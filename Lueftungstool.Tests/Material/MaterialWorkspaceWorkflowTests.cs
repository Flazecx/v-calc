using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Persistence;
using Lueftungstool.Wpf.Services.Import;
using Lueftungstool.Wpf.ViewModels;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ClosedXML.Excel;
using Xunit;

namespace Lueftungstool.Tests.Material;

/// <summary>
/// End-to-end tests for the CAD import workflow from file selection to persistence.
/// Validates Issue #7 requirements: complete Anlage-scoped import → normalize → review → persist workflow.
/// </summary>
public class MaterialWorkspaceWorkflowTests
{
    [Fact]
    public async Task CompleteImportWorkflow_CreatesAndNormalizesPositions()
    {
        // Arrange
        var testFilePath = CreateTestCadExcelFile();
        var anlageVm = CreateTestAnlage("Test-Anlage-01");
        var anlageContent = CreateTestAnlageContent(anlageVm);
        var workspace = new MaterialWorkspaceViewModel(anlageContent);

        try
        {
            // Act - Simulate the import workflow (without UI dialogs)
            var importService = new ImportSessionService();
            var session = await importService.ImportCadExcelAsync(testFilePath, anlageContent.AnlageId);
            var normalizedPositions = importService.NormalizeSession(session.Id);

            foreach (var position in normalizedPositions)
            {
                anlageContent.ImportedMaterialPositions.Add(position);
            }

            // Assert - Verify positions were created and added
            Assert.NotEmpty(anlageContent.ImportedMaterialPositions);
            Assert.Equal(5, anlageContent.ImportedMaterialPositions.Count); // 5 CAD components

            // Verify all positions start as PendingReview (safety guarantee)
            Assert.All(anlageContent.ImportedMaterialPositions,
                p => Assert.Equal(MaterialReviewDecision.PendingReview, p.ReviewDecision));

            // Verify Anlage scoping – positions carry the stable AnlageId (not the display Name)
            Assert.All(anlageContent.ImportedMaterialPositions,
                p => Assert.Equal(anlageContent.AnlageId, p.Position.AnlageId));

            // Verify source type
            Assert.All(anlageContent.ImportedMaterialPositions,
                p => Assert.Equal(MaterialSourceType.ImportedFromCad, p.Position.SourceType));

            // Verify source traceability
            Assert.All(anlageContent.ImportedMaterialPositions,
                p => Assert.Equal(session.Id, p.ImportSessionId));

            Assert.All(anlageContent.ImportedMaterialPositions,
                p => Assert.True(p.SourceRowNumber > 0)); // Valid row number

            // Verify workspace counts update
            Assert.Equal(5, workspace.ImportedPositionsCount);
            Assert.Equal(5, workspace.PendingReviewCount);
            Assert.Equal(0, workspace.AcceptedImportCount);
            Assert.Equal(0, workspace.RejectedImportCount);
        }
        finally
        {
            CleanupTestFile(testFilePath);
        }
    }

    [Fact]
    public async Task ReviewWorkflow_AcceptRejectUpdatesState()
    {
        // Arrange
        var testFilePath = CreateTestCadExcelFile();
        var anlageVm = CreateTestAnlage("Test-Anlage-02");
        var anlageContent = CreateTestAnlageContent(anlageVm);
        var workspace = new MaterialWorkspaceViewModel(anlageContent);

        try
        {
            // Import positions
            var importService = new ImportSessionService();
            var session = await importService.ImportCadExcelAsync(testFilePath, anlageContent.AnlageId);
            var normalizedPositions = importService.NormalizeSession(session.Id);

            foreach (var position in normalizedPositions)
            {
                anlageContent.ImportedMaterialPositions.Add(position);
            }

            // Act - Simulate review decisions
            var positions = anlageContent.ImportedMaterialPositions.ToList();

            // Accept first 3 positions
            for (int i = 0; i < 3; i++)
            {
                var updated = positions[i] with
                {
                    ReviewDecision = MaterialReviewDecision.Accepted,
                    ReviewedAt = DateTime.UtcNow,
                    ReviewNotes = "Approved for project"
                };
                anlageContent.ImportedMaterialPositions[i] = updated;
            }

            // Reject 1 position
            var rejected = positions[3] with
            {
                ReviewDecision = MaterialReviewDecision.Rejected,
                ReviewedAt = DateTime.UtcNow,
                ReviewNotes = "Duplicate entry"
            };
            anlageContent.ImportedMaterialPositions[3] = rejected;

            // Leave 1 position as PendingReview (positions[4])

            // Assert
            Assert.Equal(3, workspace.AcceptedImportCount);
            Assert.Equal(1, workspace.RejectedImportCount);
            Assert.Equal(1, workspace.PendingReviewCount);
            Assert.Equal(3, workspace.AuthoritativeTotalCount); // Only accepted count

            // Verify authoritative list contains only accepted positions
            var authList = workspace.AuthoritativeMaterialList.ToList();
            Assert.Equal(3, authList.Count);
            Assert.All(authList, p => Assert.Equal(MaterialSourceType.ImportedFromCad, p.SourceType));

            // Verify review metadata
            var acceptedPos = anlageContent.ImportedMaterialPositions.First(p => p.ReviewDecision == MaterialReviewDecision.Accepted);
            Assert.NotNull(acceptedPos.ReviewedAt);
            Assert.Equal("Approved for project", acceptedPos.ReviewNotes);

            var rejectedPos = anlageContent.ImportedMaterialPositions.First(p => p.ReviewDecision == MaterialReviewDecision.Rejected);
            Assert.NotNull(rejectedPos.ReviewedAt);
            Assert.Equal("Duplicate entry", rejectedPos.ReviewNotes);
        }
        finally
        {
            CleanupTestFile(testFilePath);
        }
    }

    [Fact]
    public async Task PersistenceWorkflow_SaveAndLoadPreservesReviewState()
    {
        // Arrange
        var testFilePath = CreateTestCadExcelFile();
        var anlageVm = CreateTestAnlage("Test-Anlage-03");
        var anlageContent = CreateTestAnlageContent(anlageVm);

        try
        {
            // Import and review positions
            var importService = new ImportSessionService();
            var session = await importService.ImportCadExcelAsync(testFilePath, anlageContent.AnlageId);
            var normalizedPositions = importService.NormalizeSession(session.Id);

            foreach (var position in normalizedPositions)
            {
                anlageContent.ImportedMaterialPositions.Add(position);
            }

            // Accept 2 positions
            for (int i = 0; i < 2; i++)
            {
                var updated = anlageContent.ImportedMaterialPositions[i] with
                {
                    ReviewDecision = MaterialReviewDecision.Accepted,
                    ReviewedAt = DateTime.UtcNow,
                    ReviewNotes = $"Review note {i}"
                };
                anlageContent.ImportedMaterialPositions[i] = updated;
            }

            // Act - Serialize to DTO
            var dtos = anlageContent.ImportedMaterialPositionsToDto();

            // Create new AnlageContent and restore
            var newAnlageVm = CreateTestAnlage("Test-Anlage-03");
            var newAnlageContent = CreateTestAnlageContent(newAnlageVm);
            newAnlageContent.RestoreImportedMaterialPositions(dtos);

            // Assert - Verify restoration
            Assert.Equal(5, newAnlageContent.ImportedMaterialPositions.Count);

            // Verify accepted positions
            var acceptedPositions = newAnlageContent.ImportedMaterialPositions
                .Where(p => p.ReviewDecision == MaterialReviewDecision.Accepted)
                .ToList();
            Assert.Equal(2, acceptedPositions.Count);

            // Verify review metadata survived serialization
            Assert.All(acceptedPositions, p =>
            {
                Assert.NotNull(p.ReviewedAt);
                Assert.Contains("Review note", p.ReviewNotes);
            });

            // Verify pending positions
            var pendingPositions = newAnlageContent.ImportedMaterialPositions
                .Where(p => p.ReviewDecision == MaterialReviewDecision.PendingReview)
                .ToList();
            Assert.Equal(3, pendingPositions.Count);

            // Verify source traceability survived
            Assert.All(newAnlageContent.ImportedMaterialPositions, p =>
            {
                Assert.NotEqual(Guid.Empty, p.ImportSessionId);
                Assert.True(p.SourceRowNumber > 0);
                Assert.NotEqual(CadRowCategory.Unknown, p.CadCategory);
            });

            // Verify position data survived
            Assert.All(newAnlageContent.ImportedMaterialPositions, p =>
            {
                Assert.NotNull(p.Position.Designation);
                Assert.NotNull(p.Position.Category);
                Assert.True(p.Position.Quantity > 0);
                Assert.NotNull(p.Position.Unit);
            });
        }
        finally
        {
            CleanupTestFile(testFilePath);
        }
    }

    [Fact]
    public async Task AnlageScoping_MultipleAnlagenRemainSeparate()
    {
        // Arrange
        var testFilePath1 = CreateTestCadExcelFile();
        var testFilePath2 = CreateTestCadExcelFile();

        var anlage1Vm = CreateTestAnlage("Anlage-01");
        var anlage1Content = CreateTestAnlageContent(anlage1Vm);

        var anlage2Vm = CreateTestAnlage("Anlage-02");
        var anlage2Content = CreateTestAnlageContent(anlage2Vm);

        try
        {
            // Act - Import into Anlage 1
            var importService = new ImportSessionService();
            var session1 = await importService.ImportCadExcelAsync(testFilePath1, anlage1Content.AnlageId);
            var positions1 = importService.NormalizeSession(session1.Id);

            foreach (var position in positions1)
            {
                anlage1Content.ImportedMaterialPositions.Add(position);
            }

            // Import into Anlage 2
            var session2 = await importService.ImportCadExcelAsync(testFilePath2, anlage2Content.AnlageId);
            var positions2 = importService.NormalizeSession(session2.Id);

            foreach (var position in positions2)
            {
                anlage2Content.ImportedMaterialPositions.Add(position);
            }

            // Assert - Verify separation
            Assert.Equal(5, anlage1Content.ImportedMaterialPositions.Count);
            Assert.Equal(5, anlage2Content.ImportedMaterialPositions.Count);

            // Verify Anlage 1 positions have correct AnlageId (stable, not display name)
            Assert.All(anlage1Content.ImportedMaterialPositions,
                p => Assert.Equal(anlage1Content.AnlageId, p.Position.AnlageId));

            // Verify Anlage 2 positions have correct AnlageId
            Assert.All(anlage2Content.ImportedMaterialPositions,
                p => Assert.Equal(anlage2Content.AnlageId, p.Position.AnlageId));

            // Verify different session IDs (different imports)
            var anlage1SessionIds = anlage1Content.ImportedMaterialPositions
                .Select(p => p.ImportSessionId).Distinct().ToList();
            var anlage2SessionIds = anlage2Content.ImportedMaterialPositions
                .Select(p => p.ImportSessionId).Distinct().ToList();

            Assert.Single(anlage1SessionIds);
            Assert.Single(anlage2SessionIds);
            Assert.NotEqual(anlage1SessionIds[0], anlage2SessionIds[0]);

            // Verify no cross-contamination
            Assert.Empty(anlage1Content.ImportedMaterialPositions.Where(p => p.Position.AnlageId == anlage2Content.AnlageId));
            Assert.Empty(anlage2Content.ImportedMaterialPositions.Where(p => p.Position.AnlageId == anlage1Content.AnlageId));
        }
        finally
        {
            CleanupTestFile(testFilePath1);
            CleanupTestFile(testFilePath2);
        }
    }

    [Fact]
    public async Task AuthoritativeList_OnlyIncludesAcceptedAndManualPositions()
    {
        // Arrange
        var testFilePath = CreateTestCadExcelFile();
        var anlageVm = CreateTestAnlage("Test-Anlage-04");
        var anlageContent = CreateTestAnlageContent(anlageVm);
        var workspace = new MaterialWorkspaceViewModel(anlageContent);

        try
        {
            // Import CAD positions
            var importService = new ImportSessionService();
            var session = await importService.ImportCadExcelAsync(testFilePath, anlageContent.AnlageId);
            var normalizedPositions = importService.NormalizeSession(session.Id);

            foreach (var position in normalizedPositions)
            {
                anlageContent.ImportedMaterialPositions.Add(position);
            }

            // Accept 2 CAD positions
            for (int i = 0; i < 2; i++)
            {
                var updated = anlageContent.ImportedMaterialPositions[i] with
                {
                    ReviewDecision = MaterialReviewDecision.Accepted
                };
                anlageContent.ImportedMaterialPositions[i] = updated;
            }

            // Reject 1 CAD position
            var rejected = anlageContent.ImportedMaterialPositions[2] with
            {
                ReviewDecision = MaterialReviewDecision.Rejected
            };
            anlageContent.ImportedMaterialPositions[2] = rejected;

            // Leave 2 as Pending (positions[3] and [4])

            // Add 3 manual positions
            anlageContent.ManualMaterialPositions.Add(new MaterialPosition
            {
                Id = Guid.NewGuid(),
                SourceType = MaterialSourceType.Manual,
                Category = "Schalldämpfer",
                Designation = "Manual Silencer 1",
                Quantity = 1,
                Unit = "Stk.",
                AnlageId = anlageContent.AnlageId
            });

            anlageContent.ManualMaterialPositions.Add(new MaterialPosition
            {
                Id = Guid.NewGuid(),
                SourceType = MaterialSourceType.Manual,
                Category = "Klappe",
                Designation = "Manual Damper 1",
                Quantity = 2,
                Unit = "Stk.",
                AnlageId = anlageContent.AnlageId
            });

            anlageContent.ManualMaterialPositions.Add(new MaterialPosition
            {
                Id = Guid.NewGuid(),
                SourceType = MaterialSourceType.Manual,
                Category = "Sonstiges",
                Designation = "Manual Other 1",
                Quantity = 1,
                Unit = "Stk.",
                AnlageId = anlageContent.AnlageId
            });

            // Assert
            Assert.Equal(2, workspace.AcceptedImportCount);
            Assert.Equal(1, workspace.RejectedImportCount);
            Assert.Equal(2, workspace.PendingReviewCount);
            Assert.Equal(3, workspace.ManualPositionsCount);

            // Authoritative total = 2 accepted + 3 manual = 5
            Assert.Equal(5, workspace.AuthoritativeTotalCount);

            // Verify authoritative list composition
            var authList = workspace.AuthoritativeMaterialList.ToList();
            Assert.Equal(5, authList.Count);

            var cadPositions = authList.Where(p => p.SourceType == MaterialSourceType.ImportedFromCad).ToList();
            var manualPositions = authList.Where(p => p.SourceType == MaterialSourceType.Manual).ToList();

            Assert.Equal(2, cadPositions.Count); // Only accepted
            Assert.Equal(3, manualPositions.Count); // All manual

            // Verify rejected and pending are NOT in authoritative list
            var rejectedDesignations = anlageContent.ImportedMaterialPositions
                .Where(p => p.ReviewDecision == MaterialReviewDecision.Rejected)
                .Select(p => p.Position.Designation)
                .ToList();

            var pendingDesignations = anlageContent.ImportedMaterialPositions
                .Where(p => p.ReviewDecision == MaterialReviewDecision.PendingReview)
                .Select(p => p.Position.Designation)
                .ToList();

            Assert.DoesNotContain(authList, p => rejectedDesignations.Contains(p.Designation));
            Assert.DoesNotContain(authList, p => pendingDesignations.Contains(p.Designation));
        }
        finally
        {
            CleanupTestFile(testFilePath);
        }
    }

    #region Test Helpers

    private string CreateTestCadExcelFile()
    {
        var filePath = Path.Combine(Path.GetTempPath(), $"test_cad_material_{Guid.NewGuid()}.xlsx");

        using var workbook = new XLWorkbook();
        var worksheet = workbook.AddWorksheet("CAD Export");

        // Header row
        worksheet.Cell(1, 1).Value = "Bezeichnung";
        worksheet.Cell(1, 2).Value = "Menge";
        worksheet.Cell(1, 3).Value = "Einheit";
        worksheet.Cell(1, 4).Value = "Durchmesser";
        worksheet.Cell(1, 5).Value = "Bemerkung";
        worksheet.Cell(1, 6).Value = "Hersteller";

        // Data rows - Duct
        worksheet.Cell(2, 1).Value = "Lüftungskanal rund";
        worksheet.Cell(2, 2).Value = 15.5;
        worksheet.Cell(2, 3).Value = "m";
        worksheet.Cell(2, 4).Value = "Ø 250 mm";
        worksheet.Cell(2, 5).Value = "Zuluft";
        worksheet.Cell(2, 6).Value = "Hersteller C";

        // Data rows - Fitting
        worksheet.Cell(3, 1).Value = "Bogen 90°";
        worksheet.Cell(3, 2).Value = 4;
        worksheet.Cell(3, 3).Value = "Stk.";
        worksheet.Cell(3, 4).Value = "Ø 250 mm";
        worksheet.Cell(3, 5).Value = "";
        worksheet.Cell(3, 6).Value = "Hersteller C";

        // Data rows - Damper
        worksheet.Cell(4, 1).Value = "Brandschutzklappe";
        worksheet.Cell(4, 2).Value = 2;
        worksheet.Cell(4, 3).Value = "Stk.";
        worksheet.Cell(4, 4).Value = "Ø 250 mm";
        worksheet.Cell(4, 5).Value = "90 min";
        worksheet.Cell(4, 6).Value = "Hersteller A";

        // Data rows - Silencer
        worksheet.Cell(5, 1).Value = "Schalldämpfer";
        worksheet.Cell(5, 2).Value = 1;
        worksheet.Cell(5, 3).Value = "Stk.";
        worksheet.Cell(5, 4).Value = "Ø 250 mm";
        worksheet.Cell(5, 5).Value = "L=1200mm";
        worksheet.Cell(5, 6).Value = "Hersteller D";

        // Data rows - Grille
        worksheet.Cell(6, 1).Value = "Wetterschutzgitter";
        worksheet.Cell(6, 2).Value = 1;
        worksheet.Cell(6, 3).Value = "Stk.";
        worksheet.Cell(6, 4).Value = "500x500 mm";
        worksheet.Cell(6, 5).Value = "Außenluft";
        worksheet.Cell(6, 6).Value = "Hersteller A";

        workbook.SaveAs(filePath);
        return filePath;
    }

    private void CleanupTestFile(string filePath)
    {
        if (File.Exists(filePath))
        {
            File.Delete(filePath);
        }
    }

    private AnlageViewModel CreateTestAnlage(string name)
    {
        return new AnlageViewModel
        {
            Name = name
        };
    }

    private AnlageContentVm CreateTestAnlageContent(AnlageViewModel anlage)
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

    #endregion
}
