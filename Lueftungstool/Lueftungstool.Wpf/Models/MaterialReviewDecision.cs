namespace Lueftungstool.Wpf.Models;

/// <summary>
/// Represents the review decision state for an imported material position.
/// Ensures imported positions go through an explicit review workflow
/// before being included in the authoritative material list.
/// </summary>
public enum MaterialReviewDecision
{
    /// <summary>
    /// The imported position is pending review.
    /// This is the default state for all newly imported positions.
    /// Positions in this state are NOT included in the authoritative material list.
    /// </summary>
    PendingReview,

    /// <summary>
    /// The imported position has been reviewed and accepted.
    /// Positions in this state ARE included in the authoritative material list.
    /// </summary>
    Accepted,

    /// <summary>
    /// The imported position has been reviewed and rejected.
    /// Positions in this state are NOT included in the authoritative material list.
    /// </summary>
    Rejected,

    /// <summary>
    /// The imported position has been explicitly ignored.
    /// Similar to rejected, but indicates a deliberate decision to skip this position.
    /// Positions in this state are NOT included in the authoritative material list.
    /// </summary>
    Ignored
}
