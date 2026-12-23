using Lueftungstool.Core.DuctNetwork;
using System.Linq;
using CoreMedium = Lueftungstool.Core.Domain.Medium;

namespace Lueftungstool.Tests.DuctNetwork;

/// <summary>
/// Kern des Leitungsnetz-Tabs (Phase 1, docs/LEITUNGSNETZ_KONZEPT.md):
/// Teilstrecken-Segmentierung (Grenzen an Festpunkt/Abzweig/
/// Auslass/Dimensionswechsel), V̇-Kumulation von den Auslässen zum Festpunkt,
/// Validierung (Festpunkt, Ringe, offene Enden). Koordinaten in Metern, 3D.
/// </summary>
public class DuctRouteGraphTests
{
    private static DuctNode Fest(double x, double y, double z = 0, string? label = null) =>
        new() { X_m = x, Y_m = y, Z_m = z, Kind = DuctNodeKind.Festpunkt, Label = label };

    private static DuctNode Punkt(double x, double y, double z = 0) =>
        new() { X_m = x, Y_m = y, Z_m = z, Kind = DuctNodeKind.Punkt };

    private static DuctNode Auslass(double x, double y, double vdot, double z = 0) =>
        new() { X_m = x, Y_m = y, Z_m = z, Kind = DuctNodeKind.Auslass, Vdot_m3h = vdot };

    private static DuctNetworkModel Net(params DuctNode[] nodes)
    {
        var net = new DuctNetworkModel { Medium = CoreMedium.Zuluft };
        net.Nodes.AddRange(nodes);
        return net;
    }

    private static DuctEdge Connect(DuctNetworkModel net, DuctNode a, DuctNode b,
        double? diameterM = null)
    {
        var e = new DuctEdge { FromNodeId = a.Id, ToNodeId = b.Id, DiameterM = diameterM };
        net.Edges.Add(e);
        return e;
    }

    [Fact]
    public void EinfacherStrang_EineTeilstrecke_MitLaengeUndVdot()
    {
        var f = Fest(0, 0);
        var p = Punkt(5, 0);
        var a = Auslass(10, 0, 120);
        var net = Net(f, p, a);
        Connect(net, f, p);
        Connect(net, p, a);

        var r = DuctRouteGraph.Analyze(net);

        var ts = Assert.Single(r.Teilstrecken);
        Assert.Equal(10, ts.LengthM, 3);          // Zwischenpunkt wird verschmolzen
        Assert.Equal(120, ts.Vdot_m3h, 3);
        Assert.Equal(1, ts.AuslassCount);
        Assert.True(ts.StartsAtFestpunkt);
        Assert.Equal(120, r.TotalVdot_m3h, 3);
        Assert.Empty(r.Issues);
    }

    [Fact]
    public void TStueck_DreiTeilstrecken_VdotKumuliert()
    {
        var f = Fest(0, 0);
        var j = Punkt(5, 0);
        var a1 = Auslass(5, 5, 100);
        var a2 = Auslass(5, -5, 50);
        var net = Net(f, j, a1, a2);
        Connect(net, f, j);
        Connect(net, j, a1);
        Connect(net, j, a2);

        var r = DuctRouteGraph.Analyze(net);

        Assert.Equal(3, r.Teilstrecken.Count);
        var haupt = r.Teilstrecken.Single(t => t.StartsAtFestpunkt);
        Assert.Equal(150, haupt.Vdot_m3h, 3);     // Summe beider Auslässe
        Assert.Equal(2, haupt.AuslassCount);
        Assert.Equal(5, haupt.LengthM, 3);

        var zweige = r.Teilstrecken.Where(t => !t.StartsAtFestpunkt).ToList();
        Assert.Contains(zweige, t => System.Math.Abs(t.Vdot_m3h - 100) < 0.001);
        Assert.Contains(zweige, t => System.Math.Abs(t.Vdot_m3h - 50) < 0.001);
        Assert.Equal(150, r.TotalVdot_m3h, 3);
    }

    [Fact]
    public void Knick_ZaehltLaenge_TrenntAberKeineTeilstrecke()
    {
        var f = Fest(0, 0);
        var k = Punkt(3, 0);
        var a = Auslass(3, 4, 80);
        var net = Net(f, k, a);
        Connect(net, f, k);
        Connect(net, k, a);

        var r = DuctRouteGraph.Analyze(net);

        var ts = Assert.Single(r.Teilstrecken);
        Assert.Equal(7, ts.LengthM, 3);           // 3 + 4, Knick trennt nicht
    }

    [Fact]
    public void HoehenversprungZ_ZaehltInDieLaenge()
    {
        var f = Fest(0, 0, z: 0);
        var a = Auslass(0, 0, 60, z: 3);          // reiner Steigabschnitt
        var net = Net(f, a);
        Connect(net, f, a);

        var r = DuctRouteGraph.Analyze(net);

        Assert.Equal(3, Assert.Single(r.Teilstrecken).LengthM, 3);
    }

    [Fact]
    public void Dimensionswechsel_TrenntTeilstrecke()
    {
        var f = Fest(0, 0);
        var p = Punkt(5, 0);
        var a = Auslass(10, 0, 90);
        var net = Net(f, p, a);
        Connect(net, f, p, diameterM: 0.200);
        Connect(net, p, a, diameterM: 0.125);

        var r = DuctRouteGraph.Analyze(net);

        Assert.Equal(2, r.Teilstrecken.Count);
        Assert.Equal("Ø0.200", r.Teilstrecken[0].DimensionSignature);
        Assert.Equal("Ø0.125", r.Teilstrecken[1].DimensionSignature);
        Assert.All(r.Teilstrecken, t => Assert.Equal(90, t.Vdot_m3h, 3));
    }

    [Fact]
    public void OhneFestpunkt_Issue_KeineTeilstrecken()
    {
        var p = Punkt(0, 0);
        var a = Auslass(5, 0, 100);
        var net = Net(p, a);
        Connect(net, p, a);

        var r = DuctRouteGraph.Analyze(net);

        Assert.Empty(r.Teilstrecken);
        Assert.Contains(r.Issues, i => i.Code == DuctRouteGraph.IssueNoFestpunkt);
    }

    [Fact]
    public void ZweiFestpunkte_Warnung_AberBerechnungLaeuft()
    {
        var f1 = Fest(0, 0, label: "Steigzone");
        var f2 = Fest(10, 0, label: "Geräteanschluss");
        var a = Auslass(5, 5, 100);
        var j = Punkt(5, 0);
        var net = Net(f1, f2, j, a);
        Connect(net, f1, j);
        Connect(net, j, f2);
        Connect(net, j, a);

        var r = DuctRouteGraph.Analyze(net);

        Assert.Contains(r.Issues, i => i.Code == DuctRouteGraph.IssueMultipleFestpunkte);
        Assert.NotEmpty(r.Teilstrecken);
    }

    [Fact]
    public void Ring_Issue_KeineTeilstrecken()
    {
        var f = Fest(0, 0);
        var p1 = Punkt(5, 0);
        var p2 = Punkt(5, 5);
        var net = Net(f, p1, p2);
        Connect(net, f, p1);
        Connect(net, p1, p2);
        Connect(net, p2, f); // Masche

        var r = DuctRouteGraph.Analyze(net);

        Assert.Empty(r.Teilstrecken);
        Assert.Contains(r.Issues, i => i.Code == DuctRouteGraph.IssueCycle);
    }

    [Fact]
    public void OffenesEnde_OhneAuslass_Issue()
    {
        var f = Fest(0, 0);
        var p = Punkt(5, 0);
        var net = Net(f, p);
        Connect(net, f, p);

        var r = DuctRouteGraph.Analyze(net);

        Assert.Contains(r.Issues, i => i.Code == DuctRouteGraph.IssueOpenEnd);
    }

    [Fact]
    public void AuslassOhneVolumenstrom_Issue()
    {
        var f = Fest(0, 0);
        var a = Auslass(5, 0, 0);
        var net = Net(f, a);
        Connect(net, f, a);

        var r = DuctRouteGraph.Analyze(net);

        Assert.Contains(r.Issues, i => i.Code == DuctRouteGraph.IssueAuslassOhneVdot);
    }

    [Fact]
    public void ZweiGetrennteKomponenten_BeideBerechnet()
    {
        var f1 = Fest(0, 0);
        var a1 = Auslass(5, 0, 100);
        var f2 = Fest(20, 0);
        var a2 = Auslass(25, 0, 60);
        var net = Net(f1, a1, f2, a2);
        Connect(net, f1, a1);
        Connect(net, f2, a2);

        var r = DuctRouteGraph.Analyze(net);

        Assert.Equal(2, r.Teilstrecken.Count);
        Assert.Equal(160, r.TotalVdot_m3h, 3);
        Assert.Empty(r.Issues);
    }

    [Fact]
    public void UnverbundenerKnoten_IstKeinFehler_NurUnfertig()
    {
        var f = Fest(0, 0);
        var a = Auslass(5, 0, 100);
        var frei = Auslass(50, 50, 40); // platziert, noch nicht angeschlossen
        var net = Net(f, a, frei);
        Connect(net, f, a);

        var r = DuctRouteGraph.Analyze(net);

        Assert.Single(r.Teilstrecken);
        Assert.DoesNotContain(r.Issues, i => i.Code == DuctRouteGraph.IssueNoFestpunkt);
    }

    [Fact]
    public void KanteAufGeloeschtenKnoten_WirdIgnoriert_MitIssue()
    {
        var f = Fest(0, 0);
        var a = Auslass(5, 0, 100);
        var net = Net(f, a);
        Connect(net, f, a);
        net.Edges.Add(new DuctEdge { FromNodeId = f.Id, ToNodeId = "geloescht" });

        var r = DuctRouteGraph.Analyze(net);

        Assert.Single(r.Teilstrecken);
        Assert.Contains(r.Issues, i => i.Code == DuctRouteGraph.IssueDanglingEdge);
    }
}
