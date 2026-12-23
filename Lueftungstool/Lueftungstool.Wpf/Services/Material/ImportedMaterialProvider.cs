using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services.Import;
using System.Collections.Generic;
using System.Linq;

namespace Lueftungstool.Wpf.Services.Material;

/// <summary>
/// Material position provider that returns accepted imported material positions.
/// Only positions with ReviewDecision.Accepted are included in the material output.
/// This ensures imported positions go through an explicit review workflow
/// before being included in the authoritative material list.
/// </summary>
public sealed class ImportedMaterialProvider : IMaterialPositionProvider
{
    private readonly IImportSessionService _importSessionService;

    /// <summary>
    /// Creates a new imported material provider with a reference to the import session service.
    /// </summary>
    /// <param name="importSessionService">
    /// The import session service that manages imported material positions.
    /// </param>
    public ImportedMaterialProvider(IImportSessionService importSessionService)
    {
        _importSessionService = importSessionService ?? throw new System.ArgumentNullException(nameof(importSessionService));
    }

    public IReadOnlyList<MaterialPosition> GenerateMaterialPositions(MaterialGenerationContext context)
    {
        // Get all imported positions from the service
        var allImportedPositions = _importSessionService.GetAllImportedPositions();

        // Filter to only accepted positions that match the current Anlage context
        return allImportedPositions
            .Where(imp => imp.ReviewDecision == MaterialReviewDecision.Accepted)
            .Where(imp => context.AnlageId == null || imp.Position.AnlageId == context.AnlageId || imp.Position.AnlageId == null)
            .Select(imp => imp.Position)
            .ToList();
    }
}
