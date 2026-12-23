using System;
using System.IO;
using System.Linq;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Persistence;
using Lueftungstool.Wpf.Services;
using Lueftungstool.Wpf.ViewModels;
using Xunit;

namespace Lueftungstool.Tests;

/// <summary>
/// Eigene Klimadaten: Das Programm bringt keine Klimatabellen mit. Der Anwender trägt seine
/// Standorte einmal ein, sie bleiben im Benutzerprofil gespeichert und werden von dort
/// ins Projekt übernommen. Alle Zahlen in diesen Tests sind frei erfunden.
/// </summary>
public class KlimadatenTests : IDisposable
{
    private readonly string _file = Path.Combine(Path.GetTempPath(), $"vcalc-test-klimadaten-{Guid.NewGuid():N}.json");

    public KlimadatenTests()
    {
        KlimadatenStore.OverrideFilePath = _file;
    }

    public void Dispose()
    {
        KlimadatenStore.OverrideFilePath = null;
        if (File.Exists(_file)) File.Delete(_file);
    }

    private static KlimaStation Standort(string name, string land = "CH") => new()
    {
        Land = land,
        Name = name,
        HoeheM = "1500",
        TempSommer = "27,5",
        FeuchteSommer = "45",
        TempWinter = "-14.5",
        FeuchteWinter = "80",
        Heizgradtage = "5100",
        Quelle = "eigene Messreihe",
    };

    // ── Ablage ─────────────────────────────────────────────

    [Fact]
    public void Store_WithoutFile_IsEmpty()
    {
        Assert.Empty(KlimadatenStore.LoadAll());
        Assert.False(new KlimadatenViewModel().HatStationen);
    }

    [Fact]
    public void Store_KeepsTheEnteredStations()
    {
        KlimadatenStore.SaveAll(new[] { Standort("Musterberg").ToDto(), Standort("Mustertal", "AT").ToDto() });

        var loaded = KlimadatenStore.LoadAll();

        Assert.Equal(2, loaded.Count);
        Assert.Equal("Musterberg", loaded[0].Name);
        Assert.Equal("CH", loaded[0].Land);
        Assert.Equal(1500, loaded[0].HoeheM!.Value, 6);
        Assert.Equal(27.5, loaded[0].TempSommer_C!.Value, 6);
        Assert.Equal(45, loaded[0].FeuchteSommer_Pct!.Value, 6);
        Assert.Equal(-14.5, loaded[0].TempWinter_C!.Value, 6);
        Assert.Equal(80, loaded[0].FeuchteWinter_Pct!.Value, 6);
        Assert.Equal(5100, loaded[0].Heizgradtage_Kd!.Value, 6);
        Assert.Equal("eigene Messreihe", loaded[0].Quelle);
        Assert.Equal("AT", loaded[1].Land);
    }

    [Fact]
    public void Store_DamagedFile_IsTreatedAsEmpty()
    {
        File.WriteAllText(_file, "{ kein gültiges JSON");

        Assert.Empty(KlimadatenStore.LoadAll());
    }

    // ── Zeile ──────────────────────────────────────────────

    [Theory]
    [InlineData("27,5", 27.5)]
    [InlineData("27.5", 27.5)]
    [InlineData(" -8 ", -8.0)]
    public void Station_AcceptsCommaAndPoint(string text, double expected)
    {
        var s = new KlimaStation { TempSommer = text };

        Assert.Equal(expected, s.TempSommer_Wert!.Value, 6);
    }

    [Fact]
    public void Station_EmptyFieldsStayEmpty()
    {
        var s = new KlimaStation { Name = "Musterberg" };

        Assert.Null(s.TempSommer_Wert);
        Assert.Null(s.Heizgradtage_Wert);
        Assert.False(s.IstLeer);
        Assert.True(new KlimaStation().IstLeer);

        var back = KlimaStation.FromDto(s.ToDto());
        Assert.Equal("", back.TempSommer);
        Assert.Equal("", back.Heizgradtage);
    }

    [Fact]
    public void Station_DisplayName()
    {
        Assert.Equal("Musterberg (CH)", Standort("Musterberg").Anzeigename);
        Assert.Equal("Musterberg", new KlimaStation { Name = " Musterberg " }.Anzeigename);
    }

    // ── Liste im Dialog ────────────────────────────────────

    [Fact]
    public void List_AddRemoveAndSave()
    {
        var vm = new KlimadatenViewModel();
        Assert.False(vm.StationEntfernenCommand.CanExecute(null));

        vm.StationHinzufuegenCommand.Execute(null);                 // bleibt leer → wird nicht gespeichert
        vm.StationHinzufuegenCommand.Execute(null);
        vm.Selected!.Name = "Musterberg";
        vm.Selected.Heizgradtage = "4800";
        vm.StationHinzufuegenCommand.Execute(null);
        vm.Selected!.Name = "Mustertal";

        Assert.True(vm.HatStationen);
        Assert.True(vm.StationEntfernenCommand.CanExecute(null));

        vm.StationEntfernenCommand.Execute(null);                   // «Mustertal» wieder löschen
        Assert.Equal("Musterberg", vm.Selected!.Name);

        vm.Speichern();

        var reopened = new KlimadatenViewModel();
        var only = Assert.Single(reopened.Stationen);
        Assert.Equal("Musterberg", only.Name);
        Assert.Equal(4800, only.Heizgradtage_Wert!.Value, 6);
    }

    // ── Standort zur Postleitzahl ──────────────────────────

    [Fact]
    public void Lookup_WithoutOwnStations_FindsNothing()
    {
        Assert.Null(PlzLookupService.FindNearestStation("Davos Platz", "7270", Array.Empty<KlimaStation>()));
        Assert.Null(PlzLookupService.FindNearestStation("Davos Platz", "7270"));    // leere Ablage
    }

    [Fact]
    public void Lookup_FindsTheOwnStationByName()
    {
        var eigene = new[] { Standort("Musterberg"), Standort("Davos") };

        Assert.Same(eigene[1], PlzLookupService.FindNearestStation("Davos", "7270", eigene));
        Assert.Same(eigene[1], PlzLookupService.FindNearestStation("Davos Platz", "7270", eigene));
    }

    [Fact]
    public void Lookup_FindsTheOwnStationByPostalCode()
    {
        var eigene = new[] { Standort("Musterberg"), Standort("Davos") };

        Assert.Same(eigene[1], PlzLookupService.FindNearestStation(null, "7299", eigene));
    }

    [Fact]
    public void Lookup_IgnoresStationsWithoutName()
    {
        var eigene = new[] { new KlimaStation { TempSommer = "30" } };

        Assert.Null(PlzLookupService.FindNearestStation("Davos Platz", "7270", eigene));
        Assert.Null(PlzLookupService.FindNearestStation(null, "7270", eigene));
    }

    // ── Übernahme ins Projekt über die Postleitzahl ────────

    [Fact]
    public void PostalCode_AppliesTheOwnStation()
    {
        KlimadatenStore.SaveAll(new[] { Standort("Davos").ToDto() });
        KlimaStation? resolved = null;
        var info = new AnlagenInfoViewModel { OnKlimaStationResolved = s => resolved = s };

        info.Plz = "7270";

        Assert.NotNull(resolved);
        Assert.Equal("Davos", resolved!.Name);
        Assert.Equal(-14.5, resolved.TempWinter_Wert!.Value, 6);
        Assert.Equal(5100, resolved.Heizgradtage_Wert!.Value, 6);
    }

    [Fact]
    public void PostalCode_WithoutOwnStations_OnlySetsThePlace()
    {
        KlimaStation? resolved = null;
        var info = new AnlagenInfoViewModel { OnKlimaStationResolved = s => resolved = s };

        info.Plz = "7270";

        Assert.Null(resolved);
        Assert.Equal("Davos Platz", info.AnlagenStandort);
        Assert.DoesNotContain("(", info.PlzHint ?? "");
    }
}
