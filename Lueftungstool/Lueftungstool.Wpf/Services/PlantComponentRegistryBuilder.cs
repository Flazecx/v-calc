using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.ViewModels;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace Lueftungstool.Wpf.Services;

/// <summary>
/// Assembles the per-Anlage central component registry by combining up to three sources:
/// <list type="number">
///   <item>
///     <description>
///     Main apparatus directly visible in the ventilation schema, mapped by
///     <see cref="SchemaToPlantComponentsMapper"/>.
///     </description>
///   </item>
///   <item>
///     <description>
///     Additional document-relevant components derived from the
///     <see cref="ControlConceptDefinition"/> via
///     <see cref="ControlConceptToPlantComponentsMapper"/> – these are
///     components that are typically not drawn as schema apparatus
///     (e.g. Aussenluftgitter, Regenhut, Volumenstromregler, Revisionsschalter).
///     </description>
///   </item>
///   <item>
///     <description>
///     Room-book-derived components (Luftauslässe, per-zone VSRs) from
///     <see cref="RoomBookToPlantComponentsMapper"/> when room links are provided.
///     When per-zone VSRs are present the generic "Volumenstromregler" entry from
///     the control-concept source is suppressed to avoid redundancy.
///     </description>
///   </item>
/// </list>
/// <para>
/// When a component name already appears in the schema-derived list, the
/// corresponding control-concept-derived entry is suppressed to avoid
/// duplicates (comparison is case-insensitive on <see cref="PlantComponentEntry.Name"/>).
/// </para>
/// <para>
/// Manually added entries (those with
/// <see cref="PlantComponentSource.Manual"/>) in an existing registry are
/// preserved by <see cref="Rebuild(ObservableCollection{PlantComponentEntry}, IEnumerable{DeviceViewModel}, ControlConceptDefinition, IEnumerable{RoomLinkViewModel}, Func{string, RoomRowViewModel?})"/>
/// and never removed automatically.
/// </para>
/// </summary>
public static class PlantComponentRegistryBuilder
{
    /// <summary>
    /// Builds a fresh ordered list of <see cref="PlantComponentEntry"/> instances
    /// from the current schema device inventory and the derived control concept.
    /// </summary>
    /// <param name="schemaDevices">
    /// The device collection from <see cref="SchemaViewModel.Devices"/>.
    /// </param>
    /// <param name="concept">
    /// The <see cref="ControlConceptDefinition"/> derived from the schema
    /// (typically <see cref="SchemaViewModel.DerivedControlConcept"/>).
    /// </param>
    /// <returns>
    /// A read-only list combining schema-derived entries first, followed by
    /// control-concept-derived entries that are not already represented by name
    /// in the schema portion.
    /// </returns>
    public static IReadOnlyList<PlantComponentEntry> Build(
        IEnumerable<DeviceViewModel> schemaDevices,
        ControlConceptDefinition concept)
        => Build(schemaDevices, concept, Array.Empty<RoomLinkViewModel>(), _ => null);

    /// <summary>
    /// Builds a fresh ordered list of <see cref="PlantComponentEntry"/> instances
    /// from the current schema device inventory, the derived control concept, and
    /// room-book data linked via the schema room connections.
    /// </summary>
    /// <param name="schemaDevices">
    /// The device collection from <see cref="SchemaViewModel.Devices"/>.
    /// </param>
    /// <param name="concept">
    /// The <see cref="ControlConceptDefinition"/> derived from the schema
    /// (typically <see cref="SchemaViewModel.DerivedControlConcept"/>).
    /// </param>
    /// <param name="roomLinks">
    /// Room connection symbols placed on the schema canvas
    /// (<c>SchemaViewModel.RoomLinks</c>).  Pass an empty enumerable when no
    /// room links are present.
    /// </param>
    /// <param name="roomLookup">
    /// A function that resolves a room identifier to the corresponding
    /// <see cref="RoomRowViewModel"/>, or <c>null</c> when the room is not found.
    /// </param>
    /// <returns>
    /// A read-only list with schema-derived entries first, then
    /// control-concept-derived entries (de-duplicated against schema names and
    /// suppressing the generic "Volumenstromregler" when per-zone VSRs from the
    /// room book are present), and finally room-book-derived entries.
    /// </returns>
    public static IReadOnlyList<PlantComponentEntry> Build(
        IEnumerable<DeviceViewModel> schemaDevices,
        ControlConceptDefinition concept,
        IEnumerable<RoomLinkViewModel> roomLinks,
        Func<string, RoomRowViewModel?> roomLookup)
    {
        var schemaComponents  = SchemaToPlantComponentsMapper.Map(schemaDevices);
        var conceptComponents = ControlConceptToPlantComponentsMapper.Map(concept);
        var roomBookComponents = RoomBookToPlantComponentsMapper.Map(roomLinks, roomLookup, concept);

        // Names already covered by schema apparatus – used to suppress duplicates
        // from the control-concept source.
        var schemaNames = new HashSet<string>(
            schemaComponents.Select(e => e.Name),
            StringComparer.OrdinalIgnoreCase);

        // When the room book provides per-zone VSRs, suppress the generic
        // "Volumenstromregler" entry from the control-concept source to avoid
        // having both a generic and multiple room-specific entries at the same time.
        bool hasRoomBookVsr = roomBookComponents.Any(
            e => e.Typ == PlantComponentType.Volumenstromregler);

        var filteredConcept = conceptComponents.Where(e =>
            !schemaNames.Contains(e.Name) &&
            !(hasRoomBookVsr && e.Typ == PlantComponentType.Volumenstromregler));

        // Collect all names already committed to the list before adding
        // room-book entries, so we can suppress any accidental duplicates there too.
        var allPrecedingNames = new HashSet<string>(
            schemaComponents.Concat(filteredConcept).Select(e => e.Name),
            StringComparer.OrdinalIgnoreCase);

        var filteredRoomBook = roomBookComponents
            .Where(e => !allPrecedingNames.Contains(e.Name));

        return schemaComponents
            .Concat(filteredConcept)
            .Concat(filteredRoomBook)
            .ToList()
            .AsReadOnly();
    }

    /// <summary>
    /// Synchronises <paramref name="registry"/> with a freshly built component
    /// list derived from the current schema and control concept.
    /// <para>
    /// Entries with <see cref="PlantComponentSource.Manual"/> that already
    /// exist in <paramref name="registry"/> are retained unchanged.  All
    /// auto-suggested entries (<see cref="PlantComponentSource.SchemaDerived"/>,
    /// <see cref="PlantComponentSource.ControlConceptDerived"/>, or
    /// <see cref="PlantComponentSource.RoomBookDerived"/>) are replaced with
    /// the latest derived set.
    /// </para>
    /// </summary>
    /// <param name="registry">
    /// The <see cref="ObservableCollection{T}"/> to update in place (typically
    /// <c>AnlageContentVm.PlantComponentRegistry</c>).
    /// </param>
    /// <param name="schemaDevices">Device inventory from the schema.</param>
    /// <param name="concept">Derived control concept.</param>
    public static void Rebuild(
        ObservableCollection<PlantComponentEntry> registry,
        IEnumerable<DeviceViewModel> schemaDevices,
        ControlConceptDefinition concept)
        => Rebuild(registry, schemaDevices, concept, Array.Empty<RoomLinkViewModel>(), _ => null);

    /// <summary>
    /// Synchronises <paramref name="registry"/> with a freshly built component
    /// list derived from the current schema, control concept, and room-book data.
    /// <para>
    /// Entries with <see cref="PlantComponentSource.Manual"/> that already
    /// exist in <paramref name="registry"/> are retained unchanged.
    /// </para>
    /// </summary>
    /// <param name="registry">
    /// The <see cref="ObservableCollection{T}"/> to update in place.
    /// </param>
    /// <param name="schemaDevices">Device inventory from the schema.</param>
    /// <param name="concept">Derived control concept.</param>
    /// <param name="roomLinks">
    /// Room connection symbols from the schema canvas.
    /// </param>
    /// <param name="roomLookup">
    /// Function resolving a room identifier to its <see cref="RoomRowViewModel"/>.
    /// </param>
    public static void Rebuild(
        ObservableCollection<PlantComponentEntry> registry,
        IEnumerable<DeviceViewModel> schemaDevices,
        ControlConceptDefinition concept,
        IEnumerable<RoomLinkViewModel> roomLinks,
        Func<string, RoomRowViewModel?> roomLookup)
    {
        // Preserve manually added entries.
        var manualEntries = registry
            .Where(e => e.Source == PlantComponentSource.Manual)
            .ToList();

        registry.Clear();

        foreach (var entry in Build(schemaDevices, concept, roomLinks, roomLookup))
            registry.Add(entry);

        foreach (var manual in manualEntries)
            registry.Add(manual);
    }
}

