using Lueftungstool.Wpf.Models;

namespace Lueftungstool.Wpf.Services.Rules;

/// <summary>
/// Generates IO points, text blocks, and interlocks for the heating coil
/// (Lufterhitzer / Heizregister).
/// </summary>
public sealed class HeatingCoilRule : IControlRule
{
    public string Key => "HeatingCoilRule";

    public void Apply(ControlConceptDefinition concept, ControlGenerationContext ctx)
    {
        if (!concept.Functions.HeizregisterEnabled)
            return;

        bool hasCascade = concept.Functions.KaskadenregelungEnabled;

        // ── Text block ───────────────────────────────────────────────────────

        var controlDesc = hasCascade
            ? "Kaskadenregelung (Raumtemperatur als Führungsgrösse, Zulufttemperatur als Folgegrösse)"
            : "Zulufttemperaturregelung";

        ctx.AddTextBlock(
            sortOrder: 200,
            sectionKey: "Heating",
            heading: "Lufterhitzer",
            content: $"Das Heizregister wird über eine {controlDesc} geregelt. " +
                     "Das Heizventil (Stellantrieb 0–10 V) wird durch den DDC-Regler angesteuert. " +
                     $"Sollwert Zulufttemperatur Heizfall: {concept.Setpoints.SollZulufttemperaturHeizen:F1} °C.",
            sourceKey: Key);

        // ── Interlocks ───────────────────────────────────────────────────────

        ctx.AddInterlock(
            description: "Heizventil Frostschutzstellung",
            condition: "Anlage ausgeschaltet oder Frostschutz aktiv",
            action: "Heizventil auf 100 % öffnen",
            severity: InterlockSeverity.Safety,
            sourceKey: Key);
    }
}
