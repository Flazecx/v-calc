using Lueftungstool.Wpf.Models;
using System.Collections.Generic;
using System.Linq;

namespace Lueftungstool.Wpf.Services.Material;

/// <summary>
/// Material position provider that returns accepted imported material positions
/// from a provided collection.
/// Only positions with ReviewDecision.Accepted are included in the material output.
/// This variant is useful for report generation where positions are already
/// available in a collection (e.g., from AnlageContentVm).
/// </summary>
public sealed class ImportedMaterialProviderFromCollection : IMaterialPositionProvider
{
    private readonly IEnumerable<ImportedMaterialPosition> _importedPositions;

    /// <summary>
    /// Creates a new imported material provider with a reference to the imported positions collection.
    /// </summary>
    /// <param name="importedPositions">
    /// The collection of imported material positions.
    /// </param>
    public ImportedMaterialProviderFromCollection(IEnumerable<ImportedMaterialPosition> importedPositions)
    {
        _importedPositions = importedPositions ?? throw new System.ArgumentNullException(nameof(importedPositions));
    }

    public IReadOnlyList<MaterialPosition> GenerateMaterialPositions(MaterialGenerationContext context)
    {
        // Filter to only accepted positions that match the current Anlage context
        return _importedPositions
            .Where(imp => imp.ReviewDecision == MaterialReviewDecision.Accepted)
            .Where(imp => context.AnlageId == null || imp.Position.AnlageId == context.AnlageId || imp.Position.AnlageId == null)
            .Select(imp => imp.Position)
            .ToList();
    }
}
