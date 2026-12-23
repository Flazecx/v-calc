using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.ViewModels;
using System.Collections.Generic;

namespace Lueftungstool.Wpf.Services.Material;

/// <summary>
/// Interface for material position providers.
/// A provider is responsible for generating material positions from a specific source
/// (e.g., schema devices, pressure-loss data, component registry, imports).
/// </summary>
public interface IMaterialPositionProvider
{
    /// <summary>
    /// Generates material positions from this provider's source.
    /// </summary>
    /// <param name="context">Context containing the schema and related data.</param>
    /// <returns>A collection of material positions from this provider.</returns>
    IReadOnlyList<MaterialPosition> GenerateMaterialPositions(MaterialGenerationContext context);
}

/// <summary>
/// Context object containing all data sources needed for material generation.
/// This allows providers to access only what they need without tight coupling
/// to ViewModels.
/// </summary>
public sealed record MaterialGenerationContext(
    /// <summary>The schema view model containing device and duct data.</summary>
    SchemaViewModel Schema,

    /// <summary>Optional Anlage identifier for multi-plant projects.</summary>
    string? AnlageId = null,

    /// <summary>Optional Anlage name for labeling.</summary>
    string? AnlageName = null
)
{
    /// <summary>
    /// Wahr, wenn das Leitungsnetz-Aufmass die Zuluftleitungen liefert. Die aus dem Leitungsnetz
    /// übernommenen Zeilen der Druckverlusttabelle zählen dann nicht noch einmal.
    /// </summary>
    public bool ZuluftAusLeitungsnetz { get; init; }

    /// <summary>Dasselbe für die Abluftleitungen.</summary>
    public bool AbluftAusLeitungsnetz { get; init; }
}
