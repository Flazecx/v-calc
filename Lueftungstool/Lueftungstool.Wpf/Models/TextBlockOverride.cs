namespace Lueftungstool.Wpf.Models;

/// <summary>
/// Stores a manual override for a single generated <see cref="FunctionTextBlock"/>.
/// The override is matched by <see cref="SectionKey"/>, which must equal
/// <see cref="FunctionTextBlock.SectionKey"/> of the target block.
/// Override fields are nullable; <c>null</c> means "keep the generated value".
/// </summary>
public class TextBlockOverride
{
    /// <summary>
    /// Matches the <see cref="FunctionTextBlock.SectionKey"/> of the generated block
    /// that this override targets (e.g. "Fan", "Heating", "Safety.Frost").
    /// </summary>
    public string SectionKey { get; set; } = string.Empty;

    /// <summary>
    /// Overridden heading text.
    /// <c>null</c> → keep the generated <see cref="FunctionTextBlock.Heading"/>.
    /// </summary>
    public string? Heading { get; set; }

    /// <summary>
    /// Overridden content text.
    /// <c>null</c> → keep the generated <see cref="FunctionTextBlock.Content"/>.
    /// </summary>
    public string? Content { get; set; }

    /// <summary>
    /// When <c>true</c>, the generated block is completely suppressed from the output.
    /// Takes precedence over <see cref="Heading"/> and <see cref="Content"/>.
    /// </summary>
    public bool IsDeactivated { get; set; }

    /// <summary>
    /// Snapshot of the generated <see cref="FunctionTextBlock.Content"/> at the moment
    /// this override was created/last re-adopted. Used for stale detection: the override
    /// is considered stale when the current generated content differs from this baseline.
    /// <c>null</c> for legacy overrides saved before stale detection existed.
    /// </summary>
    public string? GeneratedContentBaseline { get; set; }

    /// <summary>
    /// Snapshot of the generated <see cref="FunctionTextBlock.Heading"/> at the moment
    /// this override was created/last re-adopted. See <see cref="GeneratedContentBaseline"/>.
    /// </summary>
    public string? GeneratedHeadingBaseline { get; set; }
}
