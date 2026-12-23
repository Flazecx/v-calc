using Lueftungstool.Wpf.Models;
using System.Collections.Generic;

namespace Lueftungstool.Wpf.Services;

/// <summary>
/// Derives additional document-relevant <see cref="PlantComponentEntry"/> instances
/// from a <see cref="ControlConceptDefinition"/> for components that are
/// <em>not represented as main apparatus in the ventilation schema</em>, but are
/// nonetheless relevant for the Funktionsbeschrieb, Wartungsdokument, or
/// Inbetriebnahme documents.
/// <para>
/// Typical examples include:
/// <list type="bullet">
///   <item>Volumenstromregler (VAV / KVR) – present when volume-flow control is active.</item>
///   <item>Aussenluftgitter / Wetterschutzgitter – present whenever a supply-air path exists.</item>
///   <item>Regenhut – present whenever a supply-air path exists.</item>
///   <item>Brandschutzklappen – present when fire-protection control is configured.</item>
///   <item>Revisionsschalter – present when the safety interlock is wired.</item>
///   <item>Frostschutzthermostat – present when frost-protection is active.</item>
///   <item>Druckfühler – present when duct-pressure control is active.</item>
///   <item>Temperaturfühler – present when heating or cooling is active.</item>
/// </list>
/// </para>
/// </summary>
public static class ControlConceptToPlantComponentsMapper
{
    /// <summary>
    /// Derives additional components from <paramref name="concept"/> that are
    /// not typically shown as main apparatus in the schema.
    /// </summary>
    /// <param name="concept">The control-concept definition to evaluate.</param>
    /// <returns>
    /// A read-only list of <see cref="PlantComponentEntry"/> items with
    /// <see cref="PlantComponentSource.ControlConceptDerived"/> as origin.
    /// </returns>
    public static IReadOnlyList<PlantComponentEntry> Map(ControlConceptDefinition concept)
    {
        var entries = new List<PlantComponentEntry>();

        // ── Outdoor air path accessories ──────────────────────────────────────
        // An outdoor air grille and rain hood are required whenever a supply-air
        // fan is present, even though they are usually not drawn in the schema.
        if (concept.Functions.ZuluftventilatorEnabled)
        {
            entries.Add(Make(
                "Aussenluftgitter",
                PlantComponentType.Aussenluftgitter,
                "Regel für Aussenluftgitter bei Zuluftventilator",
                relevantForFb:   true,
                relevantForWart: false,
                relevantForIbn:  false));

            entries.Add(Make(
                "Regenhut",
                PlantComponentType.Regenhut,
                "Regel für Regenhut bei Zuluftventilator",
                relevantForFb:   true,
                relevantForWart: false,
                relevantForIbn:  false));
        }

        // ── Volume-flow control ───────────────────────────────────────────────
        // VAV boxes and KVR regulators are present when volume-flow control is
        // active but are not schema apparatus.  They are emitted as separate entries
        // with distinct names so that SyncOptionsFromRegistry can set the correct
        // flag (VavRegelungEnabled vs KvrEnabled) for the Funktionsbeschrieb.
        if (concept.Functions.VavEnabled)
        {
            entries.Add(Make(
                "Volumenstromregler VAV",
                PlantComponentType.Volumenstromregler,
                "Regel für Volumenstromregler bei VAV-Regelung",
                relevantForFb:   true,
                relevantForWart: true,
                relevantForIbn:  true));
        }

        if (concept.Functions.KvrEnabled)
        {
            entries.Add(Make(
                "Volumenstromregler KVR",
                PlantComponentType.Volumenstromregler,
                "Regel für Volumenstromregler bei KVR-Regelung",
                relevantForFb:   true,
                relevantForWart: true,
                relevantForIbn:  true));
        }

        // ── Fire protection ───────────────────────────────────────────────────
        // Fire/smoke dampers are required when fire-protection control is active.
        // They may already appear as schema devices; the registry builder will
        // deduplicate by name when combining sources.
        if (concept.Safety.BrandfallEnabled)
        {
            entries.Add(Make(
                "Brandschutzklappe",
                PlantComponentType.Brandschutzklappe,
                "Regel für Brandschutzklappe bei Brandfallsteuerung",
                relevantForFb:   true,
                relevantForWart: true,
                relevantForIbn:  true));
        }

        // ── Safety interlocks ─────────────────────────────────────────────────
        // A maintenance/service switch is wired whenever the safety interlock is
        // configured.
        if (concept.Safety.RevisionsschalterEnabled)
        {
            entries.Add(Make(
                "Revisionsschalter",
                PlantComponentType.Revisionsschalter,
                "Regel für Revisionsschalter bei aktivierter Sicherheitsverriegelung",
                relevantForFb:   true,
                relevantForWart: false,
                relevantForIbn:  true));
        }

        // ── Frost protection ──────────────────────────────────────────────────
        // A frost-protection thermostat is placed in the outdoor-air duct
        // whenever frost-protection is active.
        if (concept.Safety.FrostschutzEnabled)
        {
            entries.Add(Make(
                "Frostschutzthermostat",
                PlantComponentType.Frostschutzthermostat,
                "Regel für Frostschutzthermostat bei aktiviertem Frostschutz",
                relevantForFb:   true,
                relevantForWart: false,
                relevantForIbn:  true));
        }

        // ── Pressure sensing ──────────────────────────────────────────────────
        // A differential-pressure sensor is required for duct-pressure control.
        if (concept.Functions.DruckregelungEnabled)
        {
            entries.Add(Make(
                "Druckfühler",
                PlantComponentType.Druckfuehler,
                "Regel für Druckfühler bei Druckregelung",
                relevantForFb:   true,
                relevantForWart: false,
                relevantForIbn:  true));
        }

        // ── Temperature sensing ───────────────────────────────────────────────
        // A supply-air temperature sensor is required whenever heating or cooling
        // control is active.
        if (concept.Functions.HeizregisterEnabled || concept.Functions.KuehlregisterEnabled)
        {
            entries.Add(Make(
                "Temperaturfühler",
                PlantComponentType.Temperaturfuehler,
                "Regel für Temperaturfühler bei Heiz-/Kühlregisterregelung",
                relevantForFb:   true,
                relevantForWart: false,
                relevantForIbn:  true));
        }

        // ── CO₂ sensing ───────────────────────────────────────────────────────
        // A CO₂ sensor is required whenever demand-controlled ventilation via CO₂
        // is active.  It is used in the Funktionsbeschrieb (to generate the
        // CO₂-Regelung section) and in the Inbetriebnahme (commissioning check);
        // it is not a classic maintenance item.
        if (concept.Functions.Co2RegelungEnabled)
        {
            entries.Add(Make(
                "CO₂-Fühler",
                PlantComponentType.Co2Fuehler,
                "Regel für CO₂-Fühler bei CO₂-Steuerung",
                relevantForFb:   true,
                relevantForWart: false,
                relevantForIbn:  true));
        }

        return entries.AsReadOnly();
    }

    // ── Private factory helper ────────────────────────────────────────────────

    private static PlantComponentEntry Make(
        string name,
        PlantComponentType typ,
        string herkunft,
        bool relevantForFb,
        bool relevantForWart,
        bool relevantForIbn)
        => new()
        {
            Name                          = name,
            Bezeichnung                   = name,
            Typ                           = typ,
            Source                        = PlantComponentSource.ControlConceptDerived,
            IsAutoSuggested               = true,
            Herkunft                      = herkunft,
            RelevantForFunktionsbeschrieb = relevantForFb,
            RelevantForWartungsdokument   = relevantForWart,
            RelevantForInbetriebnahme     = relevantForIbn,
        };
}
