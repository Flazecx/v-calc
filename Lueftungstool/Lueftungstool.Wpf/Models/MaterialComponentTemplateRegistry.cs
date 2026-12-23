using System.Collections.Generic;
using System.Linq;

namespace Lueftungstool.Wpf.Models;

/// <summary>
/// Central registry for all available material component templates.
/// Provides template definitions for manual material entry.
/// </summary>
public static class MaterialComponentTemplateRegistry
{
    private static readonly Dictionary<MaterialComponentTemplateType, MaterialComponentTemplate> _templates = new()
    {
        [MaterialComponentTemplateType.AirOutlet] = new MaterialComponentTemplate
        {
            Type = MaterialComponentTemplateType.AirOutlet,
            DisplayName = "Luftauslass",
            Category = "Luftauslass",
            SubCategory = null,
            DefaultUnit = "Stk.",
            HasDimensionFields = true,
            HasMediumField = true,
            HasLocationField = true,
            HasVolumeFlowField = true,
            HasPressureDropField = true,
            HasSoundField = true,
            HasFireRatingField = false,
            HasActuationTypeField = false,
            HasInstallationContextField = false
        },

        [MaterialComponentTemplateType.Damper] = new MaterialComponentTemplate
        {
            Type = MaterialComponentTemplateType.Damper,
            DisplayName = "Regelklappe",
            Category = "Regelklappe",
            SubCategory = null,
            DefaultUnit = "Stk.",
            HasDimensionFields = true,
            HasMediumField = true,
            HasLocationField = true,
            HasVolumeFlowField = false,
            HasPressureDropField = false,
            HasSoundField = false,
            HasFireRatingField = false,
            HasActuationTypeField = true,
            HasInstallationContextField = false
        },

        [MaterialComponentTemplateType.WeatherGrille] = new MaterialComponentTemplate
        {
            Type = MaterialComponentTemplateType.WeatherGrille,
            DisplayName = "Aussengitter",
            Category = "Aussengitter",
            SubCategory = null,
            DefaultUnit = "Stk.",
            HasDimensionFields = true,
            HasMediumField = true,
            HasLocationField = true,
            HasVolumeFlowField = false,
            HasPressureDropField = false,
            HasSoundField = false,
            HasFireRatingField = false,
            HasActuationTypeField = false,
            HasInstallationContextField = true
        },

        [MaterialComponentTemplateType.Silencer] = new MaterialComponentTemplate
        {
            Type = MaterialComponentTemplateType.Silencer,
            DisplayName = "Schalldämpfer",
            Category = "Schalldämpfer",
            SubCategory = null,
            DefaultUnit = "Stk.",
            HasDimensionFields = true,
            HasMediumField = true,
            HasLocationField = false,
            HasVolumeFlowField = false,
            HasPressureDropField = true,
            HasSoundField = true,
            HasFireRatingField = false,
            HasActuationTypeField = false,
            HasInstallationContextField = false
        },

        [MaterialComponentTemplateType.FireDamper] = new MaterialComponentTemplate
        {
            Type = MaterialComponentTemplateType.FireDamper,
            DisplayName = "Brandschutzklappe",
            Category = "Brandschutzklappe",
            SubCategory = null,
            DefaultUnit = "Stk.",
            HasDimensionFields = true,
            HasMediumField = true,
            HasLocationField = true,
            HasVolumeFlowField = false,
            HasPressureDropField = false,
            HasSoundField = false,
            HasFireRatingField = true,
            HasActuationTypeField = true,
            HasInstallationContextField = true
        },

        [MaterialComponentTemplateType.FlexibleConnector] = new MaterialComponentTemplate
        {
            Type = MaterialComponentTemplateType.FlexibleConnector,
            DisplayName = "Flexibler Verbinder",
            Category = "Zubehör",
            SubCategory = "Flexibler Verbinder",
            DefaultUnit = "Stk.",
            HasDimensionFields = true,
            HasMediumField = false,
            HasLocationField = false,
            HasVolumeFlowField = false,
            HasPressureDropField = false,
            HasSoundField = false,
            HasFireRatingField = false,
            HasActuationTypeField = false,
            HasInstallationContextField = false
        },

        [MaterialComponentTemplateType.Filter] = new MaterialComponentTemplate
        {
            Type = MaterialComponentTemplateType.Filter,
            DisplayName = "Filter",
            Category = "Filter",
            SubCategory = null,
            DefaultUnit = "Stk.",
            HasDimensionFields = true,
            HasMediumField = true,
            HasLocationField = false,
            HasVolumeFlowField = false,
            HasPressureDropField = true,
            HasSoundField = false,
            HasFireRatingField = false,
            HasActuationTypeField = false,
            HasInstallationContextField = false
        },

        [MaterialComponentTemplateType.Other] = new MaterialComponentTemplate
        {
            Type = MaterialComponentTemplateType.Other,
            DisplayName = "Sonstiges",
            Category = "Zubehör",
            SubCategory = "Sonstiges",
            DefaultUnit = "Stk.",
            HasDimensionFields = true,
            HasMediumField = true,
            HasLocationField = true,
            HasVolumeFlowField = false,
            HasPressureDropField = false,
            HasSoundField = false,
            HasFireRatingField = false,
            HasActuationTypeField = false,
            HasInstallationContextField = false
        }
    };

    /// <summary>
    /// Gets the template definition for the specified template type.
    /// </summary>
    public static MaterialComponentTemplate GetTemplate(MaterialComponentTemplateType type)
        => _templates[type];

    /// <summary>
    /// Gets all available templates, ordered by display name.
    /// </summary>
    public static IReadOnlyList<MaterialComponentTemplate> GetAllTemplates()
        => _templates.Values.OrderBy(t => t.DisplayName).ToList();
}
