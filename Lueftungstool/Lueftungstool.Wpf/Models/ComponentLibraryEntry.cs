using Lueftungstool.Core.Components;
using System.Collections.Generic;

namespace Lueftungstool.Wpf.Models;

/// <summary>
/// Represents a single entry in the component library (Bauteilbibliothek).
/// Contains default parameters that can be used to pre-fill device fields.
/// </summary>
public sealed class ComponentLibraryEntry
{
    /// <summary>Stable unique identifier for this library entry.</summary>
    public string Id { get; set; } = "";

    /// <summary>Display name shown in the selection UI.</summary>
    public string Name { get; set; } = "";

    /// <summary>
    /// Optional manufacturer name. Null/empty for generic standard entries.
    /// </summary>
    public string? Manufacturer { get; set; }

    /// <summary>The component type this entry applies to.</summary>
    public ApparatTyp ComponentType { get; set; }

    /// <summary>
    /// Default parameter values (same keys as DeviceViewModel.Params).
    /// These values pre-fill the device parameter fields when the entry is selected.
    /// </summary>
    public Dictionary<string, string> Params { get; set; } = new();

    /// <summary>
    /// True for generic standard entries; false for manufacturer-specific entries.
    /// </summary>
    public bool IsGeneric { get; set; } = true;

    /// <summary>Fan performance curve (flow vs pressure). Only for Ventilator type.</summary>
    public PerformanceCurve? FanCurve { get; set; }

    /// <summary>Pressure drop by filter class or operating condition. Only for Filter type.</summary>
    public Dictionary<string, double>? PressureDropByClass { get; set; }

    /// <summary>Kv value for dampers/valves.</summary>
    public double? KvValue { get; set; }

    /// <summary>Link to manufacturer datasheet (URL).</summary>
    public string? DatasheetUrl { get; set; }

    /// <summary>Model or type code from manufacturer.</summary>
    public string? TypeCode { get; set; }

    /// <summary>Article number from manufacturer.</summary>
    public string? ArticleNumber { get; set; }

    public override string ToString() =>
        string.IsNullOrWhiteSpace(Manufacturer) ? Name : $"{Name} ({Manufacturer})";
}

/// <summary>
/// Root DTO used for JSON import/export of the component library.
/// </summary>
public sealed class ComponentLibraryDto
{
    public List<ComponentLibraryEntry> Entries { get; set; } = new();
}
