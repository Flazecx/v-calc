using ClosedXML.Excel;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services;
using Lueftungstool.Wpf.ViewModels;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Lueftungstool.Wpf.Services;

public class ExcelExportService
{
    public void ExportRaumbuchExcel(string path, IReadOnlyList<RoomRowViewModel> rooms)
    {
        using var workbook = new XLWorkbook();
        var ws = workbook.AddWorksheet("Raumbuch");

        var headers = new[]
        {
            "Raum", "Nutzung", "Fläche [m²]", "Personen", "RLQ-Stufe",
            "Raumvolumen [m³]", "Luftwechsel-Vorgabe [1/h]",
            "V̇/Person [m³/h]", "V̇/Fläche [m³/(h·m²)]",
            "LH [dB(A)]", "ΔT [K]",
            "V̇ gewählt [m³/h]", "Luftwechsel [1/h]"
        };

        for (int i = 0; i < headers.Length; i++)
        {
            ws.Cell(1, i + 1).Value = headers[i];
            ws.Cell(1, i + 1).Style.Font.Bold = true;
            ws.Cell(1, i + 1).Style.Fill.BackgroundColor = XLColor.LightGray;
        }

        for (int row = 0; row < rooms.Count; row++)
        {
            var r = rooms[row];
            var xlRow = row + 2;

            ws.Cell(xlRow, 1).Value = r.Name ?? "";
            ws.Cell(xlRow, 2).Value = r.Nutzung ?? "";
            ws.Cell(xlRow, 3).Value = r.Area_m2;
            ws.Cell(xlRow, 4).Value = r.Persons;
            // Die Stufe und die Raten, mit denen gerechnet wird: Bei «Manuell» gilt keine Stufe,
            // bei «Nach RLQ-Stufe» gelten die Raten der Stufe statt der am Raum hinterlegten.
            if (r.IsStufenMode) ws.Cell(xlRow, 5).Value = (int)r.AirQualityCategory;
            else ws.Cell(xlRow, 5).Value = "";
            ws.Cell(xlRow, 6).Value = r.RoomVolume_m3;
            ws.Cell(xlRow, 7).Value = r.Ach_1h;
            ws.Cell(xlRow, 8).Value = r.RateJePersonWirksam;
            ws.Cell(xlRow, 9).Value = r.RateJeFlaecheWirksam;
            ws.Cell(xlRow, 10).Value = r.LH_dBA;
            ws.Cell(xlRow, 11).Value = r.DeltaT_SupIda_K;            // die ΔT, mit der gerechnet wird
            ws.Cell(xlRow, 12).Value = r.Qv_m3h;
            ws.Cell(xlRow, 13).Value = Math.Round(r.Luftwechsel_1h, 2);  // ergibt sich aus V̇ gewählt ÷ Raumvolumen
        }

        ws.Columns().AdjustToContents();
        if (rooms.Count > 0)
            ws.RangeUsed()?.SetAutoFilter();

        workbook.SaveAs(path);
    }

    public void ExportRaumbuchCsv(string path, IReadOnlyList<RoomRowViewModel> rooms)
    {
        var sb = new StringBuilder();

        sb.AppendLine("Raum;Nutzung;Fläche [m²];Personen;RLQ-Stufe;Raumvolumen [m³];Luftwechsel-Vorgabe [1/h];V̇/Person [m³/h];V̇/Fläche [m³/(h·m²)];LH [dB(A)];ΔT [K];V̇ gewählt [m³/h];Luftwechsel [1/h]");

        foreach (var r in rooms)
        {
            sb.AppendLine(
                $"{Esc(r.Name)};{Esc(r.Nutzung)};{r.Area_m2:0.##};{r.Persons};{(r.IsStufenMode ? ((int)r.AirQualityCategory).ToString() : "")};" +
                $"{r.RoomVolume_m3:0.##};{r.Ach_1h:0.##};{r.RateJePersonWirksam:0.##};" +
                $"{r.RateJeFlaecheWirksam:0.##};{r.LH_dBA:0.#};{r.DeltaT_SupIda_K:0.#};{r.Qv_m3h:0};{r.Luftwechsel_1h:0.##}");
        }

        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    }

    public void ExportMaterialauszugExcel(string path, IReadOnlyList<MaterialauszugSnapshot> snapshots)
    {
        var vergeben = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        using var workbook = new XLWorkbook();

        foreach (var snap in snapshots)
        {
            var ws = workbook.AddWorksheet(BlattName(snap.AnlageName, vergeben));

            var headers = new[] { "Pos.", "Kategorie", "Bezeichnung", "Menge", "Einheit", "Bemerkung", "Quelle" };
            for (int i = 0; i < headers.Length; i++)
            {
                ws.Cell(1, i + 1).Value = headers[i];
                ws.Cell(1, i + 1).Style.Font.Bold = true;
                ws.Cell(1, i + 1).Style.Fill.BackgroundColor = XLColor.LightGray;
            }

            for (int row = 0; row < snap.Items.Count; row++)
            {
                var item = snap.Items[row];
                var xlRow = row + 2;
                ws.Cell(xlRow, 1).Value = item.Pos;
                ws.Cell(xlRow, 2).Value = item.Kategorie;
                ws.Cell(xlRow, 3).Value = item.Bezeichnung;
                ws.Cell(xlRow, 4).Value = item.Menge;
                ws.Cell(xlRow, 5).Value = item.Einheit;
                ws.Cell(xlRow, 6).Value = item.Bemerkung ?? "";
                ws.Cell(xlRow, 7).Value = item.Quelle ?? "";
            }

            ws.Columns().AdjustToContents();
            if (snap.Items.Count > 0)
                ws.RangeUsed()?.SetAutoFilter();
        }

        workbook.SaveAs(path);
    }

    /// <summary>
    /// Exportiert die I/O-Liste einer Anlage als Excel-Arbeitsblatt — der
    /// Übergabe-Artefakt für den Elektro-/MSR-Fachplaner. Deaktivierte
    /// Einträge werden durchgestrichen mitgeführt (Dokumentationszweck),
    /// die Summenzeile zählt nur aktive Punkte.
    /// </summary>
    public void ExportIoListeExcel(string path, string anlageName, IReadOnlyList<IoEntry> entries)
    {
        using var workbook = new XLWorkbook();
        var ws = workbook.AddWorksheet("IO-Liste");

        // Titel + Summenzeile
        var aktive = entries.Where(e => !e.IsDeactivated).ToList();
        int Count(string ioTyp) => aktive.Count(e => e.IoTyp == ioTyp);

        ws.Cell(1, 1).Value = string.IsNullOrWhiteSpace(anlageName)
            ? "I/O-Liste"
            : $"I/O-Liste — {anlageName}";
        ws.Cell(1, 1).Style.Font.Bold = true;
        ws.Cell(1, 1).Style.Font.FontSize = 14;

        ws.Cell(2, 1).Value =
            $"DI {Count("DI")}  ·  DO {Count("DO")}  ·  AI {Count("AI")}  ·  AO {Count("AO")}  ·  Total {aktive.Count} aktiv";
        ws.Cell(2, 1).Style.Font.FontColor = XLColor.Gray;

        const int headerRow = 4;
        var headers = new[]
        {
            "Nr", "Tag", "Bezeichnung", "Typ", "Kategorie",
            "Apparat", "Einheit", "Bemerkung", "Quelle", "Status"
        };
        for (int i = 0; i < headers.Length; i++)
        {
            ws.Cell(headerRow, i + 1).Value = headers[i];
            ws.Cell(headerRow, i + 1).Style.Font.Bold = true;
            ws.Cell(headerRow, i + 1).Style.Fill.BackgroundColor = XLColor.LightGray;
        }

        for (int row = 0; row < entries.Count; row++)
        {
            var e = entries[row];
            var xlRow = headerRow + 1 + row;

            ws.Cell(xlRow, 1).Value = e.Nr;
            ws.Cell(xlRow, 2).Value = e.Tag;
            ws.Cell(xlRow, 3).Value = e.Bezeichnung;
            ws.Cell(xlRow, 4).Value = e.IoTyp;
            ws.Cell(xlRow, 5).Value = e.KategorieLabel;
            ws.Cell(xlRow, 6).Value = e.Apparat;
            ws.Cell(xlRow, 7).Value = e.Einheit;
            ws.Cell(xlRow, 8).Value = e.Bemerkung;
            ws.Cell(xlRow, 9).Value = e.OriginLabel;
            ws.Cell(xlRow, 10).Value = e.IsDeactivated ? "Deaktiviert" : "Aktiv";

            if (e.IsDeactivated)
            {
                var range = ws.Range(xlRow, 1, xlRow, headers.Length);
                range.Style.Font.Strikethrough = true;
                range.Style.Font.FontColor = XLColor.Gray;
            }
        }

        ws.Columns().AdjustToContents();
        if (entries.Count > 0)
            ws.Range(headerRow, 1, headerRow + entries.Count, headers.Length).SetAutoFilter();

        workbook.SaveAs(path);
    }

    /// <summary>
    /// Blattname für eine Anlage: höchstens 31 Zeichen, ohne die in Excel unzulässigen Zeichen
    /// und je Mappe nur einmal (zwei gleichnamige Anlagen erhalten «(2)», «(3)» …).
    /// </summary>
    internal static string BlattName(string? anlageName, ISet<string> vergeben)
    {
        const int MaxLaenge = 31;
        var name = string.IsNullOrWhiteSpace(anlageName) ? "Materialauszug" : anlageName.Trim();
        foreach (var c in new[] { '/', '\\', '?', '*', '[', ']', ':' })
            name = name.Replace(c, '-');
        name = name.Trim('\'');
        if (name.Length == 0) name = "Materialauszug";
        if (name.Length > MaxLaenge) name = name[..MaxLaenge];

        var eindeutig = name;
        for (int n = 2; !vergeben.Add(eindeutig); n++)
        {
            var zusatz = $" ({n})";
            eindeutig = (name.Length + zusatz.Length > MaxLaenge ? name[..(MaxLaenge - zusatz.Length)] : name) + zusatz;
        }
        return eindeutig;
    }

    public void ExportMaterialauszugCsv(string path, IReadOnlyList<MaterialauszugSnapshot> snapshots)
    {
        var sb = new StringBuilder();

        foreach (var snap in snapshots)
        {
            if (!string.IsNullOrWhiteSpace(snap.AnlageName))
                sb.AppendLine($"# Anlage: {snap.AnlageName}");

            sb.AppendLine("Pos.;Kategorie;Bezeichnung;Menge;Einheit;Bemerkung;Quelle");

            foreach (var item in snap.Items)
            {
                sb.AppendLine(
                    $"{item.Pos};{Esc(item.Kategorie)};{Esc(item.Bezeichnung)};{item.Menge:0.###};" +
                    $"{Esc(item.Einheit)};{Esc(item.Bemerkung)};{Esc(item.Quelle)}");
            }

            sb.AppendLine();
        }

        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    }

    private static string Esc(string? val)
    {
        if (string.IsNullOrEmpty(val)) return "";
        if (val.Contains(';') || val.Contains('\n') || val.Contains('"'))
            return $"\"{val.Replace("\"", "\"\"")}\"";
        return val;
    }
}
