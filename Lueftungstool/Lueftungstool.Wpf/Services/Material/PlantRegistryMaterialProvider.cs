using Lueftungstool.Wpf.Models;
using System.Collections.Generic;

namespace Lueftungstool.Wpf.Services.Material;

/// <summary>
/// Generates material positions from the plant component registry.
/// This provider extracts components from PlantComponentRegistry and creates
/// material positions for items like outlets, dampers, sensors, etc.
///
/// Current implementation: STUB for future use.
/// This provider will be implemented when component registry data needs to flow
/// into the Materialauszug.
/// </summary>
public sealed class PlantRegistryMaterialProvider : IMaterialPositionProvider
{
    public IReadOnlyList<MaterialPosition> GenerateMaterialPositions(MaterialGenerationContext context)
    {
        // TODO: Implement when PlantComponentRegistry should contribute to Materialauszug
        // This will require:
        // 1. Access to AnlageContentVm or PlantComponentRegistry
        // 2. Filtering components by relevance flags
        // 3. Mapping component types to material categories
        // 4. Aggregating quantities by component type

        // For now, return empty list to maintain current behavior
        return new List<MaterialPosition>();
    }
}
