using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services.Import.Models;
using System;
using System.Globalization;
using System.Linq;

namespace Lueftungstool.Wpf.Services.Import;

/// <summary>
/// Default implementation of ICadRowMapper.
/// Maps classified CAD rows to normalized ImportedMaterialPosition objects
/// with source traceability and mapping quality assessment.
/// </summary>
public class CadRowMapper : ICadRowMapper
{
    /// <summary>
    /// Maps a raw imported row to a normalized ImportedMaterialPosition.
    /// Extracts fields based on common CAD column names and assesses mapping completeness.
    /// </summary>
    public ImportedMaterialPosition MapToMaterialPosition(
        MaterialImportRow row,
        Guid sessionId,
        CadRowCategory category,
        string? anlageId = null)
    {
        if (row == null)
            throw new ArgumentNullException(nameof(row));

        // Extract fields using column name variants
        var designation = GetColumnValue(row, "Bezeichnung", "Designation", "Description", "Name", "Benennung");
        var quantityStr = GetColumnValue(row, "Menge", "Quantity", "Anzahl", "Amount", "Qty");
        var unit = GetColumnValue(row, "Einheit", "Unit", "Maßeinheit");
        var dimensionText = GetColumnValue(row, "Durchmesser", "Dimension", "Abmessung", "Größe", "Size", "Maße");
        var medium = GetColumnValue(row, "Medium", "Luftart", "Air Type");
        var manufacturer = GetColumnValue(row, "Hersteller", "Manufacturer", "Fabrikat");
        var articleNumber = GetColumnValue(row, "Artikelnummer", "Article Number", "Part Number", "Artikelnr");
        var typeCode = GetColumnValue(row, "Typ", "Type", "Modell", "Model");
        var remarks = GetColumnValue(row, "Bemerkung", "Remarks", "Notes", "Notiz", "Hinweis");
        var categoryStr = GetColumnValue(row, "Kategorie", "Category", "Art");
        var subCategoryStr = GetColumnValue(row, "Unterkategorie", "SubCategory", "Subcategory");

        // Parse quantity
        var quantity = TryParseQuantity(quantityStr, out var parsedQty) ? parsedQty : 1.0;

        // Default unit if missing
        if (string.IsNullOrWhiteSpace(unit))
        {
            unit = InferUnitFromCategory(category);
        }

        // Build designation if empty
        if (string.IsNullOrWhiteSpace(designation))
        {
            designation = BuildDesignationFromContext(category, dimensionText, categoryStr);
        }

        // Determine material category and subcategory
        var (matCategory, matSubCategory) = MapToMaterialCategory(category, categoryStr, subCategoryStr, medium);

        // Build dimension text with medium context if available
        var finalDimensionText = BuildDimensionText(dimensionText, medium);

        // Assess mapping status based on completeness
        var mappingStatus = AssessMappingStatus(
            category,
            designation,
            quantityStr,
            unit,
            dimensionText,
            manufacturer,
            articleNumber);

        // Generate mapping notes if needed
        var mappingNotes = GenerateMappingNotes(
            category,
            designation,
            quantityStr,
            unit,
            dimensionText);

        // Build source reference (session:row)
        var sourceReference = $"{sessionId:N}:{row.RowNumber}";

        // Add category context to remarks if needed
        var finalRemarks = BuildRemarks(remarks, categoryStr, subCategoryStr);

        // Create the MaterialPosition
        var materialPosition = new MaterialPosition
        {
            SourceType = MaterialSourceType.ImportedFromCad,
            SourceReference = sourceReference,
            Category = matCategory,
            SubCategory = matSubCategory,
            Designation = designation,
            Quantity = quantity,
            Unit = unit,
            DimensionText = finalDimensionText,
            Medium = string.IsNullOrWhiteSpace(medium) ? null : medium,
            Manufacturer = string.IsNullOrWhiteSpace(manufacturer) ? null : manufacturer,
            TypeCode = string.IsNullOrWhiteSpace(typeCode) ? null : typeCode,
            ArticleNumber = string.IsNullOrWhiteSpace(articleNumber) ? null : articleNumber,
            Remarks = finalRemarks,
            AnlageId = anlageId,
            RoomId = null // CAD imports typically don't have room-level detail
        };

        // Wrap in ImportedMaterialPosition with metadata
        return new ImportedMaterialPosition
        {
            Position = materialPosition,
            ImportSessionId = sessionId,
            SourceRowNumber = row.RowNumber,
            CadCategory = category,
            MappingStatus = mappingStatus,
            MappingNotes = mappingNotes
            // ReviewDecision defaults to PendingReview
        };
    }

    private string GetColumnValue(MaterialImportRow row, params string[] possibleColumnNames)
    {
        foreach (var columnName in possibleColumnNames)
        {
            if (row.ValuesByColumn.TryGetValue(columnName, out var value))
            {
                return value ?? string.Empty;
            }
        }
        return string.Empty;
    }

    private bool TryParseQuantity(string quantityStr, out double quantity)
    {
        quantity = 0;
        if (string.IsNullOrWhiteSpace(quantityStr))
            return false;

        // Derselbe Zahlenleser wie in den Eingabefeldern: Komma oder Punkt als Dezimalzeichen,
        // Tausender-Apostroph («1'250»), Einheit hinter der Zahl («12.5 m»). Mehrdeutiges wie
        // «1.234,5» wird abgewiesen statt geraten.
        if (Lueftungstool.Core.Parsing.Parse.DoubleOrNull(quantityStr) is not double gelesen)
            return false;

        quantity = gelesen;
        return true;
    }

    private string InferUnitFromCategory(CadRowCategory category)
    {
        return category switch
        {
            CadRowCategory.DuctRound => "m",
            CadRowCategory.DuctRectangular => "m",
            CadRowCategory.FittingRound => "Stk.",
            CadRowCategory.FittingRectangular => "Stk.",
            CadRowCategory.Silencer => "Stk.",
            CadRowCategory.FlexibleConnector => "m",
            CadRowCategory.Grille => "Stk.",
            CadRowCategory.Damper => "Stk.",
            CadRowCategory.DeviceComponent => "Stk.",
            CadRowCategory.WeatherLouvre => "Stk.",
            CadRowCategory.Accessory => "Stk.",
            _ => "Stk."
        };
    }

    private string BuildDesignationFromContext(CadRowCategory category, string dimensionText, string categoryStr)
    {
        var baseName = category switch
        {
            CadRowCategory.DuctRound => "Lüftungskanal rund",
            CadRowCategory.DuctRectangular => "Lüftungskanal rechteckig",
            CadRowCategory.FittingRound => "Formstück rund",
            CadRowCategory.FittingRectangular => "Formstück rechteckig",
            CadRowCategory.Silencer => "Schalldämpfer",
            CadRowCategory.FlexibleConnector => "Flexibles Element",
            CadRowCategory.Grille => "Luftgitter",
            CadRowCategory.Damper => "Klappe",
            CadRowCategory.DeviceComponent => "Gerät",
            CadRowCategory.WeatherLouvre => "Wetterschutzgitter",
            CadRowCategory.Accessory => "Zubehör",
            CadRowCategory.Unknown => "Unbekanntes Element",
            _ => "Unbekanntes Element"
        };

        // Add category string if available and different
        if (!string.IsNullOrWhiteSpace(categoryStr) && !baseName.Contains(categoryStr, StringComparison.OrdinalIgnoreCase))
        {
            baseName = $"{baseName} ({categoryStr})";
        }

        // Add dimension if available
        if (!string.IsNullOrWhiteSpace(dimensionText))
        {
            baseName = $"{baseName} {dimensionText}";
        }

        return baseName;
    }

    private (string Category, string? SubCategory) MapToMaterialCategory(
        CadRowCategory cadCategory,
        string categoryStr,
        string subCategoryStr,
        string medium)
    {
        // Primary category mapping
        var category = cadCategory switch
        {
            CadRowCategory.DuctRound => "Kanal",
            CadRowCategory.DuctRectangular => "Kanal",
            CadRowCategory.FittingRound => "Formstücke",
            CadRowCategory.FittingRectangular => "Formstücke",
            CadRowCategory.Silencer => "Schalldämpfer",
            CadRowCategory.FlexibleConnector => "Flexible Elemente",
            CadRowCategory.Grille => "Luftdurchlässe",
            CadRowCategory.Damper => "Klappen",
            CadRowCategory.DeviceComponent => "Gerät",
            CadRowCategory.WeatherLouvre => "Wetterschutzgitter",
            CadRowCategory.Accessory => "Zubehör",
            CadRowCategory.Unknown => "Sonstiges",
            _ => "Sonstiges"
        };

        // Use explicit category string if provided
        if (!string.IsNullOrWhiteSpace(categoryStr))
        {
            category = categoryStr;
        }

        // Subcategory: prefer explicit, fallback to medium
        string? subCategory = null;
        if (!string.IsNullOrWhiteSpace(subCategoryStr))
        {
            subCategory = subCategoryStr;
        }
        else if (!string.IsNullOrWhiteSpace(medium))
        {
            subCategory = medium;
        }

        return (category, subCategory);
    }

    private string? BuildDimensionText(string dimensionText, string medium)
    {
        if (string.IsNullOrWhiteSpace(dimensionText))
            return null;

        return dimensionText;
    }

    private MaterialMappingStatus AssessMappingStatus(
        CadRowCategory category,
        string designation,
        string quantityStr,
        string unit,
        string dimensionText,
        string manufacturer,
        string articleNumber)
    {
        // Count missing critical fields
        var missingFields = 0;

        if (string.IsNullOrWhiteSpace(designation))
            missingFields++;

        if (string.IsNullOrWhiteSpace(quantityStr))
            missingFields++;

        if (string.IsNullOrWhiteSpace(unit))
            missingFields++; // Note: unit is inferred, so this should rarely be missing

        // For classified categories, dimension is often important
        if (category != CadRowCategory.Unknown && category != CadRowCategory.Accessory)
        {
            if (string.IsNullOrWhiteSpace(dimensionText))
                missingFields++;
        }

        // Unknown category is always at least NeedsReview
        if (category == CadRowCategory.Unknown)
        {
            return missingFields >= 2 ? MaterialMappingStatus.Unmapped : MaterialMappingStatus.NeedsReview;
        }

        // Assess based on completeness
        if (missingFields == 0)
        {
            // Check if we have additional detail (manufacturer or article)
            var hasDetail = !string.IsNullOrWhiteSpace(manufacturer) || !string.IsNullOrWhiteSpace(articleNumber);
            return hasDetail ? MaterialMappingStatus.Mapped : MaterialMappingStatus.PartiallyMapped;
        }
        else if (missingFields == 1)
        {
            return MaterialMappingStatus.PartiallyMapped;
        }
        else if (missingFields == 2)
        {
            return MaterialMappingStatus.NeedsReview;
        }
        else
        {
            return MaterialMappingStatus.Unmapped;
        }
    }

    private string? GenerateMappingNotes(
        CadRowCategory category,
        string designation,
        string quantityStr,
        string unit,
        string dimensionText)
    {
        var notes = new System.Collections.Generic.List<string>();

        if (category == CadRowCategory.Unknown)
        {
            notes.Add("Kategorie konnte nicht eindeutig klassifiziert werden");
        }

        if (string.IsNullOrWhiteSpace(designation))
        {
            notes.Add("Bezeichnung fehlt oder ist leer");
        }

        if (string.IsNullOrWhiteSpace(quantityStr))
        {
            notes.Add("Menge fehlt (Standard: 1 angenommen)");
        }
        else if (!TryParseQuantity(quantityStr, out _))
        {
            notes.Add($"Menge «{quantityStr.Trim()}» nicht lesbar (Standard: 1 angenommen)");
        }

        if (string.IsNullOrWhiteSpace(dimensionText) && category != CadRowCategory.Accessory && category != CadRowCategory.Unknown)
        {
            notes.Add("Abmessung fehlt");
        }

        return notes.Count > 0 ? string.Join("; ", notes) : null;
    }

    private string? BuildRemarks(string remarks, string categoryStr, string subCategoryStr)
    {
        var parts = new System.Collections.Generic.List<string>();

        if (!string.IsNullOrWhiteSpace(remarks))
        {
            parts.Add(remarks);
        }

        // Add original category context if available and not already in remarks
        if (!string.IsNullOrWhiteSpace(categoryStr) &&
            (string.IsNullOrWhiteSpace(remarks) || !remarks.Contains(categoryStr, StringComparison.OrdinalIgnoreCase)))
        {
            parts.Add($"Original: {categoryStr}");
        }

        if (!string.IsNullOrWhiteSpace(subCategoryStr) &&
            (string.IsNullOrWhiteSpace(remarks) || !remarks.Contains(subCategoryStr, StringComparison.OrdinalIgnoreCase)))
        {
            parts.Add($"Typ: {subCategoryStr}");
        }

        return parts.Count > 0 ? string.Join(" | ", parts) : null;
    }
}
