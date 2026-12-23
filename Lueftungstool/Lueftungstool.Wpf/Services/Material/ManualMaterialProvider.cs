using Lueftungstool.Wpf.Models;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace Lueftungstool.Wpf.Services.Material;

/// <summary>
/// Material position provider that returns manually added material positions.
/// </summary>
public sealed class ManualMaterialProvider : IMaterialPositionProvider
{
    private readonly ObservableCollection<MaterialPosition>? _manualPositions;

    /// <summary>
    /// Creates a new manual material provider with a reference to the manual positions collection.
    /// </summary>
    /// <param name="manualPositions">
    /// Optional reference to the manual material positions collection.
    /// If null, no manual positions will be provided.
    /// </param>
    public ManualMaterialProvider(ObservableCollection<MaterialPosition>? manualPositions = null)
    {
        _manualPositions = manualPositions;
    }

    public IReadOnlyList<MaterialPosition> GenerateMaterialPositions(MaterialGenerationContext context)
    {
        if (_manualPositions == null || _manualPositions.Count == 0)
            return new List<MaterialPosition>();

        // Return all manual positions that match the current Anlage context
        // (or all manual positions if AnlageId is not specified)
        return _manualPositions
            .Where(p => context.AnlageId == null || p.AnlageId == context.AnlageId || p.AnlageId == null)
            .ToList();
    }
}
