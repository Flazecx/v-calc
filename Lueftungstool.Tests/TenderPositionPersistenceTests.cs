using Lueftungstool.Core.Domain.Tender;
using Lueftungstool.Wpf.Persistence;
using Lueftungstool.Wpf.Persistence.Tender;
using Lueftungstool.Wpf.Services.Tender;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Lueftungstool.Tests;

/// <summary>
/// Tests for the persistence (save/load round-trip) of assigned tender positions
/// per Anlage (<see cref="AnlageDto.TenderPositions"/>).
/// </summary>
public class TenderPositionPersistenceTests
{
    // ── AnlageDto defaults ────────────────────────────────────────────────────

    [Fact]
    public void AnlageDto_TenderPositions_IsNullByDefault()
    {
        var dto = new AnlageDto { Name = "Anlage 1" };
        Assert.Null(dto.TenderPositions);
    }

    // ── TenderPositionMapper – ToDto / FromDto round-trip ─────────────────────

    [Fact]
    public void TenderPositionMapper_ToDto_PreservesAllFields()
    {
        var model = MakeAssignedPosition("101", "451", "Heat exchanger");

        var dto = TenderPositionMapper.ToDto(model);

        Assert.Equal(model.AssignedId,         dto.AssignedId);
        Assert.Equal(model.SourceCatalogId,    dto.SourceCatalogId);
        Assert.Equal(model.PositionNumber,     dto.PositionNumber);
        Assert.Equal(model.BkpCode,            dto.BkpCode);
        Assert.Equal(model.NpkChapterHint,     dto.NpkChapterHint);
        Assert.Equal(model.Title,              dto.Title);
        Assert.Equal(model.TenderText,         dto.TenderText);
        Assert.Equal(model.InternalRemarks,    dto.InternalRemarks);
        Assert.Equal(model.PrintRemarks,       dto.PrintRemarks);
        Assert.Equal(model.Quantity,           dto.Quantity);
        Assert.Equal(model.Unit,               dto.Unit);
        Assert.Equal(model.SortOrder,          dto.SortOrder);
        Assert.Equal(model.IsIncluded,         dto.IsIncluded);
        Assert.Equal(model.IsOptional,         dto.IsOptional);
        Assert.Equal(model.IsLocallyModified,  dto.IsLocallyModified);
    }

    [Fact]
    public void TenderPositionMapper_FromDto_PreservesAllFields()
    {
        var original = MakeAssignedPosition("101", "451", "Heat exchanger");
        var dto      = TenderPositionMapper.ToDto(original);
        var restored = TenderPositionMapper.FromDto(dto);

        AssertEqual(original, restored);
    }

    [Fact]
    public void TenderPositionMapper_FromDto_NullStrings_MappedToEmpty()
    {
        var dto = new AssignedTenderPositionDto
        {
            AssignedId     = Guid.NewGuid(),
            PositionNumber = null,
            BkpCode        = null,
            Title          = null,
            TenderText     = null,
            Unit           = null,
            IsIncluded     = true
        };

        var model = TenderPositionMapper.FromDto(dto);

        Assert.Equal("", model.PositionNumber);
        Assert.Equal("", model.BkpCode);
        Assert.Equal("", model.Title);
        Assert.Equal("", model.TenderText);
        Assert.Equal(AssignedTenderPosition.DefaultUnit, model.Unit);
    }

    // ── JSON round-trip via ProjectSerializer ─────────────────────────────────

    [Fact]
    public void ProjectSerializer_TenderPositions_RoundTrip_PreservesAllFields()
    {
        var assignedId     = Guid.NewGuid();
        var sourceCatalogId = Guid.NewGuid();

        var project = new ProjectDto
        {
            Anlagen = new List<AnlageDto>
            {
                new()
                {
                    Name = "Anlage 1",
                    TenderPositions = new List<AssignedTenderPositionDto>
                    {
                        new()
                        {
                            AssignedId        = assignedId,
                            SourceCatalogId   = sourceCatalogId,
                            PositionNumber    = "POS-001",
                            BkpCode           = "451.1",
                            NpkChapterHint    = "NPK-003",
                            Title             = "Wärmerückgewinnung",
                            TenderText        = "Liefern und montieren einer Wärmerückgewinnungsanlage.",
                            InternalRemarks   = "Interne Notiz",
                            PrintRemarks      = "Drucknotiz",
                            Quantity          = 2.5,
                            Unit              = "St",
                            SortOrder         = 10,
                            IsIncluded        = true,
                            IsOptional        = false,
                            IsLocallyModified = true
                        }
                    }
                }
            }
        };

        var tempFile = Path.Combine(Path.GetTempPath(), $"test_tender_{Guid.NewGuid():N}.json");
        try
        {
            ProjectSerializer.Save(tempFile, project);
            var loaded = ProjectSerializer.Load(tempFile);

            Assert.Single(loaded.Anlagen);
            var positions = loaded.Anlagen[0].TenderPositions;
            Assert.NotNull(positions);
            Assert.Single(positions!);

            var p = positions[0];
            Assert.Equal(assignedId,        p.AssignedId);
            Assert.Equal(sourceCatalogId,   p.SourceCatalogId);
            Assert.Equal("POS-001",         p.PositionNumber);
            Assert.Equal("451.1",           p.BkpCode);
            Assert.Equal("NPK-003",         p.NpkChapterHint);
            Assert.Equal("Wärmerückgewinnung", p.Title);
            Assert.Equal("Liefern und montieren einer Wärmerückgewinnungsanlage.", p.TenderText);
            Assert.Equal("Interne Notiz",   p.InternalRemarks);
            Assert.Equal("Drucknotiz",      p.PrintRemarks);
            Assert.Equal(2.5,               p.Quantity);
            Assert.Equal("St",              p.Unit);
            Assert.Equal(10,                p.SortOrder);
            Assert.True(p.IsIncluded);
            Assert.False(p.IsOptional);
            Assert.True(p.IsLocallyModified);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    [Fact]
    public void ProjectSerializer_NullTenderPositions_RoundTrip_StaysNull()
    {
        // Old project file: TenderPositions is not set → must remain null after round-trip.
        var project = new ProjectDto
        {
            Anlagen = new List<AnlageDto>
            {
                new() { Name = "Anlage 1" /* TenderPositions intentionally not set */ }
            }
        };

        var tempFile = Path.Combine(Path.GetTempPath(), $"test_tender_null_{Guid.NewGuid():N}.json");
        try
        {
            ProjectSerializer.Save(tempFile, project);
            var loaded = ProjectSerializer.Load(tempFile);

            Assert.Single(loaded.Anlagen);
            Assert.Null(loaded.Anlagen[0].TenderPositions);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    [Fact]
    public void ProjectSerializer_EmptyTenderPositions_RoundTrip()
    {
        var project = new ProjectDto
        {
            Anlagen = new List<AnlageDto>
            {
                new()
                {
                    Name = "Anlage 1",
                    TenderPositions = new List<AssignedTenderPositionDto>()
                }
            }
        };

        var tempFile = Path.Combine(Path.GetTempPath(), $"test_tender_empty_{Guid.NewGuid():N}.json");
        try
        {
            ProjectSerializer.Save(tempFile, project);
            var loaded = ProjectSerializer.Load(tempFile);

            Assert.Single(loaded.Anlagen);
            var positions = loaded.Anlagen[0].TenderPositions;
            Assert.NotNull(positions);
            Assert.Empty(positions!);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    [Fact]
    public void ProjectSerializer_MultipleAnlagen_EachHasSeparateTenderPositions()
    {
        var id1 = Guid.NewGuid();
        var id2 = Guid.NewGuid();
        var id3 = Guid.NewGuid();

        var project = new ProjectDto
        {
            Anlagen = new List<AnlageDto>
            {
                new()
                {
                    Name = "Anlage 1",
                    TenderPositions = new List<AssignedTenderPositionDto>
                    {
                        new() { AssignedId = id1, Title = "Position A1", IsIncluded = true, Unit = "St" }
                    }
                },
                new()
                {
                    Name = "Anlage 2",
                    TenderPositions = new List<AssignedTenderPositionDto>
                    {
                        new() { AssignedId = id2, Title = "Position A2a", IsIncluded = true, Unit = "St" },
                        new() { AssignedId = id3, Title = "Position A2b", IsIncluded = false, Unit = "Psch" }
                    }
                }
            }
        };

        var tempFile = Path.Combine(Path.GetTempPath(), $"test_tender_multi_{Guid.NewGuid():N}.json");
        try
        {
            ProjectSerializer.Save(tempFile, project);
            var loaded = ProjectSerializer.Load(tempFile);

            Assert.Equal(2, loaded.Anlagen.Count);

            var t1 = loaded.Anlagen[0].TenderPositions;
            Assert.NotNull(t1);
            Assert.Single(t1!);
            Assert.Equal(id1, t1[0].AssignedId);
            Assert.Equal("Position A1", t1[0].Title);

            var t2 = loaded.Anlagen[1].TenderPositions;
            Assert.NotNull(t2);
            Assert.Equal(2, t2!.Count);
            Assert.Equal(id2, t2[0].AssignedId);
            Assert.Equal(id3, t2[1].AssignedId);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    /// <summary>
    /// Verifies that an old project JSON file that does not have the TenderPositions field
    /// loads successfully with TenderPositions == null (backward compatibility).
    /// </summary>
    [Fact]
    public void ProjectSerializer_LegacyFile_WithoutTenderPositions_LoadsSuccessfully()
    {
        // Craft minimal legacy JSON without TenderPositions field
        var legacyJson = """
            {
              "anlagen": [
                {
                  "anlageId": "11111111-1111-1111-1111-111111111111",
                  "name": "LegacyAnlage",
                  "gleichzeitigkeit": 1.0,
                  "assignedRoomIds": []
                }
              ]
            }
            """;

        var tempFile = Path.Combine(Path.GetTempPath(), $"test_tender_legacy_{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(tempFile, legacyJson);
            var loaded = ProjectSerializer.Load(tempFile);

            Assert.Single(loaded.Anlagen);
            Assert.Equal("LegacyAnlage", loaded.Anlagen[0].Name);
            // TenderPositions must be null — not an error, not an empty list from the serializer
            Assert.Null(loaded.Anlagen[0].TenderPositions);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    // ── helpers ───────────────────────────────────────────────────────────────

    private static AssignedTenderPosition MakeAssignedPosition(string posNumber, string bkp, string title)
        => new()
        {
            AssignedId        = Guid.NewGuid(),
            SourceCatalogId   = Guid.NewGuid(),
            PositionNumber    = posNumber,
            BkpCode           = bkp,
            NpkChapterHint    = "NPK-001",
            Title             = title,
            TenderText        = "Sample tender text.",
            InternalRemarks   = "Internal note.",
            PrintRemarks      = "Print remark.",
            Quantity          = 1.0,
            Unit              = "St",
            SortOrder         = 5,
            IsIncluded        = true,
            IsOptional        = false,
            IsLocallyModified = false
        };

    // ── TenderPositionMapper – catalog DTO null mapping ───────────────────────

    [Fact]
    public void TenderPositionMapper_CatalogDtoNullStrings_MappedToEmpty()
    {
        var dto = new TenderCatalogPositionDto
        {
            Id             = Guid.NewGuid(),
            PositionNumber = null,
            BkpCode        = null,
            Title          = null,
            TenderText     = null,
            Unit           = null
        };

        var model = TenderPositionMapper.FromDto(dto);

        Assert.Equal("", model.PositionNumber);
        Assert.Equal("", model.BkpCode);
        Assert.Equal("", model.Title);
        Assert.Equal("", model.TenderText);
        Assert.Equal("", model.Unit);
    }

    [Fact]
    public void TenderPositionMapper_CatalogDtoNullTags_MapsToEmptyList()
    {
        var dto = new TenderCatalogPositionDto
        {
            Id   = Guid.NewGuid(),
            Tags = null
        };

        var model = TenderPositionMapper.FromDto(dto);

        Assert.NotNull(model.Tags);
        Assert.Empty(model.Tags);
    }

    [Fact]
    public void TenderPositionMapper_CatalogDto_NullOptionalFields_StayNull()
    {
        var dto = new TenderCatalogPositionDto
        {
            Id              = Guid.NewGuid(),
            NpkChapterHint  = null,
            InternalRemarks = null,
            PrintRemarks    = null,
            DefaultQuantity = null
        };

        var model = TenderPositionMapper.FromDto(dto);

        Assert.Null(model.NpkChapterHint);
        Assert.Null(model.InternalRemarks);
        Assert.Null(model.PrintRemarks);
        Assert.Null(model.DefaultQuantity);
    }

    private static void AssertEqual(AssignedTenderPosition expected, AssignedTenderPosition actual)
    {
        Assert.Equal(expected.AssignedId,        actual.AssignedId);
        Assert.Equal(expected.SourceCatalogId,   actual.SourceCatalogId);
        Assert.Equal(expected.PositionNumber,    actual.PositionNumber);
        Assert.Equal(expected.BkpCode,           actual.BkpCode);
        Assert.Equal(expected.NpkChapterHint,    actual.NpkChapterHint);
        Assert.Equal(expected.Title,             actual.Title);
        Assert.Equal(expected.TenderText,        actual.TenderText);
        Assert.Equal(expected.InternalRemarks,   actual.InternalRemarks);
        Assert.Equal(expected.PrintRemarks,      actual.PrintRemarks);
        Assert.Equal(expected.Quantity,          actual.Quantity);
        Assert.Equal(expected.Unit,              actual.Unit);
        Assert.Equal(expected.SortOrder,         actual.SortOrder);
        Assert.Equal(expected.IsIncluded,        actual.IsIncluded);
        Assert.Equal(expected.IsOptional,        actual.IsOptional);
        Assert.Equal(expected.IsLocallyModified, actual.IsLocallyModified);
    }
}
