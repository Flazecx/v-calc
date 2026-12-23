using Lueftungstool.Core.PressureLoss;
using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Tests;

/// <summary>
/// Issue #450: Die Checkbox «Apparate in der Tabelle anzeigen» blendet die aus dem Schema
/// übernommenen Apparate-Zeilen aus. Das ist eine reine Anzeige: der externe Druckverlust
/// (Kanalnetz) und der Gesamtdruck werden immer beide geführt und hängen nicht am Häkchen.
/// </summary>
public class IncludeApparateTests
{
    private static DuctSegmentViewModel Kanal() => new()
    {
        ItemType = DuctItemType.Kanal,
        VdotM3h = 3000,
        WidthM = 0.8,
        HeightM = 0.6,
        LengthM = 10,
    };

    /// <summary>Ein Kanalstück und ein aus dem Schema übernommener Apparat mit 150 Pa.</summary>
    private static DuctLossViewModel WithKanalUndApparat(out DuctSegmentViewModel apparat)
    {
        var vm = new DuctLossViewModel();
        vm.SupplySegments.Clear();
        vm.SupplySegments.Add(Kanal());

        apparat = new DuctSegmentViewModel
        {
            ItemType = DuctItemType.Geraet,
            IsAutoFromSchema = true,
            SourceDeviceId = 1,
            DeviceDpPa = 150,
        };
        vm.SupplySegments.Add(apparat);
        return vm;
    }

    [Fact]
    public void Summen_SindGetrenntNachKanalnetzUndApparaten()
    {
        var vm = WithKanalUndApparat(out var apparat);
        vm.RecalcAll();

        Assert.Equal(150.0, apparat.DpTotalPa);
        Assert.Equal(150.0, vm.DeviceSupplyPa, 6);
        Assert.True(vm.NetworkSupplyPa > 0);
        Assert.Equal(vm.NetworkSupplyPa + vm.DeviceSupplyPa, vm.TotalSupplyPa, 6);
    }

    [Fact]
    public void ApparateAusgeblendet_GesamtdruckBleibtGleich()
    {
        var vm = WithKanalUndApparat(out var apparat);
        vm.RecalcAll();
        var gesamt = vm.TotalSupplyPa;
        var netz = vm.NetworkSupplyPa;

        vm.IncludeApparate = false;

        Assert.Equal(gesamt, vm.TotalSupplyPa, 6);
        Assert.Equal(netz, vm.NetworkSupplyPa, 6);
        Assert.Equal(150.0, vm.DeviceSupplyPa, 6);
        Assert.Equal(150.0, apparat.DpTotalPa);       // die Zeile behält ihren Wert
        Assert.Equal(150.0, gesamt - netz, 6);        // Δp ext. = Gesamt ohne Apparate
    }

    [Fact]
    public void ApparateAusgeblendet_LaufendeSummeZaehltNurSichtbareZeilen()
    {
        var vm = WithKanalUndApparat(out var apparat);
        var kanal = vm.SupplySegments[0];

        // Apparat vor den Kanal stellen, damit er die laufende Summe des Kanals beeinflussen würde
        vm.SupplySegments.Move(1, 0);
        vm.RecalcAll();
        Assert.Equal(vm.TotalSupplyPa, kanal.CumSumPa!.Value, 6);

        vm.IncludeApparate = false;

        Assert.False(vm.IsRowVisible(apparat));
        Assert.True(vm.IsRowVisible(kanal));
        Assert.Equal(vm.NetworkSupplyPa, kanal.CumSumPa!.Value, 6);
    }

    [Fact]
    public void ManuellerEinzelverlust_GehoertZumKanalnetz_UndBleibtSichtbar()
    {
        // Von Hand eingetragene Zeile vom Typ «Gerät», z. B. ein Luftauslass im Netz.
        var vm = new DuctLossViewModel();
        vm.SupplySegments.Clear();
        vm.SupplySegments.Add(Kanal());
        vm.RecalcAll();
        var nurKanal = vm.NetworkSupplyPa;

        var auslass = new DuctSegmentViewModel { ItemType = DuctItemType.Geraet, DeviceDpPa = 40 };
        vm.SupplySegments.Add(auslass);
        vm.IncludeApparate = false;

        Assert.True(vm.IsRowVisible(auslass));
        Assert.Equal(nurKanal + 40.0, vm.NetworkSupplyPa, 6);
        Assert.Equal(0.0, vm.DeviceSupplyPa, 6);
        Assert.Equal(vm.NetworkSupplyPa, vm.TotalSupplyPa, 6);
    }

    [Fact]
    public void WrgDruckverlust_ZaehltZuDenApparaten_AufBeidenSeiten()
    {
        var vm = WithKanalUndApparat(out _);
        vm.RecalcAll();
        var netzZuluft = vm.NetworkSupplyPa;
        var netzAbluft = vm.NetworkExhaustPa;

        vm.WrgDpPa = 80;

        Assert.Equal(netzZuluft, vm.NetworkSupplyPa, 6);
        Assert.Equal(230.0, vm.DeviceSupplyPa, 6);
        Assert.Equal(netzZuluft + 230.0, vm.TotalSupplyPa, 6);

        Assert.Equal(netzAbluft, vm.NetworkExhaustPa, 6);
        Assert.Equal(80.0, vm.DeviceExhaustPa, 6);
        Assert.Equal(netzAbluft + 80.0, vm.TotalExhaustPa, 6);
    }

    [Fact]
    public void IncludeApparate_ToggleLoestNeuberechnungAus()
    {
        var vm = WithKanalUndApparat(out _);
        vm.RecalcAll();
        var revision = vm.DuctLossRevision;

        // Nur das Umlegen der Checkbox – ohne expliziten RecalcAll-Aufruf.
        vm.IncludeApparate = false;

        Assert.True(vm.DuctLossRevision > revision);
    }
}
