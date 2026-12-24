using System.Linq;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services;
using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Tests.Anlage;

/// <summary>
/// «nur Zuluft» und «nur Abluft»: Der Assistent legt nur an, was die Anlagenart hergibt, und die
/// Symbole zeigen in Luftrichtung.
/// </summary>
public class AssistentAnlagenartTests
{
    /// <summary>Alles angekreuzt – was nicht passt, muss der Assistent selbst weglassen.</summary>
    private static AnlageTemplateOptions Alles(WrgTyp? wrg = WrgTyp.Plattentauscher) => new()
    {
        Wrg = wrg,
        Heizen = true,
        Kuehlen = true,
        Befeuchten = true,
        Umluft = true,
        Frostschutz = true,
        ReplaceExisting = true,
    };

    private static SchemaViewModel Anlage(AnlagenArt art)
    {
        var vm = new SchemaViewModel();
        Assert.True(vm.ApplyAnlagenArt(art));
        vm.ApplyAnlageTemplate(Alles());
        return vm;
    }

    private static ApparatTyp[] InLuftrichtung(SchemaViewModel vm, params Medium[] luftweg)
        => luftweg.SelectMany(vm.DevicesInFlowOrder).Select(d => d.Typ).ToArray();

    [Fact]
    public void NurZuluft_KeinAbluftapparatKeineWrgKeineUmluft()
    {
        var vm = Anlage(AnlagenArt.NurZuluft);

        Assert.Equal(new[]
        {
            ApparatTyp.Wetterschutzgitter, ApparatTyp.Schalldaempfer, ApparatTyp.Filter,
            ApparatTyp.Ventilator, ApparatTyp.Lufterhitzer, ApparatTyp.Luftkuehler, ApparatTyp.Befeuchter,
            ApparatTyp.Schalldaempfer,
        }, InLuftrichtung(vm, Medium.Aussenluft, Medium.Zuluft));
        Assert.Equal(8, vm.Devices.Count);
        Assert.False(vm.WrgEnabled);
        Assert.True(vm.FrostschutzEnabled); // schützt den Lufterhitzer
    }

    [Fact]
    public void NurAbluft_NurFilterVentilatorSchalldaempferRegenhut()
    {
        var vm = Anlage(AnlagenArt.NurAbluft);

        Assert.Equal(new[]
        {
            ApparatTyp.Filter, ApparatTyp.Ventilator, ApparatTyp.Schalldaempfer, ApparatTyp.Regenhut,
        }, InLuftrichtung(vm, Medium.Abluft, Medium.Fortluft));
        Assert.Equal(4, vm.Devices.Count);
        Assert.False(vm.WrgEnabled);
        Assert.False(vm.FrostschutzEnabled); // nichts, was einfrieren kann
    }

    [Theory]
    [InlineData(AnlagenArt.NurZuluft)]
    [InlineData(AnlagenArt.NurAbluft)]
    public void NachDemAssistenten_LaesstSichDieAnlagenartHinUndZurueckSchalten(AnlagenArt art)
    {
        // Ein Apparat auf dem fehlenden Luftweg war unsichtbar im Weg: Der Wechsel zurück blieb gesperrt.
        var vm = Anlage(art);
        vm.AnlagenArt = AnlagenArt.ZuUndAbluft;
        Assert.True(vm.CanSwitchTo(art, out var grund), grund);
    }

    [Fact]
    public void ZuUndAbluft_WieBisher()
    {
        var plan = AnlageTemplateBuilder.Build(Alles(WrgTyp.KVS));

        Assert.Equal(14, plan.Devices.Count);
        Assert.True(plan.WrgEnabled);
        Assert.Equal(WrgTyp.KVS, plan.WrgTyp);
        Assert.Contains(plan.Devices, d => d.Typ == ApparatTyp.Mischbox);
        Assert.Contains(plan.Devices, d => d.Typ == ApparatTyp.UmluftAbgriff);
    }

    // ── Luftrichtung der Symbole ─────────────────────────────────────────────

    [Theory]
    [InlineData(AnlagenArt.ZuUndAbluft)]
    [InlineData(AnlagenArt.NurZuluft)]
    [InlineData(AnlagenArt.NurAbluft)]
    public void Symbole_ZeigenInLuftrichtung(AnlagenArt art)
    {
        var vm = Anlage(art);

        Assert.All(vm.Devices, d => Assert.Equal(!vm.FlowsLeftToRight(d.Medium), d.IsFlowReversed));
        // Nur die Abluftseite einer Zu-/Abluftanlage strömt nach links.
        Assert.All(vm.Devices, d => Assert.Equal(
            art == AnlagenArt.ZuUndAbluft && d.Medium is (Medium.Abluft or Medium.Fortluft),
            d.IsFlowReversed));

        var geladen = new SchemaViewModel();
        geladen.ApplySchemaDto(vm.ToSchemaDto());
        Assert.Equal(vm.Devices.Select(d => (d.Id, d.IsFlowReversed)), geladen.Devices.Select(d => (d.Id, d.IsFlowReversed)));
    }

    [Fact]
    public void Symbole_DrehenBeimWechselDerAnlagenart()
    {
        var vm = Anlage(AnlagenArt.NurAbluft);
        var ventilator = vm.Devices.Single(d => d.Typ == ApparatTyp.Ventilator);
        Assert.False(ventilator.IsFlowReversed);

        vm.AnlagenArt = AnlagenArt.ZuUndAbluft;
        Assert.True(ventilator.IsFlowReversed);

        Assert.True(vm.ApplyAnlagenArt(AnlagenArt.NurAbluft));
        Assert.False(ventilator.IsFlowReversed);
    }

    /// <summary>Filter und Ventilator stehen in der Abluftanlage nebeneinander: Jeder Δp-Bügel umfasst seinen Apparat.</summary>
    [Theory]
    [InlineData(AnlagenArt.NurZuluft)]
    [InlineData(AnlagenArt.NurAbluft)]
    public void DruckwaechterStehenUeberIhremApparat(AnlagenArt art)
    {
        var vm = Anlage(art);
        var waechter = vm.IoPoints.Where(p => p.IsSpanning).ToList();

        Assert.Equal(2, waechter.Count);
        Assert.All(waechter, p =>
        {
            var apparat = vm.Devices.Single(d => d.Id == p.AttachedDeviceId);
            Assert.Equal(apparat.X + apparat.Width / 2, p.CanvasLeft + p.RenderWidth / 2, 1);
            Assert.Equal(100, p.CanvasTop + p.RenderHeight, 1);
        });
    }
}
