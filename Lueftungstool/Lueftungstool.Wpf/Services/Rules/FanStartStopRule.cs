using Lueftungstool.Wpf.Models;

namespace Lueftungstool.Wpf.Services.Rules;

/// <summary>
/// Generates IO points, text blocks, and interlocks for the system release /
/// post-run function (Freigabe / Nachlauf).
/// The rule is active when the startup logic uses a time schedule or an
/// external signal (i.e. not manual-only).
/// </summary>
public sealed class FanStartStopRule : IControlRule
{
    public string Key => "FanStartStopRule";

    public void Apply(ControlConceptDefinition concept, ControlGenerationContext ctx)
    {
        bool hasScheduledRelease =
            concept.OperatingMode.Startlogik is
                StartlogikTyp.Zeitprogramm or
                StartlogikTyp.Kombiniert or
                StartlogikTyp.ExterneFreigabe;

        if (!hasScheduledRelease)
            return;

        // ── Text block ───────────────────────────────────────────────────────

        var startlogikText = concept.OperatingMode.Startlogik switch
        {
            StartlogikTyp.Zeitprogramm    => "ein Zeitprogramm (Schaltuhr)",
            StartlogikTyp.ExterneFreigabe => "ein externes Freigabesignal",
            StartlogikTyp.Kombiniert      => "Zeitprogramm und externes Freigabesignal (kombiniert)",
            _                             => "das Betriebsprogramm"
        };

        ctx.AddTextBlock(
            sortOrder: 800,
            sectionKey: "StartStop",
            heading: "Freigabe / Nachlauf",
            content: $"Die Anlage wird über {startlogikText} freigegeben. " +
                     "Ausserhalb der parametrierten Betriebszeiten befindet sich die Anlage im Standby. " +
                     "Nach der Abschaltung laufen die Ventilatoren für eine parametrierbare " +
                     "Nachlaufzeit weiter, bevor die Luftklappen geschlossen werden.",
            sourceKey: Key);

        // ── Interlocks ───────────────────────────────────────────────────────

        ctx.AddInterlock(
            description: "Freigabe-Verriegelung",
            condition: "Kein Freigabesignal aktiv",
            action: "Anlage in Standby halten",
            severity: InterlockSeverity.Warning,
            sourceKey: Key);
    }
}
