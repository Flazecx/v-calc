using Lueftungstool.Wpf.Persistence;
using Lueftungstool.Wpf.Services.Import.Models;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Lueftungstool.Wpf.Services.Import;

/// <summary>
/// Provides mapping between MaterialImportSession domain models and DTOs for persistence.
/// </summary>
public static class MaterialImportSessionMapper
{
    /// <summary>
    /// Converts a MaterialImportSession to a MaterialImportSessionDto for persistence.
    /// </summary>
    public static MaterialImportSessionDto ToDto(MaterialImportSession session)
    {
        if (session == null)
            throw new ArgumentNullException(nameof(session));

        return new MaterialImportSessionDto
        {
            Id = session.Id,
            SourceFileName = session.SourceFileName,
            ImportedAt = session.ImportedAt,
            SourceType = session.SourceType,
            WorksheetName = session.WorksheetName,
            ColumnNames = session.ColumnNames.ToList(),
            Rows = session.Rows.Select(ToDto).ToList(),
            ValidationMessages = session.ValidationMessages.Select(ToDto).ToList(),
            Status = session.Status.ToString(),
            AnlageId = session.AnlageId
        };
    }

    /// <summary>
    /// Converts a MaterialImportSessionDto to a MaterialImportSession domain model.
    /// </summary>
    public static MaterialImportSession FromDto(MaterialImportSessionDto dto)
    {
        if (dto == null)
            throw new ArgumentNullException(nameof(dto));

        return new MaterialImportSession
        {
            Id = dto.Id,
            SourceFileName = dto.SourceFileName,
            ImportedAt = dto.ImportedAt,
            SourceType = dto.SourceType,
            WorksheetName = dto.WorksheetName,
            ColumnNames = dto.ColumnNames.AsReadOnly(),
            Rows = dto.Rows.Select(FromDto).ToList().AsReadOnly(),
            ValidationMessages = dto.ValidationMessages.Select(FromDto).ToList().AsReadOnly(),
            Status = Enum.Parse<ImportSessionStatus>(dto.Status),
            AnlageId = dto.AnlageId
        };
    }

    /// <summary>
    /// Converts a MaterialImportRow to a MaterialImportRowDto for persistence.
    /// </summary>
    private static MaterialImportRowDto ToDto(MaterialImportRow row)
    {
        return new MaterialImportRowDto
        {
            RowNumber = row.RowNumber,
            ValuesByColumn = new Dictionary<string, string>(row.ValuesByColumn),
            RawTextPreview = row.RawTextPreview,
            ValidationMessages = row.ValidationMessages.Select(ToDto).ToList()
        };
    }

    /// <summary>
    /// Converts a MaterialImportRowDto to a MaterialImportRow domain model.
    /// </summary>
    private static MaterialImportRow FromDto(MaterialImportRowDto dto)
    {
        return new MaterialImportRow
        {
            RowNumber = dto.RowNumber,
            ValuesByColumn = dto.ValuesByColumn.AsReadOnly(),
            RawTextPreview = dto.RawTextPreview,
            ValidationMessages = dto.ValidationMessages.Select(FromDto).ToList().AsReadOnly()
        };
    }

    /// <summary>
    /// Converts an ImportValidationMessage to an ImportValidationMessageDto for persistence.
    /// </summary>
    private static ImportValidationMessageDto ToDto(ImportValidationMessage message)
    {
        return new ImportValidationMessageDto
        {
            Severity = message.Severity.ToString(),
            Message = message.Message,
            RowNumber = message.RowNumber,
            ColumnName = message.ColumnName,
            Source = message.Source
        };
    }

    /// <summary>
    /// Converts an ImportValidationMessageDto to an ImportValidationMessage domain model.
    /// </summary>
    private static ImportValidationMessage FromDto(ImportValidationMessageDto dto)
    {
        return new ImportValidationMessage
        {
            Severity = Enum.Parse<ImportMessageSeverity>(dto.Severity),
            Message = dto.Message,
            RowNumber = dto.RowNumber,
            ColumnName = dto.ColumnName,
            Source = dto.Source
        };
    }
}
