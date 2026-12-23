using Lueftungstool.Wpf.Models;

namespace Lueftungstool.Wpf.Services.Rules;

/// <summary>
/// Generates IO points, text blocks, and safety interlocks for the
/// fire/smoke evacuation function (Brandfall).
/// </summary>
public sealed class BrandfallRule : IControlRule
{
    public string Key => "BrandfallRule";

    public void Apply(ControlConceptDefinition concept, ControlGenerationContext ctx)
    {
        if (!concept.Safety.BrandfallEnabled)
            return;

        // ── Text block ───────────────────────────────────────────────────────

        ctx.AddTextBlock(
            sortOrder: 600,
            sectionKey: "Safety.Fire",
            heading: "Brandfallsteuerung",
            content: "Bei Aktivierung des Brandfallsignals von der EMA (potentialfreier Kontakt) " +
                     "werden alle Ventilatoren sofort gestoppt und die Brandschutzklappen (BSK) geschlossen. " +
                     "Die Rückmeldeposition der Klappen wird überwacht. " +
                     "Ein Wiederanlauf der Anlage ist nur nach Quittierung durch den Betreiber möglich.",
            sourceKey: Key);

        // ── Interlocks ───────────────────────────────────────────────────────

        ctx.AddInterlock(
            description: "Brandfall-Sofortabschaltung",
            condition: "Brandfallsignal von EMA aktiv",
            action: "Alle Ventilatoren sofort stoppen, BSK schliessen, Alarm ausgeben",
            severity: InterlockSeverity.Safety,
            sourceKey: Key);

        ctx.AddInterlock(
            description: "Brandfall-Klappenüberwachung",
            condition: "Rückmeldung BSK nicht vollständig geschlossen",
            action: "Alarm ausgeben",
            severity: InterlockSeverity.Alarm,
            sourceKey: Key);
    }
}
