using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services;
using Lueftungstool.Wpf.ViewModels;
using System.Collections.ObjectModel;

namespace Lueftungstool.Tests;

/// <summary>
/// Tests for the three new plant-component mapper / builder services introduced
/// by the PlantComponentRegistry feature:
/// <list type="bullet">
///   <item><see cref="SchemaToPlantComponentsMapper"/></item>
///   <item><see cref="ControlConceptToPlantComponentsMapper"/></item>
///   <item><see cref="PlantComponentRegistryBuilder"/></item>
/// </list>
/// </summary>
public class PlantComponentMapperTests
{
    // ── Helpers ───────────────────────────────────────────────────────────────

    private static DeviceViewModel MakeDevice(
        ApparatTyp typ,
        Medium medium = Medium.Zuluft,
        string name = "",
        int id = 1)
    {
        var dev = new DeviceViewModel(id, medium, name, 0, 0) { Typ = typ };
        return dev;
    }

    // ── SchemaToPlantComponentsMapper ─────────────────────────────────────────

    [Fact]
    public void SchemaMapper_EmptyDevices_ReturnsEmptyList()
    {
        var result = SchemaToPlantComponentsMapper.Map(Array.Empty<DeviceViewModel>());
        Assert.Empty(result);
    }

    [Fact]
    public void SchemaMapper_Ventilator_MapsToVentilatorType()
    {
        var devices = new[] { MakeDevice(ApparatTyp.Ventilator) };
        var result  = SchemaToPlantComponentsMapper.Map(devices);
        Assert.Single(result);
        Assert.Equal(PlantComponentType.Ventilator, result[0].Typ);
    }

    [Fact]
    public void SchemaMapper_Ventilator_SourceIsSchemaDerived()
    {
        var devices = new[] { MakeDevice(ApparatTyp.Ventilator) };
        var entry   = SchemaToPlantComponentsMapper.Map(devices)[0];
        Assert.Equal(PlantComponentSource.SchemaDerived, entry.Source);
    }

    [Fact]
    public void SchemaMapper_Ventilator_IsAutoSuggestedTrue()
    {
        var devices = new[] { MakeDevice(ApparatTyp.Ventilator) };
        var entry   = SchemaToPlantComponentsMapper.Map(devices)[0];
        Assert.True(entry.IsAutoSuggested);
    }

    [Fact]
    public void SchemaMapper_AbluftVentilator_BuildsDefaultName()
    {
        var devices = new[] { MakeDevice(ApparatTyp.Ventilator, Medium.Abluft) };
        var entry   = SchemaToPlantComponentsMapper.Map(devices)[0];
        Assert.Equal("Abluftventilator", entry.Name);
    }

    [Fact]
    public void SchemaMapper_ZuluftVentilator_BuildsDefaultName()
    {
        var devices = new[] { MakeDevice(ApparatTyp.Ventilator, Medium.Zuluft) };
        var entry   = SchemaToPlantComponentsMapper.Map(devices)[0];
        Assert.Equal("Zuluftventilator", entry.Name);
    }

    [Fact]
    public void SchemaMapper_DeviceWithCustomName_UsesCustomName()
    {
        var devices = new[] { MakeDevice(ApparatTyp.Ventilator, name: "Vent-1") };
        var entry   = SchemaToPlantComponentsMapper.Map(devices)[0];
        Assert.Equal("Vent-1", entry.Name);
    }

    [Fact]
    public void SchemaMapper_Lufterhitzer_RelevantForWartungsdokument()
    {
        var devices = new[] { MakeDevice(ApparatTyp.Lufterhitzer) };
        var entry   = SchemaToPlantComponentsMapper.Map(devices)[0];
        Assert.True(entry.RelevantForWartungsdokument);
        Assert.True(entry.RelevantForFunktionsbeschrieb);
    }

    [Fact]
    public void SchemaMapper_Schalldaempfer_NotRelevantForWartungAndInbetriebnahme()
    {
        var devices = new[] { MakeDevice(ApparatTyp.Schalldaempfer) };
        var entry   = SchemaToPlantComponentsMapper.Map(devices)[0];
        Assert.False(entry.RelevantForWartungsdokument);
        Assert.False(entry.RelevantForInbetriebnahme);
        Assert.True(entry.RelevantForFunktionsbeschrieb);
    }

    [Fact]
    public void SchemaMapper_Leerteil_IsSkipped()
    {
        var devices = new[] { MakeDevice(ApparatTyp.Leerteil) };
        var result  = SchemaToPlantComponentsMapper.Map(devices);
        Assert.Empty(result);
    }

    [Fact]
    public void SchemaMapper_MultipleDevices_AllMapped()
    {
        var devices = new[]
        {
            MakeDevice(ApparatTyp.Ventilator,   Medium.Zuluft, id: 1),
            MakeDevice(ApparatTyp.Ventilator,   Medium.Abluft, id: 2),
            MakeDevice(ApparatTyp.Lufterhitzer, id: 3),
        };
        var result = SchemaToPlantComponentsMapper.Map(devices);
        Assert.Equal(3, result.Count);
    }

    // ── ControlConceptToPlantComponentsMapper ─────────────────────────────────

    [Fact]
    public void ConceptMapper_EmptyConcept_ReturnsEmptyList()
    {
        var concept = new ControlConceptDefinition
        {
            Functions = new FunctionConfig
            {
                ZuluftventilatorEnabled = false,
                VavEnabled              = false,
                KvrEnabled              = false,
                DruckregelungEnabled    = false,
                HeizregisterEnabled     = false,
                KuehlregisterEnabled    = false,
            },
            Safety = new SafetyConfig
            {
                BrandfallEnabled          = false,
                RevisionsschalterEnabled  = false,
                FrostschutzEnabled        = false,
            },
        };
        var result = ControlConceptToPlantComponentsMapper.Map(concept);
        Assert.Empty(result);
    }

    [Fact]
    public void ConceptMapper_ZuluftventilatorEnabled_AddsAussenluftgitter()
    {
        var concept = new ControlConceptDefinition
        {
            Functions = new FunctionConfig { ZuluftventilatorEnabled = true },
            Safety    = new SafetyConfig   { RevisionsschalterEnabled = false, FrostschutzEnabled = false },
        };
        var result = ControlConceptToPlantComponentsMapper.Map(concept);
        Assert.Contains(result, e => e.Name == "Aussenluftgitter");
    }

    [Fact]
    public void ConceptMapper_ZuluftventilatorEnabled_AddsRegenhut()
    {
        var concept = new ControlConceptDefinition
        {
            Functions = new FunctionConfig { ZuluftventilatorEnabled = true },
            Safety    = new SafetyConfig   { RevisionsschalterEnabled = false, FrostschutzEnabled = false },
        };
        var result = ControlConceptToPlantComponentsMapper.Map(concept);
        Assert.Contains(result, e => e.Name == "Regenhut");
    }

    [Fact]
    public void ConceptMapper_VavEnabled_AddsVolumenstromregler()
    {
        var concept = new ControlConceptDefinition
        {
            Functions = new FunctionConfig { VavEnabled = true, ZuluftventilatorEnabled = false },
            Safety    = new SafetyConfig   { RevisionsschalterEnabled = false, FrostschutzEnabled = false },
        };
        var result = ControlConceptToPlantComponentsMapper.Map(concept);
        Assert.Contains(result, e => e.Name == "Volumenstromregler VAV");
    }

    [Fact]
    public void ConceptMapper_KvrEnabled_AddsVolumenstromregler()
    {
        var concept = new ControlConceptDefinition
        {
            Functions = new FunctionConfig { KvrEnabled = true, ZuluftventilatorEnabled = false },
            Safety    = new SafetyConfig   { RevisionsschalterEnabled = false, FrostschutzEnabled = false },
        };
        var result = ControlConceptToPlantComponentsMapper.Map(concept);
        Assert.Contains(result, e => e.Name == "Volumenstromregler KVR");
    }

    [Fact]
    public void ConceptMapper_BrandfallEnabled_AddsBrandschutzklappe()
    {
        var concept = new ControlConceptDefinition
        {
            Safety = new SafetyConfig
            {
                BrandfallEnabled         = true,
                RevisionsschalterEnabled = false,
                FrostschutzEnabled       = false,
            },
        };
        var result = ControlConceptToPlantComponentsMapper.Map(concept);
        Assert.Contains(result, e => e.Name == "Brandschutzklappe");
    }

    [Fact]
    public void ConceptMapper_RevisionsschalterEnabled_AddsRevisionsschalter()
    {
        var concept = new ControlConceptDefinition
        {
            Safety = new SafetyConfig { RevisionsschalterEnabled = true, FrostschutzEnabled = false },
        };
        var result = ControlConceptToPlantComponentsMapper.Map(concept);
        Assert.Contains(result, e => e.Name == "Revisionsschalter");
    }

    [Fact]
    public void ConceptMapper_FrostschutzEnabled_AddsFrostschutzthermostat()
    {
        var concept = new ControlConceptDefinition
        {
            Safety = new SafetyConfig { FrostschutzEnabled = true, RevisionsschalterEnabled = false },
        };
        var result = ControlConceptToPlantComponentsMapper.Map(concept);
        Assert.Contains(result, e => e.Name == "Frostschutzthermostat");
    }

    [Fact]
    public void ConceptMapper_DruckregelungEnabled_AddsDruckfuehler()
    {
        var concept = new ControlConceptDefinition
        {
            Functions = new FunctionConfig { DruckregelungEnabled = true, ZuluftventilatorEnabled = false },
            Safety    = new SafetyConfig   { RevisionsschalterEnabled = false, FrostschutzEnabled = false },
        };
        var result = ControlConceptToPlantComponentsMapper.Map(concept);
        Assert.Contains(result, e => e.Name == "Druckfühler");
    }

    [Fact]
    public void ConceptMapper_HeizregisterEnabled_AddsTempfuehler()
    {
        var concept = new ControlConceptDefinition
        {
            Functions = new FunctionConfig { HeizregisterEnabled = true, ZuluftventilatorEnabled = false },
            Safety    = new SafetyConfig   { RevisionsschalterEnabled = false, FrostschutzEnabled = false },
        };
        var result = ControlConceptToPlantComponentsMapper.Map(concept);
        Assert.Contains(result, e => e.Name == "Temperaturfühler");
    }

    [Fact]
    public void ConceptMapper_AllEntries_AreControlConceptDerivedSource()
    {
        var concept = new ControlConceptDefinition
        {
            Functions = new FunctionConfig
            {
                ZuluftventilatorEnabled = true,
                VavEnabled              = true,
                DruckregelungEnabled    = true,
                HeizregisterEnabled     = true,
            },
            Safety = new SafetyConfig
            {
                BrandfallEnabled         = true,
                RevisionsschalterEnabled = true,
                FrostschutzEnabled       = true,
            },
        };
        var result = ControlConceptToPlantComponentsMapper.Map(concept);
        Assert.All(result, e => Assert.Equal(PlantComponentSource.ControlConceptDerived, e.Source));
    }

    [Fact]
    public void ConceptMapper_Revisionsschalter_RelevantForInbetriebnahmeNotWartung()
    {
        var concept = new ControlConceptDefinition
        {
            Safety = new SafetyConfig { RevisionsschalterEnabled = true, FrostschutzEnabled = false },
        };
        var entry = ControlConceptToPlantComponentsMapper.Map(concept)
            .Single(e => e.Name == "Revisionsschalter");
        Assert.False(entry.RelevantForWartungsdokument);
        Assert.True(entry.RelevantForInbetriebnahme);
    }

    [Fact]
    public void ConceptMapper_AussenluftgitterRegenhut_NotRelevantForWartungAndInbetriebnahme()
    {
        var concept = new ControlConceptDefinition
        {
            Functions = new FunctionConfig { ZuluftventilatorEnabled = true },
            Safety    = new SafetyConfig   { RevisionsschalterEnabled = false, FrostschutzEnabled = false },
        };
        var result = ControlConceptToPlantComponentsMapper.Map(concept);
        var gitter = result.Single(e => e.Name == "Aussenluftgitter");
        var hut    = result.Single(e => e.Name == "Regenhut");
        Assert.False(gitter.RelevantForWartungsdokument);
        Assert.False(gitter.RelevantForInbetriebnahme);
        Assert.False(hut.RelevantForWartungsdokument);
        Assert.False(hut.RelevantForInbetriebnahme);
    }

    // ── PlantComponentRegistryBuilder ─────────────────────────────────────────

    [Fact]
    public void RegistryBuilder_NoDevicesNoRules_ReturnsEmptyList()
    {
        var concept = new ControlConceptDefinition
        {
            Functions = new FunctionConfig
            {
                ZuluftventilatorEnabled = false,
                VavEnabled              = false,
                DruckregelungEnabled    = false,
                HeizregisterEnabled     = false,
            },
            Safety = new SafetyConfig
            {
                BrandfallEnabled         = false,
                RevisionsschalterEnabled = false,
                FrostschutzEnabled       = false,
            },
        };
        var result = PlantComponentRegistryBuilder.Build(
            Array.Empty<DeviceViewModel>(), concept);
        Assert.Empty(result);
    }

    [Fact]
    public void RegistryBuilder_SchemaDevicesFirst_ThenConceptDerived()
    {
        var devices = new[] { MakeDevice(ApparatTyp.Ventilator) };
        var concept = new ControlConceptDefinition
        {
            Functions = new FunctionConfig { ZuluftventilatorEnabled = true },
            Safety    = new SafetyConfig   { RevisionsschalterEnabled = false, FrostschutzEnabled = false },
        };
        var result = PlantComponentRegistryBuilder.Build(devices, concept);

        // First entry must be schema-derived (ventilator)
        Assert.Equal(PlantComponentSource.SchemaDerived, result[0].Source);
        // Subsequent entries are concept-derived (Aussenluftgitter, Regenhut)
        Assert.True(result.Skip(1).All(e =>
            e.Source == PlantComponentSource.ControlConceptDerived));
    }

    [Fact]
    public void RegistryBuilder_DuplicateName_ConceptEntryIsSuppressed()
    {
        // The schema already has a Brandschutzklappe device; the concept rule
        // should not add a second one.
        var devices = new[]
        {
            new DeviceViewModel(1, Medium.Zuluft, "Brandschutzklappe", 0, 0)
            {
                Typ = ApparatTyp.Geraet
            }
        };
        var concept = new ControlConceptDefinition
        {
            Safety = new SafetyConfig
            {
                BrandfallEnabled         = true,
                RevisionsschalterEnabled = false,
                FrostschutzEnabled       = false,
            },
        };
        var result = PlantComponentRegistryBuilder.Build(devices, concept);

        // Only one "Brandschutzklappe" entry
        Assert.Single(result, e =>
            e.Name.Equals("Brandschutzklappe", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void RegistryBuilder_Rebuild_PreservesManualEntries()
    {
        var registry = new ObservableCollection<PlantComponentEntry>
        {
            new PlantComponentEntry
            {
                Name            = "Handgerät",
                Source          = PlantComponentSource.Manual,
                IsAutoSuggested = false,
            },
        };

        var concept = new ControlConceptDefinition
        {
            Functions = new FunctionConfig { ZuluftventilatorEnabled = false },
            Safety    = new SafetyConfig   { RevisionsschalterEnabled = false, FrostschutzEnabled = false },
        };

        PlantComponentRegistryBuilder.Rebuild(
            registry,
            Array.Empty<DeviceViewModel>(),
            concept);

        Assert.Contains(registry, e => e.Name == "Handgerät");
    }

    [Fact]
    public void RegistryBuilder_Rebuild_RemovesStaleAutoSuggestedEntries()
    {
        // Start with a Zuluftventilator auto-suggestion already in the registry.
        var registry = new ObservableCollection<PlantComponentEntry>
        {
            new PlantComponentEntry
            {
                Name            = "Zuluftventilator",
                Source          = PlantComponentSource.SchemaDerived,
                IsAutoSuggested = true,
            },
        };

        // Rebuild with an empty schema (no devices, no rules).
        var concept = new ControlConceptDefinition
        {
            Functions = new FunctionConfig { ZuluftventilatorEnabled = false },
            Safety    = new SafetyConfig   { RevisionsschalterEnabled = false, FrostschutzEnabled = false },
        };

        PlantComponentRegistryBuilder.Rebuild(
            registry,
            Array.Empty<DeviceViewModel>(),
            concept);

        Assert.DoesNotContain(registry, e => e.Name == "Zuluftventilator");
    }

    [Fact]
    public void RegistryBuilder_FullSchema_ContainsExpectedComponents()
    {
        var devices = new[]
        {
            MakeDevice(ApparatTyp.Ventilator,   Medium.Zuluft, id: 1),
            MakeDevice(ApparatTyp.Ventilator,   Medium.Abluft, id: 2),
            MakeDevice(ApparatTyp.Lufterhitzer, id: 3),
            MakeDevice(ApparatTyp.Filter,       id: 4),
        };
        var concept = new ControlConceptDefinition
        {
            Functions = new FunctionConfig
            {
                ZuluftventilatorEnabled = true,
                HeizregisterEnabled     = true,
                VavEnabled              = true,
            },
            Safety = new SafetyConfig
            {
                FrostschutzEnabled       = true,
                RevisionsschalterEnabled = true,
            },
        };
        var result = PlantComponentRegistryBuilder.Build(devices, concept);

        // Schema devices
        Assert.Contains(result, e => e.Typ == PlantComponentType.Ventilator);
        Assert.Contains(result, e => e.Typ == PlantComponentType.Lufterhitzer);
        Assert.Contains(result, e => e.Typ == PlantComponentType.Filter);

        // Concept-derived components
        Assert.Contains(result, e => e.Name == "Aussenluftgitter");
        Assert.Contains(result, e => e.Name == "Regenhut");
        Assert.Contains(result, e => e.Name == "Volumenstromregler VAV");
        Assert.Contains(result, e => e.Name == "Frostschutzthermostat");
        Assert.Contains(result, e => e.Name == "Revisionsschalter");
        Assert.Contains(result, e => e.Name == "Temperaturfühler");
    }

    // ── PlantComponentType enum – new values ──────────────────────────────────

    [Fact]
    public void PlantComponentType_NewValuesExist()
    {
        var values = Enum.GetValues<PlantComponentType>();
        Assert.Contains(PlantComponentType.Volumenstromregler,    values);
        Assert.Contains(PlantComponentType.Aussenluftgitter,      values);
        Assert.Contains(PlantComponentType.Regenhut,              values);
        Assert.Contains(PlantComponentType.Revisionsschalter,     values);
        Assert.Contains(PlantComponentType.Frostschutzthermostat, values);
        Assert.Contains(PlantComponentType.Druckfuehler,          values);
        Assert.Contains(PlantComponentType.Temperaturfuehler,     values);
    }
}
