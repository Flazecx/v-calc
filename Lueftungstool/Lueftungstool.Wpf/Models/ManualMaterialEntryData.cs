namespace Lueftungstool.Wpf.Models;

/// <summary>
/// Data model for a manual material entry being created from a component template.
/// Contains all template-specific fields plus common material position properties.
/// </summary>
public sealed class ManualMaterialEntryData
{
    /// <summary>Component template type being used.</summary>
    public MaterialComponentTemplateType TemplateType { get; set; }

    // === Common fields (all templates) ===

    /// <summary>Component designation/description.</summary>
    public string? Designation { get; set; }

    /// <summary>Manufacturer name.</summary>
    public string? Manufacturer { get; set; }

    /// <summary>Type code or model number.</summary>
    public string? TypeCode { get; set; }

    /// <summary>Article/part number.</summary>
    public string? ArticleNumber { get; set; }

    /// <summary>Quantity.</summary>
    public double Quantity { get; set; } = 1.0;

    /// <summary>Unit of measurement (e.g., "Stk.", "m").</summary>
    public string Unit { get; set; } = "Stk.";

    /// <summary>Additional remarks or notes.</summary>
    public string? Remarks { get; set; }

    // === Template-specific fields ===

    /// <summary>Dimension text (e.g., "Ø 250 mm", "400×300 mm").</summary>
    public string? DimensionText { get; set; }

    /// <summary>Medium/air type (e.g., "Zuluft", "Abluft", "Aussenluft").</summary>
    public string? Medium { get; set; }

    /// <summary>Installation location or room identifier.</summary>
    public string? Location { get; set; }

    /// <summary>Volume flow in m³/h (for air outlets, etc.).</summary>
    public double? VolumeFlow { get; set; }

    /// <summary>Pressure drop in Pa.</summary>
    public double? PressureDrop { get; set; }

    /// <summary>Sound level or attenuation in dB(A).</summary>
    public double? SoundLevel { get; set; }

    /// <summary>Fire rating as free text from the project documents (e.g., "90 min").</summary>
    public string? FireRating { get; set; }

    /// <summary>Actuation type (e.g., "Elektrisch", "Pneumatisch", "Federrücklauf").</summary>
    public string? ActuationType { get; set; }

    /// <summary>Installation context (e.g., "Wand", "Decke", "Kanal").</summary>
    public string? InstallationContext { get; set; }

    /// <summary>
    /// Converts this entry data to a MaterialPosition with SourceType.Manual.
    /// </summary>
    public MaterialPosition ToMaterialPosition(string? anlageId = null, string? roomId = null, Guid? existingId = null)
    {
        var template = MaterialComponentTemplateRegistry.GetTemplate(TemplateType);

        // Build the designation from available fields
        var designation = BuildDesignation(template);

        // Build dimension text if available
        var dimensionText = DimensionText;

        // Build remarks with template-specific information
        var remarks = BuildRemarks();

        return new MaterialPosition
        {
            Id = existingId ?? Guid.NewGuid(),
            SourceType = MaterialSourceType.Manual,
            SourceReference = null,
            Category = template.Category,
            SubCategory = template.SubCategory,
            Designation = designation,
            Quantity = Quantity,
            Unit = Unit,
            DimensionText = dimensionText,
            Medium = Medium,
            Manufacturer = Manufacturer,
            TypeCode = TypeCode,
            ArticleNumber = ArticleNumber,
            Remarks = remarks,
            AnlageId = anlageId,
            RoomId = roomId
        };
    }

    /// <summary>
    /// Loads data from an existing MaterialPosition for editing.
    /// </summary>
    public static ManualMaterialEntryData FromMaterialPosition(MaterialPosition position)
    {
        // Infer template type from category/subcategory
        var templateType = InferTemplateType(position.Category, position.SubCategory);

        return new ManualMaterialEntryData
        {
            TemplateType = templateType,
            Designation = position.Designation,
            Manufacturer = position.Manufacturer,
            TypeCode = position.TypeCode,
            ArticleNumber = position.ArticleNumber,
            Quantity = position.Quantity,
            Unit = position.Unit,
            DimensionText = position.DimensionText,
            Medium = position.Medium,
            Remarks = ParseRemarksField(position.Remarks)
        };
    }

    private static MaterialComponentTemplateType InferTemplateType(string category, string? subCategory)
    {
        // Try to match based on category and subcategory
        var allTemplates = MaterialComponentTemplateRegistry.GetAllTemplates();

        foreach (var template in allTemplates)
        {
            if (template.Category == category && template.SubCategory == subCategory)
            {
                return template.Type;
            }
        }

        // If no exact match, try category only
        foreach (var template in allTemplates)
        {
            if (template.Category == category)
            {
                return template.Type;
            }
        }

        // Default to Other if no match found
        return MaterialComponentTemplateType.Other;
    }

    private static string? ParseRemarksField(string? remarks)
    {
        // Remove technical data added by BuildRemarks() to get original user remarks
        if (string.IsNullOrWhiteSpace(remarks))
            return null;

        var parts = remarks.Split('|', StringSplitOptions.TrimEntries);
        var userRemarks = new System.Collections.Generic.List<string>();

        foreach (var part in parts)
        {
            // Skip technical data patterns
            if (part.StartsWith("Volumenstrom:", StringComparison.OrdinalIgnoreCase) ||
                part.StartsWith("Druckverlust:", StringComparison.OrdinalIgnoreCase) ||
                part.StartsWith("Schall:", StringComparison.OrdinalIgnoreCase) ||
                part.StartsWith("Feuerwiderstand:", StringComparison.OrdinalIgnoreCase) ||
                part.StartsWith("Antrieb:", StringComparison.OrdinalIgnoreCase) ||
                part.StartsWith("Einbau:", StringComparison.OrdinalIgnoreCase) ||
                part.StartsWith("Ort:", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            userRemarks.Add(part);
        }

        return userRemarks.Count > 0 ? string.Join(" | ", userRemarks) : null;
    }

    private string BuildDesignation(MaterialComponentTemplate template)
    {
        // Start with custom designation if provided
        if (!string.IsNullOrWhiteSpace(Designation))
            return Designation;

        // Otherwise build from template and key fields
        var parts = new System.Collections.Generic.List<string> { template.DisplayName };

        if (!string.IsNullOrWhiteSpace(TypeCode))
            parts.Add(TypeCode);
        else if (!string.IsNullOrWhiteSpace(Manufacturer))
            parts.Add(Manufacturer);

        if (!string.IsNullOrWhiteSpace(DimensionText))
            parts.Add(DimensionText);

        if (!string.IsNullOrWhiteSpace(Medium))
            parts.Add($"({Medium})");

        return string.Join(" ", parts);
    }

    private string? BuildRemarks()
    {
        var remarkParts = new System.Collections.Generic.List<string>();

        // Add user-provided remarks first
        if (!string.IsNullOrWhiteSpace(Remarks))
            remarkParts.Add(Remarks);

        // Add template-specific technical data
        if (VolumeFlow.HasValue)
            remarkParts.Add($"Volumenstrom: {VolumeFlow:F0} m³/h");

        if (PressureDrop.HasValue)
            remarkParts.Add($"Druckverlust: {PressureDrop:F0} Pa");

        if (SoundLevel.HasValue)
            remarkParts.Add($"Schall: {SoundLevel:F1} dB(A)");

        if (!string.IsNullOrWhiteSpace(FireRating))
            remarkParts.Add($"Feuerwiderstand: {FireRating}");

        if (!string.IsNullOrWhiteSpace(ActuationType))
            remarkParts.Add($"Antrieb: {ActuationType}");

        if (!string.IsNullOrWhiteSpace(InstallationContext))
            remarkParts.Add($"Einbau: {InstallationContext}");

        if (!string.IsNullOrWhiteSpace(Location))
            remarkParts.Add($"Ort: {Location}");

        return remarkParts.Count > 0 ? string.Join(" | ", remarkParts) : null;
    }
}
