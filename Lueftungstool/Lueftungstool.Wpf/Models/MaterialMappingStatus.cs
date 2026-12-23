namespace Lueftungstool.Wpf.Models;

/// <summary>
/// Indicates the mapping quality/confidence when converting an imported CAD row
/// to a normalized MaterialPosition.
/// </summary>
public enum MaterialMappingStatus
{
    /// <summary>
    /// The row was successfully mapped with all key fields populated.
    /// High confidence that the mapping is correct and complete.
    /// </summary>
    Mapped,

    /// <summary>
    /// The row was mapped but some fields are missing or ambiguous.
    /// Medium confidence - may require manual review.
    /// </summary>
    PartiallyMapped,

    /// <summary>
    /// The row was mapped but classification or key data is uncertain.
    /// Low confidence - manual review recommended.
    /// </summary>
    NeedsReview,

    /// <summary>
    /// The row could not be mapped meaningfully.
    /// Very low confidence or unable to classify.
    /// </summary>
    Unmapped
}
