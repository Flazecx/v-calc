using System;
using System.Collections.Generic;
using System.Linq;

namespace Lueftungstool.Wpf.ViewModels.Reporting;

/// <summary>
/// Kanonische Dokumentreihenfolge der PDF-Ausgabe — die EINZIGE Quelle für die
/// Render-Reihenfolge. Die Auswahl im Ausgabe-Dialog bleibt in Kategorien
/// gruppiert; gerendert wird immer in dieser festen Ordnung (fachlicher Fluss:
/// Frontmatter → Grundlagen → Berechnung → MSRL → Betrieb → Ausschreibung →
/// Nachweise → Endmatter).
/// <para>
/// Neue <see cref="ReportBlockId"/>-Werte MÜSSEN hier eingeordnet werden —
/// der Test <c>ReportBlockOrderTests.Canonical_ContainsEveryBlockIdExactlyOnce</c>
/// schlägt sonst fehl; unbekannte IDs sortieren bis dahin stabil ans Ende.
/// </para>
/// </summary>
public static class ReportBlockOrder
{
    /// <summary>Kanonische Reihenfolge — jede ReportBlockId genau einmal.</summary>
    public static readonly IReadOnlyList<ReportBlockId> Canonical = new[]
    {
        // ── Frontmatter (projektweit) ──
        ReportBlockId.Vorblaetter,
        ReportBlockId.ProjectOverview,
        // ── Grundlagen ──
        ReportBlockId.Temperaturen,
        ReportBlockId.RoomBook,
        // ── Berechnung ──
        ReportBlockId.SchemaSnapshot,
        ReportBlockId.Apparatedaten,
        ReportBlockId.HxSnapshot,
        ReportBlockId.DuctLoss,
        ReportBlockId.Druckverlauf,
        ReportBlockId.HydraulischerAbgleich,
        ReportBlockId.Leitungsnetz,
        ReportBlockId.Sound,
        ReportBlockId.Energie,
        // ── Funktion & Regelung (MSRL) ──
        ReportBlockId.Funktionsbeschrieb,
        ReportBlockId.IoList,
        ReportBlockId.Funktionssequenzen,
        ReportBlockId.Betriebsstufen,
        // ── Betrieb & Dokumente ──
        ReportBlockId.Wartungsdokument,
        ReportBlockId.Inbetriebnahme,
        // ── Ausschreibung ──
        ReportBlockId.Ausschreibung,
        ReportBlockId.Materialauszug,
        // ── Nachweise / Formeln ──
        ReportBlockId.FormulaDuctLoss,
        ReportBlockId.FormulaSound,
        // ── Endmatter (projektweit) ──
        ReportBlockId.Pruefbericht,
        ReportBlockId.Wirtschaftlichkeit,
    };

    // ToDictionary wirft bei Duplikaten → eingebauter Guard beim ersten Zugriff.
    private static readonly Dictionary<ReportBlockId, int> Rank =
        Canonical.Select((id, i) => (id, i)).ToDictionary(x => x.id, x => x.i);

    /// <summary>Position in der kanonischen Ordnung; unbekannte IDs ans Ende (stabil).</summary>
    public static int IndexOf(ReportBlockId id)
        => Rank.TryGetValue(id, out var i) ? i : int.MaxValue;

    /// <summary>Sortiert Block-Specs stabil in die kanonische Dokumentreihenfolge.</summary>
    public static List<ReportBlockSpec> Sort(IEnumerable<ReportBlockSpec> specs)
        => specs.OrderBy(s => IndexOf(s.Id)).ToList();
}
