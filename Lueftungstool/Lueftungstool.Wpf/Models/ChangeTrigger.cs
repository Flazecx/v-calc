namespace Lueftungstool.Wpf.Models;

/// <summary>
/// Describes the user action that initiated a rebuild / change-impact cycle.
/// Carried through the pipeline so that notifications and impact panels can
/// display a human-readable "Auslöser" label.
/// </summary>
/// <param name="Label">
/// Human-readable description of the trigger action,
/// e.g. "CO₂-Steuerung aktiviert" or "Zuluftfilter hinzugefügt".
/// </param>
/// <param name="Kind">Classifies the origin of the trigger.</param>
public record ChangeTrigger(string Label, ChangeTriggerKind Kind = ChangeTriggerKind.General);

/// <summary>
/// Classifies the origin category of a <see cref="ChangeTrigger"/>.
/// </summary>
public enum ChangeTriggerKind
{
    /// <summary>Unspecified or composite trigger.</summary>
    General,

    /// <summary>A Regeltechnik checkbox was toggled.</summary>
    RegeltechnikToggle,

    /// <summary>A device was added to or removed from the schema.</summary>
    SchemaDeviceChange,

    /// <summary>A room link was added, removed, or its properties changed.</summary>
    RoomLinkChange,

    /// <summary>A manual edit in the component registry.</summary>
    ManualEdit,
}
