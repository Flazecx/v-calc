namespace Lueftungstool.Wpf.Models;

/// <summary>
/// Stores a manual override for a single generated <see cref="IoEntry"/>.
/// Override fields are nullable; a <c>null</c> value means "keep the generated value".
/// The override is identified by <see cref="SourceId"/> (the stable <see cref="IoEntry.Id"/>
/// assigned during the first generation cycle).
/// </summary>
public class IoPointOverride
{
    /// <summary>
    /// Stable GUID of the <see cref="IoEntry"/> this override applies to.
    /// Corresponds to <see cref="IoEntry.Id"/> after ID preservation in <c>UpdateIoList</c>.
    /// </summary>
    public Guid SourceId { get; set; }

    /// <summary>
    /// Overridden tag / address label (e.g. "AI-01").
    /// <c>null</c> → keep the generated <see cref="IoEntry.Tag"/>.
    /// </summary>
    public string? Tag { get; set; }

    /// <summary>
    /// Overridden functional description (Bezeichnung).
    /// <c>null</c> → keep the generated <see cref="IoEntry.Bezeichnung"/>.
    /// </summary>
    public string? Bezeichnung { get; set; }

    /// <summary>
    /// Overridden engineering unit (e.g. "°C", "Pa").
    /// <c>null</c> → keep the generated <see cref="IoEntry.Einheit"/>.
    /// </summary>
    public string? Einheit { get; set; }

    /// <summary>
    /// Overridden remark / comment.
    /// <c>null</c> → keep the generated <see cref="IoEntry.Bemerkung"/>.
    /// </summary>
    public string? Bemerkung { get; set; }

    /// <summary>
    /// Overridden signal type string (AI, AO, DI, DO).
    /// <c>null</c> → derive the signal type from the generated <see cref="IoEntry.Signal"/> and <see cref="IoEntry.Richtung"/>.
    /// </summary>
    public string? SignalType { get; set; }

    /// <summary>
    /// When <c>true</c>, the generated entry is suppressed from the effective IO list.
    /// Takes precedence over all other override fields.
    /// </summary>
    public bool IsDeactivated { get; set; }
}
