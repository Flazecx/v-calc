using Lueftungstool.Wpf.Models;
using System.Text;

namespace Lueftungstool.Wpf.Services.Rules;

/// <summary>
/// Generates IO points, text blocks, and interlocks for the system release /
/// post-run function (Freigabe / Nachlauf).
/// <para>
/// Freigabelogik, Vorlauf und Nachlauf stehen im Sequenz-Editor «Sicherheit». Ohne Sequenz gilt
/// die Einstellung des Regelkonzepts; eine Anlage, die nur von Hand geschaltet wird, hat dann
/// kein Kapitel.
/// </para>
/// </summary>
public sealed class FanStartStopRule : IControlRule
{
    public string Key => "FanStartStopRule";

    public void Apply(ControlConceptDefinition concept, ControlGenerationContext ctx)
    {
        var seq = concept.SafetySequence;

        // Die Freigabelogik steht im Editor der Sicherheitssequenz; ohne Sequenz gilt die
        // Einstellung des Regelkonzepts.
        var startlogik = seq?.FreigabeLogik ?? concept.OperatingMode.Startlogik;

        bool hasScheduledRelease =
            startlogik is
                StartlogikTyp.Zeitprogramm or
                StartlogikTyp.Kombiniert or
                StartlogikTyp.ExterneFreigabe;

        if (!hasScheduledRelease && seq is null)
            return;

        // ── Text block ───────────────────────────────────────────────────────

        var text = new StringBuilder();

        if (hasScheduledRelease)
        {
            var startlogikText = startlogik switch
            {
                StartlogikTyp.Zeitprogramm    => "ein Zeitprogramm (Schaltuhr)",
                StartlogikTyp.ExterneFreigabe => "ein externes Freigabesignal",
                StartlogikTyp.Kombiniert      => "Zeitprogramm und externes Freigabesignal (kombiniert)",
                _                             => "das Betriebsprogramm"
            };

            text.Append($"Die Anlage wird über {startlogikText} freigegeben. " +
                        "Ausserhalb der parametrierten Betriebszeiten befindet sich die Anlage im Standby. ");
        }
        else
        {
            text.Append("Die Anlage wird von Hand ein- und ausgeschaltet. ");
        }

        if (seq is { VorlaufEnabled: true })
            text.Append($"Vor dem Start der Ventilatoren läuft eine Vorlaufzeit von {seq.Vorlaufzeit_min} min ab " +
                        "(Luftklappen öffnen, Register vorwärmen). ");

        text.Append(seq switch
        {
            null =>
                "Nach der Abschaltung laufen die Ventilatoren für eine parametrierbare " +
                "Nachlaufzeit weiter, bevor die Luftklappen geschlossen werden.",
            { NachlaufEnabled: true } =>
                $"Nach der Abschaltung laufen die Ventilatoren {seq.Nachlaufzeit_min} min nach, " +
                "bevor die Luftklappen geschlossen werden.",
            _ =>
                "Nach der Abschaltung stoppen die Ventilatoren ohne Nachlauf; die Luftklappen schliessen.",
        });

        ctx.AddTextBlock(
            sortOrder: 800,
            sectionKey: "StartStop",
            heading: "Freigabe / Nachlauf",
            content: text.ToString(),
            sourceKey: Key);

        // ── Interlocks ───────────────────────────────────────────────────────

        if (hasScheduledRelease)
            ctx.AddInterlock(
                description: "Freigabe-Verriegelung",
                condition: "Kein Freigabesignal aktiv",
                action: "Anlage in Standby halten",
                severity: InterlockSeverity.Warning,
                sourceKey: Key);
    }
}
