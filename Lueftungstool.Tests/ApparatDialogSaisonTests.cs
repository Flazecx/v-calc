using System.Collections.Generic;
using System.Linq;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.ViewModels;
using Psy = Lueftungstool.Core.Psychrometrics.Psychrometrics;

namespace Lueftungstool.Tests;

/// <summary>
/// Der Apparate-Dialog und die saisonalen Werte (Austrittstemperatur des Erhitzers,
/// Wirkungsgrad des Kühlers, Werte des Befeuchters): Was im Dialog eingetragen wird, muss in
/// der Rechnung ankommen – für die Jahreszeit, für die der Dialog geöffnet wurde.
/// </summary>
public class ApparatDialogSaisonTests
{
    private static List<FeldDef> Felder(ApparatTyp typ)
        => SchemaViewModel.APPARAT_FELDER.TryGetValue(typ, out var defs) ? defs : new List<FeldDef>();

    private static DeviceViewModel Erhitzer(int id = 1)
        => new(id, Medium.Zuluft, "Erhitzer", 600, 0)
        {
            Typ = ApparatTyp.Lufterhitzer,
            Width = 40,
            Height = 40,
            ActiveSummer = true,
            ActiveWinter = true,
        };

    private static void Eintragen(DeviceEditViewModel dialog, string key, string wert)
        => dialog.Fields.Single(f => f.Key == key).Value = wert;

    private static string? Angezeigt(DeviceEditViewModel dialog, string key)
        => dialog.Fields.Single(f => f.Key == key).Value;

    // ── Eingabe kommt an ──────────────────────────────────────────────

    [Fact]
    public void OutletTemperature_EnteredInTheDialog_IsStoredForTheSeason()
    {
        var dev = Erhitzer();
        var dialog = new DeviceEditViewModel(dev, Felder, useWinter: true);

        Eintragen(dialog, "t_out", "18");
        dialog.ApplyToDevice();

        Assert.Equal("18", dev.ParamsWinter["t_out"]);
        Assert.False(dev.ParamsSummer.ContainsKey("t_out"));   // der Sommer bleibt unberührt
    }

    [Fact]
    public void OutletTemperature_EnteredInSummer_IsStoredForSummer()
    {
        var dev = Erhitzer();
        var dialog = new DeviceEditViewModel(dev, Felder, useWinter: false);

        Eintragen(dialog, "t_out", "16");
        dialog.ApplyToDevice();

        Assert.Equal("16", dev.ParamsSummer["t_out"]);
        Assert.False(dev.ParamsWinter.ContainsKey("t_out"));
    }

    [Fact]
    public void OutletTemperature_EnteredInTheDialog_IsWhatThePlantCalculatesWith()
    {
        // Früher ging die Eingabe verloren und die Anlage rechnete mit dem Startwert 21 °C.
        var vm = new SchemaViewModel();
        Assert.True(vm.ApplyAnlagenArt(AnlagenArt.ZuUndAbluft));
        vm.UseWinter = true;
        vm.WrgEnabled = false;
        vm.SupplyVdot_m3h = 3000;
        vm.ExtractVdot_m3h = 3000;
        vm.StartAussenluft = Psy.StateFromTRh(-8, 80, 400);
        vm.StartAbluft = Psy.StateFromTRh(22, 40, 400);

        var dev = Erhitzer();
        var dialog = new DeviceEditViewModel(dev, Felder, useWinter: vm.UseWinter);
        Eintragen(dialog, "t_out", "18");
        dialog.ApplyToDevice();

        vm.Devices.Add(dev);
        vm.Recalculate();

        Assert.Equal(18.0, dev.OutletState!.Value.T_C, 6);
    }

    [Fact]
    public void CoolerEfficiency_EnteredInTheDialog_IsStoredForTheSeason()
    {
        var dev = new DeviceViewModel(1, Medium.Zuluft, "Kühler", 600, 0)
        {
            Typ = ApparatTyp.Luftkuehler, Width = 40, Height = 40, ActiveSummer = true, ActiveWinter = true,
        };
        var dialog = new DeviceEditViewModel(dev, Felder, useWinter: false);

        Eintragen(dialog, "eps", "65");
        dialog.ApplyToDevice();

        Assert.Equal("65", dev.ParamsSummer["eps"]);
    }

    [Fact]
    public void ValueThatIsNotSeasonal_GoesToTheBaseValues()
    {
        var dev = Erhitzer();
        var dialog = new DeviceEditViewModel(dev, Felder, useWinter: true);

        Eintragen(dialog, "tw_vl", "55");
        dialog.ApplyToDevice();

        Assert.Equal("55", dev.Params["tw_vl"]);
        Assert.False(dev.ParamsWinter.ContainsKey("tw_vl"));
    }

    // ── Die andere Jahreszeit bleibt, wie sie war ───────────────────────────

    [Fact]
    public void ConfirmingTheDialog_DoesNotChangeTheOtherSeason()
    {
        // Basis 25 °C gilt für beide Jahreszeiten. Dialog im Winter bestätigt, ohne etwas zu
        // ändern: Der Sommer muss weiter mit 25 °C rechnen (früher sprang die Basis auf 21 °C).
        var dev = Erhitzer();
        dev.Params["t_out"] = "25";
        var dialog = new DeviceEditViewModel(dev, Felder, useWinter: true);

        Assert.Equal("25", Angezeigt(dialog, "t_out"));
        dialog.ApplyToDevice();

        Assert.Equal("25", dev.Params["t_out"]);
        Assert.Equal("25", dev.ParamsWinter["t_out"]);

        dev.UseWinterContext = false;
        Assert.Equal("25", dev.GetParamActive("t_out"));
    }

    [Fact]
    public void WinterValue_DoesNotLeakIntoSummer()
    {
        var dev = Erhitzer();
        dev.Params["t_out"] = "25";
        var dialog = new DeviceEditViewModel(dev, Felder, useWinter: true);

        Eintragen(dialog, "t_out", "18");
        dialog.ApplyToDevice();

        dev.UseWinterContext = true;
        Assert.Equal("18", dev.GetParamActive("t_out"));
        dev.UseWinterContext = false;
        Assert.Equal("25", dev.GetParamActive("t_out"));
    }

    [Fact]
    public void EmptyField_RemovesTheSeasonValue_SoThatTheBaseValueApplies()
    {
        var dev = Erhitzer();
        dev.Params["t_out"] = "25";
        dev.ParamsWinter["t_out"] = "18";
        var dialog = new DeviceEditViewModel(dev, Felder, useWinter: true);

        Eintragen(dialog, "t_out", "");
        dialog.ApplyToDevice();

        Assert.False(dev.ParamsWinter.ContainsKey("t_out"));
        dev.UseWinterContext = true;
        Assert.Equal("25", dev.GetParamActive("t_out"));
    }

    // ── Der Dialog zeigt die Jahreszeit, in die er schreibt ───────────────────

    [Fact]
    public void Dialog_ShowsTheValueOfTheSeasonItWasOpenedFor()
    {
        // Der Kontext des Apparats steht (noch) auf Sommer, der Dialog wird für den Winter
        // geöffnet: gezeigt und geschrieben wird der Winter.
        var dev = Erhitzer();
        dev.ParamsWinter["t_out"] = "30";
        dev.ParamsSummer["t_out"] = "15";
        dev.UseWinterContext = false;

        var winter = new DeviceEditViewModel(dev, Felder, useWinter: true);
        var sommer = new DeviceEditViewModel(dev, Felder, useWinter: false);

        Assert.Equal("30", Angezeigt(winter, "t_out"));
        Assert.Equal("15", Angezeigt(sommer, "t_out"));
    }

    [Fact]
    public void Dialog_ReopenedAfterAnEntry_ShowsTheEntry()
    {
        var dev = Erhitzer();
        var dialog = new DeviceEditViewModel(dev, Felder, useWinter: true);
        Eintragen(dialog, "t_out", "18");
        dialog.ApplyToDevice();

        var erneut = new DeviceEditViewModel(dev, Felder, useWinter: true);

        Assert.Equal("18", Angezeigt(erneut, "t_out"));
    }

    // ── Jahreszeit neuer und geladener Apparate ─────────────────────────────

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DeviceAddedToThePlant_ShowsTheSeasonOfThePlant(bool winter)
    {
        var vm = new SchemaViewModel { UseWinter = winter };
        var dev = Erhitzer();
        dev.ParamsWinter["t_out"] = "30";
        dev.ParamsSummer["t_out"] = "15";

        vm.Devices.Add(dev);

        Assert.Equal(winter, dev.UseWinterContext);
        Assert.Equal(winter ? "30" : "15", dev.GetParamActive("t_out"));
    }

    [Fact]
    public void LoadedPlant_InWinter_ShowsWinterValuesOnItsDevices()
    {
        var quelle = new SchemaViewModel { UseWinter = true };
        var dev = Erhitzer();
        dev.ParamsWinter["t_out"] = "30";
        dev.ParamsSummer["t_out"] = "15";
        quelle.Devices.Add(dev);

        var geladen = new SchemaViewModel();
        geladen.ApplySchemaDto(quelle.ToSchemaDto());

        var erhitzer = geladen.Devices.Single(d => d.Typ == ApparatTyp.Lufterhitzer);
        Assert.True(geladen.UseWinter);
        Assert.True(erhitzer.UseWinterContext);
        Assert.Equal("30", erhitzer.GetParamActive("t_out"));
    }
}

/// <summary>
/// Wetterschutzgitter im Apparate-Dialog: Ohne eigene Eingabe wird mit dem Volumenstrom gerechnet,
/// den die Anlage an dieser Stelle führt – nicht mit einem festen Startwert.
/// </summary>
public class WetterschutzgitterDialogTests
{
    private static List<FeldDef> Felder(ApparatTyp typ)
        => SchemaViewModel.APPARAT_FELDER.TryGetValue(typ, out var defs) ? defs : new List<FeldDef>();

    private static DeviceViewModel Gitter()
        => new(1, Medium.Aussenluft, "Wetterschutzgitter", 0, 0)
        {
            Typ = ApparatTyp.Wetterschutzgitter,
            Width = 40,
            Height = 40,
            ActiveSummer = true,
            ActiveWinter = true,
        };

    private static DeviceEditViewModel Dialog(double anlage_m3h)
        => new(Gitter(), Felder, useWinter: true) { AnlagenVolumenstrom_m3h = anlage_m3h };

    private static void Eintragen(DeviceEditViewModel dialog, string key, string wert)
        => dialog.Fields.Single(f => f.Key == key).Value = wert;

    [Fact]
    public void NeuesGitter_HatKeinenFestenVolumenstrom()
    {
        var dialog = Dialog(1200);

        Assert.Equal("", dialog.Fields.Single(f => f.Key == "vdot_m3h").Value);
    }

    [Fact]
    public void OhneEigeneEingabe_RechnetMitDemVolumenstromDerAnlage()
    {
        var dialog = Dialog(1800);      // 0.5 m³/s
        Eintragen(dialog, "velocity_ms", "2.5");
        Eintragen(dialog, "free_area_factor", "0.5");

        var text = dialog.WeatherHoodResultsText;

        Assert.Contains("1800 m³/h  (Volumenstrom der Anlage)", text);
        Assert.Contains("A_frei   = 0.200 m²", text);       // 0.5 / 2.5
        Assert.Contains("A_brutto = 0.400 m²", text);       // 0.2 / 0.5
        Assert.Contains("w_Anström = 1.25 m/s", text);      // 2.5 · 0.5
        Assert.DoesNotContain("⚠", text);
    }

    [Fact]
    public void EigeneEingabe_GiltUndNenntDieAbweichungZurAnlage()
    {
        var dialog = Dialog(1800);
        Eintragen(dialog, "vdot_m3h", "3600");
        Eintragen(dialog, "velocity_ms", "2,5");             // Dezimalkomma
        Eintragen(dialog, "free_area_factor", "0.5");

        var text = dialog.WeatherHoodResultsText;

        Assert.Contains("3600 m³/h  (eigene Eingabe)", text);
        Assert.Contains("A_frei   = 0.400 m²", text);
        Assert.Contains("⚠ Die Anlage führt an dieser Stelle 1800 m³/h", text);
    }

    [Fact]
    public void EigeneEingabeGleichDerAnlage_OhneHinweis()
    {
        var dialog = Dialog(1800);
        Eintragen(dialog, "vdot_m3h", "1800");

        Assert.DoesNotContain("⚠", dialog.WeatherHoodResultsText);
    }

    [Fact]
    public void OhneAnlagenwertUndOhneEingabe_SagtWasFehlt()
    {
        var dialog = Dialog(0);

        Assert.Contains("Volumenstrom der Anlage ist noch nicht bekannt", dialog.WeatherHoodResultsText);
    }

    [Theory]
    [InlineData("vdot_m3h", "abc", "Volumenstrom")]
    [InlineData("velocity_ms", "0", "Geschwindigkeit")]
    [InlineData("free_area_factor", "1.2", "Freiflächen-Faktor")]
    public void UngueltigeEingabe_WirdBenannt(string feld, string wert, string erwartet)
    {
        var dialog = Dialog(1800);
        Eintragen(dialog, feld, wert);

        Assert.Contains("Ungültige Eingabe: " + erwartet, dialog.WeatherHoodResultsText);
    }

    [Fact]
    public void Schema_LiefertDenVolumenstromAmOrtDesGitters()
    {
        var schema = new SchemaViewModel { Volumenstrom_m3h = 2400 };
        var gitter = Gitter();
        schema.Devices.Add(gitter);

        Assert.Equal(2400, schema.VolumeFlowAt(gitter), 6);
    }
}
