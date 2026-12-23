using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.ViewModels;
using System;
using System.Collections.Generic;

namespace Lueftungstool.Wpf.Services;

/// <summary>
/// Derives document-relevant <see cref="PlantComponentEntry"/> instances from the
/// room-book data that is linked to a schema via <c>SchemaViewModel.RoomLinks</c>.
/// <para>
/// For every room connection symbol placed on the schema canvas this mapper produces:
/// <list type="bullet">
///   <item>
///     <description>
///     A <see cref="PlantComponentType.Luftauslass"/> entry named after the
///     connected room and the air-stream direction (e.g. "Zuluftauslass Büro").
///     </description>
///   </item>
///   <item>
///     <description>
///     When VAV or KVR volume-flow control is active
///     (<see cref="FunctionConfig.VavEnabled"/> or
///     <see cref="FunctionConfig.KvrEnabled"/>), a per-zone
///     <see cref="PlantComponentType.Volumenstromregler"/> entry for each
///     supply-air (<see cref="Medium.Zuluft"/>) room link
///     (e.g. "VSR Büro").
///     </description>
///   </item>
/// </list>
/// </para>
/// <para>
/// All entries are tagged with <see cref="PlantComponentSource.RoomBookDerived"/>
/// and carry the originating room identifier in
/// <see cref="PlantComponentEntry.RoomId"/>, enabling downstream consumers to
/// trace each component back to its source room.
/// </para>
/// </summary>
public static class RoomBookToPlantComponentsMapper
{
    /// <summary>Placeholder room name used when no room name is available.</summary>
    public const string FallbackRoomName = "(Raum)";
    /// <summary>
    /// Derives Luftauslass and (if VAV/KVR-active) per-zone Volumenstromregler
    /// entries from the supplied room links.
    /// </summary>
    /// <param name="roomLinks">
    /// The room connection symbols placed on the schema canvas
    /// (<c>SchemaViewModel.RoomLinks</c>).
    /// </param>
    /// <param name="roomLookup">
    /// A function that resolves a room identifier to the corresponding
    /// <see cref="RoomRowViewModel"/>, or <c>null</c> when the room is not found.
    /// </param>
    /// <param name="concept">
    /// The derived control concept used to determine whether volume-flow control
    /// (VAV / KVR) is active and thus per-zone VSRs should be generated.
    /// </param>
    /// <returns>
    /// A read-only list of <see cref="PlantComponentEntry"/> instances with
    /// <see cref="PlantComponentSource.RoomBookDerived"/> as origin.
    /// </returns>
    public static IReadOnlyList<PlantComponentEntry> Map(
        IEnumerable<RoomLinkViewModel> roomLinks,
        Func<string, RoomRowViewModel?> roomLookup,
        ControlConceptDefinition concept)
    {
        var entries = new List<PlantComponentEntry>();
        bool vavKvrActive = concept.Functions.VavEnabled || concept.Functions.KvrEnabled;

        foreach (var link in roomLinks)
        {
            var room = roomLookup(link.RoomId);
            string roomName = ResolveRoomName(room, link);
            string mediumPrefix = link.Medium == Medium.Zuluft ? "Zuluft" : "Abluft";
            string ausslassName = $"{mediumPrefix}auslass {roomName}";

            // ── Air outlet (Luftauslass) ──────────────────────────────────────
            entries.Add(Make(
                ausslassName,
                PlantComponentType.Luftauslass,
                $"Abgeleitet aus Raumzuordnung: {roomName} ({mediumPrefix}auslass)",
                roomId:          link.RoomId,
                relevantForFb:   true,
                relevantForWart: false,
                relevantForIbn:  true));

            // ── Per-zone volume flow controller (VSR) ─────────────────────────
            // Only supply-air (Zuluft) connections have a dedicated VSR box.
            if (vavKvrActive && link.Medium == Medium.Zuluft)
            {
                string vsrName = $"VSR {roomName}";
                entries.Add(Make(
                    vsrName,
                    PlantComponentType.Volumenstromregler,
                    $"Abgeleitet aus Raumzuordnung: {roomName} (VAV/KVR-Zone)",
                    roomId:          link.RoomId,
                    relevantForFb:   true,
                    relevantForWart: true,
                    relevantForIbn:  true));
            }
        }

        return entries.AsReadOnly();
    }

    // ── Private helpers ───────────────────────────────────────────────────────

    private static string ResolveRoomName(RoomRowViewModel? room, RoomLinkViewModel link)
    {
        if (room != null && !string.IsNullOrWhiteSpace(room.Name))
            return room.Name;
        if (!string.IsNullOrWhiteSpace(link.DisplayName) && link.DisplayName != FallbackRoomName)
            return link.DisplayName;
        return FallbackRoomName;
    }

    private static PlantComponentEntry Make(
        string name,
        PlantComponentType typ,
        string herkunft,
        string roomId,
        bool relevantForFb,
        bool relevantForWart,
        bool relevantForIbn)
        => new()
        {
            Name                          = name,
            Bezeichnung                   = name,
            Typ                           = typ,
            Source                        = PlantComponentSource.RoomBookDerived,
            RoomId                        = roomId,
            IsAutoSuggested               = true,
            Herkunft                      = herkunft,
            RelevantForFunktionsbeschrieb = relevantForFb,
            RelevantForWartungsdokument   = relevantForWart,
            RelevantForInbetriebnahme     = relevantForIbn,
        };
}
