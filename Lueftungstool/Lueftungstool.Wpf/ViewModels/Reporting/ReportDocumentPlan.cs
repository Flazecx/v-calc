using System.Collections.Generic;
using System.Linq;

namespace Lueftungstool.Wpf.ViewModels.Reporting;

/// <summary>Ein Gliederungseintrag des Berichts (Kapitel oder Unterkapitel).</summary>
/// <param name="Number">Kapitelnummer, z. B. "3" oder "3.1".</param>
/// <param name="Title">Anzeigetitel (identisch in TOC und Dialog-Vorschau).</param>
/// <param name="Bookmark">PDF-Bookmark — verbindet Gliederung, TOC und Überschrift.</param>
/// <param name="Level">0 = Kapitel (TocEntry, fett), 1 = Unterkapitel (TocEntrySub).</param>
public sealed record ReportOutlineEntry(string Number, string Title, string Bookmark, int Level);

/// <summary>
/// Der einmal pro Build berechnete Dokumentplan: geordnete, nummerierte Gliederung
/// der gewählten Blöcke. Single Source of Truth für Render-Reihenfolge,
/// Kapitelnummern (per Bookmark-Lookup), beide Inhaltsverzeichnisse und die
/// "Dokumentstruktur"-Vorschau im Ausgabe-Dialog.
/// </summary>
public sealed class ReportDocumentPlan
{
    // ── Zentrale Bookmark-Konstanten (Plan und Composer teilen exakt diese Strings) ──

    public const string BookmarkProjektdaten = "global_projektdaten";
    public const string BookmarkVorblaetter = "global_vorblaetter";
    public const string BookmarkPruefbericht = "global_pruefbericht";
    public const string BookmarkWirtschaftlichkeit = "global_wirtschaftlichkeit";
    public const string BookmarkKostenzusammenstellung = "combined_kostenzusammenstellung";

    /// <summary>Bookmark eines Blocks im Einzel-Dokument ("rb_&lt;Id&gt;" — nur Buchstaben/Unterstrich).</summary>
    public static string BlockBookmark(ReportBlockId id) => "rb_" + id;

    /// <summary>Bookmark der Anlage-Überschrift im Kombi-Dokument.</summary>
    public static string AnlageBookmark(int index) => $"anlage_{index}";

    /// <summary>Bookmark eines Blocks innerhalb einer Anlage im Kombi-Dokument.</summary>
    public static string AnlageBlockBookmark(int index, ReportBlockId id) => $"anlage_{index}_{BlockBookmark(id)}";

    public IReadOnlyList<ReportOutlineEntry> Entries { get; }

    /// <summary>Bookmark → Kapitelnummer (z. B. "3.1") für die Überschriften-Nummerierung.</summary>
    public IReadOnlyDictionary<string, string> NumberByBookmark { get; }

    private ReportDocumentPlan(List<ReportOutlineEntry> entries)
    {
        Entries = entries;
        NumberByBookmark = entries.ToDictionary(e => e.Bookmark, e => e.Number);
    }

    /// <summary>
    /// Plan für ein Einzel-Anlagen-Dokument: gewählte Blöcke = Kapitel 1..N in
    /// kanonischer Reihenfolge (lückenlos über die Auswahl).
    /// </summary>
    public static ReportDocumentPlan CreateSingle(IReadOnlyList<ReportBlockSpec> selected)
    {
        var sorted = ReportBlockOrder.Sort(selected);
        var entries = sorted
            .Select((spec, i) => new ReportOutlineEntry(
                (i + 1).ToString(), spec.Title, BlockBookmark(spec.Id), 0))
            .ToList();
        return new ReportDocumentPlan(entries);
    }

    /// <summary>
    /// Plan für das Kombi-Dokument: Frontmatter (Vorblätter, Projektübersicht) →
    /// je Anlage ein Kapitel mit n.m-Blöcken → Endmatter (Kostenzusammenstellung
    /// bei gewählter Ausschreibung, Prüfbericht, Wirtschaftlichkeit).
    /// </summary>
    public static ReportDocumentPlan CreateCombined(
        IReadOnlyList<string> anlageNames,
        IReadOnlyList<ReportBlockSpec> selected)
    {
        var sorted = ReportBlockOrder.Sort(selected);
        var entries = new List<ReportOutlineEntry>();
        int n = 0;

        bool Has(ReportBlockId id) => sorted.Any(s => s.Id == id);

        // ── Frontmatter (projektweit, 1×) ──
        if (Has(ReportBlockId.Vorblaetter))
            entries.Add(new ReportOutlineEntry((++n).ToString(),
                "Vorblätter zur Ausschreibung", BookmarkVorblaetter, 0));
        if (Has(ReportBlockId.ProjectOverview))
            entries.Add(new ReportOutlineEntry((++n).ToString(),
                "Projektübersicht", BookmarkProjektdaten, 0));

        // ── Per Anlage ──
        var perAnlage = sorted
            .Where(s => s.Id is not (ReportBlockId.Vorblaetter
                or ReportBlockId.Pruefbericht
                or ReportBlockId.Wirtschaftlichkeit))
            .ToList();

        for (int i = 0; i < anlageNames.Count; i++)
        {
            entries.Add(new ReportOutlineEntry((++n).ToString(), anlageNames[i], AnlageBookmark(i), 0));

            int m = 0;
            foreach (var spec in perAnlage)
            {
                // Im Per-Anlage-Teil heisst die Projektübersicht "Anlageninfo".
                var title = spec.Id == ReportBlockId.ProjectOverview ? "Anlageninfo" : spec.Title;
                entries.Add(new ReportOutlineEntry($"{n}.{++m}", title,
                    AnlageBlockBookmark(i, spec.Id), 1));
            }
        }

        // ── Endmatter (projektweit, 1×) ──
        if (Has(ReportBlockId.Ausschreibung))
            entries.Add(new ReportOutlineEntry((++n).ToString(),
                "Kostenzusammenstellung", BookmarkKostenzusammenstellung, 0));
        if (Has(ReportBlockId.Pruefbericht))
            entries.Add(new ReportOutlineEntry((++n).ToString(),
                "Prüfbericht (Projekt)", BookmarkPruefbericht, 0));
        if (Has(ReportBlockId.Wirtschaftlichkeit))
            entries.Add(new ReportOutlineEntry((++n).ToString(),
                "Wirtschaftlichkeit (Projekt)", BookmarkWirtschaftlichkeit, 0));

        return new ReportDocumentPlan(entries);
    }
}

/// <summary>
/// Mutabler Nummerierungskontext eines Build-Laufs: liefert nummerierte
/// Überschriftentexte. <see cref="Chapter"/> setzt das aktuelle Kapitel (per
/// Bookmark-Lookup aus dem Plan) und resettet den Unterkapitel-Zähler;
/// <see cref="Sub"/> nummeriert Block-interne Unterüberschriften N.M — aber nur,
/// wenn das Kapitel selbst top-level ist (im Kombi-Dokument sind Blöcke bereits
/// N.M, deren Unterüberschriften bleiben unnummeriert).
/// </summary>
public sealed class ReportNumberingContext
{
    private readonly IReadOnlyDictionary<string, string> _byBookmark;
    private string? _currentChapter;
    private int _sub;

    public ReportNumberingContext(IReadOnlyDictionary<string, string> byBookmark)
    {
        _byBookmark = byBookmark;
    }

    /// <summary>Nummerierungsfreier Kontext (Fallback, z. B. für Alt-Aufrufer/Tests).</summary>
    public static ReportNumberingContext None { get; } =
        new(new Dictionary<string, string>());

    /// <summary>Kapitelüberschrift: setzt aktuelles Kapitel, Sub-Zähler zurück.</summary>
    public string Chapter(string bookmark, string title)
    {
        _sub = 0;
        _currentChapter = _byBookmark.TryGetValue(bookmark, out var n) ? n : null;
        return _currentChapter is null ? title : $"{_currentChapter} {title}";
    }

    /// <summary>Unterkapitel N.M (nur unter top-level Kapiteln, sonst unverändert).</summary>
    public string Sub(string title)
        => _currentChapter is null || _currentChapter.Contains('.')
            ? title
            : $"{_currentChapter}.{++_sub} {title}";
}
