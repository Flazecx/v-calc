namespace Lueftungstool.Wpf.Models;

/// <summary>
/// Describes a single observable side-effect produced as a consequence of a user action,
/// such as enabling a function, changing a control concept, or modifying schema devices.
/// <para>
/// Instances are produced by <c>PlantComponentDiffService</c> by comparing before/after
/// snapshots of the relevant data collections.
/// </para>
/// </summary>
public class ChangeImpactEntry
{
    /// <summary>Functional domain that was affected.</summary>
    public ChangeImpactCategory Category { get; init; }

    /// <summary>Severity of the change impact.</summary>
    public ChangeImpactSeverity Severity { get; init; }

    /// <summary>
    /// Short prefix symbol used in the UI list:
    /// <c>"+"</c> for additions, <c>"−"</c> for removals, <c>"~"</c> for modifications.
    /// </summary>
    public string KindSymbol { get; init; } = string.Empty;

    /// <summary>
    /// Human-readable subject of the impact, e.g. "Druckfühler Kanal AI".
    /// </summary>
    public string Subject { get; init; } = string.Empty;

    /// <summary>
    /// Optional additional detail, e.g. "Auto → Manuell" for a property change.
    /// Empty string when no detail is needed.
    /// </summary>
    public string Detail { get; init; } = string.Empty;

    /// <summary>
    /// Indicates whether this entry is a direct consequence of the user action
    /// or an indirect / derived side-effect.  Defaults to <see cref="ChangeImpactCausality.Direct"/>.
    /// </summary>
    public ChangeImpactCausality Causality { get; init; } = ChangeImpactCausality.Direct;

    /// <summary>
    /// Formatted display label combining <see cref="KindSymbol"/>, <see cref="Subject"/>,
    /// and optionally <see cref="Detail"/>.
    /// </summary>
    public string DisplayLabel =>
        string.IsNullOrEmpty(Detail)
            ? $"{KindSymbol} {Subject}"
            : $"{KindSymbol} {Subject}: {Detail}";
}
