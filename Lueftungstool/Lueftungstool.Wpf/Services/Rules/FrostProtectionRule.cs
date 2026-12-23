using Lueftungstool.Wpf.Models;

namespace Lueftungstool.Wpf.Services.Rules;

/// <summary>
/// Generates IO points, text blocks, and safety interlocks for the
/// frost-protection function (Frostschutz).
/// </summary>
public sealed class FrostProtectionRule : IControlRule
{
    public string Key => "FrostProtectionRule";

    public void Apply(ControlConceptDefinition concept, ControlGenerationContext ctx)
    {
        if (!concept.Safety.FrostschutzEnabled)
            return;

        // ── Text block ───────────────────────────────────────────────────────

        var strategyText = concept.Safety.Froststrategie switch
        {
            FrostrategieTyp.VentilatorAus    => "Der Zuluftventilator wird gestoppt.",
            FrostrategieTyp.Vorheizregister  => "Das Vorheizregister wird vollständig aufgeheizt.",
            FrostrategieTyp.Umluft           => "Die Anlage wird auf Umluftbetrieb umgestellt.",
            _                                => "Schutzaktion gemäss Konfiguration."
        };

        ctx.AddTextBlock(
            sortOrder: 500,
            sectionKey: "Safety.Frost",
            heading: "Frostschutz",
            content: "Bei Unterschreitung des Frostschutzgrenzwerts am Frostschutzthermostat " +
                     "oder am Wasserrücklauftemperaturfühler wird die Frostschutzfunktion ausgelöst: " +
                     $"{strategyText} " +
                     "Das Heizventil wird vollständig geöffnet (100 %). " +
                     "Ein Wiederanlauf ist nur nach Quittierung und Temperaturprüfung möglich.",
            sourceKey: Key);

        // ── Interlocks ───────────────────────────────────────────────────────

        ctx.AddInterlock(
            description: "Frostschutz-Verriegelung",
            condition: "Frostschutzthermostat unterschreitet Grenzwert",
            action: "Alarm ausgeben, Heizventil 100 % öffnen, Ventilatoren sperren",
            severity: InterlockSeverity.Safety,
            sourceKey: Key);

        ctx.AddInterlock(
            description: "Frostschutz-Wasserrücklaufüberwachung",
            condition: "Wasserrücklauftemperatur unter Grenzwert",
            action: "Vorwarnung ausgeben, Heizleistung erhöhen",
            severity: InterlockSeverity.Warning,
            sourceKey: Key);
    }
}
