using Lueftungstool.Wpf.Models;

namespace Lueftungstool.Wpf.Services.Rules;

/// <summary>
/// Generates IO points and text blocks for the humidifier (Befeuchter).
/// </summary>
public sealed class HumidifierRule : IControlRule
{
    public string Key => "HumidifierRule";

    public void Apply(ControlConceptDefinition concept, ControlGenerationContext ctx)
    {
        if (!concept.Functions.BefeuchterEnabled)
            return;

        // ── Text block ───────────────────────────────────────────────────────

        ctx.AddTextBlock(
            sortOrder: 400,
            sectionKey: "Humidifier",
            heading: "Befeuchter",
            content: "Der Befeuchter wird bedarfsabhängig aktiviert, wenn die relative Zuluftfeuchte " +
                     $"unter den Sollwert von {concept.Setpoints.FeuchteSollwertMin:F0} % r.H. fällt. " +
                     "Das Befeuchtungsventil wird stufenlos über den DDC-Regler angesteuert.",
            sourceKey: Key);

        // ── Interlocks ───────────────────────────────────────────────────────

        ctx.AddInterlock(
            description: "Befeuchter-Verriegelung bei Ventilatorstillstand",
            condition: "Zuluftventilator nicht in Betrieb",
            action: "Befeuchter sperren",
            severity: InterlockSeverity.Safety,
            sourceKey: Key);
    }
}
