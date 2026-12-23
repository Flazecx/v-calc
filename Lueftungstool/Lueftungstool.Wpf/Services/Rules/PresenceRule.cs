using Lueftungstool.Wpf.Models;

namespace Lueftungstool.Wpf.Services.Rules;

/// <summary>
/// Generates IO points and text blocks for occupancy-based demand control
/// (Anwesenheitssteuerung / Präsenz).
/// </summary>
public sealed class PresenceRule : IControlRule
{
    public string Key => "PresenceRule";

    public void Apply(ControlConceptDefinition concept, ControlGenerationContext ctx)
    {
        if (!concept.Functions.AnwesenheitEnabled)
            return;

        // ── Text block ───────────────────────────────────────────────────────

        ctx.AddTextBlock(
            sortOrder: 750,
            sectionKey: "Presence",
            heading: "Anwesenheitssteuerung",
            content: "Die Lüftungsanlage wird über Präsenzmelder bedarfsgeführt betrieben. " +
                     "Bei erkannter Anwesenheit wird die Anlage in den Komfort-Betriebsmodus " +
                     "versetzt. Bei Abwesenheit wird auf reduzierten Betrieb oder Standby umgeschaltet.",
            sourceKey: Key);

        // ── Interlocks ───────────────────────────────────────────────────────

        ctx.AddInterlock(
            description: "Betriebsartwechsel Anwesenheit",
            condition: "Präsenzmelder: Anwesenheit erkannt",
            action: "Betriebsart auf Komfort schalten",
            severity: InterlockSeverity.Warning,
            sourceKey: Key);
    }
}
