using System.Linq;
using Lueftungstool.Wpf.Config;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Tests.Anlage;

/// <summary>
/// Aussen- und Fortluft stehen im Schema gleich nah am Gerät wie Zu- und Abluft – nicht am linken
/// Bildrand. Neue Apparate kommen auf der Geräteseite dazu, die vorhandenen rücken dafür nach links.
/// </summary>
public class ApparateAmGeraetTests
{
    private static SchemaViewModel Anlage(WrgTyp? wrg)
    {
        var vm = new SchemaViewModel();
        vm.ApplyAnlageTemplate(new AnlageTemplateOptions
        {
            Wrg = wrg,
            Heizen = true,
            Kuehlen = true,
            ReplaceExisting = true,
        });
        return vm;
    }

    private static double Rechts(DeviceViewModel d) => d.X + d.Width;

    private static void AssertReihe(SchemaViewModel vm, Medium medium)
    {
        var apparate = vm.Devices.Where(d => d.Medium == medium).OrderBy(d => d.X).ToList();
        for (int i = 1; i < apparate.Count; i++)
            Assert.True(apparate[i].X >= Rechts(apparate[i - 1]) - 0.01,
                $"«{apparate[i].Name}» liegt auf «{apparate[i - 1].Name}»");
        Assert.True(apparate[0].X >= vm.GetLimit(medium).XMin, "bleibt auf der Spur");
        Assert.True(Rechts(apparate[^1]) <= vm.GetLimit(medium).XMax, "bleibt auf der Spur");
    }

    [Theory]
    [InlineData(WrgTyp.Plattentauscher)]
    [InlineData(WrgTyp.Rotationswaermetauscher)]
    [InlineData(WrgTyp.KVS)]
    public void Assistent_LinksUndRechtsGleichWeitVonDerWrg(WrgTyp typ)
    {
        var vm = Anlage(typ);

        double rechts = vm.Devices.Where(d => d.Medium is Medium.Zuluft or Medium.Abluft).Min(d => d.X) - vm.WrgXRight;
        foreach (var medium in new[] { Medium.Aussenluft, Medium.Fortluft })
            Assert.Equal(rechts, vm.WrgX - vm.Devices.Where(d => d.Medium == medium).Max(Rechts), 1.0);
    }

    [Theory]
    [InlineData(AnlagenArt.NurZuluft, Medium.Aussenluft, Medium.Zuluft)]
    [InlineData(AnlagenArt.NurAbluft, Medium.Abluft, Medium.Fortluft)]
    public void EinLuftweg_StehtAmStueck(AnlagenArt art, Medium links, Medium rechts)
    {
        var vm = new SchemaViewModel();
        Assert.True(vm.ApplyAnlagenArt(art));
        foreach (var knopf in art == AnlagenArt.NurZuluft
                     ? new[] { vm.AddAulCommand, vm.AddAulCommand, vm.AddZulCommand }
                     : new[] { vm.AddAblCommand, vm.AddAblCommand, vm.AddFolCommand })
            knopf.Execute(null);

        double luecke = vm.Devices.Where(d => d.Medium == rechts).Min(d => d.X)
                        - vm.Devices.Where(d => d.Medium == links).Max(Rechts);
        Assert.InRange(luecke, SchemaLayout.DeviceGap, 60);
    }

    [Fact]
    public void NeuerApparat_KommtAmGeraetDazu_ReihenfolgeUndAbstandBleiben()
    {
        var vm = Anlage(WrgTyp.Plattentauscher);
        var vorher = vm.Devices.Where(d => d.Medium == Medium.Aussenluft).OrderBy(d => d.X).ToList();
        double ende = vorher.Max(Rechts);
        double rechtsRahmen = vm.GeraetX + vm.GeraetWidth;

        for (int i = 0; i < 6; i++)
            vm.AddAulCommand.Execute(null);

        var nachher = vm.Devices.Where(d => d.Medium == Medium.Aussenluft).OrderBy(d => d.X).ToList();
        Assert.Equal(vorher, nachher.Take(vorher.Count));
        Assert.Equal(ende, nachher.Max(Rechts), 0.01);
        AssertReihe(vm, Medium.Aussenluft);

        // Das Gehäuse wächst links mit und bleibt rechts, wo es war.
        Assert.True(vm.GeraetX < nachher[0].X);
        Assert.Equal(rechtsRahmen, vm.GeraetX + vm.GeraetWidth, 3);
    }

    /// <summary>Projekte mit Apparaten am linken Bildrand: Dort ist rechts Platz, es rückt nichts.</summary>
    [Fact]
    public void BestehendesProjekt_ApparateBleibenStehen()
    {
        var vm = Anlage(WrgTyp.Plattentauscher);
        double x = 52;
        foreach (var d in vm.Devices.Where(d => d.Medium == Medium.Aussenluft).OrderBy(d => d.X).ToList())
        {
            d.X = x;
            x = Rechts(d) + SchemaLayout.DeviceGap;
        }
        var lagen = vm.Devices.ToDictionary(d => d.Id, d => d.X);

        vm.AddAulCommand.Execute(null);

        Assert.All(lagen, l => Assert.Equal(l.Value, vm.Devices.Single(d => d.Id == l.Key).X));
        Assert.Equal(x, vm.Devices[^1].X, 3);
    }

    [Fact]
    public void RaumanschlussImWeg_ApparateRueckenNichtDarueber()
    {
        var vm = new SchemaViewModel();
        Assert.True(vm.ApplyAnlagenArt(AnlagenArt.NurAbluft));
        vm.AddAblCommand.Execute(null);
        var filter = vm.Devices.Single();
        vm.AddRoomLink("R1", Medium.Abluft);
        var raum = vm.RoomLinks.Single();
        raum.X = filter.X - SchemaViewModel.RoomLinkWidth - 2; // direkt vor dem Filter
        double x = filter.X;

        vm.AddAblCommand.Execute(null);

        Assert.Equal(x, filter.X, 3);
        Assert.True(raum.X + SchemaViewModel.RoomLinkWidth <= filter.X);
    }

    [Fact]
    public void VolleSpur_BleibtBedienbar()
    {
        var vm = Anlage(WrgTyp.Plattentauscher);
        for (int i = 0; i < 40; i++)
            vm.AddFolCommand.Execute(null);

        var fol = vm.Devices.Where(d => d.Medium == Medium.Fortluft).ToList();
        Assert.Equal(42, fol.Count);
        Assert.All(fol, d => Assert.InRange(d.X, vm.GetLimit(Medium.Fortluft).XMin, vm.GetLimit(Medium.Fortluft).XMax - d.Width));
    }

    /// <summary>Ersetzt der Assistent die ganze Kette, legt sich auch das Gehäuse neu darum.</summary>
    [Fact]
    public void AssistentNochmals_GehaeuseLiegtUmDieNeueKette()
    {
        var vm = Anlage(WrgTyp.Plattentauscher);
        var frisch = (vm.GeraetX, vm.GeraetY, vm.GeraetWidth, vm.GeraetHeight);
        (vm.GeraetX, vm.GeraetWidth) = (28, 1100);

        vm.ApplyAnlageTemplate(new AnlageTemplateOptions
        {
            Wrg = WrgTyp.Plattentauscher,
            Heizen = true,
            Kuehlen = true,
            ReplaceExisting = true,
        });

        Assert.Equal(frisch, (vm.GeraetX, vm.GeraetY, vm.GeraetWidth, vm.GeraetHeight));
    }
}
