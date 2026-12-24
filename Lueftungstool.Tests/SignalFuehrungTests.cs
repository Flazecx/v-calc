using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using Lueftungstool.Wpf.Services.Schema;

namespace Lueftungstool.Tests;

/// <summary>Wegsuche der Signallinien und Verteilung der Regler in einer Reihe.</summary>
public class SignalFuehrungTests
{
    private static readonly Rect Blatt = new(0, 0, 200, 200);

    private static Anschluss Rechts(double x, double y) => new(new Point(x, y), Anschlussseite.Rechts);
    private static Anschluss Links(double x, double y) => new(new Point(x, y), Anschlussseite.Links);

    private static SignalFuehrung Fuehrung(IReadOnlyList<Rect> sperren, IEnumerable<Strecke>? strecken, params Anschluss[] anschluesse)
        => new(Blatt, sperren, strecken ?? Array.Empty<Strecke>(), anschluesse.Select(a => a.Punkt).ToList());

    private static IReadOnlyList<Point> Weg(SignalFuehrung f, int netz, Anschluss von, Anschluss nach)
        => Assert.IsAssignableFrom<IReadOnlyList<Point>>(Assert.Single(f.FuehreNetz(netz, von, new[] { new[] { nach } })));

    [Fact]
    public void FreierWeg_IstEineGerade()
    {
        var (a, b) = (Rechts(20, 50), Links(150, 50));
        Assert.Equal(new[] { a.Punkt, b.Punkt }, Weg(Fuehrung(Array.Empty<Rect>(), null, a, b), 0, a, b));
    }

    [Fact]
    public void Hindernis_WirdMitFreiraumUmfahren()
    {
        var (a, b) = (Rechts(20, 50), Links(150, 50));
        var kasten = new Rect(70, 30, 30, 60);

        var weg = Weg(Fuehrung(new[] { kasten }, null, a, b), 0, a, b);

        Assert.Equal(6, weg.Count);
        double hoehe = weg.Min(p => p.Y); // oben ist der kürzere Umweg
        Assert.True(hoehe <= kasten.Top - SignalFuehrung.Freiraum, $"Höhe {hoehe}");
    }

    [Fact]
    public void Eingeschlossen_KeinWeg()
    {
        var (a, b) = (Rechts(20, 50), Links(150, 50));
        var wand = new Rect(80, -10, 10, 220);
        Assert.Null(Assert.Single(Fuehrung(new[] { wand }, null, a, b).FuehreNetz(0, a, new[] { new[] { b } })));
    }

    [Fact]
    public void Kanal_WirdGekreuztAberNichtVerdeckt()
    {
        var (a, b) = (Rechts(20, 20), Links(150, 150));
        var kanal = new Strecke(0, 100, 200, 100);

        var weg = Weg(Fuehrung(Array.Empty<Rect>(), new[] { kanal }, a, b), 0, a, b);

        Assert.DoesNotContain(weg.Zip(weg.Skip(1)), s => s.First.Y == s.Second.Y && Math.Abs(s.First.Y - 100) < 4);
    }

    [Fact]
    public void ZweiNetze_TeilenKeineStrecke()
    {
        var (a, b) = (Rechts(20, 50), Links(150, 50));
        var (c, d) = (Rechts(40, 50), Links(170, 50));
        var f = Fuehrung(Array.Empty<Rect>(), null, a, b, c, d);

        Weg(f, 0, a, b);
        var zweiter = Weg(f, 1, c, d);

        // Nur die Zuleitungen am Anfang und Ende dürfen auf der belegten Höhe liegen.
        double gemeinsam = zweiter.Zip(zweiter.Skip(1)).Where(s => s.First.Y == 50 && s.Second.Y == 50)
            .Sum(s => Math.Abs(s.First.X - s.Second.X));
        Assert.True(gemeinsam < 45, $"{gemeinsam} gemeinsam");
    }

    [Fact]
    public void EinNetz_VerzweigtSichStattDoppeltZuLaufen()
    {
        var von = Rechts(20, 50);
        var oben = Links(150, 50);
        var unten = Links(150, 120);
        var wege = Fuehrung(Array.Empty<Rect>(), null, von, oben, unten).FuehreNetz(0, von, new[] { new[] { oben }, new[] { unten } });

        double laenge = wege.Sum(w => w!.Zip(w!.Skip(1)).Sum(s => (s.First - s.Second).Length));
        Assert.True(laenge <= 130 + 70 + 10, $"Gesamtlänge {laenge}"); // Summe der Einzelwege wären 330
    }

    [Fact]
    public void Reihe_WunschBleibt_WennPlatzIst()
        => Assert.Equal(new[] { 300.0, 100.0, 200.0 },
            ReglerReihe.Verteile(new[] { 300.0, 100.0, 200.0 }, new[] { 1.0, 1, 1 }, 48, 0, 1000));

    [Fact]
    public void Reihe_RuecktMittigAuseinander()
        => Assert.Equal(new[] { 76.0, 124.0 },
            ReglerReihe.Verteile(new[] { 100.0, 100.0 }, new[] { 1.0, 1 }, 48, 0, 1000));

    [Fact]
    public void Reihe_SchwererBleibtStehen()
    {
        var lage = ReglerReihe.Verteile(new[] { 100.0, 101.0 }, new[] { 1.0, 0.0001 }, 48, 0, 1000);
        Assert.Equal(100, lage[0], 1);
        Assert.Equal(148, lage[1], 1);
    }

    [Fact]
    public void Reihe_BleibtZwischenDenGrenzen()
        => Assert.Equal(new[] { 156.0, 204.0, 252.0 },
            ReglerReihe.Verteile(new[] { 900.0, 900.0, 900.0 }, new[] { 1.0, 1, 1 }, 48, 0, 252));

    [Fact]
    public void Reihe_Leer() => Assert.Empty(ReglerReihe.Verteile(Array.Empty<double>(), Array.Empty<double>(), 48, 0, 100));
}
