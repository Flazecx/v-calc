using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services.Import.Models;

namespace Lueftungstool.Wpf.Services.Import;

/// <summary>
/// Interface for mapping classified CAD rows to normalized ImportedMaterialPosition objects.
/// </summary>
public interface ICadRowMapper
{
    /// <summary>
    /// Maps a raw imported row to a normalized ImportedMaterialPosition.
    /// Preserves source traceability and determines mapping quality.
    /// </summary>
    /// <param name="row">The raw imported row to map.</param>
    /// <param name="sessionId">The import session ID for source linkage.</param>
    /// <param name="category">The classified category of this row.</param>
    /// <param name="anlageId">Optional Anlage identifier from the import session.</param>
    /// <returns>A normalized ImportedMaterialPosition with mapping metadata.</returns>
    ImportedMaterialPosition MapToMaterialPosition(
        MaterialImportRow row,
        Guid sessionId,
        CadRowCategory category,
        string? anlageId = null);
}
