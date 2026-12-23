using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services.Import;
using Lueftungstool.Wpf.Services.Import.Models;
using System;
using System.Collections.Generic;
using Xunit;

namespace Lueftungstool.Tests;

public class CadRowNormalizationTests
{
    #region Classification Tests

    [Fact]
    public void Classifier_DuctRound_ClassifiesCorrectly()
    {
        // Arrange
        var classifier = new CadRowClassifier();
        var row = CreateRow(new Dictionary<string, string>
        {
            ["Bezeichnung"] = "Lüftungskanal rund",
            ["Durchmesser"] = "Ø 250 mm"
        });

        // Act
        var category = classifier.Classify(row, new[] { "Bezeichnung", "Durchmesser" });

        // Assert
        Assert.Equal(CadRowCategory.DuctRound, category);
    }

    [Fact]
    public void Classifier_DuctRectangular_ClassifiesCorrectly()
    {
        // Arrange
        var classifier = new CadRowClassifier();
        var row = CreateRow(new Dictionary<string, string>
        {
            ["Bezeichnung"] = "Lüftungskanal rechteckig",
            ["Durchmesser"] = "400×300 mm"
        });

        // Act
        var category = classifier.Classify(row, new[] { "Bezeichnung", "Durchmesser" });

        // Assert
        Assert.Equal(CadRowCategory.DuctRectangular, category);
    }

    [Fact]
    public void Classifier_FittingRound_Elbow_ClassifiesCorrectly()
    {
        // Arrange
        var classifier = new CadRowClassifier();
        var row = CreateRow(new Dictionary<string, string>
        {
            ["Bezeichnung"] = "Bogen 90°",
            ["Durchmesser"] = "Ø 250 mm"
        });

        // Act
        var category = classifier.Classify(row, new[] { "Bezeichnung", "Durchmesser" });

        // Assert
        Assert.Equal(CadRowCategory.FittingRound, category);
    }

    [Fact]
    public void Classifier_FittingRectangular_TeeClassifiesCorrectly()
    {
        // Arrange
        var classifier = new CadRowClassifier();
        var row = CreateRow(new Dictionary<string, string>
        {
            ["Bezeichnung"] = "T-Stück",
            ["Durchmesser"] = "400x300 mm"
        });

        // Act
        var category = classifier.Classify(row, new[] { "Bezeichnung", "Durchmesser" });

        // Assert
        Assert.Equal(CadRowCategory.FittingRectangular, category);
    }

    [Fact]
    public void Classifier_Silencer_ClassifiesCorrectly()
    {
        // Arrange
        var classifier = new CadRowClassifier();
        var row = CreateRow(new Dictionary<string, string>
        {
            ["Bezeichnung"] = "Schalldämpfer",
            ["Durchmesser"] = "Ø 250 mm"
        });

        // Act
        var category = classifier.Classify(row, new[] { "Bezeichnung", "Durchmesser" });

        // Assert
        Assert.Equal(CadRowCategory.Silencer, category);
    }

    [Fact]
    public void Classifier_Damper_ClassifiesCorrectly()
    {
        // Arrange
        var classifier = new CadRowClassifier();
        var row = CreateRow(new Dictionary<string, string>
        {
            ["Bezeichnung"] = "Brandschutzklappe",
            ["Durchmesser"] = "Ø 250 mm"
        });

        // Act
        var category = classifier.Classify(row, new[] { "Bezeichnung", "Durchmesser" });

        // Assert
        Assert.Equal(CadRowCategory.Damper, category);
    }

    [Fact]
    public void Classifier_Grille_ClassifiesCorrectly()
    {
        // Arrange
        var classifier = new CadRowClassifier();
        var row = CreateRow(new Dictionary<string, string>
        {
            ["Bezeichnung"] = "Luftgitter",
            ["Durchmesser"] = "300×200"
        });

        // Act
        var category = classifier.Classify(row, new[] { "Bezeichnung", "Durchmesser" });

        // Assert
        Assert.Equal(CadRowCategory.Grille, category);
    }

    [Fact]
    public void Classifier_FlexibleConnector_ClassifiesCorrectly()
    {
        // Arrange
        var classifier = new CadRowClassifier();
        var row = CreateRow(new Dictionary<string, string>
        {
            ["Bezeichnung"] = "Flexibler Schlauch",
            ["Durchmesser"] = "Ø 200 mm"
        });

        // Act
        var category = classifier.Classify(row, new[] { "Bezeichnung", "Durchmesser" });

        // Assert
        Assert.Equal(CadRowCategory.FlexibleConnector, category);
    }

    [Fact]
    public void Classifier_DeviceComponent_Fan_ClassifiesCorrectly()
    {
        // Arrange
        var classifier = new CadRowClassifier();
        var row = CreateRow(new Dictionary<string, string>
        {
            ["Bezeichnung"] = "Ventilator Zuluft"
        });

        // Act
        var category = classifier.Classify(row, new[] { "Bezeichnung" });

        // Assert
        Assert.Equal(CadRowCategory.DeviceComponent, category);
    }

    [Fact]
    public void Classifier_Accessory_ClassifiesCorrectly()
    {
        // Arrange
        var classifier = new CadRowClassifier();
        var row = CreateRow(new Dictionary<string, string>
        {
            ["Bezeichnung"] = "Halterung für Kanal"
        });

        // Act
        var category = classifier.Classify(row, new[] { "Bezeichnung" });

        // Assert
        Assert.Equal(CadRowCategory.Accessory, category);
    }

    [Fact]
    public void Classifier_WeatherLouvre_ClassifiesCorrectly()
    {
        // Arrange
        var classifier = new CadRowClassifier();
        var row = CreateRow(new Dictionary<string, string>
        {
            ["Bezeichnung"] = "Wetterschutzgitter Außenluft"
        });

        // Act
        var category = classifier.Classify(row, new[] { "Bezeichnung" });

        // Assert
        Assert.Equal(CadRowCategory.WeatherLouvre, category);
    }

    #endregion

    #region Mapping Tests

    [Fact]
    public void Mapper_BasicDuctRow_MapsCorrectly()
    {
        // Arrange
        var mapper = new CadRowMapper();
        var sessionId = Guid.NewGuid();
        var row = CreateRow(new Dictionary<string, string>
        {
            ["Bezeichnung"] = "Lüftungskanal",
            ["Menge"] = "10.5",
            ["Einheit"] = "m",
            ["Durchmesser"] = "Ø 250 mm",
            ["Bemerkung"] = "Zuluft"
        }, rowNumber: 2);

        // Act
        var position = mapper.MapToMaterialPosition(row, sessionId, CadRowCategory.DuctRound, "Anlage-01");

        // Assert
        Assert.NotNull(position);
        Assert.NotNull(position.Position);
        Assert.Equal(MaterialSourceType.ImportedFromCad, position.Position.SourceType);
        Assert.Equal("Lüftungskanal", position.Position.Designation);
        Assert.Equal(10.5, position.Position.Quantity);
        Assert.Equal("m", position.Position.Unit);
        Assert.Equal("Ø 250 mm", position.Position.DimensionText);
        Assert.Equal("Anlage-01", position.Position.AnlageId);
        Assert.Equal(sessionId, position.ImportSessionId);
        Assert.Equal(2, position.SourceRowNumber);
        Assert.Equal(CadRowCategory.DuctRound, position.CadCategory);
        Assert.Equal(MaterialReviewDecision.PendingReview, position.ReviewDecision);
    }

    [Fact]
    public void Mapper_MissingQuantity_DefaultsToOne()
    {
        // Arrange
        var mapper = new CadRowMapper();
        var sessionId = Guid.NewGuid();
        var row = CreateRow(new Dictionary<string, string>
        {
            ["Bezeichnung"] = "T-Stück",
            ["Einheit"] = "Stk."
        });

        // Act
        var position = mapper.MapToMaterialPosition(row, sessionId, CadRowCategory.FittingRound);

        // Assert
        Assert.Equal(1.0, position.Position.Quantity);
        Assert.Contains("Menge fehlt", position.MappingNotes ?? "");
    }

    [Fact]
    public void Mapper_MissingDesignation_BuildsFromCategory()
    {
        // Arrange
        var mapper = new CadRowMapper();
        var sessionId = Guid.NewGuid();
        var row = CreateRow(new Dictionary<string, string>
        {
            ["Menge"] = "5",
            ["Durchmesser"] = "Ø 200 mm"
        });

        // Act
        var position = mapper.MapToMaterialPosition(row, sessionId, CadRowCategory.FittingRound);

        // Assert
        Assert.Contains("Formstück rund", position.Position.Designation);
        Assert.Contains("Ø 200 mm", position.Position.Designation);
    }

    [Fact]
    public void Mapper_MissingUnit_InfersFromCategory()
    {
        // Arrange
        var mapper = new CadRowMapper();
        var sessionId = Guid.NewGuid();
        var row = CreateRow(new Dictionary<string, string>
        {
            ["Bezeichnung"] = "Lüftungskanal",
            ["Menge"] = "10"
        });

        // Act
        var positionDuct = mapper.MapToMaterialPosition(row, sessionId, CadRowCategory.DuctRound);
        var positionFitting = mapper.MapToMaterialPosition(row, sessionId, CadRowCategory.FittingRound);

        // Assert
        Assert.Equal("m", positionDuct.Position.Unit);
        Assert.Equal("Stk.", positionFitting.Position.Unit);
    }

    [Fact]
    public void Mapper_GermanDecimalFormat_ParsesCorrectly()
    {
        // Arrange
        var mapper = new CadRowMapper();
        var sessionId = Guid.NewGuid();
        var row = CreateRow(new Dictionary<string, string>
        {
            ["Bezeichnung"] = "Kanal",
            ["Menge"] = "12,75"  // German decimal separator
        });

        // Act
        var position = mapper.MapToMaterialPosition(row, sessionId, CadRowCategory.DuctRound);

        // Assert
        Assert.Equal(12.75, position.Position.Quantity);
    }

    [Fact]
    public void Mapper_FullDetails_MappedStatus()
    {
        // Arrange
        var mapper = new CadRowMapper();
        var sessionId = Guid.NewGuid();
        var row = CreateRow(new Dictionary<string, string>
        {
            ["Bezeichnung"] = "Lüftungskanal",
            ["Menge"] = "10",
            ["Einheit"] = "m",
            ["Durchmesser"] = "Ø 250 mm",
            ["Hersteller"] = "TestCo",
            ["Artikelnummer"] = "ABC-123"
        });

        // Act
        var position = mapper.MapToMaterialPosition(row, sessionId, CadRowCategory.DuctRound);

        // Assert
        Assert.Equal(MaterialMappingStatus.Mapped, position.MappingStatus);
        Assert.Equal("TestCo", position.Position.Manufacturer);
        Assert.Equal("ABC-123", position.Position.ArticleNumber);
    }

    [Fact]
    public void Mapper_PartialData_PartiallyMappedStatus()
    {
        // Arrange
        var mapper = new CadRowMapper();
        var sessionId = Guid.NewGuid();
        var row = CreateRow(new Dictionary<string, string>
        {
            ["Bezeichnung"] = "Lüftungskanal",
            ["Menge"] = "10",
            // Missing: Einheit (will be inferred), Durchmesser
        });

        // Act
        var position = mapper.MapToMaterialPosition(row, sessionId, CadRowCategory.DuctRound);

        // Assert
        Assert.Equal(MaterialMappingStatus.PartiallyMapped, position.MappingStatus);
        Assert.Contains("Abmessung fehlt", position.MappingNotes ?? "");
    }

    [Fact]
    public void Mapper_UnknownCategory_NeedsReviewStatus()
    {
        // Arrange
        var mapper = new CadRowMapper();
        var sessionId = Guid.NewGuid();
        var row = CreateRow(new Dictionary<string, string>
        {
            ["Bezeichnung"] = "Unbekanntes Teil",
            ["Menge"] = "5"
        });

        // Act
        var position = mapper.MapToMaterialPosition(row, sessionId, CadRowCategory.Unknown);

        // Assert
        Assert.Equal(MaterialMappingStatus.NeedsReview, position.MappingStatus);
    }

    [Fact]
    public void Mapper_SourceReferenceFormat_IsCorrect()
    {
        // Arrange
        var mapper = new CadRowMapper();
        var sessionId = Guid.Parse("12345678-1234-1234-1234-123456789abc");
        var row = CreateRow(new Dictionary<string, string>
        {
            ["Bezeichnung"] = "Test"
        }, rowNumber: 42);

        // Act
        var position = mapper.MapToMaterialPosition(row, sessionId, CadRowCategory.DuctRound);

        // Assert
        Assert.Equal("12345678123412341234123456789abc:42", position.Position.SourceReference);
    }

    #endregion

    #region Integration Tests

    [Fact]
    public void Normalizer_FullSession_NormalizesAllRows()
    {
        // Arrange
        var normalizer = new CadImportNormalizer();
        var session = CreateTestSession();

        // Act
        var positions = normalizer.NormalizeSession(session);

        // Assert
        Assert.NotNull(positions);
        Assert.Equal(3, positions.Count);
        Assert.All(positions, p => Assert.NotNull(p.Position));
        Assert.All(positions, p => Assert.Equal(session.Id, p.ImportSessionId));
    }

    [Fact]
    public void Normalizer_PreservesRowNumbers()
    {
        // Arrange
        var normalizer = new CadImportNormalizer();
        var session = CreateTestSession();

        // Act
        var positions = normalizer.NormalizeSession(session);

        // Assert
        Assert.Equal(2, positions[0].SourceRowNumber);
        Assert.Equal(3, positions[1].SourceRowNumber);
        Assert.Equal(4, positions[2].SourceRowNumber);
    }

    [Fact]
    public void ImportSessionService_NormalizeSession_WorksEndToEnd()
    {
        // Arrange
        var service = new ImportSessionService();
        var session = CreateTestSession();

        // Manually add the session to the service
        var sessionField = typeof(ImportSessionService)
            .GetField("_sessions", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var sessionsDict = (Dictionary<Guid, MaterialImportSession>)sessionField!.GetValue(service)!;
        sessionsDict[session.Id] = session;

        // Act
        var positions = service.NormalizeSession(session.Id);

        // Assert
        Assert.NotEmpty(positions);
        Assert.Equal(3, positions.Count);
    }

    #endregion

    #region Helper Methods

    private MaterialImportRow CreateRow(Dictionary<string, string> values, int rowNumber = 1)
    {
        return new MaterialImportRow
        {
            RowNumber = rowNumber,
            ValuesByColumn = values
        };
    }

    private MaterialImportSession CreateTestSession()
    {
        var rows = new List<MaterialImportRow>
        {
            new MaterialImportRow
            {
                RowNumber = 2,
                ValuesByColumn = new Dictionary<string, string>
                {
                    ["Bezeichnung"] = "Lüftungskanal",
                    ["Menge"] = "10.5",
                    ["Einheit"] = "m",
                    ["Durchmesser"] = "Ø 250 mm",
                    ["Bemerkung"] = "Zuluft"
                }
            },
            new MaterialImportRow
            {
                RowNumber = 3,
                ValuesByColumn = new Dictionary<string, string>
                {
                    ["Bezeichnung"] = "Bogen 90°",
                    ["Menge"] = "4",
                    ["Einheit"] = "Stk.",
                    ["Durchmesser"] = "Ø 250 mm"
                }
            },
            new MaterialImportRow
            {
                RowNumber = 4,
                ValuesByColumn = new Dictionary<string, string>
                {
                    ["Bezeichnung"] = "T-Stück",
                    ["Menge"] = "2",
                    ["Einheit"] = "Stk.",
                    ["Durchmesser"] = "Ø 250/200 mm",
                    ["Bemerkung"] = "Abzweig"
                }
            }
        };

        return new MaterialImportSession
        {
            SourceFileName = "test_material.xlsx",
            SourceType = "CAD Excel",
            ColumnNames = new[] { "Bezeichnung", "Menge", "Einheit", "Durchmesser", "Bemerkung" },
            Rows = rows
        };
    }

    #endregion
}
