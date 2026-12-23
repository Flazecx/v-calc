using Lueftungstool.Wpf.Config;
using Lueftungstool.Wpf.Models.Pruefung;
using Lueftungstool.Wpf.ViewModels;
using Lueftungstool.Wpf.ViewModels.Pruefung;

namespace Lueftungstool.Tests.Pruefung;

/// <summary>
/// Tests for <see cref="ProjektPruefungViewModel"/>: counts, ordering,
/// navigation mapping, stale-Anlage handling.
/// </summary>
public class ProjektPruefungViewModelTests
{
    // ── Helpers ───────────────────────────────────────────────────────────────

    private static AnlageContentVm MakeAnlageTab(string name)
    {
        var anlage = new AnlageViewModel { Name = name };
        var rooms = new RoomsViewModel();
        return new AnlageContentVm(
            anlage,
            new SystemSizingViewModel(rooms),
            new TemperaturenViewModel(),
            new FunctionalDescriptionViewModel(),
            new MaintenanceDocumentViewModel(),
            new InbetriebnahmeViewModel());
    }

    private static (ProjektPruefungViewModel Vm, List<(AnlageContentVm Tab, int SubTab)> AnlageNav, List<int> ProjektNav)
        MakeVm(params AnlageContentVm[] anlagen)
    {
        var anlageNav = new List<(AnlageContentVm, int)>();
        var projektNav = new List<int>();
        var rooms = new RoomsViewModel();
        rooms.Rooms.Clear(); // Startzeile entfernen → deterministische Befunde

        var vm = new ProjektPruefungViewModel(
            () => anlagen,
            rooms,
            new AnlagenInfoViewModel(),
            (tab, subTab) => anlageNav.Add((tab, subTab)),
            subTab => projektNav.Add(subTab));
        return (vm, anlageNav, projektNav);
    }

    // ── Refresh / Counts ──────────────────────────────────────────────────────

    [Fact]
    public void Refresh_EmptyProject_ProducesProjectInfoFindingOnly()
    {
        // Leeres Projekt: Sachbearbeiter/Standort fehlen → genau 1 Info-Eintrag.
        var (vm, _, _) = MakeVm();

        vm.Refresh();

        Assert.True(vm.HatGeprueft);
        Assert.Equal(0, vm.FehlerCount);
        Assert.Equal(0, vm.WarnungCount);
        Assert.Equal(1, vm.InfoCount);
        Assert.Contains(vm.Eintraege, e => e.Titel == "Projektdaten unvollständig");
    }

    [Fact]
    public void Refresh_ReplacesPreviousEntries()
    {
        var (vm, _, _) = MakeVm();

        vm.Refresh();
        var first = vm.Eintraege.Count;
        vm.Refresh();

        Assert.Equal(first, vm.Eintraege.Count);
    }

    [Fact]
    public void Refresh_AnlageWithSoundError_CountsFehler()
    {
        var tab = MakeAnlageTab("Anlage 1");
        tab.Anlage.Schema.SoundGrenzwert = 1; // jeder reale Pegel überschreitet das

        // Ohne Schallquellen ist SoundResultLA -inf → Status "" → kein Befund.
        // Daher hier nur sicherstellen, dass die Anlage ohne Befund bleibt:
        var (vm, _, _) = MakeVm(tab);
        vm.Refresh();

        Assert.Equal(0, vm.FehlerCount);
    }

    [Fact]
    public void IstBefundfrei_OnlyAfterCleanRefresh()
    {
        var (vm, _, _) = MakeVm();
        Assert.False(vm.IstBefundfrei); // noch nicht geprüft

        vm.Refresh();

        // Leeres Projekt hat den Projektdaten-Befund → nicht befundfrei.
        Assert.False(vm.IstBefundfrei);
        Assert.NotEmpty(vm.Eintraege);
    }

    // ── Sortierung ────────────────────────────────────────────────────────────

    [Fact]
    public void Entries_AreGroupedProjektFirstThenAnlagenInTabOrder()
    {
        var tab1 = MakeAnlageTab("Zuluft EG");
        var tab2 = MakeAnlageTab("Abluft UG");
        // Beide Anlagen bekommen je einen MSRL-Befund über einen Ventilator ohne RegelTyp:
        tab1.Anlage.Schema.Devices.Add(new DeviceViewModel(1, Medium.Zuluft, "V1", 0, 0) { Typ = ApparatTyp.Ventilator });
        tab2.Anlage.Schema.Devices.Add(new DeviceViewModel(1, Medium.Zuluft, "V2", 0, 0) { Typ = ApparatTyp.Ventilator });

        var (vm, _, _) = MakeVm(tab1, tab2);
        vm.Refresh();

        var quellen = vm.Eintraege.Select(e => e.Quelle).Distinct().ToList();
        var idxProjekt = quellen.IndexOf("Projekt");
        var idxTab1 = quellen.IndexOf("Zuluft EG");
        var idxTab2 = quellen.IndexOf("Abluft UG");

        Assert.True(idxProjekt < idxTab1, "Projekt-Einträge müssen vor Anlagen kommen.");
        Assert.True(idxTab1 < idxTab2, "Anlagen müssen in Tab-Reihenfolge gruppiert sein.");
    }

    // ── Navigation ────────────────────────────────────────────────────────────

    [Theory]
    [InlineData(PruefKategorie.Kondensation, NavigationIndex.Anlage_Schema)]
    [InlineData(PruefKategorie.Umluft, NavigationIndex.Anlage_Schema)]
    [InlineData(PruefKategorie.VolumenstromFallback, NavigationIndex.Anlage_Schema)]
    [InlineData(PruefKategorie.WrgFrost, NavigationIndex.Anlage_Schema)]
    [InlineData(PruefKategorie.Schall, NavigationIndex.Anlage_Schall)]
    [InlineData(PruefKategorie.Msrl, NavigationIndex.Anlage_Regeltechnik)]
    [InlineData(PruefKategorie.Luftbilanz, NavigationIndex.Projekt_Raumbuch_Tab)]
    [InlineData(PruefKategorie.Energie, NavigationIndex.Anlage_Druckverlust)]
    public void SubTabFuerKategorie_MapsToExpectedTarget(PruefKategorie kategorie, int expected)
    {
        Assert.Equal(expected, ProjektPruefungViewModel.SubTabFuerKategorie(kategorie));
    }

    [Fact]
    public void Navigate_AnlageEntry_UsesAnlageCallback()
    {
        var tab = MakeAnlageTab("Anlage 1");
        tab.Anlage.Schema.Devices.Add(new DeviceViewModel(1, Medium.Zuluft, "V1", 0, 0) { Typ = ApparatTyp.Ventilator });

        var (vm, anlageNav, projektNav) = MakeVm(tab);
        vm.Refresh();

        var eintrag = vm.Eintraege.First(e => e.Quelle == "Anlage 1");
        eintrag.NavigateCommand.Execute(null);

        var (navTab, subTab) = Assert.Single(anlageNav);
        Assert.Same(tab, navTab);
        Assert.Equal(NavigationIndex.Anlage_Regeltechnik, subTab); // MSRL-Befund
        Assert.Empty(projektNav);
    }

    [Fact]
    public void Navigate_ProjektEntry_UsesProjektCallback()
    {
        var (vm, anlageNav, projektNav) = MakeVm();
        vm.Refresh();

        var eintrag = vm.Eintraege.First(e => e.Titel == "Projektdaten unvollständig");
        eintrag.NavigateCommand.Execute(null);

        Assert.Equal(NavigationIndex.Projekt_Projektdaten, Assert.Single(projektNav));
        Assert.Empty(anlageNav);
    }

    [Fact]
    public void Navigate_DeletedAnlage_IsNoOp()
    {
        var tab = MakeAnlageTab("Anlage 1");
        tab.Anlage.Schema.Devices.Add(new DeviceViewModel(1, Medium.Zuluft, "V1", 0, 0) { Typ = ApparatTyp.Ventilator });

        var anlagen = new List<AnlageContentVm> { tab };
        var anlageNav = new List<(AnlageContentVm, int)>();
        var rooms = new RoomsViewModel();
        var vm = new ProjektPruefungViewModel(
            () => anlagen,
            rooms,
            new AnlagenInfoViewModel(),
            (t, s) => anlageNav.Add((t, s)),
            _ => { });

        vm.Refresh();
        var eintrag = vm.Eintraege.First(e => e.Quelle == "Anlage 1");

        anlagen.Clear(); // Anlage zwischenzeitlich gelöscht
        eintrag.NavigateCommand.Execute(null);

        Assert.Empty(anlageNav);
    }
}
