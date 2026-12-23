namespace Lueftungstool.Wpf.Models;

/// <summary>
/// Describes the origin of a <see cref="PlantComponentEntry"/> in the per-Anlage
/// component registry.
/// </summary>
public enum PlantComponentSource
{
    /// <summary>
    /// Entry was derived from <c>SchemaViewModel.Devices</c> (schema apparatus).
    /// </summary>
    SchemaDerived,

    /// <summary>
    /// Entry was derived from <c>DerivedControlConcept</c> (control logic or
    /// safety configuration).
    /// </summary>
    ControlConceptDerived,

    /// <summary>Entry was added manually by the user.</summary>
    Manual,

    /// <summary>
    /// Entry was derived from room-book data
    /// (<c>RoomsViewModel</c> + <c>SchemaViewModel.RoomLinks</c>).
    /// </summary>
    RoomBookDerived,
}
