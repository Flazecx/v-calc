using Lueftungstool.Wpf.Models;

namespace Lueftungstool.Wpf.Services.Rules;

/// <summary>
/// Generates IO points, text blocks, and alarms for filter differential-pressure
/// monitoring (Filterüberwachung).
/// </summary>
public sealed class FilterMonitoringRule : IControlRule
{
    public string Key => "FilterMonitoringRule";

    public void Apply(ControlConceptDefinition concept, ControlGenerationContext ctx)
    {
        if (!concept.Safety.FilteralarmEnabled)
            return;

        bool hasSupply  = concept.Functions.ZuluftventilatorEnabled;
        bool hasExtract = concept.Functions.AbluftventilatorEnabled;

        if (!hasSupply && !hasExtract)
        {
            ctx.AddWarning($"{Key}: Filterüberwachung konfiguriert, aber kein Ventilator vorhanden.");
            return;
        }

        // ── Text block ───────────────────────────────────────────────────────

        ctx.AddTextBlock(
            sortOrder: 550,
            sectionKey: "Safety.Filter",
            heading: "Filterüberwachung",
            content: "Die Verschmutzung der Luftfilter wird über Differenzdruckwächter überwacht. " +
                     "Bei Überschreitung des Grenzwerts wird eine Wartungsmeldung ausgegeben. " +
                     "Die Anlage bleibt betriebsbereit; ein Filtertausch wird empfohlen.",
            sourceKey: Key);

        // ── Interlocks ───────────────────────────────────────────────────────

        ctx.AddInterlock(
            description: "Filterverschmutzung Warnung",
            condition: "Differenzdruck Filter überschreitet Grenzwert",
            action: "Wartungsmeldung ausgeben",
            severity: InterlockSeverity.Warning,
            sourceKey: Key);
    }
}
