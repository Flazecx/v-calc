using Lueftungstool.Core.DuctNetwork;
using Lueftungstool.Wpf.ViewModels;
using Lueftungstool.Wpf.ViewModels.FloorPlan;
using Lueftungstool.Wpf.ViewModels.Leitungsnetz;
using System.Collections.Generic;
using System.Linq;

namespace Lueftungstool.Tests.DuctNetwork;

/// <summary>
/// Zusatzfunktionen: R-Grenzen-Redimensionierung, Durchbruchsplanung light,
/// Auto-Beschriftung der Teilstrecken und Schacht-Erkennung → Festpunkt-Vorschlag.
/// </summary>
public class LeitungsnetzAFunktionenTests
{
    private static DuctNode Fest(double x, double y) =>
        new() { X_m = x, Y_m = y, Kind = DuctNodeKind.Festpunkt };

    private static DuctNode Auslass(double x, double y, double vdot) =>
        new() { X_m = x, Y_m = y, Kind = DuctNodeKind.Auslass, Vdot_m3h = vdot };

    // ── R-Grenzen-Redimensionierung ───────────────────────────────────────────

    [Fact]
    public void RGrenze_DimensioniertHoch()
    {
        var f = Fest(0, 0);
        var a = Auslass(30, 0, 300);
        var net = new DuctNetworkModel();
        net.Nodes.AddRange(new[] { f, a });
        net.Edges.Add(new DuctEdge { FromNodeId = f.Id, ToNodeId = a.Id });
        var route = DuctRouteGraph.Analyze(net);

        var normal = DuctNetworkCalculator.Calculate(net, route, new DuctCalcOptions());
        var streng = DuctNetworkCalculator.Calculate(net, route,
            new DuctCalcOptions { MaxRPaPerM = 0.1 });

        Assert.Equal(0.224, normal.Teilstrecken[0].DiameterM, 3);           // v_max-Vorschlag
        Assert.True(streng.Teilstrecken[0].DiameterM > 0.224);              // hochdimensioniert
        Assert.True(streng.Teilstrecken[0].R_PaPerM <= 0.1 + 1e-6);         // Limit eingehalten
        Assert.True(streng.Teilstrecken[0].DpTotalPa < normal.Teilstrecken[0].DpTotalPa);
    }

    // ── Durchbruchsplanung ────────────────────────────────────────────────────

    private static IReadOnlyList<(double X, double Y)> Rechteck(double x0, double y0, double x1, double y1)
        => new List<(double, double)> { (x0, y0), (x1, y0), (x1, y1), (x0, y1) };

    [Fact]
    public void Durchbruch_LeitungKreuztRaumgrenze()
    {
        var f = Fest(-5, 5);
        var a = Auslass(5, 5, 200);
        var net = new DuctNetworkModel();
        net.Nodes.AddRange(new[] { f, a });
        net.Edges.Add(new DuctEdge { FromNodeId = f.Id, ToNodeId = a.Id });

        var polys = new List<IReadOnlyList<(double X, double Y)>> { Rechteck(0, 0, 10, 10) };
        var dias = new Dictionary<string, double> { [net.Edges[0].Id] = 0.2 };

        var funde = DurchbruchFinder.Find(net, "ZUL", polys, dias);

        var db = Assert.Single(funde);
        Assert.Equal(0, db.X_m, 3);              // Schnitt an der Wand x = 0
        Assert.Equal(5, db.Y_m, 3);
        Assert.Equal(0.2, db.DuctDiameterM, 3);
        Assert.Equal(0.30, db.OpeningDiameterM, 3); // 0.2 + 0.1 Freiraum → auf 50 mm gerundet
    }

    [Fact]
    public void Durchbruch_OhneBekannteDimension_LaesstDieGroesseOffen()
    {
        var f = Fest(-5, 5);
        var a = Auslass(5, 5, 0);                // ohne Volumenstrom gibt es keinen Vorschlag
        var net = new DuctNetworkModel();
        net.Nodes.AddRange(new[] { f, a });
        net.Edges.Add(new DuctEdge { FromNodeId = f.Id, ToNodeId = a.Id });

        var polys = new List<IReadOnlyList<(double X, double Y)>> { Rechteck(0, 0, 10, 10) };

        var funde = DurchbruchFinder.Find(net, "ZUL", polys, new Dictionary<string, double>());

        var db = Assert.Single(funde);           // die Lage ist bekannt …
        Assert.Equal(0, db.X_m, 3);
        Assert.Equal(0, db.DuctDiameterM, 6);    // … die Grösse nicht: kein angenommener Durchmesser
        Assert.Equal(0, db.OpeningDiameterM, 6);
    }

    [Fact]
    public void Durchbruch_GemeinsameWand_WirdDedupliziert()
    {
        var f = Fest(5, 5);
        var a = Auslass(15, 5, 150);
        var net = new DuctNetworkModel();
        net.Nodes.AddRange(new[] { f, a });
        net.Edges.Add(new DuctEdge { FromNodeId = f.Id, ToNodeId = a.Id });

        // Zwei Räume, gemeinsame Wand bei x = 10 → Schnittpunkt käme doppelt.
        var polys = new List<IReadOnlyList<(double X, double Y)>>
        {
            Rechteck(0, 0, 10, 10),
            Rechteck(10, 0, 20, 10),
        };
        var dias = new Dictionary<string, double> { [net.Edges[0].Id] = 0.125 };

        var funde = DurchbruchFinder.Find(net, "ABL", polys, dias);

        var db = Assert.Single(funde);
        Assert.Equal(10, db.X_m, 3);
        Assert.Equal("ABL", db.Medium);
    }

    [Fact]
    public void Durchbruch_QuerDurchDenRaum_ZweiWaende()
    {
        var f = Fest(-5, 5);
        var a = Auslass(15, 5, 200);
        var net = new DuctNetworkModel();
        net.Nodes.AddRange(new[] { f, a });
        net.Edges.Add(new DuctEdge { FromNodeId = f.Id, ToNodeId = a.Id });

        var polys = new List<IReadOnlyList<(double X, double Y)>> { Rechteck(0, 0, 10, 10) };
        var funde = DurchbruchFinder.Find(net, "ZUL", polys, new Dictionary<string, double>());

        Assert.Equal(2, funde.Count);            // Eintritt x=0 und Austritt x=10
        Assert.Contains(funde, d => System.Math.Abs(d.X_m) < 0.001);
        Assert.Contains(funde, d => System.Math.Abs(d.X_m - 10) < 0.001);
    }

    // ── Auto-Beschriftung ─────────────────────────────────────────────────────

    [Fact]
    public void Labels_ZeigenDimensionUndVdotAmMittelpunkt()
    {
        var vm = new LeitungsnetzViewModel(null, null);
        vm.ActiveTool = LeitungsnetzTool.Festpunkt;
        vm.CanvasClick(0, 0);
        vm.ActiveTool = LeitungsnetzTool.Auslass;
        vm.CanvasClick(60, 0);
        vm.ActiveTool = LeitungsnetzTool.Auswahl;
        vm.CanvasClick(60, 0);
        vm.EditVdotText = "300";
        vm.ApplyNodeEditCommand.Execute(null);
        vm.ActiveTool = LeitungsnetzTool.Zeichnen;
        vm.CanvasClick(0, 0);
        vm.CanvasClick(60, 0);

        var label = Assert.Single(vm.LabelVms);
        Assert.Contains("Ø224", label.Text);
        Assert.Contains("300", label.Text);
        Assert.True(label.IsZuluft);
        Assert.Equal(30, label.CanvasX, 1);      // Mittelpunkt (Identitäts-Transform)
        Assert.True(vm.ShowLabels);              // Default an
    }

    // ── Schacht-Erkennung ─────────────────────────────────────────────────────

    [Theory]
    [InlineData("Steigzone S1", true)]
    [InlineData("Elektroschacht", true)]
    [InlineData("SCHACHT 3", true)]
    [InlineData("Büro 1", false)]
    [InlineData(null, false)]
    public void IsSchachtName_ErkenntSchachtRaeume(string? name, bool erwartet)
        => Assert.Equal(erwartet, LeitungsnetzViewModel.IsSchachtName(name));

    [Fact]
    public void SchachtVorschlag_SetztFestpunktAmSchwerpunkt_OhneDuplikate()
    {
        var rooms = new RoomsViewModel();
        var grundriss = new GrundrissViewModel(rooms);
        grundriss.Rooms.Add(new GrundrissRoomVm("Steigzone S1", 4,
            new List<(double X, double Y)> { (0, 0), (2000, 0), (2000, 2000), (0, 2000) }));
        grundriss.Rooms.Add(new GrundrissRoomVm("Büro 1", 20,
            new List<(double X, double Y)> { (3000, 0), (8000, 0), (8000, 4000), (3000, 4000) }));

        var vm = new LeitungsnetzViewModel(grundriss, rooms);
        vm.SchachtFestpunkteVorschlagenCommand.Execute(null);

        var fest = Assert.Single(vm.ZuluftNetz.Nodes);
        Assert.Equal(DuctNodeKind.Festpunkt, fest.Kind);
        Assert.Equal("Steigzone S1", fest.Label);

        vm.SchachtFestpunkteVorschlagenCommand.Execute(null); // zweiter Aufruf
        Assert.Single(vm.ZuluftNetz.Nodes);                   // kein Duplikat
    }
}
