using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services.Import.Models;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Lueftungstool.Wpf.Services.Import;

/// <summary>
/// Service for normalizing raw CAD import sessions into ImportedMaterialPosition objects.
/// Orchestrates classification and mapping of raw import rows.
/// </summary>
public interface ICadImportNormalizer
{
    /// <summary>
    /// Normalizes all rows in an import session to ImportedMaterialPosition objects.
    /// Classifies each row, maps to MaterialPosition, and preserves source traceability.
    /// </summary>
    /// <param name="session">The import session to normalize.</param>
    /// <returns>A list of normalized imported material positions.</returns>
    IReadOnlyList<ImportedMaterialPosition> NormalizeSession(MaterialImportSession session);
}

/// <summary>
/// Default implementation of ICadImportNormalizer.
/// Uses ICadRowClassifier and ICadRowMapper to normalize import sessions.
/// </summary>
public class CadImportNormalizer : ICadImportNormalizer
{
    private readonly ICadRowClassifier _classifier;
    private readonly ICadRowMapper _mapper;

    public CadImportNormalizer(ICadRowClassifier classifier, ICadRowMapper mapper)
    {
        _classifier = classifier ?? throw new ArgumentNullException(nameof(classifier));
        _mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));
    }

    /// <summary>
    /// Creates a default instance with standard classifier and mapper.
    /// </summary>
    public CadImportNormalizer() : this(new CadRowClassifier(), new CadRowMapper())
    {
    }

    /// <summary>
    /// Normalizes all rows in an import session to ImportedMaterialPosition objects.
    /// Each row is classified, mapped, and source linkage is preserved.
    /// </summary>
    public IReadOnlyList<ImportedMaterialPosition> NormalizeSession(MaterialImportSession session)
    {
        if (session == null)
            throw new ArgumentNullException(nameof(session));

        var positions = new List<ImportedMaterialPosition>();

        foreach (var row in session.Rows)
        {
            try
            {
                // Step 1: Classify the row
                var category = _classifier.Classify(row, session.ColumnNames);

                // Step 2: Map to ImportedMaterialPosition
                var position = _mapper.MapToMaterialPosition(
                    row,
                    session.Id,
                    category,
                    session.AnlageId);

                positions.Add(position);
            }
            catch (Exception ex)
            {
                // If normalization fails for a row, create an unmapped position with error info
                var fallbackPosition = CreateFallbackPosition(row, session, ex);
                positions.Add(fallbackPosition);
            }
        }

        return positions;
    }

    private ImportedMaterialPosition CreateFallbackPosition(
        MaterialImportRow row,
        MaterialImportSession session,
        Exception exception)
    {
        // Create a minimal position to preserve the row even if normalization fails
        var sourceReference = $"{session.Id:N}:{row.RowNumber}";

        var materialPosition = new MaterialPosition
        {
            SourceType = MaterialSourceType.ImportedFromCad,
            SourceReference = sourceReference,
            Category = "Fehler",
            Designation = $"Fehler beim Normalisieren von Zeile {row.RowNumber}",
            Quantity = 0,
            Unit = "Stk.",
            Remarks = $"Normalisierungsfehler: {exception.Message}",
            AnlageId = session.AnlageId
        };

        return new ImportedMaterialPosition
        {
            Position = materialPosition,
            ImportSessionId = session.Id,
            SourceRowNumber = row.RowNumber,
            CadCategory = CadRowCategory.Unknown,
            MappingStatus = MaterialMappingStatus.Unmapped,
            MappingNotes = $"Ausnahme beim Normalisieren: {exception.GetType().Name}"
            // ReviewDecision defaults to PendingReview
        };
    }
}
