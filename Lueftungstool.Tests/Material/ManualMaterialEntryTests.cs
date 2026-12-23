using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.ViewModels;
using Xunit;
using System;
using System.Linq;

namespace Lueftungstool.Tests.Material;

/// <summary>
/// Tests for the manual material entry template system.
/// </summary>
public class ManualMaterialEntryTests
{
    [Fact]
    public void MaterialComponentTemplateRegistry_HasAllExpectedTemplates()
    {
        // Arrange & Act
        var templates = MaterialComponentTemplateRegistry.GetAllTemplates();

        // Assert
        Assert.Equal(8, templates.Count);

        var templateTypes = templates.Select(t => t.Type).ToList();
        Assert.Contains(MaterialComponentTemplateType.AirOutlet, templateTypes);
        Assert.Contains(MaterialComponentTemplateType.Damper, templateTypes);
        Assert.Contains(MaterialComponentTemplateType.WeatherGrille, templateTypes);
        Assert.Contains(MaterialComponentTemplateType.Silencer, templateTypes);
        Assert.Contains(MaterialComponentTemplateType.FireDamper, templateTypes);
        Assert.Contains(MaterialComponentTemplateType.FlexibleConnector, templateTypes);
        Assert.Contains(MaterialComponentTemplateType.Filter, templateTypes);
        Assert.Contains(MaterialComponentTemplateType.Other, templateTypes);
    }

    [Fact]
    public void MaterialComponentTemplate_AirOutlet_HasCorrectConfiguration()
    {
        // Arrange & Act
        var template = MaterialComponentTemplateRegistry.GetTemplate(MaterialComponentTemplateType.AirOutlet);

        // Assert
        Assert.Equal("Luftauslass", template.DisplayName);
        Assert.Equal("Luftauslass", template.Category);
        Assert.Equal("Stk.", template.DefaultUnit);
        Assert.True(template.HasDimensionFields);
        Assert.True(template.HasMediumField);
        Assert.True(template.HasLocationField);
        Assert.True(template.HasVolumeFlowField);
        Assert.True(template.HasPressureDropField);
        Assert.True(template.HasSoundField);
        Assert.False(template.HasFireRatingField);
        Assert.False(template.HasActuationTypeField);
    }

    [Fact]
    public void MaterialComponentTemplate_FireDamper_HasCorrectConfiguration()
    {
        // Arrange & Act
        var template = MaterialComponentTemplateRegistry.GetTemplate(MaterialComponentTemplateType.FireDamper);

        // Assert
        Assert.Equal("Brandschutzklappe", template.DisplayName);
        Assert.Equal("Brandschutzklappe", template.Category);
        Assert.True(template.HasFireRatingField);
        Assert.True(template.HasActuationTypeField);
        Assert.True(template.HasInstallationContextField);
        Assert.False(template.HasSoundField);
    }

    [Fact]
    public void ManualMaterialEntryData_ToMaterialPosition_CreatesCorrectPosition()
    {
        // Arrange
        var entryData = new ManualMaterialEntryData
        {
            TemplateType = MaterialComponentTemplateType.AirOutlet,
            Designation = "Tellerventil",
            Manufacturer = "Hersteller A",
            TypeCode = "TYP-A125",
            Quantity = 5,
            Unit = "Stk.",
            DimensionText = "Ø 125 mm",
            Medium = "Zuluft",
            Location = "Raum 101",
            VolumeFlow = 150,
            PressureDrop = 25,
            SoundLevel = 35.5,
            Remarks = "Weiss lackiert"
        };

        // Act
        var position = entryData.ToMaterialPosition("Anlage-1", "Room-101");

        // Assert
        Assert.Equal(MaterialSourceType.Manual, position.SourceType);
        Assert.Equal("Luftauslass", position.Category);
        Assert.Equal("Tellerventil", position.Designation);
        Assert.Equal("Hersteller A", position.Manufacturer);
        Assert.Equal("TYP-A125", position.TypeCode);
        Assert.Equal(5, position.Quantity);
        Assert.Equal("Stk.", position.Unit);
        Assert.Equal("Ø 125 mm", position.DimensionText);
        Assert.Equal("Zuluft", position.Medium);
        Assert.Equal("Anlage-1", position.AnlageId);
        Assert.Equal("Room-101", position.RoomId);
        Assert.True(position.IsManual);
        Assert.False(position.IsAutoDerived);
        Assert.False(position.IsImported);

        // Remarks should contain technical data
        Assert.Contains("Weiss lackiert", position.Remarks);
        Assert.Contains("Volumenstrom: 150 m³/h", position.Remarks);
        Assert.Contains("Druckverlust: 25 Pa", position.Remarks);
        Assert.Contains("Schall: 35.5 dB(A)", position.Remarks);
        Assert.Contains("Ort: Raum 101", position.Remarks);
    }

    [Fact]
    public void ManualMaterialEntryData_ToMaterialPosition_WithoutDesignation_BuildsDesignationFromFields()
    {
        // Arrange
        var entryData = new ManualMaterialEntryData
        {
            TemplateType = MaterialComponentTemplateType.Damper,
            Manufacturer = "Hersteller B",
            TypeCode = "TYP-B24",
            DimensionText = "400×300 mm",
            Medium = "Zuluft",
            Quantity = 3,
            Unit = "Stk."
        };

        // Act
        var position = entryData.ToMaterialPosition();

        // Assert
        Assert.Contains("Regelklappe", position.Designation);
        Assert.Contains("TYP-B24", position.Designation);
        Assert.Contains("400×300 mm", position.Designation);
        Assert.Contains("(Zuluft)", position.Designation);
    }

    [Fact]
    public void ManualMaterialEntryData_ToMaterialPosition_FireDamper_IncludesFireRatingInRemarks()
    {
        // Arrange
        var entryData = new ManualMaterialEntryData
        {
            TemplateType = MaterialComponentTemplateType.FireDamper,
            TypeCode = "FK-300",
            DimensionText = "300×200 mm",
            FireRating = "90 min",
            ActuationType = "Thermisch",
            InstallationContext = "Wand",
            Quantity = 2
        };

        // Act
        var position = entryData.ToMaterialPosition();

        // Assert
        Assert.Equal("Brandschutzklappe", position.Category);
        Assert.Contains("Feuerwiderstand: 90 min", position.Remarks);
        Assert.Contains("Antrieb: Thermisch", position.Remarks);
        Assert.Contains("Einbau: Wand", position.Remarks);
    }

    [Fact]
    public void ManualMaterialEntryViewModel_Initialization_SelectsFirstTemplate()
    {
        // Arrange & Act
        var viewModel = new ManualMaterialEntryViewModel();

        // Assert
        Assert.NotEmpty(viewModel.AvailableTemplates);
        Assert.NotNull(viewModel.SelectedTemplate);
        Assert.NotNull(viewModel.EntryData);
        Assert.Equal(viewModel.SelectedTemplate.Type, viewModel.EntryData.TemplateType);
    }

    [Fact]
    public void ManualMaterialEntryViewModel_ChangeTemplate_UpdatesFieldVisibility()
    {
        // Arrange
        var viewModel = new ManualMaterialEntryViewModel();
        var airOutletTemplate = MaterialComponentTemplateRegistry.GetTemplate(MaterialComponentTemplateType.AirOutlet);
        var damperTemplate = MaterialComponentTemplateRegistry.GetTemplate(MaterialComponentTemplateType.Damper);

        // Act - select air outlet
        viewModel.SelectedTemplate = airOutletTemplate;

        // Assert - air outlet should show volume flow and sound
        Assert.True(viewModel.ShowVolumeFlowField);
        Assert.True(viewModel.ShowSoundField);
        Assert.False(viewModel.ShowFireRatingField);
        Assert.False(viewModel.ShowActuationTypeField);

        // Act - change to damper
        viewModel.SelectedTemplate = damperTemplate;

        // Assert - damper should show actuation type but not volume flow
        Assert.False(viewModel.ShowVolumeFlowField);
        Assert.False(viewModel.ShowSoundField);
        Assert.True(viewModel.ShowActuationTypeField);
        Assert.False(viewModel.ShowFireRatingField);
    }

    [Fact]
    public void ManualMaterialEntryViewModel_Validate_RequiresPositiveQuantity()
    {
        // Arrange
        var viewModel = new ManualMaterialEntryViewModel();
        viewModel.EntryData.Quantity = 0;
        viewModel.EntryData.Manufacturer = "Test";

        // Act
        var isValid = viewModel.Validate();

        // Assert
        Assert.False(isValid);

        // Act - set positive quantity
        viewModel.EntryData.Quantity = 1;
        isValid = viewModel.Validate();

        // Assert
        Assert.True(isValid);
    }

    [Fact]
    public void ManualMaterialEntryViewModel_Validate_RequiresDesignationOrManufacturerOrType()
    {
        // Arrange
        var viewModel = new ManualMaterialEntryViewModel();
        viewModel.EntryData.Quantity = 5;

        // Act - no designation, manufacturer, or type
        var isValid = viewModel.Validate();

        // Assert
        Assert.False(isValid);

        // Act - add manufacturer
        viewModel.EntryData.Manufacturer = "Hersteller A";
        isValid = viewModel.Validate();

        // Assert
        Assert.True(isValid);

        // Act - clear manufacturer, add type code
        viewModel.EntryData.Manufacturer = null;
        viewModel.EntryData.TypeCode = "TYP-A125";
        isValid = viewModel.Validate();

        // Assert
        Assert.True(isValid);

        // Act - clear type code, add designation
        viewModel.EntryData.TypeCode = null;
        viewModel.EntryData.Designation = "Custom designation";
        isValid = viewModel.Validate();

        // Assert
        Assert.True(isValid);
    }

    [Fact]
    public void ManualMaterialEntryViewModel_CreateMaterialPosition_ReturnsValidPosition()
    {
        // Arrange
        var viewModel = new ManualMaterialEntryViewModel();
        viewModel.AnlageId = "Anlage-1";
        viewModel.RoomId = "Room-101";
        viewModel.EntryData.Manufacturer = "Hersteller A";
        viewModel.EntryData.TypeCode = "TYP-A125";
        viewModel.EntryData.Quantity = 5;

        // Act
        var position = viewModel.CreateMaterialPosition();

        // Assert
        Assert.NotNull(position);
        Assert.Equal(MaterialSourceType.Manual, position.SourceType);
        Assert.Equal("Anlage-1", position.AnlageId);
        Assert.Equal("Room-101", position.RoomId);
        Assert.Equal("Hersteller A", position.Manufacturer);
    }

    [Fact]
    public void ManualMaterialEntryData_FromMaterialPosition_LoadsDataCorrectly()
    {
        // Arrange - Create a MaterialPosition
        var originalPosition = new MaterialPosition
        {
            Id = Guid.NewGuid(),
            SourceType = MaterialSourceType.Manual,
            Category = "Luftauslass",
            SubCategory = null,
            Designation = "Tellerventil",
            Manufacturer = "Hersteller A",
            TypeCode = "TYP-A125",
            ArticleNumber = "12345",
            Quantity = 5,
            Unit = "Stk.",
            DimensionText = "Ø 125 mm",
            Medium = "Zuluft",
            Remarks = "Custom remark | Volumenstrom: 150 m³/h | Druckverlust: 25 Pa | Schall: 35.5 dB(A) | Ort: Raum 101",
            AnlageId = "Anlage-1",
            RoomId = "Room-101"
        };

        // Act
        var entryData = ManualMaterialEntryData.FromMaterialPosition(originalPosition);

        // Assert - Basic fields
        Assert.Equal("Tellerventil", entryData.Designation);
        Assert.Equal("Hersteller A", entryData.Manufacturer);
        Assert.Equal("TYP-A125", entryData.TypeCode);
        Assert.Equal("12345", entryData.ArticleNumber);
        Assert.Equal(5, entryData.Quantity);
        Assert.Equal("Stk.", entryData.Unit);
        Assert.Equal("Ø 125 mm", entryData.DimensionText);
        Assert.Equal("Zuluft", entryData.Medium);

        // Assert - Template type inferred
        Assert.Equal(MaterialComponentTemplateType.AirOutlet, entryData.TemplateType);

        // Assert - Remarks parsed (technical data should be removed)
        Assert.Equal("Custom remark", entryData.Remarks);
    }

    [Fact]
    public void ManualMaterialEntryData_FromMaterialPosition_InfersTemplateType()
    {
        // Arrange - Test various categories
        var damperPosition = new MaterialPosition
        {
            SourceType = MaterialSourceType.Manual,
            Category = "Regelklappe",
            SubCategory = null,
            Designation = "Test Damper",
            Quantity = 1,
            Unit = "Stk."
        };

        var fireDamperPosition = new MaterialPosition
        {
            SourceType = MaterialSourceType.Manual,
            Category = "Brandschutzklappe",
            SubCategory = null,
            Designation = "Test Fire Damper",
            Quantity = 1,
            Unit = "Stk."
        };

        var unknownPosition = new MaterialPosition
        {
            SourceType = MaterialSourceType.Manual,
            Category = "Unknown Category",
            SubCategory = null,
            Designation = "Unknown",
            Quantity = 1,
            Unit = "Stk."
        };

        // Act
        var damperData = ManualMaterialEntryData.FromMaterialPosition(damperPosition);
        var fireDamperData = ManualMaterialEntryData.FromMaterialPosition(fireDamperPosition);
        var unknownData = ManualMaterialEntryData.FromMaterialPosition(unknownPosition);

        // Assert
        Assert.Equal(MaterialComponentTemplateType.Damper, damperData.TemplateType);
        Assert.Equal(MaterialComponentTemplateType.FireDamper, fireDamperData.TemplateType);
        Assert.Equal(MaterialComponentTemplateType.Other, unknownData.TemplateType); // Default fallback
    }

    [Fact]
    public void ManualMaterialEntryViewModel_LoadExistingPosition_EntersEditMode()
    {
        // Arrange
        var existingPosition = new MaterialPosition
        {
            Id = Guid.NewGuid(),
            SourceType = MaterialSourceType.Manual,
            Category = "Luftauslass",
            SubCategory = null,
            Designation = "Tellerventil",
            Manufacturer = "Hersteller A",
            TypeCode = "TYP-A125",
            Quantity = 5,
            Unit = "Stk.",
            DimensionText = "Ø 125 mm",
            Medium = "Zuluft",
            AnlageId = "Anlage-1",
            RoomId = "Room-101"
        };

        var viewModel = new ManualMaterialEntryViewModel();

        // Act
        viewModel.LoadExistingPosition(existingPosition);

        // Assert - Edit mode enabled
        Assert.True(viewModel.IsEditMode);
        Assert.Equal(existingPosition.Id, viewModel.ExistingPositionId);
        Assert.Equal("Anlage-1", viewModel.AnlageId);
        Assert.Equal("Room-101", viewModel.RoomId);

        // Assert - Data loaded correctly
        Assert.Equal("Tellerventil", viewModel.EntryData.Designation);
        Assert.Equal("Hersteller A", viewModel.EntryData.Manufacturer);
        Assert.Equal("TYP-A125", viewModel.EntryData.TypeCode);
        Assert.Equal(5, viewModel.EntryData.Quantity);

        // Assert - Template selected correctly
        Assert.NotNull(viewModel.SelectedTemplate);
        Assert.Equal(MaterialComponentTemplateType.AirOutlet, viewModel.SelectedTemplate.Type);
    }

    [Fact]
    public void ManualMaterialEntryViewModel_EditMode_PreservesIdOnSave()
    {
        // Arrange
        var originalId = Guid.NewGuid();
        var existingPosition = new MaterialPosition
        {
            Id = originalId,
            SourceType = MaterialSourceType.Manual,
            Category = "Luftauslass",
            SubCategory = null,
            Designation = "Old Designation",
            Manufacturer = "Hersteller A",
            Quantity = 5,
            Unit = "Stk."
        };

        var viewModel = new ManualMaterialEntryViewModel();
        viewModel.LoadExistingPosition(existingPosition);

        // Act - Modify the designation
        viewModel.EntryData.Designation = "New Designation";
        var updatedPosition = viewModel.CreateMaterialPosition();

        // Assert - ID should be preserved
        Assert.Equal(originalId, updatedPosition.Id);
        Assert.Equal("New Designation", updatedPosition.Designation);
        Assert.Equal(MaterialSourceType.Manual, updatedPosition.SourceType);
    }

    [Fact]
    public void ManualMaterialEntryViewModel_CreateMode_GeneratesNewId()
    {
        // Arrange
        var viewModel = new ManualMaterialEntryViewModel();
        viewModel.EntryData.Designation = "Test";
        viewModel.EntryData.Quantity = 1;

        // Act
        var position1 = viewModel.CreateMaterialPosition();
        var position2 = viewModel.CreateMaterialPosition();

        // Assert - Each call should generate a new ID in create mode
        Assert.False(viewModel.IsEditMode);
        Assert.NotEqual(position1.Id, position2.Id);
        Assert.NotEqual(Guid.Empty, position1.Id);
        Assert.NotEqual(Guid.Empty, position2.Id);
    }
}
