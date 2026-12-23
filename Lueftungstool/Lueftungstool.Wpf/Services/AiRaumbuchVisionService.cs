using Lueftungstool.Core.FloorPlan;
using Lueftungstool.Wpf.Services.Http;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace Lueftungstool.Wpf.Services;

/// <summary>Ein von der Vision-KI erkannter Raum (Geometrie bereits in Plankoordinaten).</summary>
public sealed record VisionRoom(
    DetectedRoom Room, string? Nutzung, int? Persons, double? Confidence, string? Note);

public sealed class AiRaumbuchVisionResult
{
    public bool Success { get; init; }
    public IReadOnlyList<VisionRoom> Rooms { get; init; } = Array.Empty<VisionRoom>();
    public string? ErrorMessage { get; init; }
    public int? Remaining { get; init; }
}

/// <summary>
/// KI-Raumerkennung aus einem <b>Bild</b> des Grundrisses (Vision-Modell) – layer- und
/// linienunabhängig. Läuft über einen eigenen Proxy-Dienst (kein API-Key im Client,
/// siehe <see cref="AiFeatures"/>); der Proxy reicht das Bild als Bild-Block an das KI-Modell weiter.
///
/// Das Modell liefert Raum-Polygone in <b>Bildpixeln</b>; diese werden über
/// <see cref="PlanImageTransform"/> exakt in Plankoordinaten und Flächen zurückgerechnet. Die
/// Geometrie ist näherungsweise (Vision zeichnet nicht pixelgenau) und im Review/Polygon-Editing
/// korrigierbar.
/// </summary>
public static class AiRaumbuchVisionService
{
    private static readonly HttpClient Http = VcalcHttp.Create(TimeSpan.FromSeconds(120));

    private static readonly JsonSerializerOptions EnvelopeOpts = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private static readonly JsonSerializerOptions ItemOpts = new()
    {
        PropertyNameCaseInsensitive = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString
    };

    public static async Task<AiRaumbuchVisionResult> GenerateAsync(
        byte[] pngImage,
        PlanImageTransform transform,
        double unitScaleToMm,
        IReadOnlyList<string> availableNutzungen,
        CancellationToken ct = default)
    {
        if (!AiFeatures.IsEnabled)
            return Fail(AiFeatures.DisabledMessage);
        if (pngImage.Length == 0)
            return Fail("Kein Grundriss-Bild vorhanden.");

        var requestBody = new
        {
            prompt = BuildPrompt(transform, availableNutzungen),
            system_prompt = BuildSystemPrompt(),
            image = Convert.ToBase64String(pngImage)
        };

        var json = JsonSerializer.Serialize(requestBody);

        HttpResponseMessage response;
        try
        {
            // Kein Retry bei Timeout: die Generierung verbraucht serverseitig Quota.
            response = await HttpRetry.SendWithRetryAsync(
                ct2 => Http.PostAsync(GetProxyUrl(),
                    new StringContent(json, Encoding.UTF8, "application/json"), ct2),
                maxAttempts: 2,
                retryOnTimeout: false,
                ct: ct);
        }
        catch (TaskCanceledException)
        {
            return Fail("Zeitüberschreitung. Bitte prüfen Sie Ihre Internetverbindung.");
        }
        catch (HttpRequestException)
        {
            return Fail("Server nicht erreichbar. Bitte prüfen Sie Ihre Internetverbindung.");
        }

        string responseBody;
        try { responseBody = await response.Content.ReadAsStringAsync(ct); }
        catch { return Fail("Antwort konnte nicht gelesen werden."); }

        ServerResponse? server;
        try { server = JsonSerializer.Deserialize<ServerResponse>(responseBody, EnvelopeOpts); }
        catch { return Fail("Ungültige Server-Antwort."); }

        if (server is null || !server.Ok)
            return Fail(server?.Error ?? "Unbekannter Fehler");

        var rooms = ParseAndMap(server.Text, transform, unitScaleToMm);
        if (rooms.Count == 0)
            return Fail("Die KI-Antwort konnte nicht ausgewertet werden (keine Räume erkannt).");

        return new AiRaumbuchVisionResult
        {
            Success = true,
            Rooms = rooms,
            Remaining = server.Remaining
        };
    }

    /// <summary>
    /// Parst die Modell-Antwort (JSON-Array mit Pixel-Polygonen) und rechnet jedes Polygon über
    /// <paramref name="transform"/> in Plankoordinaten + Fläche um. Tolerant gegenüber
    /// Markdown-Codefences und Text vor/nach dem Array.
    /// </summary>
    public static IReadOnlyList<VisionRoom> ParseAndMap(
        string? text, PlanImageTransform transform, double unitScaleToMm)
    {
        if (string.IsNullOrWhiteSpace(text)) return Array.Empty<VisionRoom>();

        var start = text.IndexOf('[');
        var end = text.LastIndexOf(']');
        if (start < 0 || end <= start) return Array.Empty<VisionRoom>();

        var jsonArray = text.Substring(start, end - start + 1);

        List<ItemDto>? dtos;
        try { dtos = JsonSerializer.Deserialize<List<ItemDto>>(jsonArray, ItemOpts); }
        catch { return Array.Empty<VisionRoom>(); }
        if (dtos is null) return Array.Empty<VisionRoom>();

        var rooms = new List<VisionRoom>();
        foreach (var d in dtos)
        {
            if (d.Polygon is null || d.Polygon.Count < 3) continue;

            var planPoly = d.Polygon
                .Where(p => p != null && p.Count >= 2)
                .Select(p => transform.ToPlan(p[0], p[1]))
                .ToList();
            if (planPoly.Count < 3) continue;

            var area = Math.Round(Math.Abs(PolygonMath.ComputeAreaM2(planPoly, unitScaleToMm)), 2);
            var name = string.IsNullOrWhiteSpace(d.Name) ? $"Raum {rooms.Count + 1}" : d.Name.Trim();
            var nutzung = string.IsNullOrWhiteSpace(d.Nutzung) ? null : d.Nutzung.Trim();
            var persons = d.Persons.HasValue ? Math.Max(0, d.Persons.Value) : (int?)null;

            rooms.Add(new VisionRoom(
                new DetectedRoom(name, planPoly, area),
                nutzung, persons, d.Confidence,
                string.IsNullOrWhiteSpace(d.Note) ? null : d.Note!.Trim()));
        }

        return rooms;
    }

    private static AiRaumbuchVisionResult Fail(string message) =>
        new() { Success = false, ErrorMessage = message };

    private static string BuildSystemPrompt() => """
        Du bist ein erfahrener HLK-Ingenieur (Heizung, Lüftung, Klima) in der Schweiz und
        erkennst aus dem Bild eines Gebäude-Grundrisses die einzelnen Räume.

        Identifiziere jeden abgeschlossenen Raum (Büros, Sitzungszimmer, WC, Flur, Technik usw.).
        Nimm NICHT das Blatt/den Plankopf/Rahmen als Raum. Für jeden Raum bestimmst du:
        1. polygon: die Raumkontur als Liste von [x,y]-Bildpixeln (Ursprung oben links, x nach
           rechts, y nach unten). So genau wie möglich entlang der Innenkanten der Wände.
        2. name: der im Plan eingetragene Raumname, sonst eine treffende Bezeichnung.
        3. nutzung: möglichst aus der vorgegebenen Liste "Verfügbare Nutzungen".
        4. persons: Personenzahl, falls aus Beschriftung/Bestuhlung ableitbar, sonst null.
        5. confidence: deine Sicherheit (0.0 bis 1.0).
        6. note: kurzer Hinweis (optional).

        Antworte AUSSCHLIESSLICH mit einem gültigen JSON-Array – ein Objekt pro Raum. Kein
        Markdown, keine Erklärungen. Schema:
        [{"name":"Büro","nutzung":"Büro","persons":null,"confidence":0.8,"note":"",
          "polygon":[[120,80],[300,80],[300,210],[120,210]]}]
        """;

    private static string BuildPrompt(PlanImageTransform t, IReadOnlyList<string> availableNutzungen)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Das Bild ist ein Grundriss, {t.PixelWidth} x {t.PixelHeight} Pixel (Ursprung oben links).");
        sb.AppendLine();
        sb.AppendLine("Verfügbare Nutzungen:");
        sb.AppendLine(availableNutzungen.Count > 0
            ? string.Join(", ", availableNutzungen)
            : "(keine vorgegeben – wähle treffende Bezeichnungen)");
        sb.AppendLine();
        sb.AppendLine("Gib für jeden erkannten Raum ein JSON-Objekt mit polygon (Bildpixel), name, "
            + "nutzung, persons, confidence, note zurück. Nur das JSON-Array.");
        return sb.ToString();
    }

    private static string GetProxyUrl() => AiFeatures.ProxyUrl ?? string.Empty;

    private sealed class ServerResponse
    {
        public bool Ok { get; set; }
        public string? Text { get; set; }
        public string? Error { get; set; }
        public int? Remaining { get; set; }
    }

    private sealed class ItemDto
    {
        public string? Name { get; set; }
        public string? Nutzung { get; set; }
        public int? Persons { get; set; }
        public double? Confidence { get; set; }
        public string? Note { get; set; }
        public List<List<double>>? Polygon { get; set; }
    }
}
