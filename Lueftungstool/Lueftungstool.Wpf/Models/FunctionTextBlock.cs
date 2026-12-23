namespace Lueftungstool.Wpf.Models;

/// <summary>
/// Describes whether a <see cref="FunctionTextBlock"/> was produced by the generator,
/// created manually, or is a generated block with manual overrides applied.
/// </summary>
public enum FunctionTextBlockOrigin
{
    /// <summary>Produced entirely by the automatic generator.</summary>
    Generated,

    /// <summary>Added manually by the user (not derived from the generator).</summary>
    ManuallyAdded,

    /// <summary>Produced by the generator but one or more fields have been manually overridden.</summary>
    Overridden,
}

/// <summary>
/// A single generated text block for the functional description (Funktionsbeschrieb).
/// Text blocks are ordered by <see cref="SortOrder"/> and grouped by <see cref="SectionKey"/>.
/// </summary>
public class FunctionTextBlock
{
    /// <summary>
    /// Determines the position of this block in the final output.
    /// Lower values appear first.
    /// </summary>
    public int SortOrder { get; set; }

    /// <summary>
    /// Logical section identifier (e.g. "Fan", "Heating", "Safety.Frost").
    /// Used for grouping and deduplication.
    /// </summary>
    public string SectionKey { get; set; } = string.Empty;

    /// <summary>Optional heading displayed above the block content.</summary>
    public string Heading { get; set; } = string.Empty;

    /// <summary>The generated textual content of this block.</summary>
    public string Content { get; set; } = string.Empty;

    /// <summary>
    /// Identifies the rule or origin that produced this block
    /// (e.g. "FanRule.Supply", "FrostProtectionRule").
    /// Useful for tracing and diagnostics.
    /// </summary>
    public string SourceKey { get; set; } = string.Empty;

    /// <summary>
    /// Indicates whether this block was produced by the generator, added manually,
    /// or is a generated block with manual field overrides.
    /// </summary>
    public FunctionTextBlockOrigin Origin { get; set; } = FunctionTextBlockOrigin.Generated;
}
