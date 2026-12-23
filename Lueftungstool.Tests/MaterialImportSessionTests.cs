using Lueftungstool.Wpf.Services.Import;
using Lueftungstool.Wpf.Services.Import.Models;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ClosedXML.Excel;
using Xunit;

namespace Lueftungstool.Tests;

public class MaterialImportSessionTests
{
    [Fact]
    public async Task ImportCadExcelAsync_CreatesValidSession()
    {
        // Arrange
        var testFilePath = Path.Combine(Path.GetTempPath(), $"test_material_{Guid.NewGuid()}.xlsx");
        CreateTestExcelFile(testFilePath);

        try
        {
            var service = new ImportSessionService();

            // Act
            var session = await service.ImportCadExcelAsync(testFilePath);

            // Assert
            Assert.NotNull(session);
            Assert.NotEqual(Guid.Empty, session.Id);
            Assert.Equal("CAD Excel", session.SourceType);
            Assert.Contains("test_material_", session.SourceFileName);
            Assert.NotEmpty(session.ColumnNames);
            Assert.NotEmpty(session.Rows);
            Assert.True(session.Status == ImportSessionStatus.Completed ||
                       session.Status == ImportSessionStatus.CompletedWithWarnings);
        }
        finally
        {
            // Cleanup
            if (File.Exists(testFilePath))
            {
                File.Delete(testFilePath);
            }
        }
    }

    [Fact]
    public async Task ImportCadExcelAsync_PreservesAllColumns()
    {
        // Arrange
        var testFilePath = Path.Combine(Path.GetTempPath(), $"test_material_{Guid.NewGuid()}.xlsx");
        CreateTestExcelFile(testFilePath);

        try
        {
            var service = new ImportSessionService();

            // Act
            var session = await service.ImportCadExcelAsync(testFilePath);

            // Assert
            Assert.Contains("Bezeichnung", session.ColumnNames);
            Assert.Contains("Menge", session.ColumnNames);
            Assert.Contains("Einheit", session.ColumnNames);
            Assert.Contains("Durchmesser", session.ColumnNames);
            Assert.Contains("Bemerkung", session.ColumnNames);
        }
        finally
        {
            if (File.Exists(testFilePath))
            {
                File.Delete(testFilePath);
            }
        }
    }

    [Fact]
    public async Task ImportCadExcelAsync_PreservesAllRowData()
    {
        // Arrange
        var testFilePath = Path.Combine(Path.GetTempPath(), $"test_material_{Guid.NewGuid()}.xlsx");
        CreateTestExcelFile(testFilePath);

        try
        {
            var service = new ImportSessionService();

            // Act
            var session = await service.ImportCadExcelAsync(testFilePath);

            // Assert
            Assert.Equal(3, session.Rows.Count); // 3 data rows

            var firstRow = session.Rows[0];
            Assert.Equal("Lüftungskanal", firstRow.ValuesByColumn["Bezeichnung"]);
            Assert.Equal("10.5", firstRow.ValuesByColumn["Menge"]);
            Assert.Equal("m", firstRow.ValuesByColumn["Einheit"]);
        }
        finally
        {
            if (File.Exists(testFilePath))
            {
                File.Delete(testFilePath);
            }
        }
    }

    [Fact]
    public async Task GetAllSessions_ReturnsStoredSessions()
    {
        // Arrange
        var service = new ImportSessionService();
        var testFilePath = Path.Combine(Path.GetTempPath(), $"test_material_{Guid.NewGuid()}.xlsx");
        CreateTestExcelFile(testFilePath);

        try
        {
            // Act
            var session = await service.ImportCadExcelAsync(testFilePath);
            var allSessions = service.GetAllSessions();

            // Assert
            Assert.Contains(session, allSessions);
        }
        finally
        {
            if (File.Exists(testFilePath))
            {
                File.Delete(testFilePath);
            }
        }
    }

    [Fact]
    public async Task RemoveSession_RemovesSessionFromMemory()
    {
        // Arrange
        var service = new ImportSessionService();
        var testFilePath = Path.Combine(Path.GetTempPath(), $"test_material_{Guid.NewGuid()}.xlsx");
        CreateTestExcelFile(testFilePath);

        try
        {
            var session = await service.ImportCadExcelAsync(testFilePath);

            // Act
            var removed = service.RemoveSession(session.Id);
            var retrievedSession = service.GetSession(session.Id);

            // Assert
            Assert.True(removed);
            Assert.Null(retrievedSession);
        }
        finally
        {
            if (File.Exists(testFilePath))
            {
                File.Delete(testFilePath);
            }
        }
    }

    [Fact]
    public async Task ImportNonExistentFile_ReturnsFailedSession()
    {
        // Arrange
        var service = new ImportSessionService();
        var nonExistentPath = Path.Combine(Path.GetTempPath(), $"nonexistent_{Guid.NewGuid()}.xlsx");

        // Act
        var session = await service.ImportCadExcelAsync(nonExistentPath);

        // Assert
        Assert.Equal(ImportSessionStatus.Failed, session.Status);
        Assert.True(session.HasErrors);
        Assert.NotEmpty(session.ValidationMessages);
    }

    [Fact]
    public void MaterialImportRow_DetectsErrorsAndWarnings()
    {
        // Arrange
        var errorMessage = new ImportValidationMessage
        {
            Severity = ImportMessageSeverity.Error,
            Message = "Test error"
        };

        var warningMessage = new ImportValidationMessage
        {
            Severity = ImportMessageSeverity.Warning,
            Message = "Test warning"
        };

        var rowWithError = new MaterialImportRow
        {
            RowNumber = 1,
            ValuesByColumn = new Dictionary<string, string> { ["Test"] = "Value" },
            ValidationMessages = new[] { errorMessage }
        };

        var rowWithWarning = new MaterialImportRow
        {
            RowNumber = 2,
            ValuesByColumn = new Dictionary<string, string> { ["Test"] = "Value" },
            ValidationMessages = new[] { warningMessage }
        };

        // Assert
        Assert.True(rowWithError.HasErrors);
        Assert.False(rowWithError.HasWarnings);
        Assert.False(rowWithWarning.HasErrors);
        Assert.True(rowWithWarning.HasWarnings);
    }

    private void CreateTestExcelFile(string filePath)
    {
        using var workbook = new XLWorkbook();
        var worksheet = workbook.AddWorksheet("Material");

        // Header row
        worksheet.Cell(1, 1).Value = "Bezeichnung";
        worksheet.Cell(1, 2).Value = "Menge";
        worksheet.Cell(1, 3).Value = "Einheit";
        worksheet.Cell(1, 4).Value = "Durchmesser";
        worksheet.Cell(1, 5).Value = "Bemerkung";

        // Data rows
        worksheet.Cell(2, 1).Value = "Lüftungskanal";
        worksheet.Cell(2, 2).Value = 10.5;
        worksheet.Cell(2, 3).Value = "m";
        worksheet.Cell(2, 4).Value = "Ø 250 mm";
        worksheet.Cell(2, 5).Value = "Zuluft";

        worksheet.Cell(3, 1).Value = "Bogen 90°";
        worksheet.Cell(3, 2).Value = 4;
        worksheet.Cell(3, 3).Value = "Stk.";
        worksheet.Cell(3, 4).Value = "Ø 250 mm";
        worksheet.Cell(3, 5).Value = "";

        worksheet.Cell(4, 1).Value = "T-Stück";
        worksheet.Cell(4, 2).Value = 2;
        worksheet.Cell(4, 3).Value = "Stk.";
        worksheet.Cell(4, 4).Value = "Ø 250/200 mm";
        worksheet.Cell(4, 5).Value = "Abzweig";

        workbook.SaveAs(filePath);
    }
}
