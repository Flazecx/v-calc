using Lueftungstool.Wpf.Models;

namespace Lueftungstool.Wpf.Services.Rules;

/// <summary>
/// Generates text blocks and interlocks for supply-air and
/// extract-air fans based on <see cref="FunctionConfig"/>.
/// (IO-Punkte entstehen ausschliesslich im IoListGenerator.)
/// </summary>
public sealed class FanRule : IControlRule
{
    public string Key => "FanRule";

    public void Apply(ControlConceptDefinition concept, ControlGenerationContext ctx)
    {
        bool hasSupply  = concept.Functions.ZuluftventilatorEnabled;
        bool hasExtract = concept.Functions.AbluftventilatorEnabled;

        if (!hasSupply && !hasExtract)
            return;

        // ── Text block ───────────────────────────────────────────────────────

        var fans = new List<string>();
        if (hasSupply)  fans.Add("Zuluftventilator");
        if (hasExtract) fans.Add("Abluftventilator");

        var fanList = string.Join(" und ", fans);
        var controlType = concept.Functions.DruckregelungEnabled
            ? "Druckregelung über Frequenzumrichter"
            : "Drehzahlregelung über Frequenzumrichter";

        ctx.AddTextBlock(
            sortOrder: 100,
            sectionKey: "Fan",
            heading: "Ventilatoren",
            content: $"Die Anlage verfügt über {fanList}. " +
                     $"Die Drehzahlregelung erfolgt über {controlType}. " +
                     "Betriebsmeldung und Störmeldung (Motorschutz) werden überwacht.",
            sourceKey: Key);

        // ── Interlocks ───────────────────────────────────────────────────────

        ctx.AddInterlock(
            description: "Ventilator-Störverriegelung",
            condition: "Motorschutzrelais löst aus",
            action: "Ventilator sofort stoppen, Störmeldung ausgeben",
            severity: InterlockSeverity.Alarm,
            sourceKey: Key);
    }
}
