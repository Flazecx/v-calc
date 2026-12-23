using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Persistence;
using Lueftungstool.Wpf.Services.Import;
using Lueftungstool.Wpf.ViewModels;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ClosedXML.Excel;
using Xunit;

namespace Lueftungstool.Tests;

/// <summary>
/// Tests for the stable AnlageId feature (Issue: stop using Anlage.Name as technical identity).
/// Validates that:
/// - Each AnlageViewModel has a unique, stable AnlageId
/// - AnlageId is separate from the editable display Name
/// - Renaming an Anlage does not change its AnlageId
/// - AnlageId survives round-trip serialisation
/// - Old projects without AnlageId receive a generated one on load
/// - Material/import positions are scoped by AnlageId, not Name
/// - Session restore matches by AnlageId first, then Name (backward compat)
/// </summary>
public class AnlageIdentityTests
{
    // ── Basic identity properties ─────────────────────────────────────────────

    [Fact]
    public void AnlageViewModel_HasNonEmptyAnlageId_OnConstruction()
    {
        var vm = new AnlageViewModel { Name = "Test" };
        Assert.False(string.IsNullOrEmpty(vm.AnlageId));
    }

    [Fact]
    public void TwoAnlageViewModels_HaveDifferentAnlageIds()
    {
        var vm1 = new AnlageViewModel { Name = "Anlage 1" };
        var vm2 = new AnlageViewModel { Name = "Anlage 2" };
        Assert.NotEqual(vm1.AnlageId, vm2.AnlageId);
    }

    [Fact]
    public void AnlageId_IsGuidFormat()
    {
        var vm = new AnlageViewModel();
        Assert.True(Guid.TryParse(vm.AnlageId, out _),
            $"AnlageId '{vm.AnlageId}' is not a valid GUID.");
    }

    // ── Rename does not affect identity ───────────────────────────────────────

    [Fact]
    public void RenamingAnlage_DoesNotChangeAnlageId()
    {
        var vm = new AnlageViewModel { Name = "Ursprünglicher Name" };
        var originalId = vm.AnlageId;

        vm.Name = "Neuer Name";

        Assert.Equal(originalId, vm.AnlageId);
    }

    [Fact]
    public void AnlageContentVm_AnlageId_MirrorsUnderlyingAnlage()
    {
        var anlage = new AnlageViewModel { Name = "Test" };
        var content = CreateTestAnlageContent(anlage);
        Assert.Equal(anlage.AnlageId, content.AnlageId);
    }

    [Fact]
    public void AnlageContentVm_AnlageId_RemainsStableAfterRename()
    {
        var anlage = new AnlageViewModel { Name = "Name A" };
        var content = CreateTestAnlageContent(anlage);
        var idBefore = content.AnlageId;

        anlage.Name = "Name B";

        Assert.Equal(idBefore, content.AnlageId);
        Assert.Equal("Name B", content.Title); // Title should reflect new name
    }

    // ── Persistence round-trip ────────────────────────────────────────────────

    [Fact]
    public void AnlageDto_ContainsAnlageId_AfterToAnlagenDtos()
    {
        var rooms = new RoomsViewModel();
        var sizing = new SystemSizingViewModel(rooms);
        // Default state already has one Anlage
        var anlage = sizing.Anlagen[0];
        var originalId = anlage.AnlageId;

        var dtos = sizing.ToAnlagenDtos();

        Assert.Single(dtos);
        Assert.Equal(originalId, dtos[0].AnlageId);
    }

    [Fact]
    public void SystemSizingViewModel_ApplyAnlagenDtos_RestoresAnlageId()
    {
        var rooms = new RoomsViewModel();
        var sizing = new SystemSizingViewModel(rooms);
        var knownId = Guid.NewGuid().ToString("D");
        var dtos = new List<AnlageDto>
        {
            new AnlageDto
            {
                AnlageId = knownId,
                Name = "Anlage X",
                Gleichzeitigkeit = 1.0,
                AssignedRoomIds = new List<string>()
            }
        };

        sizing.ApplyAnlagenDtos(dtos);

        Assert.Single(sizing.Anlagen);
        Assert.Equal(knownId, sizing.Anlagen[0].AnlageId);
        Assert.Equal("Anlage X", sizing.Anlagen[0].Name);
    }

    [Fact]
    public void SystemSizingViewModel_ApplyAnlagenDtos_GeneratesAnlageId_ForLegacyDto()
    {
        // Old project files have AnlageId = null
        var rooms = new RoomsViewModel();
        var sizing = new SystemSizingViewModel(rooms);
        var dtos = new List<AnlageDto>
        {
            new AnlageDto
            {
                AnlageId = null, // legacy – no id persisted
                Name = "Legacy Anlage",
                Gleichzeitigkeit = 1.0,
                AssignedRoomIds = new List<string>()
            }
        };

        sizing.ApplyAnlagenDtos(dtos);

        Assert.Single(sizing.Anlagen);
        Assert.False(string.IsNullOrEmpty(sizing.Anlagen[0].AnlageId),
            "A new AnlageId must be generated for legacy projects that lack one.");
        Assert.True(Guid.TryParse(sizing.Anlagen[0].AnlageId, out _));
    }

    [Fact]
    public void ProjectSerializer_RoundTrip_PreservesAnlageId()
    {
        var knownId = Guid.NewGuid().ToString("D");
        var project = new ProjectDto
        {
            Anlagen = new List<AnlageDto>
            {
                new AnlageDto
                {
                    AnlageId = knownId,
                    Name = "Anlage Persist Test",
                    Gleichzeitigkeit = 1.0,
                    AssignedRoomIds = new List<string>()
                }
            }
        };

        var tempFile = Path.Combine(Path.GetTempPath(), $"test_anlage_id_{Guid.NewGuid():N}.json");
        try
        {
            ProjectSerializer.Save(tempFile, project);
            var loaded = ProjectSerializer.Load(tempFile);

            Assert.Single(loaded.Anlagen);
            Assert.Equal(knownId, loaded.Anlagen[0].AnlageId);
            Assert.Equal("Anlage Persist Test", loaded.Anlagen[0].Name);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    [Fact]
    public void ProjectSerializer_LoadsLegacyFile_WithNullAnlageId()
    {
        // Simulate a legacy project file without AnlageId
        var json = """
            {
              "fileType": "Project",
              "version": 1,
              "anlagen": [
                {
                  "name": "Alte Anlage",
                  "gleichzeitigkeit": 1.0,
                  "schema": { "wrgEnabled": false, "devices": [] }
                }
              ]
            }
            """;

        var tempFile = Path.Combine(Path.GetTempPath(), $"test_legacy_{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(tempFile, json);
            var loaded = ProjectSerializer.Load(tempFile);

            Assert.Single(loaded.Anlagen);
            Assert.Null(loaded.Anlagen[0].AnlageId); // null in JSON → null in DTO
            Assert.Equal("Alte Anlage", loaded.Anlagen[0].Name);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    // ── Import scoping uses AnlageId ─────────────────────────────────────────

    [Fact]
    public async Task ImportedPositions_ScopedByAnlageId_NotByName()
    {
        var testFilePath = CreateTestCadExcelFile();
        var anlage = new AnlageViewModel { Name = "Vor Umbenennung" };
        var content = CreateTestAnlageContent(anlage);
        var stableId = content.AnlageId;

        try
        {
            var importService = new ImportSessionService();
            var session = await importService.ImportCadExcelAsync(testFilePath, content.AnlageId);
            var positions = importService.NormalizeSession(session.Id);

            foreach (var p in positions)
                content.ImportedMaterialPositions.Add(p);

            // Rename the Anlage
            anlage.Name = "Nach Umbenennung";

            // The positions should still carry the stable AnlageId (not the old or new name)
            Assert.All(content.ImportedMaterialPositions,
                p => Assert.Equal(stableId, p.Position.AnlageId));

            // AnlageId must not equal the old or new display name
            Assert.All(content.ImportedMaterialPositions,
                p => Assert.NotEqual("Vor Umbenennung", p.Position.AnlageId));
            Assert.All(content.ImportedMaterialPositions,
                p => Assert.NotEqual("Nach Umbenennung", p.Position.AnlageId));
        }
        finally
        {
            CleanupTestFile(testFilePath);
        }
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static AnlageContentVm CreateTestAnlageContent(AnlageViewModel anlage)
    {
        var rooms = new RoomsViewModel();
        var systemSizing = new SystemSizingViewModel(rooms);
        var temperaturen = new TemperaturenViewModel();
        var functionalDescription = new FunctionalDescriptionViewModel();
        var maintenanceDocument = new MaintenanceDocumentViewModel();
        var inbetriebnahme = new InbetriebnahmeViewModel();

        return new AnlageContentVm(
            anlage,
            systemSizing,
            temperaturen,
            functionalDescription,
            maintenanceDocument,
            inbetriebnahme);
    }

    private static string CreateTestCadExcelFile()
    {
        var filePath = Path.Combine(Path.GetTempPath(), $"test_id_{Guid.NewGuid()}.xlsx");

        using var workbook = new XLWorkbook();
        var worksheet = workbook.AddWorksheet("CAD Export");
        worksheet.Cell(1, 1).Value = "Bezeichnung";
        worksheet.Cell(1, 2).Value = "Menge";
        worksheet.Cell(1, 3).Value = "Einheit";
        worksheet.Cell(2, 1).Value = "Lüftungskanal rund";
        worksheet.Cell(2, 2).Value = 5.0;
        worksheet.Cell(2, 3).Value = "m";
        workbook.SaveAs(filePath);
        return filePath;
    }

    private static void CleanupTestFile(string filePath)
    {
        if (File.Exists(filePath))
            File.Delete(filePath);
    }
}
