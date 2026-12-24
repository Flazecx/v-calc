using System;
using System.Collections.Generic;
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
/// Regelkreise im Schema: Die Regler liegen auf keinem Apparat und keinem MSRL-Symbol, die
/// Signallinien laufen um alles herum und verbinden den Regler mit dem richtigen Fühler.
/// </summary>
public class RegelkreisLageTests
{
    private static SchemaViewModel Anlage(string fall)
    {
        var vm = new SchemaViewModel();
        bool Hat(string teil) => fall.Contains(teil, StringComparison.Ordinal);

        if (Hat("NurZuluft")) vm.ApplyAnlagenArt(AnlagenArt.NurZuluft);
        if (Hat("NurAbluft")) vm.ApplyAnlagenArt(AnlagenArt.NurAbluft);
        vm.ApplyAnlageTemplate(new AnlageTemplateOptions
        {
            Wrg = Hat("Platte") ? WrgTyp.Plattentauscher : Hat("Rotor") ? WrgTyp.Rotationswaermetauscher : Hat("KVS") ? WrgTyp.KVS : null,
            Heizen = !Hat("NurAbluft"),
            Kuehlen = !Hat("NurAbluft"),
            Befeuchten = Hat("Befeuchter"),
            Umluft = Hat("Umluft"),
            Frostschutz = true,
            ReplaceExisting = true,
        });
        vm.ReglWrgSteuerung = true;
        vm.ReglFrostschutzSteuerung = !Hat("NurAbluft");
        vm.ReglCo2Steuerung = !Hat("Druck");
        if (Hat("Druck"))
            foreach (var v in vm.Devices.Where(d => d.Typ == ApparatTyp.Ventilator)) v.RegelTyp = "Druckregelung Staudruck";
        if (Hat("Kaskade"))
            foreach (var e in vm.Devices.Where(d => d.Typ == ApparatTyp.Lufterhitzer)) e.RegelTyp = "Kaskadenregelung (Raum/Zuluft)";
        vm.UpdateIoList();
        vm.OnRegeltechnikStateChanged();
        vm.CoolerSeqTaupunktbegrenzung = true;
        vm.HumidifierSeqTaupunktueberwachung = true;
        vm.ShowRegelkreise = true;
        vm.RebuildRegelkreise();
        return vm;
    }

    public static TheoryData<string> Faelle => new()
    {
        "Platte", "Rotor", "KVS",
        "Platte Befeuchter Druck Kaskade", "Rotor Befeuchter Druck Kaskade", "KVS Befeuchter Druck Kaskade",
        "Platte Umluft Befeuchter", "Rotor Umluft Befeuchter", "KVS Umluft",
        "ohne", "ohne Befeuchter Druck", "NurZuluft", "NurZuluft Befeuchter Druck", "NurAbluft Druck",
    };

    // ── Masse des Gezeichneten ───────────────────────────────────────────────

    private static Rect Flaeche(IoPointViewModel p)
    {
        if (p.IsSpanning) // zwischen den Messleitungen steht der Apparat, belegt ist der Kasten
        {
            var (x, y) = p.ConnectionAnchor();
            return new Rect(x - p.HeadRadiusX(), y - p.HeadRadiusX(), 2 * p.HeadRadiusX(), 2 * p.HeadRadiusX());
        }
        var box = new Rect(p.CanvasLeft, p.CanvasTop, p.RenderWidth, p.RenderHeight);
        if (p.GetRenderSymbol() is not { } s) return box;
        var flaeche = HvacSymbolRenderer.TransformViewBoxBounds(s, box);
        if (!p.IsSensor) flaeche.Width = p.ConnectionAnchor().X + p.HeadRadiusX() - flaeche.X; // Motor ohne Raum für «Stetig»
        return flaeche;
    }

    /// <summary>Rundes Symbol: Beim Anschluss neben der Mitte liegt der Berührpunkt innerhalb der umhüllenden Box.</summary>
    private static (Point Mitte, double Radius)? Rund(SchemaViewModel vm, string name)
    {
        if (vm.Devices.FirstOrDefault(d => $"{d.Typ} {d.Id}" == name) is { Typ: ApparatTyp.Ventilator } v)
            return (new Point(v.X + v.Width / 2, v.Y + v.Height / 2),
                HvacSymbolRenderer.TransformViewBoxBounds(HvacSymbolGeometry.GetSymbol(v.Typ), new Rect(v.X + 2, v.Y + 2, v.Width - 4, v.Height - 4)).Width / 2);
        if (vm.IoPoints.FirstOrDefault(p => $"{p.Name} {p.Type}" == name) is { IsSensor: true, IsSpanning: false } p
            && p.GetRenderSymbol()?.Arcs.Count > 0)
            return (new Point(p.ConnectionAnchor().X, p.ConnectionAnchor().Y), p.HeadRadiusX());
        return null;
    }

    private static bool Durchquert(SchemaViewModel vm, string name, Rect flaeche, Point a, Point b)
    {
        if (Rund(vm, name) is not { } kreis) return Ueberdeckt(Kleiner(flaeche, 0.6), new Rect(a, b));
        var strecke = new Rect(a, b);
        var naechster = new Point(Math.Clamp(kreis.Mitte.X, strecke.Left, strecke.Right), Math.Clamp(kreis.Mitte.Y, strecke.Top, strecke.Bottom));
        return (naechster - kreis.Mitte).Length < kreis.Radius - 0.6;
    }

    private static List<(string Name, Rect R)> Gezeichnetes(SchemaViewModel vm)
    {
        var liste = vm.Devices
            .Select(d => ($"{d.Typ} {d.Id}", HvacSymbolRenderer.TransformViewBoxBounds(
                HvacSymbolGeometry.GetSymbol(d.Typ, d.Bauart), new Rect(d.X + 2, d.Y + 2, d.Width - 4, d.Height - 4))))
            .Concat(vm.IoPoints.Where(p => !p.IsSchaltschrankFunktion).Select(p => ($"{p.Name} {p.Type}", Flaeche(p))))
            .ToList();
        if (vm.WrgEnabled && vm.WrgWidth > 0) liste.Add(("WRG", new Rect(vm.WrgX, vm.WrgY, vm.WrgWidth, vm.WrgHeight)));
        return liste;
    }

    private static Rect Kasten(RegelkreisViewModel r) => SchemaViewModel.ReglerFlaeche(r.ReglerLeft, r.ReglerTop);

    private static Rect Kleiner(Rect r, double rand) => r.Width <= 2 * rand || r.Height <= 2 * rand
        ? new Rect(r.X + r.Width / 2, r.Y + r.Height / 2, 0, 0)
        : new Rect(r.X + rand, r.Y + rand, r.Width - 2 * rand, r.Height - 2 * rand);

    private static bool Ueberdeckt(Rect a, Rect b)
        => a.Left < b.Right - 0.01 && b.Left < a.Right - 0.01 && a.Top < b.Bottom - 0.01 && b.Top < a.Bottom - 0.01;

    private static IEnumerable<(RegelkreisLink Linie, Point A, Point B)> Abschnitte(SchemaViewModel vm)
        => vm.RegelkreisLinks.SelectMany(l => l.Points.Zip(l.Points.Skip(1), (a, b) => (l, a, b)));

    // ── Lage ─────────────────────────────────────────────────────────────────

    [Theory]
    [MemberData(nameof(Faelle))]
    public void Regler_LiegenAufNichts_UndUeberdeckenSichNicht(string fall)
    {
        var vm = Anlage(fall);
        Assert.NotEmpty(vm.Regelkreise);

        var fehler = new List<string>();
        foreach (var r in vm.Regelkreise)
        {
            fehler.AddRange(Gezeichnetes(vm).Where(g => Ueberdeckt(g.R, Kasten(r))).Select(g => $"{r.Key} auf {g.Name}"));
            fehler.AddRange(vm.Regelkreise.Where(a => a != r && Ueberdeckt(Kasten(a), Kasten(r))).Select(a => $"{r.Key} auf {a.Key}"));
            Assert.InRange(r.ReglerTop, -SchemaViewModel.SchemaTopPad, vm.GeraetY - 18); // über dem Gehäuse
        }
        Assert.True(fehler.Count == 0, string.Join("; ", fehler));
    }

    [Theory]
    [MemberData(nameof(Faelle))]
    public void Signallinien_LaufenRechtwinklig_UndDurchKeinSymbol(string fall)
    {
        var vm = Anlage(fall);
        var gezeichnet = Gezeichnetes(vm).Concat(vm.Regelkreise.Select(r => (r.Key, Kasten(r)))).ToList();

        var fehler = new List<string>();
        foreach (var (linie, a, b) in Abschnitte(vm))
        {
            if (Math.Abs(a.X - b.X) > 0.05 && Math.Abs(a.Y - b.Y) > 0.05)
                fehler.Add($"{linie.Key}: schräg {a} → {b}");
            // Der Anschluss berührt die Kante des eigenen Symbols, mehr nicht.
            fehler.AddRange(gezeichnet.Where(g => Durchquert(vm, g.Item1, g.Item2, a, b))
                .Select(g => $"{linie.Key}: durch {g.Item1} ({a} → {b})"));
        }
        Assert.True(fehler.Count == 0, string.Join("; ", fehler));
    }

    [Theory]
    [MemberData(nameof(Faelle))]
    public void Signallinien_LaufenNichtAufDemKanal_UndNichtAufeinander(string fall)
    {
        var vm = Anlage(fall);
        double[] kanaele = vm.IsUnidirectional ? new[] { 100.0 } : new[] { 50.0, 150.0 };
        var abschnitte = Abschnitte(vm).ToList();

        var fehler = abschnitte
            .Where(s => Math.Abs(s.A.Y - s.B.Y) < 0.05 && Math.Abs(s.A.X - s.B.X) > 1 && kanaele.Any(y => Math.Abs(y - s.A.Y) < 3))
            .Select(s => $"{s.Linie.Key}: auf dem Kanal {s.A} → {s.B}").ToList();

        // Zwei verschiedene Leitungen dürfen sich kreuzen, aber nicht decken.
        for (int i = 0; i < abschnitte.Count; i++)
            for (int j = i + 1; j < abschnitte.Count; j++)
            {
                var (s, t) = (abschnitte[i], abschnitte[j]);
                if (s.Linie == t.Linie) continue;
                double x = Math.Min(Math.Max(s.A.X, s.B.X), Math.Max(t.A.X, t.B.X)) - Math.Max(Math.Min(s.A.X, s.B.X), Math.Min(t.A.X, t.B.X));
                double y = Math.Min(Math.Max(s.A.Y, s.B.Y), Math.Max(t.A.Y, t.B.Y)) - Math.Max(Math.Min(s.A.Y, s.B.Y), Math.Min(t.A.Y, t.B.Y));
                if (x > -0.05 && y > -0.05 && Math.Max(x, y) > 0.5)
                    fehler.Add($"{s.Linie.Key}/{t.Linie.Key}: gemeinsam {s.A} → {s.B} und {t.A} → {t.B}");
            }
        Assert.True(fehler.Count == 0, string.Join("; ", fehler));
    }

    [Fact]
    public void Regler_StehtUeberSeinemStellglied()
    {
        var vm = Anlage("Rotor");
        var ventil = vm.IoPoints.Single(p => p.Funktion == "Heizventil");

        var ausgang = Assert.Single(vm.RegelkreisLinks, l => l.Key == "Frostschutz" && !l.VomFuehler);

        Assert.Equal(ventil.ConnectionAnchor().X, ausgang.Points[^1].X, 1);
        Assert.Equal(3, ausgang.Points.Count); // seitlich hinaus und gerade hinunter
    }

    // ── Verbindungen ─────────────────────────────────────────────────────────

    private static bool EndetAn(RegelkreisLink linie, IoPointViewModel punkt)
    {
        var box = Flaeche(punkt);
        box.Inflate(0.5, 0.5);
        return box.Contains(linie.Points[^1]);
    }

    private static void EndetAn(SchemaViewModel vm, string kreis, string fuehler)
        => Assert.Contains(vm.RegelkreisLinks, l => l.Key == kreis && l.VomFuehler
            && vm.IoPoints.Any(p => p.Funktion == fuehler && EndetAn(l, p)));

    [Fact]
    public void Eingang_KommtVomFuehlerDerMessgroesse()
    {
        var vm = Anlage("Rotor Befeuchter Kaskade");

        EndetAn(vm, "Frostschutz", "Frostschutzthermostat");
        EndetAn(vm, "Volumenstrom", vm.IoPoints.Single(p => p.Name == "B-CO2").Funktion);
        EndetAn(vm, "Taupunkt", "Zulufttemperaturfühler");
        EndetAn(vm, "Feuchte", "Zuluftfeuchtefühler");
        EndetAn(vm, "MaxZuluftfeuchte", "Zuluftfeuchtefühler");
        // Kaskade: Folgegrösse in der Zuluft und Führungsgrösse im Raum.
        EndetAn(vm, "Zulufttemperatur", "Zulufttemperaturfühler");
        EndetAn(vm, "Zulufttemperatur", "Raumtemperaturfühler");
    }

    [Fact]
    public void Druckregelung_BeideVentilatorenMitIhremKanaldruckfuehler()
    {
        var vm = Anlage("Rotor Druck");

        var kreis = vm.RegelkreisModelle.Single(k => k.Key == "Volumenstrom");
        var fuehler = vm.RegelkreisFuehler(kreis);

        Assert.Equal(2, fuehler.Count);
        Assert.All(fuehler, f => Assert.Equal(IoPointType.PressureSensor, f.Type));
        Assert.Equal(kreis.Stellglieder.Select(s => s.DeviceId).Order(), fuehler.Select(f => f.AttachedDeviceId).Order());
        Assert.Equal(2, vm.RegelkreisLinks.Count(l => l.Key == "Volumenstrom" && l.VomFuehler));
    }

    [Theory]
    [MemberData(nameof(Faelle))]
    public void Kanalfuehler_StehenAusserhalbDesGeraetsAufIhremKanal(string fall)
    {
        var vm = Anlage(fall);
        double[] kanaele = vm.IsUnidirectional ? new[] { 100.0 } : new[] { 50.0, 150.0 };

        // Der wasserseitige Frostschutzfühler misst nicht im Kanal: Er sitzt am Lufterhitzer.
        foreach (var p in vm.IoPoints.Where(p => p.IsDuctSensor && !p.AmApparat))
        {
            Assert.Contains(kanaele, y => Math.Abs(y - (p.CanvasTop + p.RenderHeight)) < 0.01);
            Assert.True(p.CanvasLeft >= vm.GeraetX + vm.GeraetWidth || p.CanvasLeft + p.RenderWidth <= vm.GeraetX, $"{p.Name} im Gerät");
            Assert.DoesNotContain(vm.Devices, d => Ueberdeckt(new Rect(d.X, d.Y, d.Width, d.Height), Flaeche(p)));
        }
        if (vm.AnlagenArt == AnlagenArt.NurAbluft) // Abluft tritt hier links ein
            Assert.All(vm.IoPoints.Where(p => p.Type == IoPointType.PressureSensor), p => Assert.True(p.CanvasLeft < vm.GeraetX));
    }

    /// <summary>Gleiche Anlagen sehen gleich aus: Die Fühler stehen vom Gerät weg in der Reihenfolge der I/O-Liste.</summary>
    [Theory]
    [MemberData(nameof(Faelle))]
    public void Kanalfuehler_StehenInDerReihenfolgeDerListe(string fall)
    {
        static void Pruefe(SchemaViewModel vm)
        {
            var platz = vm.IoList.Select((e, i) => (e.Id, i)).ToDictionary(x => x.Id, x => x.i);
            double mitte = vm.GeraetX + vm.GeraetWidth / 2;
            foreach (var spur in vm.IoPoints.Where(p => p.IsDuctSensor)
                         .GroupBy(p => (Y: Math.Round(p.CanvasTop + p.RenderHeight), Links: p.CanvasLeft < mitte)))
            {
                var vomGeraetWeg = spur.OrderBy(p => Math.Abs(p.CanvasLeft + p.RenderWidth / 2 - mitte))
                    .Select(p => platz[p.IoEntryReferenceId!.Value]).ToList();
                Assert.Equal(vomGeraetWeg.Order(), vomGeraetWeg);
            }
        }

        var anlage = Anlage(fall);
        Pruefe(anlage);

        var geladen = new SchemaViewModel();
        geladen.ApplySchemaDto(anlage.ToSchemaDto());
        Pruefe(geladen);
        Assert.Equal(
            anlage.IoPoints.Where(p => p.IsDuctSensor).Select(p => (p.Name, Math.Round(p.CanvasLeft, 1))).Order(),
            geladen.IoPoints.Where(p => p.IsDuctSensor).Select(p => (p.Name, Math.Round(p.CanvasLeft, 1))).Order());
    }

    [Fact]
    public void Kanalfuehler_VonHandAngefuegt_StehtAmEnde()
    {
        var vm = Anlage("Rotor");
        var erhitzer = vm.Devices.Single(d => d.Typ == ApparatTyp.Lufterhitzer);

        var eigener = vm.AddIoPoint(erhitzer.Id, IoPointType.TemperatureSensor, IoPlacement.AfterDevice, "A-eigener");

        Assert.All(vm.IoPoints.Where(p => p.IsDuctSensor && p != eigener && p.CanvasTop + p.RenderHeight < 60),
            p => Assert.True(p.CanvasLeft < eigener.CanvasLeft, p.Name));
    }

    [Fact]
    public void Vereisungsschutz_MisstDieFortluftNachDerWrg()
    {
        var vm = Anlage("Platte");
        var fuehler = vm.IoPoints.Single(p => p.Name == IoListGenerator.FortluftfuehlerWrg);

        Assert.Equal(IoPointType.TemperatureSensor, fuehler.Type);
        Assert.Equal(150, fuehler.CanvasTop + fuehler.RenderHeight, 1); // Fortluft: untere Spur …
        Assert.True(fuehler.CanvasLeft + fuehler.RenderWidth <= vm.GeraetX); // … links vom Gerät
        EndetAn(vm, "VereisungsschutzWrg", "Fortlufttemperaturfühler");
        EndetAn(vm, "Taupunkt", "Zulufttemperaturfühler"); // unverändert in der Zuluft
    }

    [Fact]
    public void Vereisungsschutz_FuehlerGeloescht_HatKeineErfundeneMesslinie()
    {
        var vm = Anlage("Platte");

        vm.RemoveIoPoint(vm.IoPoints.Single(p => p.Name == IoListGenerator.FortluftfuehlerWrg));
        vm.UpdateIoList();

        Assert.DoesNotContain(vm.IoPoints, p => p.Name == IoListGenerator.FortluftfuehlerWrg);
        Assert.Contains(vm.Regelkreise, r => r.Key == "VereisungsschutzWrg");
        Assert.DoesNotContain(vm.RegelkreisLinks, l => l.Key == "VereisungsschutzWrg" && l.VomFuehler);
    }

    [Fact]
    public void Fortluftfuehler_FolgtFolMin()
    {
        bool Da(SchemaViewModel s) => s.IoList.Any(e => e.SourceKey == IoListGenerator.FortluftfuehlerWrg);
        var vm = Anlage("Platte");
        Assert.True(Da(vm));

        vm.FrostschutzEnabled = false;
        Assert.False(Da(vm));
        vm.FrostschutzEnabled = true;
        Assert.True(Da(vm));

        foreach (var typ in new[] { WrgTyp.Rotationswaermetauscher, WrgTyp.KVS })
        {
            vm.SelectedWrgTyp = typ; // «FOL min» wirkt nur beim Plattentauscher
            Assert.False(Da(vm));
        }
        vm.SelectedWrgTyp = WrgTyp.Plattentauscher;
        Assert.Single(vm.IoPoints, p => p.Name == IoListGenerator.FortluftfuehlerWrg);
        vm.ReglWrgSteuerung = false;
        Assert.False(Da(vm));
    }

    [Theory]
    [InlineData("Platte", 50)]
    [InlineData("Rotor", 150)]
    public void Co2Fuehler_IstLuftqualitaetsfuehlerInDerAbluft(string fall, double spur)
    {
        var vm = Anlage(fall);
        var co2 = vm.IoPoints.Single(p => p.Name == "B-CO2");

        Assert.Equal(IoPointType.AirQualitySensor, co2.Type);
        Assert.Equal(spur, co2.CanvasTop + co2.RenderHeight, 1);
    }

    [Fact]
    public void Co2Fuehler_AusAelteremStand_WirdBerichtigt()
    {
        var vm = Anlage("Rotor");
        vm.IoPoints.Single(p => p.Name == "B-CO2").Type = IoPointType.AirflowSensor;

        vm.UpdateIoList();

        Assert.Equal(IoPointType.AirQualitySensor, vm.IoPoints.Single(p => p.Name == "B-CO2").Type);
    }

    // ── Verschieben ──────────────────────────────────────────────────────────

    [Fact]
    public void VonHandVerschoben_BleibtDort_AndereReglerBleibenStehen()
    {
        var vm = Anlage("Rotor");
        var tc = vm.Regelkreise.Single(r => r.Key == "Zulufttemperatur");
        var andere = vm.Regelkreise.Where(r => r != tc).ToDictionary(r => r.Key, r => (r.ReglerLeft, r.ReglerTop));
        var (x, y) = (tc.ReglerLeft, tc.ReglerTop);

        vm.ApplyRegelkreisDrag(tc.Key, 60, -10);

        Assert.Same(tc, vm.Regelkreise.Single(r => r.Key == "Zulufttemperatur")); // sonst verliert die Maus den Griff
        Assert.Equal((x + 60, y - 10), (tc.ReglerLeft, tc.ReglerTop));
        Assert.All(andere, a => Assert.Equal(a.Value, vm.Regelkreise.Where(r => r.Key == a.Key).Select(r => (r.ReglerLeft, r.ReglerTop)).Single()));
        var kasten = Kasten(tc);
        Assert.Contains(vm.RegelkreisLinks, l => l.Key == tc.Key && l.VomFuehler
            && Math.Abs(l.Points[0].X - kasten.Right) < 0.05 && Math.Abs(l.Points[0].Y - (kasten.Y + kasten.Height / 2)) < 0.05);

        vm.UpdateIoList();
        Assert.Equal((x + 60, y - 10), (tc.ReglerLeft, tc.ReglerTop));
    }

    [Fact]
    public void VonHandVerschoben_BleibtNachSpeichernUndOeffnen()
    {
        var vm = Anlage("Rotor");
        Assert.Null(vm.ToSchemaDto().RegelkreisOffsets); // nichts verschoben, nichts in der Datei
        var tc = vm.Regelkreise.Single(r => r.Key == "Zulufttemperatur");
        vm.ApplyRegelkreisDrag(tc.Key, 60, -10);

        var json = System.Text.Json.JsonSerializer.Serialize(vm.ToSchemaDto());
        var geladen = new SchemaViewModel();
        geladen.ApplySchemaDto(System.Text.Json.JsonSerializer.Deserialize<Lueftungstool.Wpf.Persistence.SchemaDto>(json)!);
        geladen.ShowRegelkreise = true;

        foreach (var r in vm.Regelkreise)
        {
            var neu = geladen.Regelkreise.Single(g => g.Key == r.Key);
            Assert.Equal(r.ReglerLeft, neu.ReglerLeft, 1);
            Assert.Equal(r.ReglerTop, neu.ReglerTop, 1);
        }

        // Ein Projekt ohne Verschiebungen übernimmt keine aus dem vorher geladenen.
        geladen.ApplySchemaDto(Anlage("Rotor").ToSchemaDto());
        Assert.Null(geladen.ToSchemaDto().RegelkreisOffsets);
    }

    [Fact]
    public void AutoPosition_SetztNurDiesenReglerZurueck()
    {
        var vm = Anlage("Rotor");
        var tc = vm.Regelkreise.Single(r => r.Key == "Zulufttemperatur");
        var (x, y) = (tc.ReglerLeft, tc.ReglerTop);
        vm.ApplyRegelkreisDrag(tc.Key, 60, -10);
        vm.ApplyRegelkreisDrag("Volumenstrom", -40, 0);

        vm.ResetRegelkreisLage(tc.Key);

        Assert.Equal((x, y), (tc.ReglerLeft, tc.ReglerTop));
        Assert.Equal("Volumenstrom", Assert.Single(vm.ToSchemaDto().RegelkreisOffsets!).Key);
    }

    [Fact]
    public void NeueKette_VerwirftAlteVerschiebungen()
    {
        var vm = Anlage("Rotor");
        vm.ApplyRegelkreisDrag("Zulufttemperatur", 60, -10);

        vm.ApplyAnlageTemplate(new AnlageTemplateOptions { Heizen = true, ReplaceExisting = true });

        Assert.Null(vm.ToSchemaDto().RegelkreisOffsets);
    }

    [Fact]
    public void UeberDenBlattrandGezogen_FolgtDerMausSofortZurueck()
    {
        var vm = Anlage("Rotor");
        var tc = vm.Regelkreise.Single(r => r.Key == "Zulufttemperatur");

        vm.ApplyRegelkreisDrag(tc.Key, 0, -5000);
        Assert.Equal(-SchemaViewModel.SchemaTopPad, tc.ReglerTop);
        vm.ApplyRegelkreisDrag(tc.Key, 0, 10);

        Assert.Equal(-SchemaViewModel.SchemaTopPad + 10, tc.ReglerTop);
    }

    [Fact]
    public void ReglerReihe_FolgtDemGehaeuse()
    {
        var vm = Anlage("Rotor");
        double vorher = vm.Regelkreise[0].ReglerTop, gehaeuse = vm.GeraetY;

        vm.GeraetY = gehaeuse + 12;
        Assert.Equal(vorher + 12, vm.Regelkreise[0].ReglerTop, 3);

        // Bis an den oberen Blattrand gezogen: Darüber ist kein Platz mehr, die Reihe steht im Gehäuse.
        vm.GeraetY = -SchemaViewModel.SchemaTopPad;
        Assert.All(vm.Regelkreise, r => Assert.True(r.ReglerTop > vm.GeraetY + 17));
        Assert.DoesNotContain(Gezeichnetes(vm), g => vm.Regelkreise.Any(r => Ueberdeckt(g.R, Kasten(r))));
    }

    [Fact]
    public void ApparatVerschoben_LinienLaufenMit()
    {
        var vm = Anlage("Rotor");
        var kuehler = vm.Devices.Single(d => d.Typ == ApparatTyp.Luftkuehler);
        var ventil = vm.IoPoints.Single(p => p.Funktion == "Kühlventil");
        double vorher = ventil.CanvasLeft;

        kuehler.X += 100;
        vm.RebuildAllIoPointPositions();

        Assert.Equal(vorher + 100, ventil.CanvasLeft, 1);
        Assert.True(EndetAn(vm.RegelkreisLinks.Single(l => l.Key == "Taupunkt" && !l.VomFuehler), ventil));
    }

    [Fact]
    public void Ausgeblendet_KeineReglerUndLinien_EingeblendetWiederDa()
    {
        var vm = Anlage("Rotor");
        int linien = vm.RegelkreisLinks.Count;

        vm.ShowRegelkreise = false;
        vm.RebuildRegelkreise();
        Assert.Empty(vm.RegelkreisLinks);
        Assert.Empty(vm.Regelkreise);

        vm.ShowRegelkreise = true;
        Assert.Equal(linien, vm.RegelkreisLinks.Count);
    }

    // ── DXF ──────────────────────────────────────────────────────────────────

    [Fact]
    public void Dxf_MedienLegendeWeichtDenReglernAus()
    {
        var vm = Anlage("Rotor");
        var tc = vm.Regelkreise.Single(r => r.Key == "Zulufttemperatur");
        vm.ApplyRegelkreisDrag(tc.Key, 560 - tc.ReglerLeft, 0); // mitten auf den Platz der Legende

        var pfad = Path.Combine(Path.GetTempPath(), $"vcalc-regler-{Guid.NewGuid():N}.dxf");
        try
        {
            new DxfExportService().Export(vm, pfad);
            var dxf = DxfFile.Load(pfad);
            double legende = dxf.Entities.OfType<DxfText>().Where(t => t.Value is "Medien" or "Fortluft").Min(t => t.Location.Y);
            double regler = dxf.Entities.OfType<DxfText>().Single(t => t.Layer == "REGELUNG" && t.Value == "TC").Location.Y;
            Assert.True(legende > regler + 5, $"Legende {legende}, Regler {regler}");
        }
        finally { File.Delete(pfad); }
    }
}
