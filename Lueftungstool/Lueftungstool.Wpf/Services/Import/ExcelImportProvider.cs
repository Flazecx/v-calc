using ClosedXML.Excel;
using Lueftungstool.Wpf.Services.Import.Models;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace Lueftungstool.Wpf.Services.Import;

/// <summary>
/// Excel import provider using ClosedXML.
/// Reads Excel files and produces raw material import sessions with full row preservation.
/// </summary>
public class ExcelImportProvider : IExcelImportProvider
{
    /// <inheritdoc/>
    public Task<MaterialImportSession> ImportFromExcelAsync(string filePath, string sourceType, string? anlageId = null)
    {
        // Perform import synchronously (ClosedXML is not async)
        var result = ImportFromExcel(filePath, sourceType, anlageId);
        return Task.FromResult(result);
    }

    private MaterialImportSession ImportFromExcel(string filePath, string sourceType, string? anlageId)
    {
        var validationMessages = new List<ImportValidationMessage>();
        var fileName = Path.GetFileName(filePath);

        try
        {
            if (!File.Exists(filePath))
            {
                return CreateFailedSession(fileName, sourceType, anlageId,
                    $"File not found: {filePath}");
            }

            using var workbook = new XLWorkbook(filePath);
            var worksheet = workbook.Worksheets.FirstOrDefault();

            if (worksheet == null)
            {
                return CreateFailedSession(fileName, sourceType, anlageId,
                    "Excel file contains no worksheets");
            }

            var worksheetName = worksheet.Name;

            // Find the first non-empty row (header row)
            var firstRow = worksheet.FirstRowUsed();
            if (firstRow == null)
            {
                return CreateFailedSession(fileName, sourceType, anlageId,
                    "Worksheet is empty", worksheetName);
            }

            // Extract column names from header row
            var columnNames = ExtractColumnNames(firstRow, validationMessages);

            if (columnNames.Count == 0)
            {
                return CreateFailedSession(fileName, sourceType, anlageId,
                    "No valid column headers found in first row", worksheetName);
            }

            // Extract data rows
            var dataRows = ExtractDataRows(worksheet, firstRow, columnNames, validationMessages);

            // Determine overall status
            var status = DetermineStatus(dataRows, validationMessages);

            return new MaterialImportSession
            {
                SourceFileName = fileName,
                SourceType = sourceType,
                WorksheetName = worksheetName,
                ColumnNames = columnNames,
                Rows = dataRows,
                ValidationMessages = validationMessages,
                Status = status,
                AnlageId = anlageId
            };
        }
        catch (Exception ex)
        {
            return CreateFailedSession(fileName, sourceType, anlageId,
                $"Error reading Excel file: {ex.Message}");
        }
    }

    private List<string> ExtractColumnNames(IXLRow headerRow, List<ImportValidationMessage> messages)
    {
        var columnNames = new List<string>();
        var usedCells = headerRow.CellsUsed();

        foreach (var cell in usedCells)
        {
            var cellValue = cell.GetString().Trim();

            if (string.IsNullOrWhiteSpace(cellValue))
            {
                // Skip empty header cells but log warning
                messages.Add(new ImportValidationMessage
                {
                    Severity = ImportMessageSeverity.Warning,
                    Message = $"Empty column header at position {cell.Address.ColumnNumber}",
                    Source = "header detection"
                });
                continue;
            }

            // Handle duplicate column names
            var originalName = cellValue;
            var counter = 1;
            while (columnNames.Contains(cellValue))
            {
                cellValue = $"{originalName}_{counter}";
                counter++;
            }

            if (cellValue != originalName)
            {
                messages.Add(new ImportValidationMessage
                {
                    Severity = ImportMessageSeverity.Warning,
                    Message = $"Duplicate column name '{originalName}' renamed to '{cellValue}'",
                    Source = "header detection"
                });
            }

            columnNames.Add(cellValue);
        }

        return columnNames;
    }

    private List<MaterialImportRow> ExtractDataRows(
        IXLWorksheet worksheet,
        IXLRow headerRow,
        List<string> columnNames,
        List<ImportValidationMessage> messages)
    {
        var rows = new List<MaterialImportRow>();
        var headerRowNumber = headerRow.RowNumber();
        var lastRow = worksheet.LastRowUsed();

        if (lastRow == null || lastRow.RowNumber() <= headerRowNumber)
        {
            messages.Add(new ImportValidationMessage
            {
                Severity = ImportMessageSeverity.Warning,
                Message = "No data rows found after header row",
                Source = "data extraction"
            });
            return rows;
        }

        // Get the column range from the header
        var firstColumn = headerRow.FirstCellUsed()?.Address.ColumnNumber ?? 1;
        var columnCount = columnNames.Count;

        // Process each data row
        for (int rowNum = headerRowNumber + 1; rowNum <= lastRow.RowNumber(); rowNum++)
        {
            var row = worksheet.Row(rowNum);

            // Skip completely empty rows
            if (!row.CellsUsed().Any())
            {
                continue;
            }

            var rowMessages = new List<ImportValidationMessage>();
            var valuesByColumn = new Dictionary<string, string>();
            var rawTextParts = new List<string>();

            // Extract values for each column
            for (int i = 0; i < columnCount; i++)
            {
                var columnName = columnNames[i];
                var cellAddress = row.Cell(firstColumn + i).Address;
                var cell = worksheet.Cell(cellAddress);

                string cellValue;
                try
                {
                    // Get cell value as string, handling formulas and various types
                    if (cell.HasFormula)
                    {
                        cellValue = cell.CachedValue.ToString() ?? string.Empty;
                    }
                    else
                    {
                        cellValue = cell.GetString();
                    }

                    cellValue = cellValue.Trim();
                }
                catch (Exception ex)
                {
                    cellValue = string.Empty;
                    rowMessages.Add(new ImportValidationMessage
                    {
                        Severity = ImportMessageSeverity.Warning,
                        Message = $"Error reading cell value: {ex.Message}",
                        RowNumber = rowNum,
                        ColumnName = columnName,
                        Source = "cell parsing"
                    });
                }

                valuesByColumn[columnName] = cellValue;
                rawTextParts.Add(cellValue);
            }

            var importRow = new MaterialImportRow
            {
                RowNumber = rowNum,
                ValuesByColumn = valuesByColumn,
                RawTextPreview = string.Join(" | ", rawTextParts),
                ValidationMessages = rowMessages
            };

            rows.Add(importRow);
        }

        messages.Add(new ImportValidationMessage
        {
            Severity = ImportMessageSeverity.Info,
            Message = $"Successfully imported {rows.Count} data rows",
            Source = "data extraction"
        });

        return rows;
    }

    private ImportSessionStatus DetermineStatus(
        List<MaterialImportRow> rows,
        List<ImportValidationMessage> sessionMessages)
    {
        var hasErrors = sessionMessages.Any(m => m.Severity == ImportMessageSeverity.Error) ||
                       rows.Any(r => r.HasErrors);

        if (hasErrors)
        {
            return ImportSessionStatus.Failed;
        }

        var hasWarnings = sessionMessages.Any(m => m.Severity == ImportMessageSeverity.Warning) ||
                         rows.Any(r => r.HasWarnings);

        return hasWarnings ? ImportSessionStatus.CompletedWithWarnings : ImportSessionStatus.Completed;
    }

    private MaterialImportSession CreateFailedSession(
        string fileName,
        string sourceType,
        string? anlageId,
        string errorMessage,
        string? worksheetName = null)
    {
        return new MaterialImportSession
        {
            SourceFileName = fileName,
            SourceType = sourceType,
            WorksheetName = worksheetName,
            ColumnNames = [],
            Rows = [],
            ValidationMessages =
            [
                new ImportValidationMessage
                {
                    Severity = ImportMessageSeverity.Error,
                    Message = errorMessage,
                    Source = "file import"
                }
            ],
            Status = ImportSessionStatus.Failed,
            AnlageId = anlageId
        };
    }
}
