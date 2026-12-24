using System;
using System.Collections.Generic;
using System.Linq;

namespace Lueftungstool.Wpf.Services.Schema;

/// <summary>Verteilt gleich breite Kästen in einer Reihe ohne Überdeckung.</summary>
public static class ReglerReihe
{
    /// <summary>
    /// Rückt die gewünschten linken Kanten so auseinander, dass jeder Kasten mindestens
    /// <paramref name="teilung"/> vom nächsten entfernt beginnt. Die Reihenfolge der Wünsche bleibt,
    /// die Abweichungen sind so klein wie möglich, alles liegt zwischen den Grenzen. Je grösser das
    /// Gewicht, desto näher bleibt ein Kasten an seinem Wunsch.
    /// </summary>
    public static double[] Verteile(IReadOnlyList<double> wunsch, IReadOnlyList<double> gewicht,
        double teilung, double kleinste, double groesste)
    {
        int n = wunsch.Count;
        var folge = Enumerable.Range(0, n).OrderBy(i => wunsch[i]).ToArray(); // stabil: Gleichstand bleibt in Listenfolge

        // Nach Abzug der Teilung bleibt eine nicht fallende Folge gesucht: Wo Wünsche sich
        // überholen, teilen sie sich das gewichtete Mittel.
        var bloecke = new List<(double Summe, double Gewicht, int Anzahl)>();
        for (int k = 0; k < n; k++)
        {
            double g = gewicht[folge[k]];
            bloecke.Add(((wunsch[folge[k]] - k * teilung) * g, g, 1));
            while (bloecke.Count > 1
                   && bloecke[^2].Summe / bloecke[^2].Gewicht >= bloecke[^1].Summe / bloecke[^1].Gewicht)
            {
                var (summe, gewichte, anzahl) = bloecke[^1];
                bloecke.RemoveAt(bloecke.Count - 1);
                bloecke[^1] = (bloecke[^1].Summe + summe, bloecke[^1].Gewicht + gewichte, bloecke[^1].Anzahl + anzahl);
            }
        }

        double hoechstens = Math.Max(kleinste, groesste - Math.Max(0, n - 1) * teilung);
        var lage = new double[n];
        int platz = 0;
        foreach (var (summe, gewichte, anzahl) in bloecke)
        {
            double start = Math.Clamp(summe / gewichte, kleinste, hoechstens);
            for (int k = 0; k < anzahl; k++, platz++)
                lage[folge[platz]] = start + platz * teilung;
        }
        return lage;
    }
}
