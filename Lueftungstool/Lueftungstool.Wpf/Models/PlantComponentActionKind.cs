namespace Lueftungstool.Wpf.Models;

/// <summary>
/// Describes the lifecycle action that can be applied to a
/// <see cref="PlantComponentEntry"/> in the per-Anlage component registry.
/// <para>
/// The permitted action for a given entry depends on its
/// <see cref="PlantComponentSource"/>:
/// </para>
/// <list type="bullet">
///   <item>
///     <see cref="PlantComponentSource.Manual"/> entries support only
///     <see cref="Remove"/>.
///   </item>
///   <item>
///     Auto-derived entries (<see cref="PlantComponentSource.SchemaDerived"/>,
///     <see cref="PlantComponentSource.ControlConceptDerived"/>,
///     <see cref="PlantComponentSource.RoomBookDerived"/>) support
///     <see cref="Deactivate"/>, <see cref="Suppress"/>, <see cref="ReEnable"/>,
///     and <see cref="ResetToSuggestedState"/>.
///   </item>
/// </list>
/// </summary>
public enum PlantComponentActionKind
{
    /// <summary>
    /// Physically remove the entry from the registry.
    /// Only permitted for <see cref="PlantComponentSource.Manual"/> entries.
    /// </summary>
    Remove,

    /// <summary>
    /// Set <see cref="PlantComponentEntry.IsActive"/> to <c>false</c>.
    /// The entry remains in the registry so that re-generation can detect and
    /// respect the user's deliberate deactivation.
    /// Only meaningful for auto-derived entries.
    /// </summary>
    Deactivate,

    /// <summary>
    /// Set <see cref="PlantComponentEntry.IsSuppressed"/> to <c>true</c>.
    /// The entry stays in the registry and participates in re-generation, but is
    /// excluded from all document output.
    /// Only meaningful for auto-derived entries.
    /// </summary>
    Suppress,

    /// <summary>
    /// Restore an entry that was previously deactivated or suppressed:
    /// sets <see cref="PlantComponentEntry.IsActive"/> to <c>true</c> and
    /// <see cref="PlantComponentEntry.IsSuppressed"/> to <c>false</c>.
    /// Only meaningful for auto-derived entries.
    /// </summary>
    ReEnable,

    /// <summary>
    /// Resets all user-applied overrides (deactivation, suppression, manual
    /// maintenance-interval override) back to the auto-suggested defaults.
    /// Only meaningful for auto-derived entries.
    /// </summary>
    ResetToSuggestedState,
}
