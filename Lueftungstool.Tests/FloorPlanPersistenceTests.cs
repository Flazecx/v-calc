using Lueftungstool.Wpf.Persistence;
using System.Text.Json;
using Xunit;

namespace Lueftungstool.Tests;

public class FloorPlanPersistenceTests
{
    [Fact]
    public void FloorPlanDataDto_UnitScale_SurvivesJsonRoundtrip()
    {
        var dto = new FloorPlanDataDto
        {
            OriginalWidthMm = 12000,
            OriginalHeightMm = 8000,
            UnitScaleToMm = 1000.0             // Plan in Metern
        };

        var json = JsonSerializer.Serialize(dto);
        var back = JsonSerializer.Deserialize<FloorPlanDataDto>(json)!;

        Assert.Equal(1000.0, back.UnitScaleToMm);
    }

    [Fact]
    public void FloorPlanDataDto_LegacyWithoutNewFields_DefaultsToMillimetre()
    {
        // Altes Projekt ohne die neuen Felder.
        var legacyJson = "{\"OriginalWidthMm\":5000,\"OriginalHeightMm\":4000}";

        var back = JsonSerializer.Deserialize<FloorPlanDataDto>(legacyJson)!;

        Assert.Equal(1.0, back.UnitScaleToMm); // Default = mm
    }

    [Fact]
    public void FloorPlanDataDto_LegacyWithRemovedDetectionFields_StillDeserializes()
    {
        // Altes Projekt mit den entfernten Raumerkennungs-Feldern (SelectedLayers/MaxDoorGapM):
        // unbekannte Felder werden von System.Text.Json ignoriert.
        var legacyJson = "{\"OriginalWidthMm\":5000,\"OriginalHeightMm\":4000,"
            + "\"UnitScaleToMm\":10.0,\"SelectedLayers\":[\"WAND\"],\"MaxDoorGapM\":1.2}";

        var back = JsonSerializer.Deserialize<FloorPlanDataDto>(legacyJson)!;

        Assert.Equal(10.0, back.UnitScaleToMm);
        Assert.Equal(5000, back.OriginalWidthMm);
    }
}
