using System.Collections.Generic;

namespace Lueftungstool.Wpf.Models;

/// <summary>
/// Bauteil-Vorlage für den Schall-Tab: ein selbst erstellter, frei editierbarer
/// Richtwert für ein typisches Bauteil (Schalldämpfer, Gerät, Auslass).
/// Es werden bewusst KEINE genormten oder lizenzierten Herstellerdaten hinterlegt —
/// die Werte sind grobe Anhaltswerte und müssen für die Auslegung durch
/// Herstellerdaten ersetzt werden.
/// </summary>
/// <param name="Name">Anzeigename inkl. „(Richtwert)".</param>
/// <param name="Kind">Quelle (Lw) oder Dämpfer (IL).</param>
/// <param name="Octaves">8 Werte für 63 … 8000 Hz.</param>
public sealed record SoundComponentPreset(string Name, SchallBeitragTyp Kind, double[] Octaves);

/// <summary>
/// Katalog selbst erstellter Bauteil-Richtwerte. Reihenfolge der Bänder:
/// 63, 125, 250, 500, 1000, 2000, 4000, 8000 Hz.
/// </summary>
public static class SoundComponentPresets
{
    public static IReadOnlyList<SoundComponentPreset> All { get; } = new[]
    {
        // Quellen (Schallleistung Lw) — fallen zu hohen Frequenzen hin ab
        new SoundComponentPreset("Lüftungsgerät klein (Richtwert)", SchallBeitragTyp.Erzeugung,
            new double[] { 72, 70, 68, 65, 62, 58, 54, 49 }),
        new SoundComponentPreset("Lüftungsgerät gross (Richtwert)", SchallBeitragTyp.Erzeugung,
            new double[] { 82, 80, 78, 75, 72, 68, 63, 58 }),
        new SoundComponentPreset("Luftauslass (Richtwert)", SchallBeitragTyp.Erzeugung,
            new double[] { 45, 43, 42, 40, 38, 35, 30, 25 }),

        // Dämpfer (Einfügungsdämpfung IL) — Wirkung im mittleren Frequenzbereich am grössten
        new SoundComponentPreset("Schalldämpfer 0.5 m (Richtwert)", SchallBeitragTyp.Daempfung,
            new double[] { 2, 4, 7, 11, 14, 10, 6, 3 }),
        new SoundComponentPreset("Schalldämpfer 1.0 m (Richtwert)", SchallBeitragTyp.Daempfung,
            new double[] { 4, 8, 14, 20, 24, 17, 9, 5 }),
        new SoundComponentPreset("Schalldämpfer 1.5 m (Richtwert)", SchallBeitragTyp.Daempfung,
            new double[] { 6, 12, 20, 28, 33, 24, 13, 7 }),

        // Verzweigung – kein Richtwert, sondern gerechnet: Die Schallleistung teilt sich wie die
        // Luftmenge auf. In jeden von n gleichen Zweigen gelangt 1/n, also 10·lg(n) dB weniger,
        // in allen Bändern gleich. Für ungleiche Zweige: 10·lg(Gesamtluftmenge / Luftmenge des Zweigs).
        Aufteilung(2),
        Aufteilung(4),
        Aufteilung(10),
    };

    /// <summary>Dämpfung durch die Aufteilung der Schallleistung auf n gleiche Zweige: 10·lg(n) dB je Band.</summary>
    private static SoundComponentPreset Aufteilung(int zweige)
    {
        var db = System.Math.Round(10.0 * System.Math.Log10(zweige), 1);
        var baender = new double[8];
        System.Array.Fill(baender, db);
        return new SoundComponentPreset($"Aufteilung auf {zweige} gleiche Zweige (gerechnet)", SchallBeitragTyp.Daempfung, baender);
    }
}
