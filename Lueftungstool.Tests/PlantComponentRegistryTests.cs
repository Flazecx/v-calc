using Lueftungstool.Wpf.Models;

namespace Lueftungstool.Tests;

/// <summary>
/// Tests for the per-Anlage component registry models introduced by the
/// PlantComponentRegistry feature: <see cref="PlantComponentEntry"/>,
/// <see cref="PlantComponentType"/>, and <see cref="PlantComponentSource"/>.
/// </summary>
public class PlantComponentRegistryTests
{
    // ── PlantComponentEntry – defaults ────────────────────────────────────────

    [Fact]
    public void PlantComponentEntry_NewInstance_HasUniqueId()
    {
        var e1 = new PlantComponentEntry();
        var e2 = new PlantComponentEntry();
        Assert.NotEqual(e1.Id, e2.Id);
    }

    [Fact]
    public void PlantComponentEntry_NewInstance_IdIsNotEmpty()
    {
        var entry = new PlantComponentEntry();
        Assert.NotEqual(Guid.Empty, entry.Id);
    }

    [Fact]
    public void PlantComponentEntry_NewInstance_DefaultsToManualSource()
    {
        var entry = new PlantComponentEntry();
        Assert.Equal(PlantComponentSource.Manual, entry.Source);
    }

    [Fact]
    public void PlantComponentEntry_NewInstance_RelevanceFlagsAreFalseByDefault()
    {
        var entry = new PlantComponentEntry();
        Assert.False(entry.RelevantForFunktionsbeschrieb);
        Assert.False(entry.RelevantForWartungsdokument);
        Assert.False(entry.RelevantForInbetriebnahme);
    }

    [Fact]
    public void PlantComponentEntry_NewInstance_IsAutoSuggestedFalseByDefault()
    {
        var entry = new PlantComponentEntry();
        Assert.False(entry.IsAutoSuggested);
    }

    [Fact]
    public void PlantComponentEntry_NewInstance_SchemaDeviceIdIsNull()
    {
        var entry = new PlantComponentEntry();
        Assert.Null(entry.SchemaDeviceId);
    }

    // ── PlantComponentEntry – mutability ──────────────────────────────────────

    [Fact]
    public void PlantComponentEntry_SettingName_UpdatesProperty()
    {
        var entry = new PlantComponentEntry { Name = "Zuluftventilator" };
        Assert.Equal("Zuluftventilator", entry.Name);
    }

    [Fact]
    public void PlantComponentEntry_SettingRelevanceFlags_UpdatesProperties()
    {
        var entry = new PlantComponentEntry
        {
            RelevantForFunktionsbeschrieb = true,
            RelevantForWartungsdokument   = true,
            RelevantForInbetriebnahme     = true,
        };
        Assert.True(entry.RelevantForFunktionsbeschrieb);
        Assert.True(entry.RelevantForWartungsdokument);
        Assert.True(entry.RelevantForInbetriebnahme);
    }

    // ── PlantComponentEntry – source / schema link ────────────────────────────

    [Fact]
    public void PlantComponentEntry_SchemaDerivedSource_CanStoreSchemaDeviceId()
    {
        var deviceId = Guid.NewGuid();
        var entry = new PlantComponentEntry
        {
            Source       = PlantComponentSource.SchemaDerived,
            SchemaDeviceId = deviceId,
        };
        Assert.Equal(PlantComponentSource.SchemaDerived, entry.Source);
        Assert.Equal(deviceId, entry.SchemaDeviceId);
    }

    [Fact]
    public void PlantComponentEntry_ControlConceptDerivedSource_NoSchemaDeviceIdRequired()
    {
        var entry = new PlantComponentEntry
        {
            Source = PlantComponentSource.ControlConceptDerived,
            IsAutoSuggested = true,
            Herkunft = "Abgeleitet aus ControlConcept"
        };
        Assert.Equal(PlantComponentSource.ControlConceptDerived, entry.Source);
        Assert.Null(entry.SchemaDeviceId);
        Assert.True(entry.IsAutoSuggested);
    }

    // ── PlantComponentType enum coverage ──────────────────────────────────────

    [Fact]
    public void PlantComponentType_AllExpectedValuesExist()
    {
        var values = Enum.GetValues<PlantComponentType>();
        Assert.Contains(PlantComponentType.Ventilator,          values);
        Assert.Contains(PlantComponentType.Filter,              values);
        Assert.Contains(PlantComponentType.Waermerueckgewinnung, values);
        Assert.Contains(PlantComponentType.Lufterhitzer,        values);
        Assert.Contains(PlantComponentType.Luftkuehler,         values);
        Assert.Contains(PlantComponentType.Befeuchter,          values);
        Assert.Contains(PlantComponentType.Tropfenabscheider,   values);
        Assert.Contains(PlantComponentType.Schalldaempfer,      values);
        Assert.Contains(PlantComponentType.Brandschutzklappe,   values);
        Assert.Contains(PlantComponentType.Regelklappe,         values);
        Assert.Contains(PlantComponentType.Sonstiges,           values);
    }

    // ── PlantComponentSource enum coverage ────────────────────────────────────

    [Fact]
    public void PlantComponentSource_AllExpectedValuesExist()
    {
        var values = Enum.GetValues<PlantComponentSource>();
        Assert.Contains(PlantComponentSource.SchemaDerived,          values);
        Assert.Contains(PlantComponentSource.ControlConceptDerived,  values);
        Assert.Contains(PlantComponentSource.Manual,                 values);
    }
}
