using System;
using System.Linq;
using Lueftungstool.Wpf.Config;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Tests;

/// <summary>
/// Das Schema führt nach, was sich ändert: Der wasserseitige Frostschutzfühler sitzt am
/// Lufterhitzer, jeder Datenpunkt hat ein Kürzel, ein Apparat nimmt nach dem Typwechsel die Masse
/// seines Symbols an, und ein abgebrochener neuer Apparat hinterlässt keine Spur.
/// </summary>
public class SchemaNachfuehrungTests
{
    private static SchemaViewModel Anlage(AnlagenArt art = AnlagenArt.ZuUndAbluft, bool heizen = true,
        WrgTyp wrg = WrgTyp.Plattentauscher)
    {
        var vm = new SchemaViewModel();
        Assert.True(vm.ApplyAnlagenArt(art));
        vm.ApplyAnlageTemplate(new AnlageTemplateOptions
        {
            Wrg = wrg,
            Heizen = heizen,
            Kuehlen = true,
            Frostschutz = true,
            ReplaceExisting = true,
        });
        vm.ReglFrostschutzSteuerung = true;
        vm.UpdateIoList();
        return vm;
    }

    private static IoPointViewModel Wasserfuehler(SchemaViewModel vm)
        => vm.IoPoints.Single(p => p.Name == IoListGenerator.FrostwaechterWasser);

    // ── Frostschutzwächter Wasser ────────────────────────────────────────────

    [Theory]
    [InlineData(AnlagenArt.ZuUndAbluft)]
    [InlineData(AnlagenArt.NurZuluft)]
    public void Wasserfuehler_HaengtUnterDemLufterhitzer(AnlagenArt art)
    {
        var vm = Anlage(art);
        var erhitzer = vm.Devices.Single(d => d.Typ == ApparatTyp.Lufterhitzer);
        var fuehler = Wasserfuehler(vm);

        Assert.True(fuehler.AmApparat);
        Assert.True(fuehler.StielOben);
        Assert.Equal(erhitzer.Y + erhitzer.Height, fuehler.CanvasTop, 1);
        Assert.Equal(erhitzer.X + erhitzer.Width / 2, fuehler.CanvasLeft + fuehler.RenderWidth / 2, 1);
        // Der Kopf liegt unten: Dort schliessen Signallinien an.
        Assert.True(fuehler.ConnectionAnchor().Y > fuehler.CanvasTop + fuehler.RenderHeight / 2);

        // Der Zulufttemperaturfühler bleibt im Kanal.
        var zuluft = vm.IoPoints.Single(p => p.Funktion == "Zulufttemperaturfühler");
        Assert.False(zuluft.AmApparat);
        Assert.Equal(vm.GetLimit(Medium.Zuluft).YLine, zuluft.CanvasTop + zuluft.RenderHeight, 1);
    }

    /// <summary>Liegt die Zuluft oben, ist unter dem Erhitzer die Abluft: Der Fühler steht dann darüber.</summary>
    [Theory]
    [InlineData(WrgTyp.Rotationswaermetauscher)]
    [InlineData(WrgTyp.KVS)]
    public void Wasserfuehler_ZuluftOben_StehtAufDemLufterhitzer(WrgTyp wrg)
    {
        var vm = Anlage(wrg: wrg);
        var erhitzer = vm.Devices.Single(d => d.Typ == ApparatTyp.Lufterhitzer);
        var fuehler = Wasserfuehler(vm);

        Assert.True(fuehler.AmApparat);
        Assert.False(fuehler.StielOben);
        Assert.Equal(erhitzer.Y, fuehler.CanvasTop + fuehler.RenderHeight, 1);          // Stiel endet auf dem Erhitzer
        double stiel = fuehler.CanvasLeft + fuehler.RenderWidth / 2;
        Assert.InRange(stiel, erhitzer.X, erhitzer.X + erhitzer.Width);
        Assert.True(fuehler.ConnectionAnchor().Y < fuehler.CanvasTop + fuehler.RenderHeight / 2); // Kopf oben

        // Der Stiel läuft am Ventilantrieb vorbei, der Kopf liegt über ihm – und auf keinem anderen Symbol.
        var kopf = new System.Windows.Rect(fuehler.CanvasLeft, fuehler.CanvasTop, fuehler.RenderWidth, IoPointViewModel.SensorDiameter);
        foreach (var p in vm.IoPoints.Where(p => p != fuehler && !p.IsSchaltschrankFunktion))
        {
            var flaeche = new System.Windows.Rect(p.CanvasLeft, p.CanvasTop, p.RenderWidth, p.RenderHeight);
            Assert.False(kopf.IntersectsWith(flaeche), $"Kopf liegt auf {p.Name}");
            if (!p.IsSpanning)
                Assert.False(stiel > flaeche.Left && stiel < flaeche.Right
                    && flaeche.Top < erhitzer.Y && flaeche.Bottom > fuehler.CanvasTop, $"Stiel läuft durch {p.Name}");
        }
        Assert.DoesNotContain(vm.Devices, d => kopf.IntersectsWith(new System.Windows.Rect(d.X, d.Y, d.Width, d.Height)));
    }

    [Fact]
    public void Wasserfuehler_GehtMitDemLufterhitzerMit()
    {
        var vm = Anlage();
        var erhitzer = vm.Devices.Single(d => d.Typ == ApparatTyp.Lufterhitzer);
        var kuehler = vm.Devices.Single(d => d.Typ == ApparatTyp.Luftkuehler);
        (erhitzer.X, kuehler.X) = (kuehler.X, erhitzer.X);

        var fuehler = Wasserfuehler(vm);
        Assert.Equal(erhitzer.X + erhitzer.Width / 2, fuehler.CanvasLeft + fuehler.RenderWidth / 2, 1);

        var geladen = new SchemaViewModel();
        geladen.ApplySchemaDto(vm.ToSchemaDto());
        Assert.Equal(fuehler.CanvasLeft, Wasserfuehler(geladen).CanvasLeft, 1);
        Assert.Equal(fuehler.CanvasTop, Wasserfuehler(geladen).CanvasTop, 1);
    }

    [Fact]
    public void Wasserfuehler_OhneLufterhitzer_BleibtImKanal()
    {
        var vm = Anlage(heizen: false);
        var fuehler = Wasserfuehler(vm);

        Assert.False(fuehler.AmApparat);
        Assert.Equal(vm.GetLimit(Medium.Zuluft).YLine, fuehler.CanvasTop + fuehler.RenderHeight, 1);
    }

    [Theory]
    [InlineData(WrgTyp.Plattentauscher)]
    [InlineData(WrgTyp.Rotationswaermetauscher)]
    public void Wasserfuehler_VonHandVerschoben_BleibtVerschoben(WrgTyp wrg)
    {
        var vm = Anlage(wrg: wrg);
        var fuehler = Wasserfuehler(vm);
        var (x, y) = (fuehler.CanvasLeft, fuehler.CanvasTop);

        vm.ApplyIoPointDrag(fuehler, 15, 10);
        Assert.Equal((x + 15, y + 10), (fuehler.CanvasLeft, fuehler.CanvasTop));

        vm.ResetIoPointPosition(fuehler);
        Assert.Equal((x, y), (fuehler.CanvasLeft, fuehler.CanvasTop));
    }

    // ── Kürzel ──────────────────────────────────────────────────────────────

    [Fact]
    public void JederDatenpunktTyp_HatEinKuerzel()
    {
        Assert.All(Enum.GetValues<IoPointType>(), typ => Assert.NotEqual("?", IoPointViewModel.GetSymbol(typ)));
    }
}
