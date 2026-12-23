using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services.Http;
using Lueftungstool.Wpf.ViewModels;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Lueftungstool.Wpf.Services;

public sealed class AiDescriptionResult
{
    public bool Success { get; init; }
    public string? Text { get; init; }
    public string? ErrorMessage { get; init; }
    public int? Remaining { get; init; }

    /// <summary>
    /// Kapitelweise geparste Antwort (SectionKey → Kapiteltext) im Dokument-Modus.
    /// <c>null</c> oder leer, wenn die Antwort keine Kapitel-Marker enthielt.
    /// </summary>
    public Dictionary<string, string>? Chapters { get; init; }
}

/// <summary>
/// KI-Anbindung des Funktionsbeschriebs über einen eigenen Proxy-Dienst
/// (siehe <see cref="AiFeatures"/>). Zwei Modi:
/// <list type="bullet">
///   <item><see cref="GenerateDocumentAsync"/> — formuliert das komplette Dokument
///   kapitelweise aus; die Antwort trägt pro Kapitel einen Marker und wird als
///   Overrides auf die bestehenden Kapitel angewendet.</item>
///   <item><see cref="GenerateChapterAsync"/> — formuliert ein einzelnes Kapitel aus.</item>
/// </list>
/// </summary>
public static class AiDescriptionService
{
    private static readonly HttpClient Http = VcalcHttp.Create(TimeSpan.FromSeconds(90));

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true
    };

    /// <summary>Marker-Format der kapitelweisen Antwort: eine Zeile pro Kapitelanfang.</summary>
    private const string ChapterMarkerPrefix = "@@KAPITEL:";

    private static readonly Regex ChapterMarkerRegex = new(
        @"^@@KAPITEL:(?<key>[^@\r\n]+)@@\s*$",
        RegexOptions.Multiline | RegexOptions.Compiled);

    // ── Dokument-Modus ───────────────────────────────────────────────────────

    /// <summary>
    /// Formuliert das komplette Funktionsbeschrieb-Dokument aus. Die aktuellen
    /// Kapitel (inkl. manueller Overrides) sind Teil des Prompts — die KI
    /// verfeinert den bestehenden Text, statt bei null anzufangen.
    /// </summary>
    public static async Task<AiDescriptionResult> GenerateDocumentAsync(
        SchemaViewModel schema,
        FunctionalDescriptionOptions options,
        IReadOnlyList<FunctionTextBlock> currentChapters,
        string? userNotes,
        CancellationToken ct = default)
    {
        var prompt = BuildDocumentPrompt(schema, options, currentChapters, userNotes);
        var systemPrompt = BuildDocumentSystemPrompt();

        var result = await SendAsync(prompt, systemPrompt, ct);
        if (!result.Success || result.Text is null)
            return result;

        return new AiDescriptionResult
        {
            Success   = true,
            Text      = result.Text,
            Remaining = result.Remaining,
            Chapters  = ParseChapterResponse(result.Text),
        };
    }

    /// <summary>Formuliert ein einzelnes Kapitel aus (Antwort = reiner Kapiteltext).</summary>
    public static async Task<AiDescriptionResult> GenerateChapterAsync(
        SchemaViewModel schema,
        FunctionalDescriptionOptions options,
        string chapterHeading,
        string chapterContent,
        string? userNotes,
        CancellationToken ct = default)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Formuliere das Kapitel «{chapterHeading}» eines Funktionsbeschriebs professionell aus.");
        sb.AppendLine();
        sb.AppendLine("## Aktueller Kapiteltext");
        sb.AppendLine(string.IsNullOrWhiteSpace(chapterContent) ? "(noch leer)" : chapterContent);
        sb.AppendLine();
        AppendProjectData(sb, schema, options);
        if (!string.IsNullOrWhiteSpace(userNotes))
        {
            sb.AppendLine("## Zusätzliche Hinweise vom Benutzer");
            sb.AppendLine(userNotes);
        }

        var systemPrompt = """
            Du bist ein erfahrener HLK-Ingenieur (Heizung, Lüftung, Klima) in der Schweiz.
            Formuliere genau EIN Kapitel eines Funktionsbeschriebs für eine Lüftungsanlage aus.

            Regeln:
            - Schreibe auf Deutsch (Schweizer Hochdeutsch, "ss" statt "ß").
            - Verwende die Projektdaten als Faktengrundlage. Erfinde keine Werte.
            - Behalte die fachliche Aussage des aktuellen Kapiteltexts bei und formuliere sie professionell aus.
            - Gib NUR den Kapiteltext aus — keine Überschrift, keine Erklärungen, keine Marker.
            """;

        return await SendAsync(sb.ToString(), systemPrompt, ct);
    }

    // ── Prompt-Aufbau ────────────────────────────────────────────────────────

    private static string BuildDocumentSystemPrompt()
    {
        return $$"""
            Du bist ein erfahrener HLK-Ingenieur (Heizung, Lüftung, Klima) in der Schweiz.
            Formuliere den Funktionsbeschrieb einer Lüftungsanlage kapitelweise professionell aus.

            Regeln:
            - Schreibe auf Deutsch (Schweizer Hochdeutsch, "ss" statt "ß").
            - Verwende die Projektdaten und die vorhandenen Kapiteltexte als Faktengrundlage. Erfinde keine Werte.
            - Wenn Benutzerhinweise den Projektdaten widersprechen, priorisiere die Projektdaten und weise auf den Widerspruch hin.
            - Behalte die vorgegebene Kapitelstruktur exakt bei: gib für jedes Kapitel einen Abschnitt aus,
              eingeleitet mit einer eigenen Zeile im Format {{ChapterMarkerPrefix}}<Schlüssel>@@
              (die Schlüssel stehen in eckigen Klammern vor jedem Kapitel).
            - Nach jeder Marker-Zeile folgt NUR der ausformulierte Kapiteltext ohne Überschrift.
            - Erfinde keine neuen Kapitel und lasse keine Kapitel weg.
            - Schreibe prägnant und technisch korrekt. Keine Erklärungen oder Kommentare ausserhalb der Kapitel.
            """;
    }

    private static string BuildDocumentPrompt(
        SchemaViewModel schema,
        FunctionalDescriptionOptions options,
        IReadOnlyList<FunctionTextBlock> currentChapters,
        string? userNotes)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Formuliere den folgenden Funktionsbeschrieb kapitelweise professionell aus.");
        sb.AppendLine();

        sb.AppendLine("## Aktuelles Dokument (Kapitel mit Schlüssel)");
        foreach (var chapter in currentChapters)
        {
            sb.AppendLine($"[{chapter.SectionKey}] {chapter.Heading}:");
            sb.AppendLine(string.IsNullOrWhiteSpace(chapter.Content) ? "(leer)" : chapter.Content);
            sb.AppendLine();
        }

        AppendProjectData(sb, schema, options);

        if (!string.IsNullOrWhiteSpace(userNotes))
        {
            sb.AppendLine("## Zusätzliche Hinweise vom Benutzer");
            sb.AppendLine(userNotes);
            sb.AppendLine();
        }

        return sb.ToString();
    }

    /// <summary>Projektdaten-Abschnitte (Identifikation, Volumenströme, Regelung, Gerätekette).</summary>
    private static void AppendProjectData(
        StringBuilder sb,
        SchemaViewModel schema,
        FunctionalDescriptionOptions options)
    {
        sb.AppendLine("## Anlagedaten");
        if (!string.IsNullOrWhiteSpace(options.Objekt))
            sb.AppendLine($"- Objekt: {options.Objekt}");
        if (!string.IsNullOrWhiteSpace(options.Anlagennummer))
            sb.AppendLine($"- Anlagen-Nr.: {options.Anlagennummer}");
        if (!string.IsNullOrWhiteSpace(options.Anlagenbezeichnung))
            sb.AppendLine($"- Bezeichnung: {options.Anlagenbezeichnung}");
        if (!string.IsNullOrWhiteSpace(options.Standort))
            sb.AppendLine($"- Standort: {options.Standort}");
        if (!string.IsNullOrWhiteSpace(options.Anlagenzweck))
            sb.AppendLine($"- Anlagenzweck: {options.Anlagenzweck}");
        sb.AppendLine();

        sb.AppendLine("## Volumenströme");
        if (schema.SupplyVdot_m3h > 0)
            sb.AppendLine($"- Zuluft: {schema.SupplyVdot_m3h:F0} m³/h");
        if (schema.ExtractVdot_m3h > 0)
            sb.AppendLine($"- Abluft: {schema.ExtractVdot_m3h:F0} m³/h");
        if (schema.SupplyVdot_m3h <= 0 && schema.ExtractVdot_m3h <= 0 && schema.Volumenstrom_m3h > 0)
            sb.AppendLine($"- Volumenstrom: {schema.Volumenstrom_m3h:F0} m³/h");
        if (schema.WrgEnabled && schema.WrgEpsT_text is { Length: > 0 })
            sb.AppendLine($"- WRG Rückwärmzahl: {schema.WrgEpsT_text} %");
        sb.AppendLine();

        sb.AppendLine("## Regelungsstrategie");
        if (schema.ReglCo2Steuerung) sb.AppendLine("- CO₂-Steuerung aktiv");
        if (schema.ReglVav) sb.AppendLine("- Variable Volumenstromregelung (VAV) aktiv");
        if (schema.ReglKvr) sb.AppendLine("- Konstantvolumenstromregelung (KVR) aktiv");
        if (schema.ReglBrandfall) sb.AppendLine("- Brandfall-Funktion aktiv");
        if (schema.ReglFrostschutzSteuerung) sb.AppendLine("- Frostschutz-Steuerung aktiv");
        if (schema.ReglNachtAuskuehlung) sb.AppendLine("- Nachtauskühlung aktiv");
        sb.AppendLine();

        var deviceSummary = BuildDeviceSummary(schema);
        if (!string.IsNullOrWhiteSpace(deviceSummary))
        {
            sb.AppendLine("## Geräte im Schema (Detailkette)");
            sb.AppendLine(deviceSummary);
            sb.AppendLine();
        }
    }

    private static string BuildDeviceSummary(SchemaViewModel schema)
    {
        if (schema.Devices.Count == 0)
            return string.Empty;

        var sb = new StringBuilder();
        var devices = schema.Devices
            .OrderBy(d => d.X)
            .ToList();

        foreach (var dev in devices)
        {
            sb.AppendLine($"- {dev.BlockLabel} ({dev.MediumShort}, {dev.TypShort})");
        }

        return sb.ToString().TrimEnd();
    }

    // ── Antwort-Parsing ──────────────────────────────────────────────────────

    /// <summary>
    /// Zerlegt eine Dokument-Antwort anhand der Kapitel-Marker in
    /// SectionKey → Kapiteltext. Liefert eine leere Map, wenn keine Marker vorkommen.
    /// </summary>
    internal static Dictionary<string, string> ParseChapterResponse(string text)
    {
        var result = new Dictionary<string, string>();
        var matches = ChapterMarkerRegex.Matches(text);

        for (int i = 0; i < matches.Count; i++)
        {
            var key = matches[i].Groups["key"].Value.Trim();
            int contentStart = matches[i].Index + matches[i].Length;
            int contentEnd = i + 1 < matches.Count ? matches[i + 1].Index : text.Length;
            var content = text[contentStart..contentEnd].Trim();
            if (key.Length > 0 && content.Length > 0)
                result[key] = content;
        }

        return result;
    }

    // ── Projekt-Fragen (Q&A mit Anlagen-Kontext) ─────────────────────────────

    /// <summary>
    /// Beantwortet eine freie Frage zur konkreten Anlage. Der Prompt enthält
    /// die Projektdaten und das aktuelle Funktionsbeschrieb-Dokument als
    /// Faktengrundlage — im Gegensatz zu <see cref="SendFreeformAsync"/>,
    /// das ohne Projektbezug arbeitet.
    /// </summary>
    public static Task<AiDescriptionResult> AnswerProjectQuestionAsync(
        SchemaViewModel schema,
        FunctionalDescriptionOptions options,
        IReadOnlyList<FunctionTextBlock> currentChapters,
        string question,
        CancellationToken ct = default)
    {
        var prompt = BuildProjectQuestionPrompt(schema, options, currentChapters, question);

        const string systemPrompt = """
            Du bist ein erfahrener HLK-Ingenieur (Heizung, Lüftung, Klima) in der Schweiz.
            Beantworte Fragen zu einer konkreten Lüftungsanlage anhand der mitgelieferten
            Projektdaten und des Funktionsbeschriebs.

            Regeln:
            - Schreibe auf Deutsch (Schweizer Hochdeutsch, "ss" statt "ß").
            - Stütze dich primär auf die mitgelieferten Daten. Erfinde keine Werte.
            - Fehlt eine Angabe in den Daten, sage das explizit — und gib, wenn sinnvoll,
              eine allgemeine fachliche Einschätzung, klar als solche gekennzeichnet.
            - Antworte prägnant und technisch korrekt, ohne Floskeln.
            """;

        return SendAsync(prompt, systemPrompt, ct);
    }

    internal static string BuildProjectQuestionPrompt(
        SchemaViewModel schema,
        FunctionalDescriptionOptions options,
        IReadOnlyList<FunctionTextBlock> currentChapters,
        string question)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Beantworte die folgende Frage zur unten beschriebenen Lüftungsanlage.");
        sb.AppendLine();
        sb.AppendLine("## Frage");
        sb.AppendLine(question);
        sb.AppendLine();

        AppendProjectData(sb, schema, options);

        if (currentChapters.Count > 0)
        {
            sb.AppendLine("## Funktionsbeschrieb (aktueller Stand)");
            foreach (var chapter in currentChapters)
            {
                sb.AppendLine($"### {chapter.Heading}");
                sb.AppendLine(string.IsNullOrWhiteSpace(chapter.Content) ? "(leer)" : chapter.Content);
                sb.AppendLine();
            }
        }

        return sb.ToString();
    }

    // ── Freiform-Fragen (HLK-Assistent) ──────────────────────────────────────

    public static Task<AiDescriptionResult> SendFreeformAsync(
        string question,
        CancellationToken ct = default)
    {
        const string systemPrompt =
            "Du bist ein erfahrener HLK-Ingenieur (Heizung, Lüftung, Klima) in der Schweiz. " +
            "Beantworte Fragen fachlich korrekt und prägnant auf Deutsch (Schweizer Hochdeutsch, \"ss\" statt \"ß\"). " +
            "Du darfst auf alle Themen rund um Lüftung, Klima, Heizung, Kälte, Regeltechnik und Gebäudetechnik eingehen. " +
            "Nenne keine Normen und gib keine Inhalte, Tabellenwerte oder Grenzwerte aus Normen wieder; " +
            "weise bei solchen Fragen darauf hin, dass die gültigen Vorgaben selbst nachzuschlagen sind.";

        return SendAsync(question, systemPrompt, ct);
    }

    // ── Gemeinsamer Proxy-Aufruf ─────────────────────────────────────────────

    private static async Task<AiDescriptionResult> SendAsync(
        string prompt,
        string systemPrompt,
        CancellationToken ct)
    {
        if (!AiFeatures.IsEnabled)
            return new AiDescriptionResult { Success = false, ErrorMessage = AiFeatures.DisabledMessage };

        var requestBody = new
        {
            prompt,
            system_prompt = systemPrompt
        };

        var json = JsonSerializer.Serialize(requestBody);

        HttpResponseMessage response;
        try
        {
            // 2 Versuche, nur Verbindungsfehler. Kein Retry bei Timeout: die Generierung
            // verbraucht serverseitig Quota — der Server könnte trotz Timeout fertig sein.
            response = await HttpRetry.SendWithRetryAsync(
                ct2 => Http.PostAsync(GetProxyUrl(),
                    new StringContent(json, Encoding.UTF8, "application/json"), ct2),
                maxAttempts: 2,
                retryOnTimeout: false,
                ct: ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (TaskCanceledException)
        {
            return new AiDescriptionResult
            {
                Success = false,
                ErrorMessage = "Zeitüberschreitung. Bitte prüfen Sie Ihre Internetverbindung."
            };
        }
        catch (HttpRequestException)
        {
            return new AiDescriptionResult
            {
                Success = false,
                ErrorMessage = "Server nicht erreichbar. Bitte prüfen Sie Ihre Internetverbindung."
            };
        }

        string responseBody;
        try
        {
            responseBody = await response.Content.ReadAsStringAsync(ct);
        }
        catch
        {
            return new AiDescriptionResult
            {
                Success = false,
                ErrorMessage = "Antwort konnte nicht gelesen werden."
            };
        }

        ServerResponse? serverResponse;
        try
        {
            serverResponse = JsonSerializer.Deserialize<ServerResponse>(responseBody, JsonOpts);
        }
        catch
        {
            return new AiDescriptionResult
            {
                Success = false,
                ErrorMessage = "Ungültige Server-Antwort."
            };
        }

        if (serverResponse is null || !serverResponse.Ok)
        {
            return new AiDescriptionResult
            {
                Success = false,
                ErrorMessage = serverResponse?.Error ?? "Unbekannter Fehler"
            };
        }

        return new AiDescriptionResult
        {
            Success = true,
            Text = serverResponse.Text,
            Remaining = serverResponse.Remaining
        };
    }

    private static string GetProxyUrl() => AiFeatures.ProxyUrl ?? string.Empty;

    private sealed class ServerResponse
    {
        public bool Ok { get; set; }
        public string? Text { get; set; }
        public string? Error { get; set; }
        public int? Remaining { get; set; }
    }
}
