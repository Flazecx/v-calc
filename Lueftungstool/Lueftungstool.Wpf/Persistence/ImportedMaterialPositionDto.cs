using System;

namespace Lueftungstool.Wpf.Persistence;

/// <summary>
/// DTO for persisting imported material position with review state.
/// Stores both the normalized material position and import-specific metadata.
/// </summary>
public class ImportedMaterialPositionDto
{
    /// <summary>Session ID this position originated from.</summary>
    public Guid ImportSessionId { get; set; }

    /// <summary>Row number in the original import session (1-based).</summary>
    public int SourceRowNumber { get; set; }

    /// <summary>The classified category of the original CAD row.</summary>
    public string CadCategory { get; set; } = string.Empty;

    /// <summary>The mapping status indicating quality/confidence.</summary>
    public string MappingStatus { get; set; } = string.Empty;

    /// <summary>Optional mapping notes or issues encountered.</summary>
    public string? MappingNotes { get; set; }

    /// <summary>The review decision state.</summary>
    public string ReviewDecision { get; set; } = "PendingReview";

    /// <summary>Optional timestamp when the review decision was made.</summary>
    public DateTime? ReviewedAt { get; set; }

    /// <summary>Optional notes or reason for the review decision.</summary>
    public string? ReviewNotes { get; set; }

    /// <summary>The normalized material position.</summary>
    public MaterialPositionDto Position { get; set; } = new();
}
