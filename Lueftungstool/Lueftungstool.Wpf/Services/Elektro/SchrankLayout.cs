using Lueftungstool.Wpf.Models;
using System;
using System.Linq;

namespace Lueftungstool.Wpf.Services.Elektro;

/// <summary>
/// Berechnet die Knotenpositionen des Schaltschrank-Boards: Schrank links,
/// Apparate rechts in einer Spalte, Sammelknoten unten.
/// </summary>
/// <remarks>
/// Rein und deterministisch — gleiche Eingabe ergibt immer dasselbe Layout.
/// Genau darum werden Positionen nicht persistiert; gespeichert wird nur der
/// Korrektur-Offset des Nutzers, der auf das Ergebnis addiert wird.
/// </remarks>
public static class SchrankLayout
{
    /// <summary>
    /// Rand um den gesamten Inhalt. Muss deutlich über dem Rahmenabstand des
    /// Zeichnungsblatts liegen, damit zwischen Planrahmen und erstem Knoten Luft bleibt.
    /// </summary>
    public const double Rand = 60;

    /// <summary>
    /// Höhe, die unten für den Plankopf frei bleibt, damit keine Knoten darüber
    /// laufen. Muss mindestens <c>SchematicSheet.FeldHoeheMax</c> entsprechen —
    /// abgesichert durch <c>SchematicDrawTests</c>.
    /// </summary>
    public const double SchriftfeldReserveHoehe = 108;

    /// <summary>Breite des Plankopfs; das Blatt darf nicht schmaler werden.</summary>
    public const double SchriftfeldBreite = 336;

    public const double SchrankWidth = 220;
    public const double SchrankMinHeight = 160;

    /// <summary>Kleinster horizontaler Abstand zwischen Schrank- und Gerätespalte.</summary>
    public const double SpaltenAbstandMin = 300;

    /// <summary>Grösster horizontaler Abstand — darüber wird das Blatt unnötig breit.</summary>
    public const double SpaltenAbstandMax = 1000;

    /// <summary>Breite, die ein Kabelkorridor mindestens für sich braucht.</summary>
    public const double KorridorAbstand = 12;

    /// <summary>Gerade Strecke, die eine Kante am Schrank verlässt, bevor sie abbiegt.</summary>
    public const double KorridorRandLinks = 26;

    /// <summary>Gerade Strecke, auf der eine Kante am Knoten ankommt.</summary>
    public const double KorridorRandRechts = 26;

    public const double GeraetWidth = 240;
    public const double GeraetHeight = 54;

    /// <summary>Vertikaler Abstand zwischen zwei Geräteknoten.</summary>
    public const double ZeilenAbstand = 18;

    /// <summary>Zusätzliche Lücke vor dem Sammelknoten, damit er sich optisch absetzt.</summary>
    public const double SammelknotenLuecke = 28;

    /// <summary>Höhenzuwachs des Schranks je Abgang.</summary>
    public const double SchrankHoeheProAbgang = 14;

    /// <summary>Setzt X/Y/Width/Height aller Knoten sowie die Canvas-Grösse des Graphen.</summary>
    public static void Compute(SchrankGraph graph)
    {
        ArgumentNullException.ThrowIfNull(graph);

        double geraetX = Rand + SchrankWidth + SpaltenAbstandFuer(graph.Kanten.Count);
        double y = Rand;

        // Gerätespalte in der Reihenfolge, die der Builder festgelegt hat.
        foreach (var node in graph.Nodes.Where(n => n.Kind != SchrankNodeKind.Schrank))
        {
            if (node.Kind == SchrankNodeKind.Anlagenweit) y += SammelknotenLuecke;

            node.X = geraetX;
            node.Y = y;
            node.Width = GeraetWidth;
            node.Height = GeraetHeight;

            y += GeraetHeight + ZeilenAbstand;
        }

        // Höhe der Spalte ohne den letzten Zeilenabstand.
        bool hatGeraete = graph.Nodes.Any(n => n.Kind != SchrankNodeKind.Schrank);
        double spaltenHoehe = hatGeraete ? y - ZeilenAbstand - Rand : 0;

        // Schrank wächst mit der Zahl der Abgänge, bleibt aber innerhalb der Spaltenhöhe
        // und wird vertikal dagegen zentriert.
        double schrankHoehe = Math.Max(
            SchrankMinHeight,
            Math.Min(
                Math.Max(spaltenHoehe, SchrankMinHeight),
                graph.Kanten.Count * SchrankHoeheProAbgang + 60));

        var schrank = graph.Schrank;
        schrank.X = Rand;
        schrank.Y = Rand + Math.Max(0, (spaltenHoehe - schrankHoehe) / 2);
        schrank.Width = SchrankWidth;
        schrank.Height = schrankHoehe;

        graph.CanvasWidth = Math.Max(
            geraetX + GeraetWidth + Rand,
            2 * Rand + SchriftfeldBreite);

        // Unten Platz für den Plankopf freihalten — sonst schieben sich die
        // untersten Knoten darüber.
        graph.CanvasHeight = Rand + Math.Max(spaltenHoehe, schrankHoehe)
                             + Rand + SchriftfeldReserveHoehe;
    }

    /// <summary>
    /// Breite der Kabelzone: wächst mit der Zahl der Anschlüsse, damit jeder
    /// Korridor seinen eigenen senkrechten Lauf bekommt.
    /// </summary>
    public static double SpaltenAbstandFuer(int kantenAnzahl)
        => Math.Clamp(
            KorridorRandLinks + KorridorRandRechts + Math.Max(0, kantenAnzahl) * KorridorAbstand,
            SpaltenAbstandMin,
            SpaltenAbstandMax);

    /// <summary>
    /// X-Position des senkrechten Laufs einer Kante. Jede Kante bekommt einen eigenen
    /// Korridor, gleichmässig über die Kabelzone verteilt.
    /// </summary>
    /// <remarks>
    /// Vorher lag die Mitte für jede Kante bei <c>(von + nach) / 2</c> — alle senkrechten
    /// Läufe fielen damit auf dieselbe Linie und überlagerten sich zu einem Strich.
    /// </remarks>
    public static double KorridorX(double vonX, double nachX, int index, int anzahl)
    {
        double links = vonX + KorridorRandLinks;
        double rechts = nachX - KorridorRandRechts;

        if (rechts <= links) return (vonX + nachX) / 2;
        if (anzahl <= 1) return (links + rechts) / 2;

        return links + (rechts - links) * Math.Clamp(index, 0, anzahl - 1) / (anzahl - 1);
    }

    /// <summary>
    /// Orthogonaler (Manhattan-)Kantenverlauf vom Schrankabgang zum Knoteneingang:
    /// waagrecht bis zum eigenen Korridor, senkrecht, waagrecht weiter. Bei gleicher
    /// Höhe bleibt es eine gerade Linie.
    /// </summary>
    public static (double X, double Y)[] KantenPunkte(
        double vonX, double vonY, double nachX, double nachY, double korridorX)
    {
        if (Math.Abs(vonY - nachY) < 0.5)
            return [(vonX, vonY), (nachX, nachY)];

        return [(vonX, vonY), (korridorX, vonY), (korridorX, nachY), (nachX, nachY)];
    }

    /// <summary>
    /// Verteilt <paramref name="anzahl"/> Abgänge gleichmässig über die rechte
    /// Schrankkante, damit die Kanten nicht alle im selben Punkt starten.
    /// </summary>
    public static double AbgangY(SchrankNode schrank, int index, int anzahl)
    {
        if (anzahl <= 1) return schrank.Y + schrank.Height / 2;

        const double innenRand = 14;
        double oben = schrank.Y + innenRand;
        double nutzbar = Math.Max(0, schrank.Height - 2 * innenRand);
        return oben + nutzbar * index / (anzahl - 1);
    }
}
