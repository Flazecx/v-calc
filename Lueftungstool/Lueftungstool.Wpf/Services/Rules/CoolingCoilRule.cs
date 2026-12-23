using Lueftungstool.Wpf.Models;

namespace Lueftungstool.Wpf.Services.Rules;

/// <summary>
/// Generates IO points, text blocks, and interlocks for the cooling coil
/// (Luftkühler / Kühlregister).
/// </summary>
public sealed class CoolingCoilRule : IControlRule
{
    public string Key => "CoolingCoilRule";

    public void Apply(ControlConceptDefinition concept, ControlGenerationContext ctx)
    {
        if (!concept.Functions.KuehlregisterEnabled)
            return;

        bool hasCascade = concept.Functions.KaskadenregelungEnabled;

        // ── Text block ───────────────────────────────────────────────────────

        var controlDesc = hasCascade
            ? "Kaskadenregelung (Raumtemperatur als Führungsgrösse, Zulufttemperatur als Folgegrösse)"
            : "Zulufttemperaturregelung";

        ctx.AddTextBlock(
            sortOrder: 300,
            sectionKey: "Cooling",
            heading: "Luftkühler",
            content: $"Das Kühlregister wird über eine {controlDesc} geregelt. " +
                     "Das Kühlventil (Stellantrieb 0–10 V) wird durch den DDC-Regler angesteuert. " +
                     $"Sollwert Zulufttemperatur Kühlfall: {concept.Setpoints.SollZulufttemperaturKuehlen:F1} °C.",
            sourceKey: Key);

        // ── Interlocks ───────────────────────────────────────────────────────

        ctx.AddInterlock(
            description: "Kühlventil Sicherheitsstellung",
            condition: "Anlage ausgeschaltet",
            action: "Kühlventil schliessen (0 %)",
            severity: InterlockSeverity.Safety,
            sourceKey: Key);
    }
}
