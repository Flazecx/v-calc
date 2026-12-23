using Lueftungstool.Wpf.Models;

namespace Lueftungstool.Wpf.Services.Rules;

/// <summary>
/// Generates IO points and text blocks for CO₂-based demand-controlled
/// ventilation (CO₂-Regelung).
/// </summary>
public sealed class Co2ControlRule : IControlRule
{
    public string Key => "Co2ControlRule";

    public void Apply(ControlConceptDefinition concept, ControlGenerationContext ctx)
    {
        if (!concept.Functions.Co2RegelungEnabled)
            return;

        // ── Text block ───────────────────────────────────────────────────────

        ctx.AddTextBlock(
            sortOrder: 700,
            sectionKey: "Co2Control",
            heading: "CO₂-Regelung",
            content: "Der Frischluftanteil wird bedarfsgeführt über einen CO₂-Sensor geregelt. " +
                     $"Warnschwelle: {concept.Setpoints.Co2GrenzwertWarnung:F0} ppm. " +
                     $"Alarmschwelle: {concept.Setpoints.Co2GrenzwertAlarm:F0} ppm. " +
                     "Bei Überschreitung der Warnschwelle wird der Volumenstrom automatisch erhöht. " +
                     "Bei Überschreitung der Alarmschwelle wird eine Meldung ausgegeben.",
            sourceKey: Key);

        // ── Interlocks ───────────────────────────────────────────────────────

        ctx.AddInterlock(
            description: "CO₂-Grenzwert Warnung",
            condition: $"CO₂-Konzentration > {concept.Setpoints.Co2GrenzwertWarnung:F0} ppm",
            action: "Volumenstrom erhöhen",
            severity: InterlockSeverity.Warning,
            sourceKey: Key);

        ctx.AddInterlock(
            description: "CO₂-Grenzwert Alarm",
            condition: $"CO₂-Konzentration > {concept.Setpoints.Co2GrenzwertAlarm:F0} ppm",
            action: "Alarm ausgeben, maximaler Volumenstrom",
            severity: InterlockSeverity.Alarm,
            sourceKey: Key);
    }
}
