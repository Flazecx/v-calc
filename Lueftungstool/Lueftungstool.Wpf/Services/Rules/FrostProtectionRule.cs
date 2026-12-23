using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services.Regeltechnik;
using System.Collections.Generic;

namespace Lueftungstool.Wpf.Services.Rules;

/// <summary>
/// Generates IO points, text blocks, and safety interlocks for the
/// frost-protection function (Frostschutz).
/// <para>
/// Der Text beschreibt nur, was die Anlage hat: Frostschutzthermostat und Ventil gehören zum
/// Lufterhitzer mit Wasser oder Dampf, ein Thermostat allein zum Luftkühler mit Wasser; dazu
/// kommt der Schutz der Wärmerückgewinnung vor Vereisung. Ohne wasserführendes Register und
/// ohne Wärmerückgewinnung gibt es nichts, was einfrieren kann – dann entfällt das Kapitel.
/// Grenzwert, Schutzaktion und Verzögerung stehen in den Sequenz-Editoren; die Frostgrenze der
/// Wärmerückgewinnung ist «FOL min» der Auslegung (<see cref="FrostschutzLogik"/>).
/// </para>
/// </summary>
public sealed class FrostProtectionRule : IControlRule
{
    public string Key => "FrostProtectionRule";

    public void Apply(ControlConceptDefinition concept, ControlGenerationContext ctx)
    {
        var register = FrostschutzLogik.Register(
            concept, concept.Functions.HeizregisterEnabled, concept.Functions.KuehlregisterEnabled);
        bool wrg = FrostschutzLogik.WrgVereisungsschutz(concept);

        if (register is null && !wrg)
            return;

        var ventil = FrostschutzLogik.VentilName(concept.HeaterSequence?.Medium ?? HeaterMedium.Wasser);
        var saetze = new List<string>();

        // ── Register ─────────────────────────────────────────────────────────

        if (register is not null)
        {
            var strategyText = register.Strategie switch
            {
                FrostrategieTyp.VentilatorAus    => "Der Zuluftventilator wird gestoppt.",
                FrostrategieTyp.Vorheizregister  => "Das Vorheizregister wird vollständig aufgeheizt.",
                FrostrategieTyp.Umluft           => "Die Anlage wird auf Umluftbetrieb umgestellt.",
                _                                => "Schutzaktion gemäss Konfiguration."
            };

            var grenzwert = register.Grenzwert_C is double g ? $" von {g:F1} °C" : "";

            var ort = !register.AmLufterhitzer
                ? "am Frostschutzthermostat des Luftkühlers"
                : (concept.HeaterSequence?.Medium ?? HeaterMedium.Wasser) == HeaterMedium.Wasser
                    ? "am Frostschutzthermostat oder am Wasserrücklauftemperaturfühler"
                    : "am Frostschutzthermostat";

            var verzoegerung = register.Verzoegerung_s switch
            {
                null  => "",
                <= 0  => " unverzögert",
                var v => $" nach einer Verzögerung von {v} s",
            };

            saetze.Add($"Bei Unterschreitung des Frostschutzgrenzwerts{grenzwert} {ort} " +
                       $"wird die Frostschutzfunktion{verzoegerung} ausgelöst: {strategyText}");
            if (register.AmLufterhitzer)
                saetze.Add($"Das {ventil} wird vollständig geöffnet (100 %).");
            saetze.Add("Ein Wiederanlauf ist nur nach Quittierung und Temperaturprüfung möglich.");
        }

        // ── Wärmerückgewinnung ───────────────────────────────────────────────

        if (wrg)
        {
            saetze.Add(FrostschutzLogik.WrgFolMin(concept) is double folMin
                ? "Die Wärmerückgewinnung wird vor Vereisung geschützt: Sinkt die Fortlufttemperatur nach der " +
                  $"Wärmerückgewinnung unter {folMin:F1} °C, wird ihre Leistung zurückgenommen " +
                  $"({HeatRecoveryRule.Schutzaktion(concept.Functions.WrgTyp, concept.WrgSequence?.BypassEnabled ?? true)}), " +
                  "bis der Grenzwert wieder eingehalten ist."
                : "Die Wärmerückgewinnung wird vor Vereisung geschützt: Bei Frostgefahr auf der " +
                  "Fortluftseite wird ihre Leistung zurückgenommen, bis die Gefahr vorüber ist.");
        }

        ctx.AddTextBlock(
            sortOrder: 500,
            sectionKey: "Safety.Frost",
            heading: "Frostschutz",
            content: string.Join(" ", saetze),
            sourceKey: Key);

        // ── Interlocks ───────────────────────────────────────────────────────

        if (register is null)
            return;

        ctx.AddInterlock(
            description: "Frostschutz-Verriegelung",
            condition: register.Grenzwert_C is double grenz
                ? $"Frostschutzthermostat unterschreitet Grenzwert ({grenz:F1} °C)"
                : "Frostschutzthermostat unterschreitet Grenzwert",
            action: register.AmLufterhitzer
                ? $"Alarm ausgeben, {ventil} 100 % öffnen, Ventilatoren sperren"
                : "Alarm ausgeben, Ventilatoren sperren",
            severity: InterlockSeverity.Safety,
            sourceKey: Key);

        if (register.AmLufterhitzer
            && (concept.HeaterSequence?.Medium ?? HeaterMedium.Wasser) == HeaterMedium.Wasser)
            ctx.AddInterlock(
                description: "Frostschutz-Wasserrücklaufüberwachung",
                condition: "Wasserrücklauftemperatur unter Grenzwert",
                action: "Vorwarnung ausgeben, Heizleistung erhöhen",
                severity: InterlockSeverity.Warning,
                sourceKey: Key);
    }
}
