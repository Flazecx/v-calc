using Lueftungstool.Wpf.Models;

namespace Lueftungstool.Wpf.Services.Rules;

/// <summary>
/// Generates IO points, text blocks, and interlocks for the
/// heat-recovery unit (Wärmerückgewinnung, WRG).
/// </summary>
public sealed class HeatRecoveryRule : IControlRule
{
    public string Key => "HeatRecoveryRule";

    public void Apply(ControlConceptDefinition concept, ControlGenerationContext ctx)
    {
        if (!concept.Functions.WrgEnabled)
            return;

        var wrgTypName = concept.Functions.WrgTyp switch
        {
            WrgTypConfig.Rotationswaermetauscher => "Rotationswärmetauscher",
            WrgTypConfig.Plattenwaermetauscher   => "Plattenwärmetauscher",
            WrgTypConfig.Kreislaufverbund        => "Kreislaufverbundsystem (KVS)",
            _                                    => "Wärmerückgewinnung"
        };

        // ── Text block ───────────────────────────────────────────────────────

        ctx.AddTextBlock(
            sortOrder: 150,
            sectionKey: "HeatRecovery",
            heading: "Wärmerückgewinnung",
            content: $"Die Anlage ist mit einem {wrgTypName} ausgestattet. " +
                     "Die WRG wird automatisch gesteuert und optimiert die Energieeffizienz " +
                     "durch Rückgewinnung von Wärme aus der Abluft. " +
                     "Der Betrieb wird in Abhängigkeit der Aussen- und Zulufttemperatur geregelt.",
            sourceKey: Key);

        // ── Interlocks ───────────────────────────────────────────────────────

        ctx.AddInterlock(
            description: "WRG-Frostschutz",
            condition: "Zulufttemperatur nach WRG unterschreitet Frostschutzgrenzwert",
            action: "WRG-Leistung reduzieren oder Bypass aktivieren",
            severity: InterlockSeverity.Safety,
            sourceKey: Key);
    }
}
