using System;

namespace Lueftungstool.Wpf.Models;

/// <summary>
/// Represents a normalized material position created from an imported CAD row.
/// Contains the normalized MaterialPosition along with import-specific metadata
/// including source traceability and mapping quality information.
/// </summary>
public sealed record ImportedMaterialPosition
{
    /// <summary>
    /// The normalized material position.
    /// </summary>
    public required MaterialPosition Position { get; init; }

    /// <summary>
    /// The import session ID this position originated from.
    /// Links back to the MaterialImportSession.
    /// </summary>
    public required Guid ImportSessionId { get; init; }

    /// <summary>
    /// The row number in the original import session (1-based).
    /// Links back to the MaterialImportRow within the session.
    /// </summary>
    public required int SourceRowNumber { get; init; }

    /// <summary>
    /// The classified category of the original CAD row.
    /// Indicates what type of component this was identified as during classification.
    /// </summary>
    public required CadRowCategory CadCategory { get; init; }

    /// <summary>
    /// The mapping status indicating the quality/confidence of the mapping.
    /// Used to identify positions that may need manual review.
    /// </summary>
    public required MaterialMappingStatus MappingStatus { get; init; }

    /// <summary>
    /// Optional mapping notes or issues encountered during normalization.
    /// Examples: "Missing manufacturer data", "Ambiguous dimension format".
    /// </summary>
    public string? MappingNotes { get; init; }

    /// <summary>
    /// True if this imported position should be considered authoritative.
    /// Default is false - imported positions are non-authoritative until reviewed/approved.
    /// </summary>
    [Obsolete("Use ReviewDecision instead. IsAuthoritative is computed from ReviewDecision.")]
    public bool IsAuthoritative => ReviewDecision == MaterialReviewDecision.Accepted;

    /// <summary>
    /// The review decision state for this imported position.
    /// Default is PendingReview - imported positions must be explicitly accepted
    /// before they are included in the authoritative material list.
    /// </summary>
    public MaterialReviewDecision ReviewDecision { get; init; } = MaterialReviewDecision.PendingReview;

    /// <summary>
    /// Optional timestamp when the review decision was made.
    /// </summary>
    public DateTime? ReviewedAt { get; init; }

    /// <summary>
    /// Optional notes or reason for the review decision.
    /// Examples: "Duplicate of manual entry", "Verified with project manager", "Wrong Anlage".
    /// </summary>
    public string? ReviewNotes { get; init; }
}
