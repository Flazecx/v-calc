using Lueftungstool.Core.DuctNetwork;
using Lueftungstool.Core.PressureLoss;
using System.Linq;

namespace Lueftungstool.Tests.DuctNetwork;

/// <summary>
/// Leitungsnetz Phase 3: Dimensionsvorschlag (Reihe der Wickelfalzrohre nach v_max),
/// Δp je Teilstrecke (Reibung + ζ-Richtwerte + Endauslass-Pauschale),
/// Strang-Δp, massgebender Strang und Abgleich-Δp je Festpunkt.
/// </summary>
public class DuctNetworkCalculatorTests
{
    private static DuctNode Fest(double x, double y) =>
        new() { X_m = x, Y_m = y, Kind = DuctNodeKind.Festpunkt };

    private static DuctNode Punkt(double x, double y) =>
        new() { X_m = x, Y_m = y, Kind = DuctNodeKind.Punkt };

    private static DuctNode Auslass(double x, double y, double vdot, string? label = null) =>
        new() { X_m = x, Y_m = y, Kind = DuctNodeKind.Auslass, Vdot_m3h = vdot, Label = label };

    private static DuctNetworkModel Net(params DuctNode[] nodes)
    {
        var net = new DuctNetworkModel();
        net.Nodes.AddRange(nodes);
        return net;
    }

    private static void Connect(DuctNetworkModel net, DuctNode a, DuctNode b, double? diameterM = null)
        => net.Edges.Add(new DuctEdge { FromNodeId = a.Id, ToNodeId = b.Id, DiameterM = diameterM });

    private static DuctCalcResult Calc(DuctNetworkModel net)
        => DuctNetworkCalculator.Calculate(net, DuctRouteGraph.Analyze(net));

    [Fact]
    public void EinfacherStrang_RohrVorschlagNachVmax()
    {
        var f = Fest(0, 0);
        var a = Auslass(10, 0, 300);
        var net = Net(f, a);
        Connect(net, f, a);

        var r = Calc(net);

        var ts = Assert.Single(r.Teilstrecken);
        // 300 m³/h bei Richtgeschwindigkeit 2.5 m/s (Startwert) → erforderlich Ø206 → Rohr Ø224.
        Assert.Equal(0.224, ts.DiameterM, 3);
        Assert.False(ts.IsFixedDimension);
        Assert.InRange(ts.VelocityMps, 2.0, 2.5);
        Assert.False(ts.VelocityExceeded);
        Assert.True(ts.DpReibungPa > 0);
        Assert.Equal(30, ts.DpAuslassPa, 1);      // Endauslass-Pauschale
        Assert.True(ts.DpTotalPa > 30);

        var strang = Assert.Single(r.Straenge);
        Assert.True(strang.IsMassgebend);
        Assert.Equal(0, strang.AbgleichDpPa, 3);
        Assert.Equal(strang.DpPa, r.MaxDpPa, 3);
    }

    [Fact]
    public void FesteDimension_WirdRespektiert_UndVGeprueft()
    {
        var f = Fest(0, 0);
        var a = Auslass(10, 0, 300);
        var net = Net(f, a);
        Connect(net, f, a, diameterM: 0.125);   // bewusst zu klein

        var ts = Assert.Single(Calc(net).Teilstrecken);

        Assert.True(ts.IsFixedDimension);
        Assert.Equal(0.125, ts.DiameterM, 3);
        Assert.True(ts.VelocityMps > 6);        // ≈ 6.8 m/s
        Assert.True(ts.VelocityExceeded);       // über v_max-Richtwert
    }

    [Fact]
    public void Bogen_ErhoehtZeta()
    {
        var f = Fest(0, 0);
        var k = Punkt(5, 0);
        var a = Auslass(5, 5, 200);
        var net = Net(f, k, a);
        Connect(net, f, k);
        Connect(net, k, a);

        var ts = Assert.Single(Calc(net).Teilstrecken);

        Assert.Equal(1, ts.BogenCount);          // 90°-Knick
        Assert.InRange(ts.ZetaSum, 0.29, 0.31);  // Default ζ_Bogen = 0.3
        Assert.True(ts.DpZetaPa > 0);
    }

    [Fact]
    public void TStueck_DurchgangUndAbzweig_WerdenGetrenntBewertet()
    {
        var f = Fest(0, 0);
        var j = Punkt(5, 0);
        var gerade = Auslass(10, 0, 100);
        var seitlich = Auslass(5, 5, 100);
        var net = Net(f, j, gerade, seitlich);
        Connect(net, f, j);
        Connect(net, j, gerade);
        Connect(net, j, seitlich);

        var r = Calc(net);

        // Gerade weiter: nur der kleine Verlust des durchgehenden Asts
        var durchgang = r.Teilstrecken.Single(t => t.Teilstrecke.ToNodeId == gerade.Id);
        Assert.Equal(TStueckArt.Durchgang, durchgang.TStueck);
        Assert.Equal(ZetaStartwerte.TStueckDurchgang, durchgang.ZetaSum, 6);

        // Abbiegend: der volle Abzweigverlust
        var abzweig = r.Teilstrecken.Single(t => t.Teilstrecke.ToNodeId == seitlich.Id);
        Assert.Equal(TStueckArt.Abzweig, abzweig.TStueck);
        Assert.Equal(ZetaStartwerte.TStueckAbzweig, abzweig.ZetaSum, 6);
        Assert.Equal(0, abzweig.BogenCount);     // die Umlenkung steckt im T-Stück, kein Bogen dazu

        Assert.True(ZetaStartwerte.TStueckAbzweig > ZetaStartwerte.TStueckDurchgang);

        var haupt = r.Teilstrecken.Single(t => t.Teilstrecke.StartsAtFestpunkt);
        Assert.Equal(TStueckArt.Keines, haupt.TStueck);
        Assert.Equal(0, haupt.ZetaSum, 6);       // gerade Hauptstrecke ohne Formstück
    }

    [Fact]
    public void TStueck_BeideAesteBiegenAb_BeideSindAbzweig()
    {
        var f = Fest(0, 0);
        var j = Punkt(5, 0);
        var links = Auslass(5, 5, 100);
        var rechts = Auslass(5, -5, 100);
        var net = Net(f, j, links, rechts);
        Connect(net, f, j);
        Connect(net, j, links);
        Connect(net, j, rechts);

        var zweige = Calc(net).Teilstrecken.Where(t => !t.Teilstrecke.StartsAtFestpunkt).ToList();

        Assert.Equal(2, zweige.Count);
        Assert.All(zweige, t => Assert.Equal(TStueckArt.Abzweig, t.TStueck));
        Assert.All(zweige, t => Assert.Equal(ZetaStartwerte.TStueckAbzweig, t.ZetaSum, 6));
    }

    [Fact]
    public void Festpunkt_MitZweiAbgaengen_IstEinAbzweig()
    {
        // Am Festpunkt kommt die Luft von aussen und teilt sich auf zwei Leitungen auf
        var f = Fest(0, 0);
        var a1 = Auslass(-10, 0, 100);
        var a2 = Auslass(10, 0, 100);
        var net = Net(f, a1, a2);
        Connect(net, f, a1);
        Connect(net, f, a2);

        var r = Calc(net);

        Assert.Equal(2, r.Teilstrecken.Count);
        Assert.All(r.Teilstrecken, t => Assert.Equal(TStueckArt.Abzweig, t.TStueck));
    }

    [Fact]
    public void Festpunkt_MitEinemAbgang_HatKeinTStueck()
    {
        var f = Fest(0, 0);
        var a = Auslass(10, 0, 100);
        var net = Net(f, a);
        Connect(net, f, a);

        var ts = Assert.Single(Calc(net).Teilstrecken);

        Assert.Equal(TStueckArt.Keines, ts.TStueck);
        Assert.Equal(0, ts.ZetaSum, 6);
    }

    [Fact]
    public void EigeneBeiwerte_WerdenVerwendet()
    {
        var f = Fest(0, 0);
        var j = Punkt(5, 0);
        var gerade = Auslass(10, 0, 100);
        var k = Punkt(5, 5);
        var seitlich = Auslass(10, 5, 100);
        var net = Net(f, j, gerade, k, seitlich);
        Connect(net, f, j);
        Connect(net, j, gerade);
        Connect(net, j, k);
        Connect(net, k, seitlich);

        var opts = new DuctCalcOptions
        {
            ZetaBogen90 = 0.7, ZetaTAbzweig = 2.2, ZetaTDurchgang = 0.05, AuslassDpPa = 45,
        };
        var r = DuctNetworkCalculator.Calculate(net, DuctRouteGraph.Analyze(net), opts);

        var durchgang = r.Teilstrecken.Single(t => t.Teilstrecke.ToNodeId == gerade.Id);
        Assert.Equal(0.05, durchgang.ZetaSum, 6);
        Assert.Equal(45, durchgang.DpAuslassPa, 6);

        var abzweig = r.Teilstrecken.Single(t => t.Teilstrecke.ToNodeId == seitlich.Id);
        Assert.Equal(1, abzweig.BogenCount);
        Assert.Equal(2.2 + 0.7, abzweig.ZetaSum, 6);
    }

    [Fact]
    public void EinzelverlustDerStrecke_IstZetaMalStaudruck()
    {
        var f = Fest(0, 0);
        var j = Punkt(5, 0);
        var gerade = Auslass(10, 0, 100);
        var seitlich = Auslass(5, 5, 100);
        var net = Net(f, j, gerade, seitlich);
        Connect(net, f, j);
        Connect(net, j, gerade);
        Connect(net, j, seitlich);

        var abzweig = Calc(net).Teilstrecken.Single(t => t.Teilstrecke.ToNodeId == seitlich.Id);

        // Staudruck der Strecke aus ihrer eigenen Geschwindigkeit (Luft bei 0 m, 20 °C)
        var rho = DuctPressureLoss.AirDensityKgPerM3(0, 20);
        var staudruck = rho / 2.0 * abzweig.VelocityMps * abzweig.VelocityMps;
        Assert.Equal(abzweig.ZetaSum * staudruck, abzweig.DpZetaPa, 6);
    }

    [Fact]
    public void MassgebenderStrang_UndAbgleich()
    {
        var f = Fest(0, 0);
        var j = Punkt(5, 0);
        var nah = Auslass(5, 2, 100, "Nah");
        var fern = Auslass(45, 0, 100, "Fern");   // deutlich längerer Weg
        var net = Net(f, j, nah, fern);
        Connect(net, f, j);
        Connect(net, j, nah);
        Connect(net, j, fern);

        var r = Calc(net);

        Assert.Equal(2, r.Straenge.Count);
        var massgebend = Assert.Single(r.Straenge, s => s.IsMassgebend);
        Assert.Equal("Fern", massgebend.AuslassLabel);
        Assert.Equal(0, massgebend.AbgleichDpPa, 3);

        var anderer = r.Straenge.Single(s => !s.IsMassgebend);
        Assert.True(anderer.AbgleichDpPa > 0);
        Assert.Equal(r.MaxDpPa - anderer.DpPa, anderer.AbgleichDpPa, 3);
    }

    [Fact]
    public void GetrennteKomponenten_JeEigenerMassgebenderStrang()
    {
        var f1 = Fest(0, 0);
        var a1 = Auslass(20, 0, 200);
        var f2 = Fest(0, 50);
        var a2 = Auslass(5, 50, 100);
        var net = Net(f1, a1, f2, a2);
        Connect(net, f1, a1);
        Connect(net, f2, a2);

        var r = Calc(net);

        Assert.Equal(2, r.Straenge.Count);
        Assert.All(r.Straenge, s => Assert.True(s.IsMassgebend));   // je Komponente einer
        Assert.All(r.Straenge, s => Assert.Equal(0, s.AbgleichDpPa, 3));
    }

    [Fact]
    public void StrangKette_SummiertTeilstreckenUeberAbzweigeHinweg()
    {
        var f = Fest(0, 0);
        var j = Punkt(10, 0);
        var a1 = Auslass(10, 5, 100);
        var a2 = Auslass(30, 0, 100);
        var net = Net(f, j, a1, a2);
        Connect(net, f, j);
        Connect(net, j, a1);
        Connect(net, j, a2);

        var r = Calc(net);
        var fernStrang = r.Straenge.Single(s => s.AuslassNodeId == a2.Id);

        Assert.Equal(2, fernStrang.TeilstreckenIds.Count); // Haupt + Zweig
        var summe = fernStrang.TeilstreckenIds
            .Sum(id => r.Teilstrecken.Single(t => t.Teilstrecke.Id == id).DpTotalPa);
        Assert.Equal(summe, fernStrang.DpPa, 3);
    }

    // ── Auslässe mitten in der Leitung ───────────────────────────────────────

    [Fact]
    public void AuslassInDerLeitung_BekommtEigenenStrang()
    {
        var f = Fest(0, 0);
        var erster = Auslass(10, 0, 100, "Erster");
        var letzter = Auslass(20, 0, 100, "Letzter");
        var net = Net(f, erster, letzter);
        Connect(net, f, erster);
        Connect(net, erster, letzter);

        var r = Calc(net);

        Assert.Equal(2, r.Teilstrecken.Count);
        var ts1 = r.Teilstrecken.Single(t => t.Teilstrecke.ToNodeId == erster.Id);
        var ts2 = r.Teilstrecken.Single(t => t.Teilstrecke.ToNodeId == letzter.Id);
        Assert.Equal(200, ts1.Teilstrecke.Vdot_m3h, 6);   // bis zum ersten Auslass strömt alles
        Assert.Equal(100, ts2.Teilstrecke.Vdot_m3h, 6);

        // Die Luft des letzten Auslasses strömt am ersten vorbei: dessen Druckverlust
        // gehört nicht in die Strecke, sondern nur in seinen eigenen Strang.
        Assert.Equal(0, ts1.DpAuslassPa, 6);
        Assert.Equal(30, ts2.DpAuslassPa, 6);

        Assert.Equal(2, r.Straenge.Count);
        var strangErster = r.Straenge.Single(s => s.AuslassLabel == "Erster");
        var strangLetzter = r.Straenge.Single(s => s.AuslassLabel == "Letzter");

        Assert.Equal(30, strangErster.AuslassDpPa, 6);
        Assert.Equal(ts1.DpTotalPa + 30, strangErster.DpPa, 6);
        Assert.Single(strangErster.TeilstreckenIds);

        Assert.Equal(0, strangLetzter.AuslassDpPa, 6);
        Assert.Equal(ts1.DpTotalPa + ts2.DpTotalPa, strangLetzter.DpPa, 6);

        // Massgebend ist der Weg bis zum Ende; der erste Auslass wird um den Rest gedrosselt
        Assert.True(strangLetzter.IsMassgebend);
        Assert.False(strangErster.IsMassgebend);
        Assert.Equal(ts2.DpReibungPa + ts2.DpZetaPa, strangErster.AbgleichDpPa, 6);
    }

    [Fact]
    public void DreiAuslaesseInReihe_JederHatSeinenStrang()
    {
        var f = Fest(0, 0);
        var a1 = Auslass(5, 0, 80, "A1");
        var a2 = Auslass(10, 0, 80, "A2");
        var a3 = Auslass(15, 0, 80, "A3");
        var net = Net(f, a1, a2, a3);
        Connect(net, f, a1);
        Connect(net, a1, a2);
        Connect(net, a2, a3);

        var r = Calc(net);

        Assert.Equal(3, r.Straenge.Count);
        Assert.Equal("A3", Assert.Single(r.Straenge, s => s.IsMassgebend).AuslassLabel);
        Assert.Single(r.Straenge.Single(s => s.AuslassLabel == "A1").TeilstreckenIds);
        Assert.Equal(2, r.Straenge.Single(s => s.AuslassLabel == "A2").TeilstreckenIds.Count);
        Assert.Equal(3, r.Straenge.Single(s => s.AuslassLabel == "A3").TeilstreckenIds.Count);

        // Der Abgleich wächst zum Festpunkt hin
        var b1 = r.Straenge.Single(s => s.AuslassLabel == "A1").AbgleichDpPa;
        var b2 = r.Straenge.Single(s => s.AuslassLabel == "A2").AbgleichDpPa;
        Assert.True(b1 > b2 && b2 > 0);
    }

    [Fact]
    public void AuslassInDerLeitung_MitKnick_ZaehltAlsBogen()
    {
        var f = Fest(0, 0);
        var erster = Auslass(10, 0, 100);
        var letzter = Auslass(10, 10, 100);
        var net = Net(f, erster, letzter);
        Connect(net, f, erster);
        Connect(net, erster, letzter);

        var ts2 = Calc(net).Teilstrecken.Single(t => t.Teilstrecke.ToNodeId == letzter.Id);

        Assert.Equal(1, ts2.BogenCount);                       // die Leitung knickt am Auslass ab
        Assert.Equal(TStueckArt.Keines, ts2.TStueck);
        Assert.Equal(ZetaStartwerte.RohrBogen90, ts2.ZetaSum, 6);
    }

    [Fact]
    public void Dimensionswechsel_ImKnick_ZaehltDenBogen()
    {
        var f = Fest(0, 0);
        var k = Punkt(10, 0);
        var a = Auslass(10, 10, 200);
        var net = Net(f, k, a);
        Connect(net, f, k, diameterM: 0.25);
        Connect(net, k, a, diameterM: 0.2);

        var r = Calc(net);

        Assert.Equal(2, r.Teilstrecken.Count);
        Assert.Equal(1, r.Teilstrecken.Sum(t => t.BogenCount));   // genau ein Bogen, nicht verloren
    }

    // ── Mehrere Festpunkte im selben Netz ────────────────────────────────────

    [Fact]
    public void ZweiterFestpunkt_TeiltDenStrangNicht()
    {
        var f1 = Fest(0, 0);
        var f2 = Fest(10, 0);                     // versehentlich gesetzter zweiter Festpunkt
        var a = Auslass(20, 0, 200, "Ende");
        var net = Net(f1, f2, a);
        Connect(net, f1, f2);
        Connect(net, f2, a);

        var route = DuctRouteGraph.Analyze(net);
        var r = DuctNetworkCalculator.Calculate(net, route);

        Assert.Contains(route.Issues, i => i.Code == DuctRouteGraph.IssueMultipleFestpunkte);

        // Gerechnet wird vom ersten Festpunkt aus – über den zweiten hinweg
        var strang = Assert.Single(r.Straenge);
        Assert.Equal(f1.Id, strang.RootNodeId);
        Assert.Equal(2, strang.TeilstreckenIds.Count);
        Assert.Equal(r.Teilstrecken.Sum(t => t.DpTotalPa), strang.DpPa, 6);
        Assert.Single(r.Teilstrecken, t => t.Teilstrecke.StartsAtFestpunkt);
    }

    [Fact]
    public void ZweiterFestpunkt_AmAbzweig_AlleStraengeGehoerenZusammen()
    {
        var f1 = Fest(0, 0);
        var f2 = Fest(10, 0);
        var nah = Auslass(10, 3, 100, "Nah");
        var fern = Auslass(40, 0, 100, "Fern");
        var net = Net(f1, f2, nah, fern);
        Connect(net, f1, f2);
        Connect(net, f2, nah);
        Connect(net, f2, fern);

        var r = Calc(net);

        Assert.Equal(2, r.Straenge.Count);
        Assert.All(r.Straenge, s => Assert.Equal(f1.Id, s.RootNodeId));
        Assert.All(r.Straenge, s => Assert.Equal(2, s.TeilstreckenIds.Count));

        // Ein gemeinsamer Abgleich: genau ein massgebender Strang
        Assert.Equal("Fern", Assert.Single(r.Straenge, s => s.IsMassgebend).AuslassLabel);
        Assert.True(r.Straenge.Single(s => s.AuslassLabel == "Nah").AbgleichDpPa > 0);
    }
}
