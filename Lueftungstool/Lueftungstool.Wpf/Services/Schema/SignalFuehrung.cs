using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace Lueftungstool.Wpf.Services.Schema;

/// <summary>Seite, von der eine Signallinie an ein Symbol tritt.</summary>
public enum Anschlussseite { Links, Rechts, Oben, Unten }

/// <summary>Möglicher Anschluss einer Signallinie: Berührpunkt an der Symbolkante und ihre Seite.</summary>
/// <param name="Aufpreis">Zuschlag für Anschlüsse, die nur zweite Wahl sind.</param>
public readonly record struct Anschluss(Point Punkt, Anschlussseite Seite, double Aufpreis = 0);

/// <summary>Gerade, die eine Signallinie kreuzen, aber nicht verdecken darf (Kanal, Gehäuse, Messleitung).</summary>
public readonly record struct Strecke(double X1, double Y1, double X2, double Y2);

/// <summary>
/// Sucht rechtwinklige Wege für Signallinien im Schema: um Apparate und Symbole herum, mit wenig
/// Knicken und Kreuzungen und nie deckungsgleich mit einer fremden Linie. Linien desselben Netzes
/// verzweigen sich, statt doppelt nebeneinander zu laufen.
/// </summary>
public sealed class SignalFuehrung
{
    /// <summary>Freiraum zwischen einer Signallinie und einem Symbol.</summary>
    public const double Freiraum = 3.0;

    private const double Raster = 5.0;
    private const double Nah = 4.0;                  // näher gilt als «läuft auf der Linie»
    private const double KostenKnick = 15.0;
    private const double KostenKreuzung = 6.0;       // Kanal, Gehäuse, Messleitung
    private const double KostenSignalkreuzung = 12.0;
    private const double KostenMitlauf = 20.0;       // je Längeneinheit auf einer Geraden
    private const double KostenSignalmitlauf = 60.0;
    private const double KostenKnickAufSignal = 60.0;
    private const double KostenBelegterAnschluss = 200.0;
    private const double KostenOhneWeg = 10000.0;

    private readonly double[] _x, _y;
    private readonly IReadOnlyList<Rect> _sperren;
    private readonly bool[] _gesperrt;
    private readonly double[] _waagrecht, _senkrecht; // Kosten der Kante nach rechts bzw. nach unten
    private readonly List<(int Netz, Strecke S)> _belegt = new();
    private readonly List<(int Netz, Point P)> _belegteAnschluesse = new();

    /// <param name="bereich">Fläche, in der Signallinien laufen dürfen.</param>
    /// <param name="sperren">Symbole und Apparate, durch die keine Linie führt.</param>
    /// <param name="strecken">Geraden, die gekreuzt, aber nicht verdeckt werden dürfen.</param>
    /// <param name="stuetzpunkte">Punkte, durch die eine Rasterlinie gehen muss (alle Anschlüsse).</param>
    public SignalFuehrung(Rect bereich, IReadOnlyList<Rect> sperren, IEnumerable<Strecke> strecken,
        IReadOnlyCollection<Point> stuetzpunkte)
    {
        _sperren = sperren;
        _x = Achse(bereich.Left, bereich.Right, stuetzpunkte.Select(p => p.X));
        _y = Achse(bereich.Top, bereich.Bottom, stuetzpunkte.Select(p => p.Y));

        _gesperrt = new bool[_x.Length * _y.Length];
        foreach (var r in sperren)
        {
            var f = Mit(r, Freiraum);
            for (int j = Ab(_y, f.Top); j < _y.Length && _y[j] < f.Bottom; j++)
                for (int i = Ab(_x, f.Left); i < _x.Length && _x[i] < f.Right; i++)
                    if (Innen(f, _x[i], _y[j])) _gesperrt[Knoten(i, j)] = true;
        }

        _waagrecht = new double[_gesperrt.Length];
        _senkrecht = new double[_gesperrt.Length];
        for (int j = 0; j < _y.Length; j++)
            for (int i = 0; i < _x.Length; i++)
            {
                _waagrecht[Knoten(i, j)] = i + 1 < _x.Length ? _x[i + 1] - _x[i] : double.PositiveInfinity;
                _senkrecht[Knoten(i, j)] = j + 1 < _y.Length ? _y[j + 1] - _y[j] : double.PositiveInfinity;
            }
        foreach (var s in strecken)
            Belege(_waagrecht, _senkrecht, s, KostenMitlauf, KostenKreuzung);
    }

    /// <summary>Hält eine Strecke für ein Netz frei (z. B. den Austritt vor einem Regler).</summary>
    public void Reserviere(int netz, Strecke strecke) => _belegt.Add((netz, strecke));

    /// <summary>
    /// Führt die Leitungen eines Netzes von <paramref name="von"/> zu allen <paramref name="ziele"/>;
    /// je Ziel genügt einer der angebotenen Anschlüsse. Die zweite und jede weitere Leitung darf von
    /// einer schon geführten abzweigen. Von allen Reihenfolgen gewinnt die mit den kleinsten Kosten.
    /// Ergebnis in der Folge der Ziele; <c>null</c>, wo es keinen freien Weg gibt.
    /// </summary>
    public IReadOnlyList<Point>?[] FuehreNetz(int netz, Anschluss von, IReadOnlyList<IReadOnlyList<Anschluss>> ziele)
    {
        var feld = FeldFuer(netz);
        var starts = Austritte(netz, new[] { von });
        var zielfelder = ziele.Select(z => Austritte(netz, z)).ToArray();

        double bestwert = double.PositiveInfinity;
        var beste = new Weg?[ziele.Count];
        foreach (var folge in Reihenfolgen(ziele.Count))
        {
            var eigene = new Dictionary<int, double>(); // Knoten der schon geführten Leitungen → Kosten des Abzweigs
            var wege = new Weg?[ziele.Count];
            double summe = 0;
            foreach (int z in folge)
            {
                var weg = Suche(feld, starts, eigene, zielfelder[z]);
                wege[z] = weg;
                summe += weg?.Kosten ?? KostenOhneWeg;
                if (summe >= bestwert) break;
                if (weg is not null) MerkeKnoten(weg.Punkte, eigene);
            }
            if (summe < bestwert) (bestwert, beste) = (summe, wege);
        }

        foreach (var weg in beste)
        {
            if (weg is null) continue;
            _belegteAnschluesse.Add((netz, weg.Punkte[^1]));
            for (int n = 0; n + 1 < weg.Punkte.Count; n++)
                _belegt.Add((netz, new Strecke(weg.Punkte[n].X, weg.Punkte[n].Y, weg.Punkte[n + 1].X, weg.Punkte[n + 1].Y)));
        }
        return beste.Select(w => w?.Punkte).ToArray();
    }

    // ── Suche ─────────────────────────────────────────────────────────────────

    /// <summary>Kosten des Rasters aus Sicht eines Netzes: fremde Leitungen sind schon eingerechnet.</summary>
    private sealed record Feld(double[] Waagrecht, double[] Senkrecht, double[] Knick);

    /// <summary>Freier Rasterknoten vor einem Anschluss mit den Kosten der Zuleitung.</summary>
    private readonly record struct Austritt(int Knoten, int Richtung, Point Punkt, double Kosten);

    private sealed record Weg(IReadOnlyList<Point> Punkte, double Kosten);

    private Feld FeldFuer(int netz)
    {
        var feld = new Feld((double[])_waagrecht.Clone(), (double[])_senkrecht.Clone(), new double[_gesperrt.Length]);
        foreach (var (fremd, s) in _belegt)
        {
            if (fremd == netz) continue;
            Belege(feld.Waagrecht, feld.Senkrecht, s, KostenSignalmitlauf, KostenSignalkreuzung);
            foreach (int k in KnotenAuf(new Point(s.X1, s.Y1), new Point(s.X2, s.Y2)))
                feld.Knick[k] = KostenKnickAufSignal;
        }
        return feld;
    }

    // A*: Zustand = Knoten × 2 + Richtung (0 waagrecht, 1 senkrecht)
    private Weg? Suche(Feld feld, List<Austritt> starts, Dictionary<int, double> eigene, List<Austritt> ziele)
    {
        if (ziele.Count == 0) return null;

        int breite = _x.Length;
        var zielX = ziele.Select(z => _x[z.Knoten % breite]).ToArray();
        var zielY = ziele.Select(z => _y[z.Knoten / breite]).ToArray();
        var jeKnoten = ziele.ToLookup(z => z.Knoten);

        var kosten = new double[_gesperrt.Length * 2];
        Array.Fill(kosten, double.PositiveInfinity);
        var vorher = new int[kosten.Length];
        var fertig = new bool[kosten.Length];
        var offen = new PriorityQueue<int, double>();

        // Mindestens noch nötiger Weg: gerade Strecke, dazu ein Knick, wenn das Ziel schräg liegt.
        double Rest(int knoten)
        {
            double x = _x[knoten % breite], y = _y[knoten / breite], rest = double.PositiveInfinity;
            for (int n = 0; n < zielX.Length; n++)
            {
                double dx = Math.Abs(zielX[n] - x), dy = Math.Abs(zielY[n] - y);
                rest = Math.Min(rest, dx + dy + ziele[n].Kosten + (dx > 0.01 && dy > 0.01 ? KostenKnick : 0));
            }
            return rest;
        }

        void Melde(int zustand, double wert, int herkunft)
        {
            if (wert >= kosten[zustand]) return;
            kosten[zustand] = wert;
            vorher[zustand] = herkunft;
            offen.Enqueue(zustand, wert + Rest(zustand / 2));
        }

        // Herkunft < 0: Anfang – an einem Anschluss (−1 − Nummer) oder als Abzweig (Abzweig)
        const int Abzweig = int.MinValue;
        for (int n = 0; n < starts.Count; n++)
            Melde(starts[n].Knoten * 2 + starts[n].Richtung, starts[n].Kosten, -1 - n);
        foreach (var (k, wert) in eigene)
        {
            Melde(k * 2, wert, Abzweig);
            Melde(k * 2 + 1, wert, Abzweig);
        }

        double bestwert = double.PositiveInfinity;
        int bestes = -1;
        Point ende = default;
        while (offen.TryDequeue(out int z, out double schaetzung))
        {
            if (schaetzung >= bestwert) break;
            if (fertig[z]) continue;
            fertig[z] = true;

            double wert = kosten[z];
            int k = z / 2, richtung = z % 2;
            foreach (var ziel in jeKnoten[k])
            {
                double gesamt = wert + ziel.Kosten + (ziel.Richtung != richtung ? KostenKnick + feld.Knick[k] : 0);
                if (gesamt < bestwert) (bestwert, bestes, ende) = (gesamt, z, ziel.Punkt);
            }

            int i = k % breite, j = k / breite;
            if (i > 0) Schritt(k - 1, 0, feld.Waagrecht[k - 1]);
            if (i + 1 < breite) Schritt(k + 1, 0, feld.Waagrecht[k]);
            if (j > 0) Schritt(k - breite, 1, feld.Senkrecht[k - breite]);
            if (j + 1 < _y.Length) Schritt(k + breite, 1, feld.Senkrecht[k]);

            void Schritt(int nach, int neueRichtung, double kante)
            {
                if (_gesperrt[nach]) return;
                Melde(nach * 2 + neueRichtung,
                    wert + kante + (neueRichtung != richtung ? KostenKnick + feld.Knick[k] : 0), z);
            }
        }
        if (bestes < 0) return null;

        var punkte = new List<Point> { ende };
        int zustand = bestes;
        while (true)
        {
            punkte.Add(new Point(_x[zustand / 2 % breite], _y[zustand / 2 / breite]));
            int herkunft = vorher[zustand];
            if (herkunft < 0)
            {
                if (herkunft != Abzweig) punkte.Add(starts[-1 - herkunft].Punkt);
                break;
            }
            zustand = herkunft;
        }
        punkte.Reverse();
        return new Weg(Vereinfacht(punkte), bestwert);
    }

    // Abzweige sind überall möglich, bevorzugt in einer Ecke: Dort läuft die Leitung gerade weiter.
    private void MerkeKnoten(IReadOnlyList<Point> punkte, Dictionary<int, double> eigene)
    {
        for (int n = 0; n + 1 < punkte.Count; n++)
            foreach (int k in KnotenAuf(punkte[n], punkte[n + 1]))
                if (!_gesperrt[k]) eigene.TryAdd(k, KostenKnick / 2);
        for (int n = 1; n + 1 < punkte.Count; n++)
        {
            int k = Knoten(Naechster(_x, punkte[n].X), Naechster(_y, punkte[n].Y));
            if (!_gesperrt[k]) eigene[k] = KostenKnick / 4;
        }
    }

    // Bis drei Ziele alle Reihenfolgen, darüber nur vorwärts und rückwärts.
    private static IEnumerable<int[]> Reihenfolgen(int n)
    {
        if (n > 3)
        {
            yield return Enumerable.Range(0, n).ToArray();
            yield return Enumerable.Range(0, n).Reverse().ToArray();
            yield break;
        }
        for (int a = 0; a < n; a++)
        {
            if (n == 1) { yield return new[] { 0 }; yield break; }
            for (int b = 0; b < n; b++)
            {
                if (b == a) continue;
                yield return n == 2 ? new[] { a, b } : new[] { a, b, 3 - a - b };
            }
        }
    }

    /// <summary>
    /// Erste freie Rasterknoten vor den Anschlüssen. Die Zuleitung darf das eigene Symbol queren;
    /// steht ein anderes davor, ist der Anschluss nicht erreichbar.
    /// </summary>
    private List<Austritt> Austritte(int netz, IReadOnlyList<Anschluss> anschluesse)
    {
        var liste = new List<Austritt>();
        foreach (var a in anschluesse)
        {
            var (di, dj) = a.Seite switch
            {
                Anschlussseite.Links => (-1, 0),
                Anschlussseite.Rechts => (1, 0),
                Anschlussseite.Oben => (0, -1),
                _ => (0, 1),
            };
            double kosten = a.Aufpreis
                + (_belegteAnschluesse.Any(b => b.Netz != netz && (b.P - a.Punkt).Length < Nah) ? KostenBelegterAnschluss : 0);

            int i = Naechster(_x, a.Punkt.X), j = Naechster(_y, a.Punkt.Y);
            for (; i >= 0 && j >= 0 && i < _x.Length && j < _y.Length; i += di, j += dj)
            {
                double laenge = Math.Abs(_x[i] - a.Punkt.X) + Math.Abs(_y[j] - a.Punkt.Y);
                if (_gesperrt[Knoten(i, j)])
                {
                    if (FremdesSymbol(_x[i], _y[j], a.Punkt)) break;
                }
                else if (laenge >= Freiraum)
                {
                    liste.Add(new Austritt(Knoten(i, j), dj == 0 ? 0 : 1, a.Punkt, laenge + kosten));
                    break;
                }
            }
        }
        return liste;

        bool FremdesSymbol(double x, double y, Point anschluss) => _sperren.Any(r =>
        {
            var f = Mit(r, Freiraum);
            return Innen(f, x, y) && !Innen(f, anschluss.X, anschluss.Y);
        });
    }

    private IEnumerable<int> KnotenAuf(Point a, Point b)
    {
        double x2 = Math.Max(a.X, b.X) + 0.01, y2 = Math.Max(a.Y, b.Y) + 0.01;
        for (int j = Ab(_y, Math.Min(a.Y, b.Y) - 0.01); j < _y.Length && _y[j] <= y2; j++)
            for (int i = Ab(_x, Math.Min(a.X, b.X) - 0.01); i < _x.Length && _x[i] <= x2; i++)
                yield return Knoten(i, j);
    }

    // ── Raster ────────────────────────────────────────────────────────────────

    // Verteuert Kanten, die auf der Geraden laufen, und solche, die sie kreuzen.
    private void Belege(double[] waagrecht, double[] senkrecht, Strecke s, double mitlauf, double kreuzung)
    {
        double x1 = Math.Min(s.X1, s.X2), x2 = Math.Max(s.X1, s.X2);
        double y1 = Math.Min(s.Y1, s.Y2), y2 = Math.Max(s.Y1, s.Y2);

        if (x2 - x1 >= y2 - y1)
        {
            double y = (y1 + y2) / 2;
            for (int j = 0; j < _y.Length; j++)
            {
                if (Math.Abs(_y[j] - y) < Nah)
                    for (int i = 0; i + 1 < _x.Length; i++)
                        waagrecht[Knoten(i, j)] += mitlauf * Math.Max(0, Math.Min(_x[i + 1], x2) - Math.Max(_x[i], x1));
                if (j + 1 < _y.Length && _y[j] < y && y <= _y[j + 1])
                    for (int i = Ab(_x, x1); i < _x.Length && _x[i] <= x2; i++)
                        senkrecht[Knoten(i, j)] += kreuzung;
            }
        }
        else
        {
            double x = (x1 + x2) / 2;
            for (int i = 0; i < _x.Length; i++)
            {
                if (Math.Abs(_x[i] - x) < Nah)
                    for (int j = 0; j + 1 < _y.Length; j++)
                        senkrecht[Knoten(i, j)] += mitlauf * Math.Max(0, Math.Min(_y[j + 1], y2) - Math.Max(_y[j], y1));
                if (i + 1 < _x.Length && _x[i] < x && x <= _x[i + 1])
                    for (int j = Ab(_y, y1); j < _y.Length && _y[j] <= y2; j++)
                        waagrecht[Knoten(i, j)] += kreuzung;
            }
        }
    }

    // Rasterlinien alle 5 Einheiten, dazu genau durch die Stützpunkte.
    private static double[] Achse(double von, double bis, IEnumerable<double> stuetzen)
    {
        var fest = stuetzen.Where(v => v >= von && v <= bis).Select(v => Math.Round(v, 2)).Distinct().ToList();
        var werte = new List<double>(fest);
        for (double v = von; v <= bis; v += Raster)
            if (!fest.Any(f => Math.Abs(f - v) < Raster / 2)) werte.Add(v);
        werte.Sort();
        return werte.ToArray();
    }

    private static List<Point> Vereinfacht(List<Point> weg)
    {
        var aus = new List<Point>();
        foreach (var p in weg)
        {
            if (aus.Count > 0 && (aus[^1] - p).Length < 0.02) continue;
            if (aus.Count > 1
                && ((Gleich(aus[^2].X, aus[^1].X) && Gleich(aus[^1].X, p.X))
                    || (Gleich(aus[^2].Y, aus[^1].Y) && Gleich(aus[^1].Y, p.Y))))
                aus[^1] = p;
            else
                aus.Add(p);
        }
        return aus;
    }

    private int Knoten(int i, int j) => j * _x.Length + i;
    private static bool Gleich(double a, double b) => Math.Abs(a - b) < 0.02;
    private static Rect Mit(Rect r, double rand) => new(r.X - rand, r.Y - rand, r.Width + 2 * rand, r.Height + 2 * rand);
    private static bool Innen(Rect r, double x, double y)
        => x > r.Left + 0.01 && x < r.Right - 0.01 && y > r.Top + 0.01 && y < r.Bottom - 0.01;

    private static int Ab(double[] achse, double wert)
    {
        int i = Array.BinarySearch(achse, wert);
        return i >= 0 ? i : ~i;
    }

    private static int Naechster(double[] achse, double wert)
    {
        int i = Math.Min(Ab(achse, wert), achse.Length - 1);
        return i > 0 && wert - achse[i - 1] < achse[i] - wert ? i - 1 : i;
    }
}
