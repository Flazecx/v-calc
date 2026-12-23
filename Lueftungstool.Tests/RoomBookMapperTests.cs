using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services;
using Lueftungstool.Wpf.ViewModels;
using System.Collections.ObjectModel;

namespace Lueftungstool.Tests;

/// <summary>
/// Tests for <see cref="RoomBookToPlantComponentsMapper"/> and for the
/// room-book-aware overloads of <see cref="PlantComponentRegistryBuilder"/>
/// introduced by the room-book derivation feature.
/// </summary>
public class RoomBookMapperTests
{
    // ── Helpers ───────────────────────────────────────────────────────────────

    private static RoomLinkViewModel MakeLink(
        string roomId,
        Medium medium = Medium.Zuluft,
        string displayName = "(Raum)")
    {
        var link = new RoomLinkViewModel(Guid.NewGuid().ToString("N"))
        {
            RoomId      = roomId,
            Medium      = medium,
            DisplayName = displayName,
        };
        return link;
    }

    private static RoomRowViewModel MakeRoom(string roomId, string name)
    {
        // RoomId has internal set; use reflection to set it from tests.
        var room = new RoomRowViewModel { Name = name };
        typeof(RoomRowViewModel)
            .GetProperty(nameof(RoomRowViewModel.RoomId))!
            .SetValue(room, roomId);
        return room;
    }

    private static ControlConceptDefinition EmptyConcept() =>
        new()
        {
            Functions = new FunctionConfig(),
            Safety    = new SafetyConfig(),
        };

    private static ControlConceptDefinition ConceptWithVav() =>
        new()
        {
            Functions = new FunctionConfig { VavEnabled = true },
            Safety    = new SafetyConfig(),
        };

    private static ControlConceptDefinition ConceptWithKvr() =>
        new()
        {
            Functions = new FunctionConfig { KvrEnabled = true },
            Safety    = new SafetyConfig(),
        };

    // ── RoomBookToPlantComponentsMapper – empty input ─────────────────────────

    [Fact]
    public void RoomBookMapper_NoRoomLinks_ReturnsEmptyList()
    {
        var result = RoomBookToPlantComponentsMapper.Map(
            Array.Empty<RoomLinkViewModel>(),
            _ => null,
            EmptyConcept());

        Assert.Empty(result);
    }

    // ── RoomBookToPlantComponentsMapper – Luftauslass entries ─────────────────

    [Fact]
    public void RoomBookMapper_ZuluftLink_CreatesZuluftauslass()
    {
        string roomId = "room1";
        var links = new[] { MakeLink(roomId, Medium.Zuluft) };
        var rooms = new Dictionary<string, RoomRowViewModel>
        {
            [roomId] = MakeRoom(roomId, "Büro"),
        };

        var result = RoomBookToPlantComponentsMapper.Map(
            links,
            id => rooms.GetValueOrDefault(id),
            EmptyConcept());

        var auslass = result.Single(e => e.Typ == PlantComponentType.Luftauslass);
        Assert.Equal("Zuluftauslass Büro", auslass.Name);
    }

    [Fact]
    public void RoomBookMapper_AbluftLink_CreatesAbluftauslass()
    {
        string roomId = "room2";
        var links = new[] { MakeLink(roomId, Medium.Abluft) };
        var rooms = new Dictionary<string, RoomRowViewModel>
        {
            [roomId] = MakeRoom(roomId, "Küche"),
        };

        var result = RoomBookToPlantComponentsMapper.Map(
            links,
            id => rooms.GetValueOrDefault(id),
            EmptyConcept());

        var auslass = result.Single(e => e.Typ == PlantComponentType.Luftauslass);
        Assert.Equal("Abluftauslass Küche", auslass.Name);
    }

    [Fact]
    public void RoomBookMapper_Luftauslass_SourceIsRoomBookDerived()
    {
        string roomId = "room3";
        var links = new[] { MakeLink(roomId, Medium.Zuluft) };
        var rooms = new Dictionary<string, RoomRowViewModel>
        {
            [roomId] = MakeRoom(roomId, "Besprechung"),
        };

        var result = RoomBookToPlantComponentsMapper.Map(
            links,
            id => rooms.GetValueOrDefault(id),
            EmptyConcept());

        Assert.True(result.All(e => e.Source == PlantComponentSource.RoomBookDerived));
    }

    [Fact]
    public void RoomBookMapper_Luftauslass_IsAutoSuggested()
    {
        string roomId = "room4";
        var links = new[] { MakeLink(roomId, Medium.Zuluft) };

        var result = RoomBookToPlantComponentsMapper.Map(
            links,
            _ => null,
            EmptyConcept());

        Assert.True(result[0].IsAutoSuggested);
    }

    [Fact]
    public void RoomBookMapper_Luftauslass_CarriesRoomId()
    {
        string roomId = "my-room-id";
        var links = new[] { MakeLink(roomId, Medium.Zuluft) };

        var result = RoomBookToPlantComponentsMapper.Map(
            links,
            _ => null,
            EmptyConcept());

        var auslass = result.Single(e => e.Typ == PlantComponentType.Luftauslass);
        Assert.Equal(roomId, auslass.RoomId);
    }

    [Fact]
    public void RoomBookMapper_Luftauslass_RelevantForFunktionsbeschriebAndInbetriebnahme()
    {
        string roomId = "room5";
        var links = new[] { MakeLink(roomId, Medium.Zuluft) };

        var result = RoomBookToPlantComponentsMapper.Map(
            links,
            _ => null,
            EmptyConcept());

        var auslass = result.Single(e => e.Typ == PlantComponentType.Luftauslass);
        Assert.True(auslass.RelevantForFunktionsbeschrieb);
        Assert.True(auslass.RelevantForInbetriebnahme);
        Assert.False(auslass.RelevantForWartungsdokument);
    }

    [Fact]
    public void RoomBookMapper_RoomNotFound_FallsBackToDisplayName()
    {
        var links = new[] { MakeLink("unknown-id", Medium.Zuluft, displayName: "Serverraum") };

        var result = RoomBookToPlantComponentsMapper.Map(
            links,
            _ => null,
            EmptyConcept());

        var auslass = result.Single(e => e.Typ == PlantComponentType.Luftauslass);
        Assert.Equal("Zuluftauslass Serverraum", auslass.Name);
    }

    [Fact]
    public void RoomBookMapper_RoomNameEmpty_FallsBackToPlaceholder()
    {
        string roomId = "room6";
        var links = new[] { MakeLink(roomId, Medium.Zuluft, RoomBookToPlantComponentsMapper.FallbackRoomName) };
        var rooms = new Dictionary<string, RoomRowViewModel>
        {
            [roomId] = MakeRoom(roomId, ""),   // empty name
        };

        var result = RoomBookToPlantComponentsMapper.Map(
            links,
            id => rooms.GetValueOrDefault(id),
            EmptyConcept());

        var auslass = result.Single(e => e.Typ == PlantComponentType.Luftauslass);
        Assert.Equal(
            $"Zuluftauslass {RoomBookToPlantComponentsMapper.FallbackRoomName}",
            auslass.Name);
    }

    [Fact]
    public void RoomBookMapper_MultipleLinks_CreatesOneAusslassEach()
    {
        var links = new[]
        {
            MakeLink("r1", Medium.Zuluft),
            MakeLink("r2", Medium.Zuluft),
            MakeLink("r3", Medium.Abluft),
        };
        var rooms = new Dictionary<string, RoomRowViewModel>
        {
            ["r1"] = MakeRoom("r1", "Büro 1"),
            ["r2"] = MakeRoom("r2", "Büro 2"),
            ["r3"] = MakeRoom("r3", "Flur"),
        };

        var result = RoomBookToPlantComponentsMapper.Map(
            links,
            id => rooms.GetValueOrDefault(id),
            EmptyConcept());

        var auslasse = result.Where(e => e.Typ == PlantComponentType.Luftauslass).ToList();
        Assert.Equal(3, auslasse.Count);
    }

    // ── RoomBookToPlantComponentsMapper – VSR entries (VAV/KVR) ──────────────

    [Fact]
    public void RoomBookMapper_NoVavKvr_NoVsrEntries()
    {
        var links = new[] { MakeLink("r1", Medium.Zuluft) };

        var result = RoomBookToPlantComponentsMapper.Map(
            links,
            _ => null,
            EmptyConcept());

        Assert.DoesNotContain(result, e => e.Typ == PlantComponentType.Volumenstromregler);
    }

    [Fact]
    public void RoomBookMapper_VavEnabled_CreatesPerZoneVsr()
    {
        string roomId = "r1";
        var links = new[] { MakeLink(roomId, Medium.Zuluft) };
        var rooms = new Dictionary<string, RoomRowViewModel>
        {
            [roomId] = MakeRoom(roomId, "Büro"),
        };

        var result = RoomBookToPlantComponentsMapper.Map(
            links,
            id => rooms.GetValueOrDefault(id),
            ConceptWithVav());

        var vsr = result.Single(e => e.Typ == PlantComponentType.Volumenstromregler);
        Assert.Equal("VSR Büro", vsr.Name);
    }

    [Fact]
    public void RoomBookMapper_KvrEnabled_CreatesPerZoneVsr()
    {
        string roomId = "r1";
        var links = new[] { MakeLink(roomId, Medium.Zuluft) };
        var rooms = new Dictionary<string, RoomRowViewModel>
        {
            [roomId] = MakeRoom(roomId, "Besprechung"),
        };

        var result = RoomBookToPlantComponentsMapper.Map(
            links,
            id => rooms.GetValueOrDefault(id),
            ConceptWithKvr());

        var vsr = result.Single(e => e.Typ == PlantComponentType.Volumenstromregler);
        Assert.Equal("VSR Besprechung", vsr.Name);
    }

    [Fact]
    public void RoomBookMapper_VavEnabled_AbluftLink_DoesNotCreateVsr()
    {
        // VSRs are only on supply air (Zuluft) ducts
        var links = new[] { MakeLink("r1", Medium.Abluft) };

        var result = RoomBookToPlantComponentsMapper.Map(
            links,
            _ => null,
            ConceptWithVav());

        Assert.DoesNotContain(result, e => e.Typ == PlantComponentType.Volumenstromregler);
    }

    [Fact]
    public void RoomBookMapper_VavEnabled_VsrCarriesRoomId()
    {
        string roomId = "my-zone";
        var links = new[] { MakeLink(roomId, Medium.Zuluft) };

        var result = RoomBookToPlantComponentsMapper.Map(
            links,
            _ => null,
            ConceptWithVav());

        var vsr = result.Single(e => e.Typ == PlantComponentType.Volumenstromregler);
        Assert.Equal(roomId, vsr.RoomId);
    }

    [Fact]
    public void RoomBookMapper_VavEnabled_VsrRelevantForAllDocuments()
    {
        var links = new[] { MakeLink("r1", Medium.Zuluft) };

        var result = RoomBookToPlantComponentsMapper.Map(
            links,
            _ => null,
            ConceptWithVav());

        var vsr = result.Single(e => e.Typ == PlantComponentType.Volumenstromregler);
        Assert.True(vsr.RelevantForFunktionsbeschrieb);
        Assert.True(vsr.RelevantForWartungsdokument);
        Assert.True(vsr.RelevantForInbetriebnahme);
    }

    [Fact]
    public void RoomBookMapper_VavEnabled_TwoZuluftLinks_TwoVsrs()
    {
        var links = new[]
        {
            MakeLink("r1", Medium.Zuluft),
            MakeLink("r2", Medium.Zuluft),
        };

        var result = RoomBookToPlantComponentsMapper.Map(
            links,
            _ => null,
            ConceptWithVav());

        Assert.Equal(2, result.Count(e => e.Typ == PlantComponentType.Volumenstromregler));
    }

    // ── RegistryBuilder – room-book-aware overload ────────────────────────────

    [Fact]
    public void RegistryBuilder_WithRoomLinks_IncludesLuftauslass()
    {
        var links = new[] { MakeLink("r1", Medium.Zuluft, "Raum 1") };

        var result = PlantComponentRegistryBuilder.Build(
            Array.Empty<DeviceViewModel>(),
            EmptyConcept(),
            links,
            _ => null);

        Assert.Contains(result, e => e.Typ == PlantComponentType.Luftauslass);
    }

    [Fact]
    public void RegistryBuilder_WithRoomLinksAndVav_IncludesPerZoneVsrButSuppressesGenericVsr()
    {
        // Concept has VAV → control-concept mapper would produce a generic "Volumenstromregler"
        // Room links exist → room-book mapper should produce per-zone VSRs instead
        var concept = new ControlConceptDefinition
        {
            Functions = new FunctionConfig { VavEnabled = true },
            Safety    = new SafetyConfig(),
        };

        var links = new[]
        {
            MakeLink("r1", Medium.Zuluft, "Büro"),
            MakeLink("r2", Medium.Zuluft, "Besprechung"),
        };
        var rooms = new Dictionary<string, RoomRowViewModel>
        {
            ["r1"] = MakeRoom("r1", "Büro"),
            ["r2"] = MakeRoom("r2", "Besprechung"),
        };

        var result = PlantComponentRegistryBuilder.Build(
            Array.Empty<DeviceViewModel>(),
            concept,
            links,
            id => rooms.GetValueOrDefault(id));

        // Generic "Volumenstromregler" must NOT be present
        Assert.DoesNotContain(result, e =>
            e.Typ == PlantComponentType.Volumenstromregler &&
            e.Source == PlantComponentSource.ControlConceptDerived);

        // Per-zone VSRs must be present
        Assert.Contains(result, e => e.Name == "VSR Büro");
        Assert.Contains(result, e => e.Name == "VSR Besprechung");
    }

    [Fact]
    public void RegistryBuilder_NoRoomLinks_StillContainsGenericVsrFromConcept()
    {
        var concept = new ControlConceptDefinition
        {
            Functions = new FunctionConfig { VavEnabled = true },
            Safety    = new SafetyConfig(),
        };

        // No room links → fall back to generic Volumenstromregler from concept
        var result = PlantComponentRegistryBuilder.Build(
            Array.Empty<DeviceViewModel>(),
            concept,
            Array.Empty<RoomLinkViewModel>(),
            _ => null);

        Assert.Contains(result, e =>
            e.Name == "Volumenstromregler VAV" &&
            e.Source == PlantComponentSource.ControlConceptDerived);
    }

    [Fact]
    public void RegistryBuilder_RoomBookAwareRebuild_PreservesManualEntries()
    {
        var registry = new ObservableCollection<PlantComponentEntry>
        {
            new PlantComponentEntry
            {
                Name            = "Handgerät",
                Source          = PlantComponentSource.Manual,
                IsAutoSuggested = false,
            },
        };

        var links = new[] { MakeLink("r1", Medium.Zuluft, "Testroom") };

        PlantComponentRegistryBuilder.Rebuild(
            registry,
            Array.Empty<DeviceViewModel>(),
            EmptyConcept(),
            links,
            _ => null);

        Assert.Contains(registry, e => e.Name == "Handgerät");
    }

    [Fact]
    public void RegistryBuilder_RoomBookAwareRebuild_ReplacesPreviousRoomBookEntries()
    {
        var registry = new ObservableCollection<PlantComponentEntry>
        {
            new PlantComponentEntry
            {
                Name            = "Zuluftauslass Altbüro",
                Source          = PlantComponentSource.RoomBookDerived,
                IsAutoSuggested = true,
                Typ             = PlantComponentType.Luftauslass,
            },
        };

        // Rebuild with a different room link – old entry should be gone
        var links = new[] { MakeLink("r1", Medium.Zuluft, "Neubüro") };

        PlantComponentRegistryBuilder.Rebuild(
            registry,
            Array.Empty<DeviceViewModel>(),
            EmptyConcept(),
            links,
            _ => null);

        Assert.DoesNotContain(registry, e => e.Name == "Zuluftauslass Altbüro");
        Assert.Contains(registry, e => e.Name == "Zuluftauslass Neubüro");
    }

    // ── PlantComponentSource – new enum value ─────────────────────────────────

    [Fact]
    public void PlantComponentSource_RoomBookDerivedExists()
    {
        Assert.Contains(
            PlantComponentSource.RoomBookDerived,
            Enum.GetValues<PlantComponentSource>());
    }

    // ── PlantComponentType – new enum value ───────────────────────────────────

    [Fact]
    public void PlantComponentType_LuftauslassExists()
    {
        Assert.Contains(
            PlantComponentType.Luftauslass,
            Enum.GetValues<PlantComponentType>());
    }

    // ── PlantComponentsViewModel – label helpers ──────────────────────────────

    [Fact]
    public void SourceLabel_RoomBookDerived_ReturnsRaumbuch()
    {
        Assert.Equal(
            "Raumbuch",
            PlantComponentsViewModel.SourceLabel(PlantComponentSource.RoomBookDerived));
    }

    [Fact]
    public void TypLabel_Luftauslass_ReturnsGermanLabel()
    {
        Assert.Equal(
            "Luftauslass",
            PlantComponentsViewModel.TypLabel(PlantComponentType.Luftauslass));
    }
}
