using Lueftungstool.Wpf.Config;
using Lueftungstool.Wpf.ViewModels;
using Lueftungstool.Wpf.ViewModels.QuickSearch;

namespace Lueftungstool.Tests;

/// <summary>
/// Tests für die Schnellsuche / Befehlspalette (Ctrl+K): Standardliste, Filtern,
/// Auswahl-Navigation und Aktivierung (Sprung + Schließen).
/// </summary>
public class QuickSearchTests
{
    private static QuickSearchViewModel Build(
        RoomsViewModel? rooms = null,
        Action<AnlageContentVm, int>? navAnlage = null,
        Action<int>? navProjekt = null)
        => new(
            () => Array.Empty<AnlageContentVm>(),
            rooms ?? new RoomsViewModel(),
            navAnlage ?? ((_, _) => { }),
            navProjekt ?? (_ => { }));

    [Fact]
    public void Open_EmptyQuery_ShowsAllProjektTabs()
    {
        var qs = Build();
        qs.Open();

        Assert.True(qs.IsOpen);
        Assert.Equal(8, qs.Results.Count);
        Assert.All(qs.Results, r => Assert.Equal("Tab", r.Category));
        Assert.Equal("Dashboard", qs.SelectedResult?.Title);
    }

    [Fact]
    public void Filter_MatchesTabsCaseInsensitive()
    {
        var qs = Build();
        qs.Open();
        qs.Query = "raum";

        Assert.Contains(qs.Results, r => r.Title == "Raumbuch");
        Assert.DoesNotContain(qs.Results, r => r.Title == "Dashboard");
    }

    [Fact]
    public void Filter_FindsRoomByName()
    {
        var rooms = new RoomsViewModel();
        rooms.Rooms.Add(new RoomRowViewModel { Name = "Großraumbüro" });

        var qs = Build(rooms);
        qs.Open();
        qs.Query = "büro";

        Assert.Contains(qs.Results, r => r.Title == "Großraumbüro" && r.Category == "Raum");
    }

    [Fact]
    public void MoveSelection_ClampsWithinBounds()
    {
        var qs = Build();
        qs.Open();

        qs.MoveSelection(-1); // bleibt beim ersten
        Assert.Equal(qs.Results[0], qs.SelectedResult);

        qs.MoveSelection(1);
        Assert.Equal(qs.Results[1], qs.SelectedResult);

        qs.MoveSelection(1000); // klemmt auf den letzten
        Assert.Equal(qs.Results[^1], qs.SelectedResult);
    }

    [Fact]
    public void ActivateSelected_InvokesNavigationAndCloses()
    {
        int? navigatedProjektTab = null;
        var qs = Build(navProjekt: idx => navigatedProjektTab = idx);
        qs.Open();
        qs.Query = "Dashboard";

        qs.ActivateSelected();

        Assert.False(qs.IsOpen);
        Assert.Equal(NavigationIndex.Projekt_Dashboard, navigatedProjektTab);
    }
}
