using System;
using System.IO;
using System.Linq;
using System.Windows;
using IxMilia.Dxf;
using IxMilia.Dxf.Entities;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services.Schema;
using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Tests;

/// <summary>
/// Die Mischbox sitzt auf der Zuluft: Ihre linke Klappe liegt im Luftstrom, die zweite zeigt zur
/// Abluft. Dort setzt die Umluftlinie an. Die Antriebe stehen über der linken Klappe, frei von
/// Kanal und Umluftlinie. Dazu: Die Fühler im Kanal rücken am Blattrand zusammen.
/// </summary>
public class MischboxLageTests
{
    private static SchemaViewModel Anlage(WrgTyp? wrg, bool voll = false, bool befeuchten = false)
    {
        var vm = new SchemaViewModel();
        vm.ApplyAnlageTemplate(new AnlageTemplateOptions
        {
            Wrg = wrg,
            Heizen = true,
            Kuehlen = true,
            Befeuchten = voll || befeuchten,
            Umluft = true,
            Frostschutz = true,
            ReplaceExisting = true,
        });
        if (voll)
        {
            vm.ReglWrgSteuerung = true;
            vm.ReglFrostschutzSteuerung = true;
            vm.ReglCo2Steuerung = false;
            foreach (var v in vm.Devices.Where(d => d.Typ == ApparatTyp.Ventilator)) v.RegelTyp = "Druckregelung Staudruck";
            foreach (var e in vm.Devices.Where(d => d.Typ == ApparatTyp.Lufterhitzer)) e.RegelTyp = "Kaskadenregelung (Raum/Zuluft)";
        }
        vm.UpdateIoList();
        vm.OnRegeltechnikStateChanged();
        return vm;
    }

    public static TheoryData<WrgTyp?> Bauarten => new()
    {
        WrgTyp.Plattentauscher, WrgTyp.Rotationswaermetauscher, WrgTyp.KVS, null,
    };

    private static DeviceViewModel Mischbox(SchemaViewModel vm) => vm.Devices.Single(d => d.Typ == ApparatTyp.Mischbox);

    private static double Spur(SchemaViewModel vm, Medium luftweg) => vm.GetLimit(luftweg).YLine;

    private static Rect Flaeche(IoPointViewModel p) => new(p.CanvasLeft, p.CanvasTop, p.RenderWidth, p.RenderHeight);

    /// <summary>Lage der Mischbox, ihrer Umluftlinie und ihrer Antriebe stimmt mit der Spurlage überein.</summary>
    private static void PruefeLage(SchemaViewModel vm)
    {
        var box = Mischbox(vm);
        double zuluft = Spur(vm, Medium.Zuluft), abluft = Spur(vm, Medium.Abluft);
        bool vonUnten = abluft > zuluft;

        Assert.Equal(zuluft, box.Y + box.Height / 2, 0.5);
        Assert.Equal(vonUnten, box.SymbolStehtKopf);

        // Eine Umluftlinie: senkrecht von der Klappe, die zur Abluft zeigt, bis auf die Abluft.
        var linie = Assert.Single(vm.UmluftLinks);
        Assert.Equal(linie.X1, linie.X2, 6);
        Assert.Equal(abluft, linie.Y2, 6);
        Assert.InRange(linie.X1, box.X + box.Width / 2, box.X + box.Width);
        if (vonUnten) Assert.InRange(linie.Y1, zuluft + box.Height / 4, box.Y + box.Height);
        else Assert.InRange(linie.Y1, box.Y, zuluft - box.Height / 4);

        // Zwei Antriebe, über der linken Klappe, übereinander.
        var antriebe = vm.IoPoints.Where(p => p.AttachedDeviceId == box.Id && !p.IsSensor).ToList();
        Assert.Equal(2, antriebe.Count);
        Assert.False(Flaeche(antriebe[0]).IntersectsWith(Flaeche(antriebe[1])));
        foreach (var antrieb in antriebe)
        {
            var flaeche = Flaeche(antrieb);
            double x = antrieb.ConnectionAnchor().X;
            Assert.InRange(x, box.X, box.X + box.Width * 0.3);
            Assert.True(flaeche.Bottom <= box.Y + 0.01, $"{antrieb.Name} steht nicht über der Mischbox");

            // Frei von beiden Kanälen und von der Umluftlinie.
            foreach (double kanal in new[] { zuluft, abluft })
                Assert.False(flaeche.Top - 2 < kanal && kanal < flaeche.Bottom + 2, $"{antrieb.Name} liegt auf einem Kanal");
            Assert.True(linie.X1 > flaeche.Right + 5, $"{antrieb.Name} liegt an der Umluftlinie");

            // Die Wirklinie führt senkrecht zur linken Klappe.
            Assert.Equal(x, antrieb.ConnectorX1, 6);
            Assert.Equal(x, antrieb.ConnectorX2, 6);
            Assert.InRange(antrieb.ConnectorY2, box.Y, box.Y + box.Height / 2);
        }
    }

    [Theory]
    [MemberData(nameof(Bauarten))]
    public void Mischbox_SitztAufDerZuluft_UmluftKommtVonDerAbluft(WrgTyp? wrg) => PruefeLage(Anlage(wrg));

    [Theory]
    [InlineData(WrgTyp.Plattentauscher, WrgTyp.Rotationswaermetauscher)]
    [InlineData(WrgTyp.Rotationswaermetauscher, WrgTyp.Plattentauscher)]
    [InlineData(WrgTyp.Plattentauscher, WrgTyp.KVS)]
    [InlineData(WrgTyp.KVS, WrgTyp.Plattentauscher)]
    public void WrgWechsel_MischboxFolgtDerSpurlage(WrgTyp von, WrgTyp nach)
    {
        var vm = Anlage(von);
        bool vorher = Mischbox(vm).SymbolStehtKopf;

        vm.SelectedWrgTyp = nach;
        vm.Recalculate();

        Assert.NotEqual(vorher, Mischbox(vm).SymbolStehtKopf); // Platte: Abluft oben, sonst unten
        PruefeLage(vm);
    }

    [Theory]
    [MemberData(nameof(Bauarten))]
    public void NachDemOeffnen_SitztDieMischboxAufDerZuluft_AuchAusAlterLage(WrgTyp? wrg)
    {
        var vm = Anlage(wrg);
        var dto = vm.ToSchemaDto();
        var alt = dto.Devices.Single(d => d.Typ == ApparatTyp.Mischbox);
        alt.Y = (Spur(vm, Medium.Zuluft) + Spur(vm, Medium.Abluft)) / 2 - Mischbox(vm).Height / 2; // frühere Lage: zwischen den Spuren

        var geladen = new SchemaViewModel();
        geladen.ApplySchemaDto(dto);
        geladen.UpdateIoList();

        Assert.Equal(Mischbox(vm).Y, Mischbox(geladen).Y);
        PruefeLage(geladen);
    }

    [Fact]
    public void AntriebVonHandVerschoben_BleibtWoErIst()
    {
        var vm = Anlage(WrgTyp.Plattentauscher);
        var box = Mischbox(vm);
        var antrieb = vm.IoPoints.First(p => p.AttachedDeviceId == box.Id && !p.IsSensor);
        vm.RebuildIoPointPositionsForDevice(box);
        double links = antrieb.CanvasLeft, oben = antrieb.CanvasTop;

        antrieb.HasManualPosition = true;
        antrieb.ManualOffsetX = 70;
        antrieb.ManualOffsetY = -40;
        vm.RebuildIoPointPositionsForDevice(box);
        double verschoben = antrieb.CanvasLeft;
        vm.RebuildIoPointPositionsForDevice(box);

        Assert.Equal(verschoben, antrieb.CanvasLeft, 6); // bleibt, auch beim nächsten Durchgang
        Assert.True(antrieb.CanvasLeft > links + 40, "der Antrieb ist zur linken Klappe zurückgesprungen");
        Assert.True(antrieb.CanvasTop < oben);
    }

    [Theory]
    [MemberData(nameof(Bauarten))]
    public void AntriebZiehen_BeginntWoErSteht(WrgTyp? wrg)
    {
        var vm = Anlage(wrg);
        var box = Mischbox(vm);
        // Der obere zuerst: Er steht im Stapel und seitlich versetzt.
        foreach (var antrieb in vm.IoPoints.Where(p => p.AttachedDeviceId == box.Id && !p.IsSensor)
                     .OrderBy(p => p.CanvasTop).ToList())
        {
            double links = antrieb.CanvasLeft, oben = antrieb.CanvasTop;

            vm.ApplyIoPointDrag(antrieb, 6, -4);
            Assert.Equal(links + 6, antrieb.CanvasLeft, 6);
            Assert.Equal(oben - 4, antrieb.CanvasTop, 6);

            vm.ApplyIoPointDrag(antrieb, 3, 2);
            vm.RebuildIoPointPositionsForDevice(box);
            Assert.Equal(links + 9, antrieb.CanvasLeft, 6);
            Assert.Equal(oben - 2, antrieb.CanvasTop, 6);
        }
    }

    // ── DXF ────────────────────────────────────────────────────────────────

    private static DxfFile Dxf(SchemaViewModel vm)
    {
        var pfad = Path.Combine(Path.GetTempPath(), $"vcalc_mischbox_{Guid.NewGuid():N}.dxf");
        try
        {
            new DxfExportService().Export(vm, pfad);
            return DxfFile.Load(pfad);
        }
        finally
        {
            if (File.Exists(pfad)) File.Delete(pfad);
        }
    }

    /// <summary>Linien des Mischbox-Symbols im DXF, bezogen auf die Mitte des Apparats (y nach oben).</summary>
    private static string[] SymbolLinien(SchemaViewModel vm, DxfFile dxf)
    {
        var box = Mischbox(vm);
        var alle = dxf.Entities.OfType<DxfLine>().Where(l => l.Layer == "DEVICES").ToList();

        // Blattkoordinaten des DXF: y = Blatthöhe − y am Bildschirm. Die Blatthöhe ergibt sich aus
        // der Umluftlinie, die auf der Abluftspur endet.
        var umluft = dxf.Entities.OfType<DxfLine>().Single(l => l.Layer == "CONNECTIONS"
            && Math.Abs(l.P1.X - l.P2.X) < 1e-6 && Math.Abs(l.P1.X - (box.X + box.Width / 2)) < box.Width / 2);
        double blatt = umluft.P2.Y + Spur(vm, Medium.Abluft);
        double mx = box.X + box.Width / 2, my = blatt - (box.Y + box.Height / 2);

        string Punkt(DxfPoint p) => FormattableString.Invariant($"{p.X - mx:0.0}/{p.Y - my:0.0}");
        return alle
            .Where(l => Math.Abs(l.P1.X - mx) <= box.Width / 2 && Math.Abs(l.P2.X - mx) <= box.Width / 2
                     && Math.Abs(l.P1.Y - my) <= box.Height / 2 && Math.Abs(l.P2.Y - my) <= box.Height / 2)
            .Select(l => string.CompareOrdinal(Punkt(l.P1), Punkt(l.P2)) <= 0 ? $"{Punkt(l.P1)} {Punkt(l.P2)}" : $"{Punkt(l.P2)} {Punkt(l.P1)}")
            .OrderBy(t => t, StringComparer.Ordinal)
            .ToArray();
    }

    [Fact]
    public void Dxf_MischboxStehtKopf_WennDieAbluftUntenLiegt()
    {
        var platte = Anlage(WrgTyp.Plattentauscher);
        var rotor = Anlage(WrgTyp.Rotationswaermetauscher);
        Assert.False(Mischbox(platte).SymbolStehtKopf);
        Assert.True(Mischbox(rotor).SymbolStehtKopf);

        var aufrecht = SymbolLinien(platte, Dxf(platte));
        var kopf = SymbolLinien(rotor, Dxf(rotor));
        Assert.NotEmpty(aufrecht);

        // Dasselbe Symbol, an der Waagrechten gespiegelt: jedes y mit umgekehrtem Vorzeichen.
        static string Gespiegelt(string linie)
        {
            var punkte = linie.Split(' ').Select(p =>
            {
                var t = p.Split('/');
                double y = -double.Parse(t[1], System.Globalization.CultureInfo.InvariantCulture);
                return FormattableString.Invariant($"{t[0]}/{(Math.Abs(y) < 0.05 ? 0 : y):0.0}");
            }).OrderBy(t => t, StringComparer.Ordinal);
            return string.Join(' ', punkte);
        }
        Assert.Equal(aufrecht.Select(Gespiegelt).OrderBy(t => t, StringComparer.Ordinal), kopf);
    }

    [Theory]
    [MemberData(nameof(Bauarten))]
    public void Dxf_UmluftlinieSetztAnDerKlappeAn(WrgTyp? wrg)
    {
        var vm = Anlage(wrg);
        var box = Mischbox(vm);
        var (x, yKlappe, yAbluft) = vm.UmluftLinie(box, symbolRand: 0);

        var linie = Dxf(vm).Entities.OfType<DxfLine>().Single(l => l.Layer == "CONNECTIONS"
            && Math.Abs(l.P1.X - l.P2.X) < 1e-6 && Math.Abs(l.P1.X - x) < 1e-6);

        Assert.Equal(Math.Abs(yKlappe - yAbluft), Math.Abs(linie.P1.Y - linie.P2.Y), 6);
        Assert.InRange(Math.Abs(yKlappe - Spur(vm, Medium.Zuluft)), box.Height / 4, box.Height / 2); // an der Kante des Symbols
    }

    // ── Fühler im Kanal ────────────────────────────────────────────────────

    private static void FuehlerImKanalNebeneinander(SchemaViewModel vm)
    {
        var fuehler = vm.IoPoints.Where(p => p.IsDuctSensor && !p.AmApparat && !p.HasManualPosition).ToList();
        foreach (var a in fuehler)
            foreach (var b in fuehler.Where(b => !ReferenceEquals(a, b)))
                Assert.False(Flaeche(a).IntersectsWith(Flaeche(b)), $"{a.Name} und {b.Name} stehen aufeinander");
        Assert.All(fuehler, p => Assert.InRange(p.CanvasLeft, 0, 1300 - p.RenderWidth));
    }

    [Theory]
    [MemberData(nameof(Bauarten))]
    public void FuehlerImKanal_VolleAnlage_RueckenAmBlattrandZusammen(WrgTyp? wrg)
    {
        var vm = Anlage(wrg, voll: true);
        Assert.True(ReihenRechts(vm).Max(r => r.Count) >= 4);
        FuehlerImKanalNebeneinander(vm);
    }

    /// <summary>Die Fühlerreihen im Kanal rechts des Geräts, je Kanal von innen nach aussen.</summary>
    private static System.Collections.Generic.List<System.Collections.Generic.List<IoPointViewModel>> ReihenRechts(SchemaViewModel vm)
        => vm.IoPoints
            .Where(p => p.IsDuctSensor && !p.AmApparat && p.CanvasLeft > vm.GeraetX + vm.GeraetWidth)
            .GroupBy(p => Math.Round(p.ConnectionAnchor().Y))
            .Select(g => g.OrderBy(p => p.CanvasLeft).ToList())
            .ToList();

    [Theory]
    [MemberData(nameof(Bauarten))]
    public void FuehlerImKanal_MitPlatzAufDemBlatt_BehaltenIhrenAbstand(WrgTyp? wrg)
    {
        var vm = Anlage(wrg, befeuchten: true);
        var reihen = ReihenRechts(vm);
        Assert.Contains(reihen, r => r.Count >= 2);
        foreach (var reihe in reihen)
            for (int i = 1; i < reihe.Count; i++)
                Assert.Equal(IoPointViewModel.SensorDiameter + 10, reihe[i].CanvasLeft - reihe[i - 1].CanvasLeft, 6);
    }
}
