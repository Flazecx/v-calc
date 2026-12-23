using Lueftungstool.Wpf.Models;
using System.Text;

namespace Lueftungstool.Wpf.Services.Rules;

/// <summary>
/// Generates IO points and text blocks for the humidifier (Befeuchter).
/// <para>Jede Eingabe des Sequenz-Editors des Befeuchters steht im Kapitel.</para>
/// </summary>
public sealed class HumidifierRule : IControlRule
{
    public string Key => "HumidifierRule";

    public void Apply(ControlConceptDefinition concept, ControlGenerationContext ctx)
    {
        if (!concept.Functions.BefeuchterEnabled)
            return;

        var seq = concept.HumidifierSequence;
        var name = seq?.Medium switch
        {
            HumidifierMedium.Dampf       => "Dampfbefeuchter",
            HumidifierMedium.Spray       => "Sprühbefeuchter",
            HumidifierMedium.Verdunstung => "Verdunstungsbefeuchter",
            _                            => "Befeuchter",
        };

        // ── Text block ───────────────────────────────────────────────────────

        var text = new StringBuilder();
        text.Append($"Der {name} wird bedarfsabhängig aktiviert, wenn die relative Zuluftfeuchte " +
                    // Der Sollwert der Sequenz gilt; nur ohne Sequenz der Startwert
                    $"unter den Sollwert von {seq?.SollwertMin_Percent ?? concept.Setpoints.FeuchteSollwertMin:F0} % r.F. fällt. " +
                    "Die Befeuchtungsleistung wird stufenlos über den DDC-Regler angesteuert.");

        if (seq is not null)
        {
            text.Append($" Die Zuluftfeuchte soll zwischen {seq.SollwertMin_Percent:F0} und {seq.SollwertMax_Percent:F0} % r.F. " +
                        "liegen; der Befeuchter hält die untere Grenze.");

            if (seq.FreigabeNachBetrieb)
                text.Append(" Er ist nur bei laufendem Zuluftventilator freigegeben.");

            text.Append($" Unter {seq.MinAussentemperatur_C:F1} °C Aussentemperatur ist er gesperrt.");

            if (seq.TaupunktueberwachungEnabled)
                text.Append($" Eine überlagerte Maximalbegrenzung nimmt ihn zurück, sobald die Zuluftfeuchte " +
                            $"{seq.MaxZuluftfeuchte_Percent:F0} % r.F. erreicht (Schutz vor Kondensat im Kanal).");

            if (seq.HygieneSpuelzyklusEnabled)
                text.Append($" Zur Hygiene wird er alle {seq.HygieneIntervall_h} h gespült.");
        }

        ctx.AddTextBlock(
            sortOrder: 400,
            sectionKey: "Humidifier",
            heading: "Befeuchter",
            content: text.ToString(),
            sourceKey: Key);

        // ── Interlocks ───────────────────────────────────────────────────────

        if (seq is null or { FreigabeNachBetrieb: true })
            ctx.AddInterlock(
                description: "Befeuchter-Verriegelung bei Ventilatorstillstand",
                condition: "Zuluftventilator nicht in Betrieb",
                action: "Befeuchter sperren",
                severity: InterlockSeverity.Safety,
                sourceKey: Key);
    }
}
