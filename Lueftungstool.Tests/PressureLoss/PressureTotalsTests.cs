using System.Linq;
using Lueftungstool.Core.PressureLoss;
using Lueftungstool.Core.Psychrometrics;
using Lueftungstool.Wpf.Factories;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.ViewModels;
using Lueftungstool.Wpf.ViewModels.Reporting;

namespace Lueftungstool.Tests.PressureLoss;

/// <summary>
/// Ein Gesamtdruck je Luftseite für alle Stellen: Druckverlust-Tab, Ventilator im Schema,
/// Druckverlauf, energetische Bewertung und Bericht. Die Anzeigeoption «Apparate in der
/// Tabelle anzeigen» ändert daran nichts.
/// </summary>
public class PressureTotalsTests
{
    private sealed record Plant(
        SchemaViewModel Vm,
        DeviceViewModel Filter,
        DeviceViewModel SupplyFan,
        DeviceViewModel ExhaustFan);

    private static DeviceViewModel Device(int id, Medium medium, ApparatTyp typ, double x, string? dpPa = null)
    {
        var dev = new DeviceViewModel(id, medium, $"{typ} {id}", x, 0)
        {
            Typ = typ,
            Width = 40,
            Height = 40,
            IncludePressure = true,
            ActiveSummer = true,
            ActiveWinter = true,
        };
        if (dpPa != null) dev.Params["dp_Pa"] = dpPa;
        return dev;
    }

    /// <summary>
    /// Zu-/Abluftanlage mit 3000 m³/h: Filter 100 Pa in der Aussenluft, Erhitzer 40 Pa und
    /// Ventilator in der Zuluft, Filter 60 Pa in der Abluft und Ventilator in der Fortluft.
    /// Dazu je Seite ein Kanalstück.
    /// </summary>
    private static Plant BuildPlant()
    {
        var vm = new SchemaViewModel();
        vm.Volumenstrom_m3h = 3000;
        vm.StartAussenluft = Psychrometrics.StateFromTRh(-8, 80, 400);
        vm.StartAbluft = Psychrometrics.StateFromTRh(22, 40, 400);

        var filter = Device(1, Medium.Aussenluft, ApparatTyp.Filter, 200, "100");
        var heater = Device(2, Medium.Zuluft, ApparatTyp.Lufterhitzer, 900, "40");
        var supplyFan = Device(3, Medium.Zuluft, ApparatTyp.Ventilator, 1000);
        var exhaustFilter = Device(4, Medium.Abluft, ApparatTyp.Filter, 1000, "60");
        var exhaustFan = Device(5, Medium.Fortluft, ApparatTyp.Ventilator, 300);

        foreach (var dev in new[] { filter, heater, supplyFan, exhaustFilter, exhaustFan })
            vm.Devices.Add(dev);

        foreach (var row in new[] { vm.DuctLoss.SupplySegments[0], vm.DuctLoss.ExhaustSegments[0] })
        {
            row.ItemType = DuctItemType.Kanal;
            row.WidthM = 0.5;
            row.HeightM = 0.3;
            row.LengthM = 25;
            row.ZetaSum = 3;
        }

        vm.Recalculate();
        return new Plant(vm, filter, supplyFan, exhaustFan);
    }

    /// <summary>Summe aller Druckverluste im Verlauf (der Ventilator-Punkt trägt die Druckerhöhung).</summary>
    private static double LossInProfile(SchemaViewModel vm, string profileName)
    {
        vm.SelectedPressureProfileName = vm.PressureProfileChoices.Single(c => c.StartsWith(profileName));
        return vm.SelectedPressureProfile.Where(p => !p.IsFan).Sum(p => -p.dP_Pa);
    }

    // ── Aufteilung ───────────────────────────────────────────────────────

    [Fact]
    public void Totals_SplitIntoNetworkAndDevices()
    {
        var p = BuildPlant();
        var duct = p.Vm.DuctLoss;

        Assert.Equal(140.0, duct.DeviceSupplyPa, 6);    // Filter 100 + Erhitzer 40, Ventilator zählt nicht
        Assert.Equal(60.0, duct.DeviceExhaustPa, 6);
        Assert.True(duct.NetworkSupplyPa > 1.0);
        Assert.True(duct.NetworkExhaustPa > 1.0);
        Assert.Equal(duct.NetworkSupplyPa + duct.DeviceSupplyPa, duct.TotalSupplyPa, 6);
        Assert.Equal(duct.NetworkExhaustPa + duct.DeviceExhaustPa, duct.TotalExhaustPa, 6);
    }

    // ── Ventilator im Schema ─────────────────────────────────────────────

    [Fact]
    public void Fan_ShowsTheTotalPressureOfItsAirSide()
    {
        var p = BuildPlant();

        Assert.Equal(p.Vm.DuctLoss.TotalSupplyPa, p.SupplyFan.RequiredDpPa, 6);
        Assert.Equal(p.Vm.DuctLoss.TotalExhaustPa, p.ExhaustFan.RequiredDpPa, 6);

        // nicht nur die Apparate des eigenen Mediums (früher 40 Pa bzw. 0 Pa)
        Assert.True(p.SupplyFan.RequiredDpPa > 140.0);
        Assert.Contains($"Δp {p.Vm.DuctLoss.TotalSupplyPa:0} Pa", p.SupplyFan.ParamsSummary);
    }

    [Fact]
    public void Fan_FollowsChangesInThePressureLossTab()
    {
        var p = BuildPlant();
        var before = p.SupplyFan.RequiredDpPa;

        p.Vm.DuctLoss.SupplySegments.Last().LengthM = 60;      // längerer Kanal, kein Schema-Recalc

        Assert.True(p.SupplyFan.RequiredDpPa > before);
        Assert.Equal(p.Vm.DuctLoss.TotalSupplyPa, p.SupplyFan.RequiredDpPa, 6);

        p.Vm.DuctLoss.WrgDpPa = 120;

        Assert.Equal(p.Vm.DuctLoss.TotalSupplyPa, p.SupplyFan.RequiredDpPa, 6);
        Assert.Equal(p.Vm.DuctLoss.TotalExhaustPa, p.ExhaustFan.RequiredDpPa, 6);
    }

    [Fact]
    public void Fan_TwoFansInSeries_ShareThePressure()
    {
        var p = BuildPlant();
        var second = Device(6, Medium.Aussenluft, ApparatTyp.Ventilator, 400);
        p.Vm.Devices.Add(second);
        p.Vm.Recalculate();

        var total = p.Vm.DuctLoss.TotalSupplyPa;
        Assert.Equal(total / 2.0, p.SupplyFan.RequiredDpPa, 6);
        Assert.Equal(total / 2.0, second.RequiredDpPa, 6);
    }

    // ── Anzeigeoption ────────────────────────────────────────────────────

    [Fact]
    public void HidingDevices_ChangesNeitherTotalNorFanNorEnergy()
    {
        var p = BuildPlant();
        var duct = p.Vm.DuctLoss;

        p.Vm.EnergyReport.Recalc();
        var total = duct.TotalSupplyPa;
        var fan = p.SupplyFan.RequiredDpPa;
        var fanEnergy = p.Vm.EnergyReport.FanEnergy;
        var sfp = p.Vm.EnergyReport.SfpValue;
        Assert.True(fanEnergy > 0);

        duct.IncludeApparate = false;
        p.Vm.Recalculate();
        p.Vm.EnergyReport.Recalc();

        Assert.Equal(total, duct.TotalSupplyPa, 6);
        Assert.Equal(fan, p.SupplyFan.RequiredDpPa, 6);
        Assert.Equal(fanEnergy, p.Vm.EnergyReport.FanEnergy, 6);
        Assert.Equal(sfp, p.Vm.EnergyReport.SfpValue, 6);
    }

    // ── Druckverlauf ─────────────────────────────────────────────────────

    [Fact]
    public void Profile_EndsAtTheSameTotalAsThePressureLossTab()
    {
        var p = BuildPlant();

        Assert.Equal(p.Vm.DuctLoss.TotalSupplyPa, LossInProfile(p.Vm, "Zuluft"), 6);
        Assert.Equal(p.Vm.DuctLoss.TotalExhaustPa, LossInProfile(p.Vm, "Abluft"), 6);
    }

    [Fact]
    public void Profile_ContainsEachSchemaDeviceOnlyOnce()
    {
        var p = BuildPlant();
        p.Vm.SelectedPressureProfileName = p.Vm.PressureProfileChoices.Single(c => c.StartsWith("Zuluft"));

        var profile = p.Vm.SelectedPressureProfile;

        Assert.Single(profile, pt => pt.DeviceId == p.Filter.Id);
        Assert.DoesNotContain(profile, pt => pt.Label.StartsWith("Gerät #"));
    }

    [Fact]
    public void Profile_IncludesTheWrgPressureDrop()
    {
        var p = BuildPlant();
        p.Vm.DuctLoss.WrgDpPa = 120;

        Assert.Equal(p.Vm.DuctLoss.TotalSupplyPa, LossInProfile(p.Vm, "Zuluft"), 6);
        Assert.Equal(p.Vm.DuctLoss.TotalExhaustPa, LossInProfile(p.Vm, "Abluft"), 6);
    }

    [Fact]
    public void Profile_FanRaisesThePressureByTheTotal()
    {
        var p = BuildPlant();
        p.Vm.SelectedPressureProfileName = p.Vm.PressureProfileChoices.Single(c => c.StartsWith("Zuluft"));

        var profile = p.Vm.SelectedPressureProfile;
        var fanPoint = profile.Single(pt => pt.IsFan);

        Assert.Equal(p.Vm.DuctLoss.TotalSupplyPa, fanPoint.dP_Pa, 6);
        Assert.Equal(0.0, profile[^1].P_Pa, 6);       // am Austritt wieder Umgebungsdruck
    }

    [Fact]
    public void Profile_HidingDevices_DoesNotChangeIt()
    {
        var p = BuildPlant();
        var before = LossInProfile(p.Vm, "Zuluft");

        p.Vm.DuctLoss.IncludeApparate = false;

        Assert.Equal(before, LossInProfile(p.Vm, "Zuluft"), 6);
    }

    // ── Bericht ──────────────────────────────────────────────────────────

    [Fact]
    public void Report_HiddenDevices_AreNotListedButStillCounted()
    {
        var p = BuildPlant();
        var duct = p.Vm.DuctLoss;

        var shown = ReportContextFactory.BuildDuctLossSnapshot(p.Vm);
        Assert.Contains(shown.Supply, r => r.IsAuto);

        duct.IncludeApparate = false;
        var hidden = ReportContextFactory.BuildDuctLossSnapshot(p.Vm);

        Assert.DoesNotContain(hidden.Supply, r => r.IsAuto);
        Assert.Equal(shown.TotalSupplyPa, hidden.TotalSupplyPa, 6);
        Assert.Equal(duct.NetworkSupplyPa, hidden.NetworkSupplyPa, 6);
        Assert.Equal(140.0, hidden.DeviceSupplyPa, 6);
        Assert.Equal(hidden.NetworkSupplyPa + hidden.DeviceSupplyPa, hidden.TotalSupplyPa, 6);
    }

    [Fact]
    public void Report_TotalLine_ShowsTheSplitOnlyWhenThereAreDevices()
    {
        Assert.Equal(
            "Total Zuluft: 400 Pa (Kanalnetz Δp ext. 260 Pa + Apparate/WRG 140 Pa)",
            MigraDocReportComposer.FormatDuctTotal("Total Zuluft", 260, 140, 400));

        Assert.Equal(
            "Total Zuluft: 260 Pa",
            MigraDocReportComposer.FormatDuctTotal("Total Zuluft", 260, 0, 260));
    }
}
