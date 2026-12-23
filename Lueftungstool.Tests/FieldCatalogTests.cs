using Lueftungstool.Wpf.Metadata;
using System;
using System.Linq;

namespace Lueftungstool.Tests;

/// <summary>
/// Unit tests for <see cref="FieldCatalog"/> and related metadata types.
/// Verifies that the catalog is internally consistent, all critical fields are registered,
/// and the helper methods return the expected values.
/// </summary>
public class FieldCatalogTests
{
    // ── Catalog consistency ───────────────────────────────────────────────────

    [Fact]
    public void Validate_ReturnsNoErrors()
    {
        var errors = FieldCatalog.Validate();
        Assert.Empty(errors);
    }

    [Fact]
    public void All_ContainsAllDeclaredFieldIds()
    {
        var registeredIds = FieldCatalog.All.Select(f => f.Id).ToHashSet();
        var declaredIds = Enum.GetValues<FieldId>();

        foreach (var id in declaredIds)
            Assert.Contains(id, registeredIds);
    }

    [Fact]
    public void All_HasNoDuplicateFieldIds()
    {
        var ids = FieldCatalog.All.Select(f => f.Id).ToList();
        Assert.Equal(ids.Count, ids.Distinct().Count());
    }

    [Fact]
    public void All_HasNoDuplicateDisplayLabels()
    {
        var labels = FieldCatalog.All.Select(f => f.DisplayLabel).ToList();
        var duplicates = labels.GroupBy(l => l, StringComparer.OrdinalIgnoreCase)
                               .Where(g => g.Count() > 1)
                               .Select(g => g.Key)
                               .ToList();
        Assert.Empty(duplicates);
    }

    // ── Get ───────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData(FieldId.ProjektName)]
    [InlineData(FieldId.AnlagenStandort)]
    [InlineData(FieldId.KlimaStation)]
    [InlineData(FieldId.AnlagenHoehe)]
    [InlineData(FieldId.AnlagenNummer)]
    [InlineData(FieldId.AnlagenBezeichnung)]
    [InlineData(FieldId.GebaeudeBereich)]
    [InlineData(FieldId.DesignVolumeFlow)]
    public void Get_KnownFieldId_ReturnsDefinition(FieldId id)
    {
        var def = FieldCatalog.Get(id);
        Assert.Equal(id, def.Id);
    }

    // ── Scope ─────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData(FieldId.ProjektName)]
    [InlineData(FieldId.AnlagenStandort)]
    [InlineData(FieldId.KlimaStation)]
    [InlineData(FieldId.AnlagenHoehe)]
    public void ProjectFields_HaveProjectScope(FieldId id)
    {
        Assert.Equal(FieldScope.Project, FieldCatalog.Get(id).Scope);
    }

    [Theory]
    [InlineData(FieldId.AnlagenNummer)]
    [InlineData(FieldId.AnlagenBezeichnung)]
    [InlineData(FieldId.GebaeudeBereich)]
    [InlineData(FieldId.DesignVolumeFlow)]
    public void AnlageFields_HaveAnlageScope(FieldId id)
    {
        Assert.Equal(FieldScope.Anlage, FieldCatalog.Get(id).Scope);
    }

    // ── Source type ───────────────────────────────────────────────────────────

    [Theory]
    [InlineData(FieldId.ProjektName)]
    [InlineData(FieldId.AnlagenStandort)]
    [InlineData(FieldId.KlimaStation)]
    [InlineData(FieldId.AnlagenHoehe)]
    [InlineData(FieldId.AnlagenNummer)]
    [InlineData(FieldId.AnlagenBezeichnung)]
    [InlineData(FieldId.GebaeudeBereich)]
    public void ManualInputFields_HaveManualInputSourceType(FieldId id)
    {
        Assert.Equal(FieldSourceType.ManualInput, FieldCatalog.Get(id).SourceType);
    }

    [Fact]
    public void DesignVolumeFlow_IsDerived_AndNotEditable()
    {
        var def = FieldCatalog.Get(FieldId.DesignVolumeFlow);
        Assert.Equal(FieldSourceType.Derived, def.SourceType);
        Assert.False(def.IsEditable);
    }

    // ── Editability ───────────────────────────────────────────────────────────

    [Theory]
    [InlineData(FieldId.ProjektName)]
    [InlineData(FieldId.AnlagenStandort)]
    [InlineData(FieldId.KlimaStation)]
    [InlineData(FieldId.AnlagenHoehe)]
    [InlineData(FieldId.AnlagenNummer)]
    [InlineData(FieldId.AnlagenBezeichnung)]
    [InlineData(FieldId.GebaeudeBereich)]
    public void ManualInputFields_AreEditable(FieldId id)
    {
        Assert.True(FieldCatalog.Get(id).IsEditable);
    }

    // ── Units ─────────────────────────────────────────────────────────────────

    [Fact]
    public void AnlagenHoehe_HasUnit_m()
    {
        Assert.Equal("m", FieldCatalog.Unit(FieldId.AnlagenHoehe));
    }

    [Fact]
    public void DesignVolumeFlow_HasUnit_m3h()
    {
        Assert.Equal("m³/h", FieldCatalog.Unit(FieldId.DesignVolumeFlow));
    }

    [Theory]
    [InlineData(FieldId.ProjektName)]
    [InlineData(FieldId.AnlagenStandort)]
    [InlineData(FieldId.KlimaStation)]
    [InlineData(FieldId.AnlagenNummer)]
    [InlineData(FieldId.AnlagenBezeichnung)]
    [InlineData(FieldId.GebaeudeBereich)]
    public void DimensionlessFields_ReturnEmptyUnit(FieldId id)
    {
        Assert.Equal(string.Empty, FieldCatalog.Unit(id));
    }

    // ── Report labels ─────────────────────────────────────────────────────────

    [Fact]
    public void ReportLabel_WhenReportLabelIsNull_FallsBackToDisplayLabel()
    {
        // ProjektName has no explicit ReportLabel set
        var def = FieldCatalog.Get(FieldId.ProjektName);
        Assert.Null(def.ReportLabel);
        Assert.Equal(def.DisplayLabel, FieldCatalog.ReportLabel(FieldId.ProjektName));
    }

    [Theory]
    [InlineData(FieldId.ProjektName, "Projektname")]
    [InlineData(FieldId.AnlagenStandort, "Anlagenstandort")]
    [InlineData(FieldId.KlimaStation, "Klimastation")]
    [InlineData(FieldId.AnlagenHoehe, "Anlagenhöhe")]
    [InlineData(FieldId.AnlagenNummer, "Anlagennummer")]
    [InlineData(FieldId.AnlagenBezeichnung, "Anlagenbezeichnung")]
    [InlineData(FieldId.GebaeudeBereich, "Gebäudebereich")]
    [InlineData(FieldId.DesignVolumeFlow, "Volumenstrom")]
    public void ReportLabel_ReturnsExpectedLabel(FieldId id, string expectedLabel)
    {
        Assert.Equal(expectedLabel, FieldCatalog.ReportLabel(id));
    }

    // ── Visibility ────────────────────────────────────────────────────────────

    [Theory]
    [InlineData(FieldId.ProjektName)]
    [InlineData(FieldId.AnlagenStandort)]
    [InlineData(FieldId.KlimaStation)]
    [InlineData(FieldId.AnlagenHoehe)]
    [InlineData(FieldId.AnlagenNummer)]
    [InlineData(FieldId.AnlagenBezeichnung)]
    [InlineData(FieldId.GebaeudeBereich)]
    [InlineData(FieldId.DesignVolumeFlow)]
    public void AllCriticalFields_AreVisibleInBothReportAndUi(FieldId id)
    {
        var def = FieldCatalog.Get(id);
        Assert.True(def.Visibility.HasFlag(FieldVisibility.Report), $"{id} should be report-visible");
        Assert.True(def.Visibility.HasFlag(FieldVisibility.Ui), $"{id} should be UI-visible");
    }

    // ── OwnerNotes ────────────────────────────────────────────────────────────

    [Theory]
    [InlineData(FieldId.ProjektName)]
    [InlineData(FieldId.AnlagenStandort)]
    [InlineData(FieldId.KlimaStation)]
    [InlineData(FieldId.AnlagenHoehe)]
    [InlineData(FieldId.AnlagenNummer)]
    [InlineData(FieldId.AnlagenBezeichnung)]
    [InlineData(FieldId.GebaeudeBereich)]
    [InlineData(FieldId.DesignVolumeFlow)]
    public void AllCriticalFields_HaveOwnerNotes(FieldId id)
    {
        var def = FieldCatalog.Get(id);
        Assert.False(string.IsNullOrWhiteSpace(def.OwnerNotes),
            $"FieldId.{id} should have OwnerNotes documenting ownership.");
    }

    // ── EffectiveReportLabel ──────────────────────────────────────────────────

    [Fact]
    public void EffectiveReportLabel_WhenReportLabelSet_ReturnsReportLabel()
    {
        // Test FieldDefinition directly with an explicit ReportLabel override
        var def = new FieldDefinition(
            Id: FieldId.ProjektName,
            DisplayLabel: "Projektname",
            Scope: FieldScope.Project,
            SourceType: FieldSourceType.ManualInput,
            Visibility: FieldVisibility.Both,
            IsEditable: true,
            ReportLabel: "Projektbezeichnung (Bericht)");

        Assert.Equal("Projektbezeichnung (Bericht)", def.EffectiveReportLabel);
    }

    [Fact]
    public void EffectiveReportLabel_WhenReportLabelNotSet_ReturnsDisplayLabel()
    {
        var def = FieldCatalog.Get(FieldId.KlimaStation);
        Assert.Null(def.ReportLabel);
        Assert.Equal(def.DisplayLabel, def.EffectiveReportLabel);
    }
}
