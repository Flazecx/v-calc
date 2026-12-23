using Lueftungstool.Wpf.ViewModels;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Lueftungstool.Tests;

/// <summary>
/// Tests für die verwalteten Bereiche/Zonen des Raumbuchs (anlegen, umbenennen, löschen,
/// Laden/Migration) sowie die synchrone Dropdown-Auswahlliste <c>BereichAuswahl</c>.
/// </summary>
public class RoomsBereichManagementTests
{
    private static RoomRowViewModel Room(string name, string bereich = "")
        => new() { Name = name, Nutzung = "Büro", Bereich = bereich };

    [Fact]
    public void BereichAuswahl_BeginntMitLeereintrag()
    {
        var vm = new RoomsViewModel();
        Assert.NotEmpty(vm.BereichAuswahl);
        Assert.Equal("", vm.BereichAuswahl[0]);
    }

    [Fact]
    public void RaumMitBereich_WirdInVerwalteteListeUebernommen()
    {
        var vm = new RoomsViewModel();
        vm.Rooms.Clear();
        vm.Rooms.Add(Room("A", "Zone 1"));

        Assert.Contains("Zone 1", vm.Bereiche);
        Assert.Contains("Zone 1", vm.BereichAuswahl);
    }

    [Fact]
    public void EnsureBereich_DedupliziertCaseInsensitive()
    {
        var vm = new RoomsViewModel();
        vm.Rooms.Clear();
        vm.Rooms.Add(Room("A", "Nord"));
        vm.Rooms.Add(Room("B", "nord"));

        Assert.Single(vm.Bereiche);
    }

    [Fact]
    public void LoadBereiche_VereintGespeicherteUndRaumWerteSortiert()
    {
        var vm = new RoomsViewModel();
        vm.Rooms.Clear();
        vm.Rooms.Add(Room("A", "B-Zone"));

        vm.LoadBereiche(new[] { "C-Zone", "A-Zone" });

        Assert.Equal(new[] { "A-Zone", "B-Zone", "C-Zone" }, vm.Bereiche.ToArray());
        Assert.Equal(new[] { "", "A-Zone", "B-Zone", "C-Zone" }, vm.BereichAuswahl.ToArray());
    }

    [Fact]
    public void ApplyBereichManagement_BenennenWirdAufRaeumeUebernommen()
    {
        var vm = new RoomsViewModel();
        vm.Rooms.Clear();
        var r = Room("A", "Alt");
        vm.Rooms.Add(r);

        vm.ApplyBereichManagement(
            finalList: new[] { "Neu" },
            renames: new Dictionary<string, string> { ["Alt"] = "Neu" },
            removed: Array.Empty<string>());

        Assert.Equal("Neu", r.Bereich);
        Assert.Equal(new[] { "Neu" }, vm.Bereiche.ToArray());
        Assert.DoesNotContain("Alt", vm.BereichAuswahl);
        Assert.Contains("Neu", vm.BereichAuswahl);
    }

    [Fact]
    public void ApplyBereichManagement_LoeschenHebtZuordnungAuf()
    {
        var vm = new RoomsViewModel();
        vm.Rooms.Clear();
        var r = Room("A", "Weg");
        vm.Rooms.Add(r);

        vm.ApplyBereichManagement(
            finalList: Array.Empty<string>(),
            renames: new Dictionary<string, string>(),
            removed: new[] { "Weg" });

        Assert.Equal("", r.Bereich);
        Assert.DoesNotContain("Weg", vm.Bereiche);
    }

    [Fact]
    public void ApplyBereichManagement_LaesstNichtBetroffeneRaeumeUnveraendert()
    {
        var vm = new RoomsViewModel();
        vm.Rooms.Clear();
        var keep = Room("A", "Behalten");
        var rem = Room("B", "Weg");
        vm.Rooms.Add(keep);
        vm.Rooms.Add(rem);

        vm.ApplyBereichManagement(
            finalList: new[] { "Behalten" },
            renames: new Dictionary<string, string>(),
            removed: new[] { "Weg" });

        Assert.Equal("Behalten", keep.Bereich);   // unverändert (Regression: kein null-Rückschreiben)
        Assert.Equal("", rem.Bereich);
    }

    [Fact]
    public void ApplyBereichManagement_NeuerBereichLandetNurInDerListe()
    {
        var vm = new RoomsViewModel();
        vm.Rooms.Clear();
        var r = Room("A", "");
        vm.Rooms.Add(r);

        vm.ApplyBereichManagement(
            finalList: new[] { "Frisch" },
            renames: new Dictionary<string, string>(),
            removed: Array.Empty<string>());

        Assert.Contains("Frisch", vm.Bereiche);
        Assert.Equal("", r.Bereich);
    }
}
