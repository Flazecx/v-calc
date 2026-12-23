using Lueftungstool.Wpf.Models;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Lueftungstool.Wpf.Services;

/// <summary>
/// Baut die Zusatz-Kapitel des einheitlichen Funktionsbeschrieb-Dokuments, die
/// nicht aus dem Rule-System (<see cref="ControlConceptGenerator"/>) stammen:
/// Anlagenzweck, Anlagenaufbau (aus der Komponenten-Registry), Auslegungsdaten,
/// Funktionssequenzen und die MSR-Punkte-Zusammenfassung.
/// <para>
/// SortOrder-Konvention des Gesamtdokuments:
///   10  Anlagenzweck
///   20  Anlagenaufbau
///   30  Auslegungsdaten und Sollwerte
///   100–800  Funktions-Kapitel aus den Rules (Ventilatoren … Freigabe/Nachlauf)
///   900 Regelkreise
///   920 Funktionssequenzen
///   940 Mess-, Steuer- und Meldepunkte
///   2000+ manuell hinzugefügte Kapitel
/// </para>
/// Reine Funktionen ohne WPF-Abhängigkeit — direkt testbar.
/// </summary>
public static class FunktionsbeschriebChapterBuilder
{
    public const string SectionZweck      = "Anlagenzweck";
    public const string SectionAufbau     = "Aufbau";
    public const string SectionAuslegung  = "Auslegung";
    public const string SectionSequenzen  = "Sequenzen";
    public const string SectionIoSummary  = "IoSummary";

    /// <summary>Präfix der SectionKeys manuell hinzugefügter Kapitel.</summary>
    public const string ManualSectionPrefix = "Manual.";

    // ── 1. Anlagenzweck ──────────────────────────────────────────────────────

    /// <summary>
    /// Einleitungskapitel aus den Identifikationsfeldern. Ohne jegliche Angaben
    /// (weder Identifikation noch Zweck) wird kein Kapitel erzeugt.
    /// </summary>
    public static FunctionTextBlock? BuildZweck(FunctionalDescriptionOptions o)
    {
        bool hatIdent = !string.IsNullOrWhiteSpace(o.Anlagenbezeichnung)
                     || !string.IsNullOrWhiteSpace(o.Anlagennummer)
                     || !string.IsNullOrWhiteSpace(o.Standort)
                     || !string.IsNullOrWhiteSpace(o.Objekt);
        bool hatZweck = !string.IsNullOrWhiteSpace(o.Anlagenzweck);
        if (!hatIdent && !hatZweck)
            return null;

        var sb = new StringBuilder();
        sb.Append("Die Lüftungsanlage");
        if (!string.IsNullOrWhiteSpace(o.Anlagenbezeichnung))
            sb.Append(' ').Append(o.Anlagenbezeichnung.Trim());
        if (!string.IsNullOrWhiteSpace(o.Anlagennummer))
            sb.Append(" (Anlagen-Nr. ").Append(o.Anlagennummer.Trim()).Append(')');
        if (!string.IsNullOrWhiteSpace(o.Standort))
            sb.Append(" am Standort ").Append(o.Standort.Trim());

        sb.Append(hatZweck
            ? $" dient {o.Anlagenzweck.Trim()}."
            : " dient der kontrollierten Be- und Entlüftung der angeschlossenen Räume.");

        if (!string.IsNullOrWhiteSpace(o.Objekt))
            sb.Append(" Objekt: ").Append(o.Objekt.Trim()).Append('.');

        return new FunctionTextBlock
        {
            SortOrder  = 10,
            SectionKey = SectionZweck,
            Heading    = "Anlagenzweck",
            Content    = sb.ToString(),
            SourceKey  = "ChapterBuilder.Zweck",
            Origin     = FunctionTextBlockOrigin.Generated,
        };
    }

    // ── 2. Anlagenaufbau (aus der Komponenten-Registry) ─────────────────────

    /// <summary>
    /// Aufbau-Kapitel direkt aus der zentralen Komponenten-Registry (aktive,
    /// nicht unterdrückte, für den Funktionsbeschrieb relevante Einträge).
    /// Detailangaben (WRG-Typ, Heiz-/Kühlmedium) reichern die Zeilen an.
    /// </summary>
    public static FunctionTextBlock? BuildAufbau(
        IEnumerable<PlantComponentEntry>? registry,
        FunctionalDescriptionOptions? o)
    {
        if (registry == null)
            return null;

        var relevant = registry
            .Where(e => e.RelevantForFunktionsbeschrieb && e.IsActive && !e.IsSuppressed)
            .ToList();
        if (relevant.Count == 0)
            return null;

        var sb = new StringBuilder();
        sb.AppendLine("Die Anlage besteht aus folgenden Komponenten:");
        foreach (var entry in relevant)
        {
            var line = entry.Name;
            var detail = DetailFor(entry, o);
            if (!string.IsNullOrWhiteSpace(detail))
                line += $" ({detail})";
            sb.Append("  – ").AppendLine(line);
        }

        return new FunctionTextBlock
        {
            SortOrder  = 20,
            SectionKey = SectionAufbau,
            Heading    = "Anlagenaufbau",
            Content    = sb.ToString().TrimEnd(),
            SourceKey  = "ChapterBuilder.Aufbau",
            Origin     = FunctionTextBlockOrigin.Generated,
        };
    }

    private static string DetailFor(PlantComponentEntry entry, FunctionalDescriptionOptions? o)
    {
        if (o == null) return string.Empty;

        switch (entry.Typ)
        {
            case PlantComponentType.Waermerueckgewinnung:
                var parts = new List<string>();
                if (!string.IsNullOrWhiteSpace(o.WrgTyp)) parts.Add(o.WrgTyp);
                if (o.WrgFeuchterueckgewinnung) parts.Add("mit Feuchterückgewinnung");
                if (o.WrgSpuelzone) parts.Add("mit Spülzone");
                return string.Join(", ", parts);
            case PlantComponentType.Lufterhitzer:
                return string.IsNullOrWhiteSpace(o.Heizmedium) ? string.Empty : $"Medium: {o.Heizmedium}";
            case PlantComponentType.Luftkuehler:
                var kParts = new List<string>();
                if (!string.IsNullOrWhiteSpace(o.KuehlartTyp)) kParts.Add(o.KuehlartTyp);
                if (!string.IsNullOrWhiteSpace(o.Kuehlmedium)) kParts.Add($"Medium: {o.Kuehlmedium}");
                return string.Join(", ", kParts);
            default:
                return string.Empty;
        }
    }

    // ── 3. Auslegungsdaten und Sollwerte ─────────────────────────────────────

    /// <summary>
    /// Auslegungs-Kapitel mit echten Werten aus der Berechnung (Volumenströme,
    /// WRG-Rückwärmgrad, Druckverluste) plus den erfassten Sollwerten.
    /// </summary>
    public static FunctionTextBlock? BuildAuslegung(
        double supplyVdot_m3h,
        double extractVdot_m3h,
        double totalVdot_m3h,
        bool wrgEnabled,
        string? wrgEpsT,
        double supplyPressure_Pa,
        double extractPressure_Pa,
        FunctionalDescriptionOptions? o)
    {
        var lines = new List<string>();

        if (supplyVdot_m3h > 0)
            lines.Add($"Zuluft-Volumenstrom: {supplyVdot_m3h:N0} m³/h");
        if (extractVdot_m3h > 0)
            lines.Add($"Abluft-Volumenstrom: {extractVdot_m3h:N0} m³/h");
        if (supplyVdot_m3h <= 0 && extractVdot_m3h <= 0 && totalVdot_m3h > 0)
            lines.Add($"Volumenstrom: {totalVdot_m3h:N0} m³/h");

        if (wrgEnabled && !string.IsNullOrWhiteSpace(wrgEpsT))
            lines.Add($"WRG Temperatur-Rückwärmgrad: {wrgEpsT} %");

        if (supplyPressure_Pa > 0)
            lines.Add($"Externer Druckverlust Zuluft: {supplyPressure_Pa:N0} Pa");
        if (extractPressure_Pa > 0)
            lines.Add($"Externer Druckverlust Abluft: {extractPressure_Pa:N0} Pa");

        if (o != null)
        {
            if (!string.IsNullOrWhiteSpace(o.SollZulufttemperaturHeizfall))
                lines.Add($"Soll-Zulufttemperatur Heizfall: {o.SollZulufttemperaturHeizfall} °C");
            if (!string.IsNullOrWhiteSpace(o.SollZulufttemperaturKuehlung))
                lines.Add($"Soll-Zulufttemperatur Kühlfall: {o.SollZulufttemperaturKuehlung} °C");
            if (!string.IsNullOrWhiteSpace(o.VavCo2Grenzwert))
                lines.Add($"CO₂-Grenzwert: {o.VavCo2Grenzwert} ppm");
            if (!string.IsNullOrWhiteSpace(o.FrostschutzAusloesetemperatur))
                lines.Add($"Frostschutz-Auslösetemperatur: {o.FrostschutzAusloesetemperatur} °C");
        }

        if (lines.Count == 0)
            return null;

        var sb = new StringBuilder();
        foreach (var line in lines)
            sb.Append("  – ").AppendLine(line);

        return new FunctionTextBlock
        {
            SortOrder  = 30,
            SectionKey = SectionAuslegung,
            Heading    = "Auslegungsdaten und Sollwerte",
            Content    = sb.ToString().TrimEnd(),
            SourceKey  = "ChapterBuilder.Auslegung",
            Origin     = FunctionTextBlockOrigin.Generated,
        };
    }

    // ── 6. Funktionssequenzen ────────────────────────────────────────────────

    /// <summary>
    /// Übernimmt die generierten Funktionssequenzen (Ein-/Ausschalt-, Frostschutz-,
    /// Brandfall-Sequenz) als eigenes Kapitel ins Dokument.
    /// </summary>
    public static FunctionTextBlock? BuildSequenzen(string? funktionsSequenzen)
    {
        if (string.IsNullOrWhiteSpace(funktionsSequenzen))
            return null;

        return new FunctionTextBlock
        {
            SortOrder  = 920,
            SectionKey = SectionSequenzen,
            Heading    = "Funktionssequenzen",
            Content    = funktionsSequenzen.TrimEnd(),
            SourceKey  = "ChapterBuilder.Sequenzen",
            Origin     = FunctionTextBlockOrigin.Generated,
        };
    }

    // ── 8. Mess-, Steuer- und Meldepunkte ────────────────────────────────────

    /// <summary>
    /// Kompakte MSR-Zusammenfassung aus der wirksamen I/O-Liste: Gesamtzahlen
    /// pro Signaltyp und die analogen Messpunkte im Klartext. Die vollständige
    /// Liste bleibt der I/O-Tab bzw. der eigene I/O-Report-Block.
    /// </summary>
    public static FunctionTextBlock? BuildIoSummary(IReadOnlyList<IoEntry>? ioList)
    {
        if (ioList == null)
            return null;

        var active = ioList.Where(e => !e.IsDeactivated).ToList();
        if (active.Count == 0)
            return null;

        int di = active.Count(e => e.IoTyp == "DI");
        int doCount = active.Count(e => e.IoTyp == "DO");
        int ai = active.Count(e => e.IoTyp == "AI");
        int ao = active.Count(e => e.IoTyp == "AO");

        var sb = new StringBuilder();
        sb.Append($"Die Anlage umfasst insgesamt {active.Count} Datenpunkte");
        var typParts = new List<string>();
        if (di > 0) typParts.Add($"{di} DI");
        if (doCount > 0) typParts.Add($"{doCount} DO");
        if (ai > 0) typParts.Add($"{ai} AI");
        if (ao > 0) typParts.Add($"{ao} AO");
        if (typParts.Count > 0)
            sb.Append(" (").Append(string.Join(", ", typParts)).Append(')');
        sb.AppendLine(".");

        var messpunkte = active.Where(e => e.IoTyp == "AI").ToList();
        if (messpunkte.Count > 0)
        {
            sb.AppendLine("Wesentliche Messpunkte:");
            foreach (var m in messpunkte)
            {
                var line = string.IsNullOrWhiteSpace(m.Tag) ? m.Bezeichnung : $"{m.Tag} — {m.Bezeichnung}";
                sb.Append("  – ").AppendLine(line);
            }
        }

        sb.Append("Die vollständige I/O-Liste ist im Anhang bzw. im I/O-Listen-Auszug dokumentiert.");

        return new FunctionTextBlock
        {
            SortOrder  = 940,
            SectionKey = SectionIoSummary,
            Heading    = "Mess-, Steuer- und Meldepunkte",
            Content    = sb.ToString().TrimEnd(),
            SourceKey  = "ChapterBuilder.IoSummary",
            Origin     = FunctionTextBlockOrigin.Generated,
        };
    }
}
