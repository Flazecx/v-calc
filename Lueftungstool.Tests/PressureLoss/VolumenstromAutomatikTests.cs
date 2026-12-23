using System.Linq;
using System.Text.Json;
using Lueftungstool.Core.PressureLoss;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Persistence;
using Lueftungstool.Wpf.ViewModels;
using Psy = Lueftungstool.Core.Psychrometrics.Psychrometrics;

namespace Lueftungstool.Tests;

/// <summary>
/// Volumenstrom in der Druckverlust-Tabelle: Zeilen mit Automatik folgen dem Volumenstrom
/// der Anlage, die Automatik wird je Zeile gespeichert, und ein Hinweis meldet, wenn die
/// Tabelle nicht mehr zum Volumenstrom der Anlage passt.
/// </summary>
public class VolumenstromAutomatikTests
{
    // ── Tabelle allein ───────────────────────────────────────────────────

    /// <summary>Kanalstück mit von Hand eingetragenem Volumenstrom (Automatik aus).</summary>
    private static DuctSegmentViewModel Hand(double vdotM3h, bool ausLeitungsnetz = false) => new()
    {
        ItemType = DuctItemType.Kanal,
        VdotM3h = vdotM3h,
        WidthM = 0.6,
        HeightM = 0.4,
        LengthM = 10,
        IsFromLeitungsnetz = ausLeitungsnetz,
    };

    private static DuctLossViewModel Table(double plantM3h, params DuctSegmentViewModel[] supplyRows)
    {
        var vm = new DuctLossViewModel();
        vm.SupplySegments.Clear();
        foreach (var r in supplyRows) vm.SupplySegments.Add(r);
        vm.ApplyDefaultVdot(plantM3h, plantM3h);
        return vm;
    }

    [Fact]
    public void NewRow_TakesThePlantVolumeFlowAndFollowsIt()
    {
        var vm = new DuctLossViewModel();
        vm.ApplyDefaultVdot(3000, 2500);

        vm.AddSupplyCommand.Execute(null);
        vm.AddExhaustCommand.Execute(null);
        var supply = vm.SupplySegments.Last();
        var exhaust = vm.ExhaustSegments.Last();

        Assert.True(supply.AutoVdot);
        Assert.Equal(3000, supply.VdotM3h, 6);
        Assert.Equal(2500, exhaust.VdotM3h, 6);

        vm.ApplyDefaultVdot(3600, 2800);

        Assert.Equal(3600, supply.VdotM3h, 6);
        Assert.Equal(2800, exhaust.VdotM3h, 6);
    }

    [Fact]
    public void TypedValue_SwitchesTheAutomaticOff()
    {
        var vm = Table(3000, new DuctSegmentViewModel { ItemType = DuctItemType.Kanal });
        var row = vm.SupplySegments[0];
        Assert.Equal(3000, row.VdotM3h, 6);

        row.VdotM3h = 1200;                                         // Teilstrecke von Hand
        vm.ApplyDefaultVdot(3600, 3600);

        Assert.False(row.AutoVdot);
        Assert.Equal(1200, row.VdotM3h, 6);
    }

    [Fact]
    public void SwitchingTheAutomaticOn_TakesThePlantVolumeFlowAgain()
    {
        var vm = Table(3000, Hand(1200));
        var row = vm.SupplySegments[0];

        row.AutoVdot = true;

        Assert.Equal(3000, row.VdotM3h, 6);

        vm.ApplySupplyVdot(3400);

        Assert.Equal(3400, row.VdotM3h, 6);
    }

    [Fact]
    public void SwitchingTheAutomaticOn_ExhaustRowTakesTheExhaustVolumeFlow()
    {
        var vm = new DuctLossViewModel();
        vm.ExhaustSegments.Clear();
        vm.ExhaustSegments.Add(Hand(900));
        vm.ApplyDefaultVdot(3000, 2400);

        vm.ExhaustSegments[0].AutoVdot = true;

        Assert.Equal(2400, vm.ExhaustSegments[0].VdotM3h, 6);
    }

    [Fact]
    public void Hint_IsEmpty_WhenTheTableFollowsThePlant()
    {
        var vm = Table(3000, new DuctSegmentViewModel { ItemType = DuctItemType.Kanal });

        Assert.Equal("", vm.VdotHinweisSupply);
        Assert.False(vm.VdotUebernehmenSupplyCommand.CanExecute(null));
    }

    [Fact]
    public void Hint_IsEmpty_ForPartialFlowsBesideAFullFlowRow()
    {
        // Hauptkanal mit vollem Volumenstrom, danach Teilstrecken – so ist die Tabelle gedacht
        var vm = Table(3000, Hand(3000), Hand(1800), Hand(600));

        Assert.Equal("", vm.VdotHinweisSupply);
    }

    [Fact]
    public void Hint_WhenNoRowCarriesThePlantVolumeFlow()
    {
        var vm = Table(3500, Hand(3000), Hand(3000), Hand(1200));

        Assert.Contains("Keine Zeile", vm.VdotHinweisSupply);
        Assert.Contains("3500", vm.VdotHinweisSupply);
        Assert.Contains("3000", vm.VdotHinweisSupply);
        Assert.Equal("", vm.VdotHinweisExhaust);
    }

    [Fact]
    public void Hint_WhenARowCarriesMoreThanThePlant()
    {
        var vm = Table(2500, Hand(3000), Hand(2500), Hand(1200));

        Assert.Contains("mehr Luft", vm.VdotHinweisSupply);
        Assert.Contains("2500", vm.VdotHinweisSupply);
    }

    [Fact]
    public void Hint_AppearsAndDisappearsWithThePlantVolumeFlow()
    {
        var vm = Table(3000, Hand(3000), Hand(1200));
        Assert.Equal("", vm.VdotHinweisSupply);

        vm.ApplySupplyVdot(3600);                                   // Anlage geändert, Tabelle nicht
        Assert.NotEqual("", vm.VdotHinweisSupply);

        vm.ApplySupplyVdot(3000);
        Assert.Equal("", vm.VdotHinweisSupply);
    }

    [Fact]
    public void Hint_IgnoresRowsWithFixedPressureLoss()
    {
        // Bei «Gerät» mit festem Δp geht der Volumenstrom nicht in die Rechnung ein
        var geraet = new DuctSegmentViewModel { ItemType = DuctItemType.Geraet, VdotM3h = 9000, DeviceDpPa = 80 };
        var vm = Table(3000, Hand(3000), geraet);

        Assert.Equal("", vm.VdotHinweisSupply);
    }

    [Fact]
    public void Hint_IsEmpty_ForAnAirSideThePlantDoesNotHave()
    {
        var vm = Table(3500, Hand(3000));
        Assert.NotEqual("", vm.VdotHinweisSupply);

        vm.SetAirSides(hasSupply: false, hasExhaust: true);

        Assert.Equal("", vm.VdotHinweisSupply);
    }

    [Fact]
    public void Adopt_SwitchesTheRowsWithTheLargestValue_AndLeavesPartialFlows()
    {
        var vm = Table(3500, Hand(3000), Hand(3000), Hand(1200));
        var before = vm.TotalSupplyPa;

        Assert.True(vm.VdotUebernehmenSupplyCommand.CanExecute(null));
        vm.VdotUebernehmenSupplyCommand.Execute(null);

        Assert.Equal(new[] { 3500.0, 3500.0, 1200.0 }, vm.SupplySegments.Select(r => r.VdotM3h));
        Assert.Equal(new[] { true, true, false }, vm.SupplySegments.Select(r => r.AutoVdot));
        Assert.Equal("", vm.VdotHinweisSupply);
        Assert.True(vm.TotalSupplyPa > before);                     // mehr Luft, mehr Druckverlust

        vm.ApplySupplyVdot(4000);                                   // und sie folgen danach weiter

        Assert.Equal(new[] { 4000.0, 4000.0, 1200.0 }, vm.SupplySegments.Select(r => r.VdotM3h));
    }

    [Fact]
    public void Adopt_ReducesTheRowsAboveThePlantVolumeFlow()
    {
        var vm = Table(2500, Hand(3000), Hand(2800), Hand(1200));

        vm.VdotUebernehmenSupplyCommand.Execute(null);

        Assert.Equal(new[] { 2500.0, 2500.0, 1200.0 }, vm.SupplySegments.Select(r => r.VdotM3h));
        Assert.Equal("", vm.VdotHinweisSupply);
    }

    [Fact]
    public void Adopt_NeverChangesRowsTakenFromTheDuctNetwork()
    {
        var netz = Hand(3000, ausLeitungsnetz: true);
        var vm = Table(2500, netz, Hand(3000));

        vm.VdotUebernehmenSupplyCommand.Execute(null);

        Assert.Equal(3000, netz.VdotM3h, 6);
        Assert.False(netz.AutoVdot);
        Assert.Equal(2500, vm.SupplySegments[1].VdotM3h, 6);

        // Die Netzzeile rechnet weiter mit mehr Luft: Hinweis bleibt, Knopf entfällt
        Assert.Contains("mehr Luft", vm.VdotHinweisSupply);
        Assert.False(vm.VdotUebernehmenSupplyCommand.CanExecute(null));
    }

    [Fact]
    public void Adopt_ExhaustSideUsesTheExhaustVolumeFlow()
    {
        var vm = new DuctLossViewModel();
        vm.ExhaustSegments.Clear();
        vm.ExhaustSegments.Add(Hand(3000));
        vm.ApplyDefaultVdot(3000, 2400);

        Assert.Equal("", vm.VdotHinweisSupply);
        Assert.Contains("mehr Luft", vm.VdotHinweisExhaust);

        vm.VdotUebernehmenExhaustCommand.Execute(null);

        Assert.Equal(2400, vm.ExhaustSegments[0].VdotM3h, 6);
        Assert.Equal("", vm.VdotHinweisExhaust);
    }

    // ── Anlage, Speichern und Laden ──────────────────────────────────────

    private static SchemaViewModel Plant(double vdotM3h = 3000)
    {
        var vm = new SchemaViewModel();
        Assert.True(vm.ApplyAnlagenArt(AnlagenArt.ZuUndAbluft));
        Prepare(vm, vdotM3h);

        vm.Devices.Add(new DeviceViewModel(1, Medium.Aussenluft, "Filter", 200, 0)
        {
            Typ = ApparatTyp.Filter, Width = 40, Height = 40,
            IncludePressure = true, ActiveSummer = true, ActiveWinter = true,
        });

        foreach (var row in new[] { vm.DuctLoss.SupplySegments[0], vm.DuctLoss.ExhaustSegments[0] })
        {
            row.ItemType = DuctItemType.Kanal;
            row.WidthM = 0.5;
            row.HeightM = 0.3;
            row.LengthM = 25;
        }

        vm.Recalculate();
        return vm;
    }

    // Höhe und Volumenstrom kommen aus dem Projekt, nicht aus dem Schema
    private static void Prepare(SchemaViewModel vm, double vdotM3h)
    {
        vm.Anlagenhoehe_m = 400;
        vm.Volumenstrom_m3h = vdotM3h;
        vm.UseWinter = true;
        vm.StartAussenluft = Psy.StateFromTRh(-8, 80, 400);
        vm.StartAbluft = Psy.StateFromTRh(22, 40, 400);
    }

    private static SchemaViewModel Reload(SchemaDto dto, double vdotM3h)
    {
        var loaded = new SchemaViewModel();
        loaded.ApplySchemaDto(dto);
        Prepare(loaded, vdotM3h);
        loaded.Recalculate();
        return loaded;
    }

    private static DuctSegmentViewModel UserRow(SchemaViewModel vm, bool supply = true)
        => (supply ? vm.DuctLoss.SupplySegments : vm.DuctLoss.ExhaustSegments).First(r => !r.IsAutoFromSchema);

    [Fact]
    public void Plant_RowsFollowTheVolumeFlowOfTheirAirSide()
    {
        var vm = Plant();
        Assert.Equal(3000, UserRow(vm).VdotM3h, 6);

        vm.SupplyVdot_m3h = 4000;                                   // getrennter Wert, z. B. aus dem Raumbuch

        Assert.Equal(4000, UserRow(vm).VdotM3h, 6);
        Assert.Equal(3000, UserRow(vm, supply: false).VdotM3h, 6);

        vm.SupplyVdot_m3h = 0;                                      // ohne getrennten Wert gilt wieder die Anlage

        Assert.Equal(3000, UserRow(vm).VdotM3h, 6);
    }

    [Fact]
    public void SavedPlant_KeepsTheAutomaticAndFollowsAChangedVolumeFlow()
    {
        var vm = Plant();
        Assert.True(UserRow(vm).AutoVdot);

        var loaded = Reload(vm.ToSchemaDto(), vdotM3h: 3600);       // Anlage inzwischen grösser

        Assert.True(UserRow(loaded).AutoVdot);
        Assert.Equal(3600, UserRow(loaded).VdotM3h, 6);
        Assert.Equal(3600, UserRow(loaded, supply: false).VdotM3h, 6);
        Assert.Equal("", loaded.DuctLoss.VdotHinweisSupply);
    }

    [Fact]
    public void SavedPlant_KeepsAHandEnteredVolumeFlow()
    {
        var vm = Plant();
        UserRow(vm).VdotM3h = 1200;

        var loaded = Reload(vm.ToSchemaDto(), vdotM3h: 3600);

        Assert.False(UserRow(loaded).AutoVdot);
        Assert.Equal(1200, UserRow(loaded).VdotM3h, 6);
        Assert.True(UserRow(loaded, supply: false).AutoVdot);
    }

    [Fact]
    public void OlderProject_StaysAsItIs_AndGetsTheHint()
    {
        var vm = Plant();
        var dto = vm.ToSchemaDto();
        var ductLoss = Assert.IsType<DuctLossDto>(dto.DuctLoss);

        // Älteres Projekt: Die Angabe zur Automatik fehlt in jeder Zeile
        dto.DuctLoss = ductLoss with
        {
            Supply = ductLoss.Supply.Select(s => s with { AutoVdot = null }).ToList(),
            Exhaust = ductLoss.Exhaust.Select(s => s with { AutoVdot = null }).ToList(),
        };

        var same = Reload(dto, vdotM3h: 3000);

        Assert.False(UserRow(same).AutoVdot);                       // wie bisher: eingetragener Wert = von Hand
        Assert.Equal(3000, UserRow(same).VdotM3h, 6);
        Assert.Equal("", same.DuctLoss.VdotHinweisSupply);          // passt zur Anlage: kein Hinweis

        var changed = Reload(dto, vdotM3h: 3600);

        Assert.Equal(3000, UserRow(changed).VdotM3h, 6);            // nichts wird von selbst umgestellt
        Assert.Contains("Keine Zeile", changed.DuctLoss.VdotHinweisSupply);

        changed.DuctLoss.VdotUebernehmenSupplyCommand.Execute(null);

        Assert.Equal(3600, UserRow(changed).VdotM3h, 6);
        Assert.True(UserRow(changed).AutoVdot);
        Assert.Equal("", changed.DuctLoss.VdotHinweisSupply);
    }

    [Fact]
    public void ProjectFile_WithoutTheAutomaticField_IsStillReadable()
    {
        const string old = """
            {"Nr":1,"VdotM3h":3000,"ItemType":0,"WidthM":0.5,"HeightM":0.3,"DiameterM":0,
             "Material":"Stahlblech verzinkt","RoughnessMm":0.15,"LengthM":25,"ZetaSum":0,"DeviceDpPa":0}
            """;

        var row = JsonSerializer.Deserialize<DuctSegmentDto>(old);

        Assert.NotNull(row);
        Assert.Null(row!.AutoVdot);
        Assert.Equal(3000, row.VdotM3h, 6);

        var roundTrip = JsonSerializer.Deserialize<DuctSegmentDto>(
            JsonSerializer.Serialize(row with { AutoVdot = true }));

        Assert.True(roundTrip!.AutoVdot);
    }
}
