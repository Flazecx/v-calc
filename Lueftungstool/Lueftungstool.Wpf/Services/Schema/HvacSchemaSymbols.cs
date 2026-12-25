using System;
using System.Collections.Generic;
using System.Windows;

namespace Lueftungstool.Wpf.Services.Schema;

/// <summary>
/// Schema-Symbole der Apparate und MSRL-Elemente (Fühler, Wächter, Antriebe, Regler).
/// <para>
/// Jedes Symbol ist hier von Hand konstruktiv aus wenigen Grundformen aufgebaut
/// (Rahmen, Linie, Kreis, Halbkreis, Schraffur, Pfeilspitze, Beschriftung) und folgt den
/// in der Lüftungs- und MSRL-Technik üblichen Sinnbildern. Es werden keine Symboldaten
/// aus fremden Bibliotheken übernommen.
/// </para>
/// <para>
/// Koordinaten: x nach rechts, y nach unten. Die Einheit ist frei (ViewBox); das Modul
/// <see cref="M"/> entspricht der Kanalhöhe. Apparate sind ¼, ½ oder 1 Modul breit.
/// </para>
/// </summary>
public static class HvacSchemaSymbols
{
    /// <summary>Modul = Kanalhöhe im Symbolraum.</summary>
    private const double M = 36.0;

    // Drehpunkt einer Klappe: zwei konzentrische Kreise.
    private const double AchseAussen = 2.4;
    private const double AchseInnen = 1.0;

    // Beschriftungshöhen
    private const double SchriftNormal = 3.8;
    private const double SchriftKlein = 3.0;

    // ── Apparate ─────────────────────────────────────────────────────────────

    /// <summary>Ventilator: Kreis mit eingeschriebenem Dreieck, Spitze in Strömungsrichtung.</summary>
    public static HvacSymbolData Ventilator()
    {
        const double d = 24.0, r = d / 2.0;
        static Point Auf(double grad) => new(r + r * Math.Cos(Rad(grad)), r + r * Math.Sin(Rad(grad)));

        var z = new Zeichnung().Kreis(r, r, r);
        z.Linie(Auf(120), Auf(0)).Linie(Auf(0), Auf(240)).Linie(Auf(240), Auf(120));
        // Runde weisse Füllung unter dem Kreis (kein weisses Quadrat in den Ecken).
        return Apparat(d, d, z, SymbolBackgroundShape.Ellipse);
    }

    /// <summary>Lufterhitzer: Rahmen, steigende Diagonale, Pluszeichen.</summary>
    public static HvacSymbolData Lufterhitzer()
    {
        const double w = M / 2, h = M;
        var z = new Zeichnung().Rahmen(0, 0, w, h)
            .Linie(0, h, w, 0)
            .Linie(w / 2 - 2.5, 5, w / 2 + 2.5, 5)
            .Linie(w / 2, 2.5, w / 2, 7.5);
        return Apparat(w, h, z);
    }

    /// <summary>Luftkühler: Rahmen, fallende Diagonale, Minuszeichen.</summary>
    public static HvacSymbolData Luftkuehler()
    {
        const double w = M / 2, h = M;
        var z = new Zeichnung().Rahmen(0, 0, w, h)
            .Linie(0, 0, w, h)
            .Linie(w / 2 - 2.5, 5, w / 2 + 2.5, 5);
        return Apparat(w, h, z);
    }

    /// <summary>Schalldämpfer: Rahmen mit drei Kulissenlinien.</summary>
    public static HvacSymbolData Schalldaempfer()
    {
        const double w = M / 4, h = M;
        var z = new Zeichnung().Rahmen(0, 0, w, h);
        for (int i = 1; i <= 3; i++)
            z.Linie(0, i * h / 4, w, i * h / 4);
        return Apparat(w, h, z);
    }

    /// <summary>Tropfenabscheider: Rahmen, Mittellinie und Ablauf-Winkel unten.</summary>
    public static HvacSymbolData Tropfenabscheider()
    {
        const double w = M / 2, h = M;
        var z = new Zeichnung().Rahmen(0, 0, w, h)
            .Linie(w / 2, 0, w / 2, h)
            .Linie(w / 2, h, 0, h - 8)
            .Linie(w / 2, h, w, h - 8);
        return Apparat(w, h, z);
    }

    /// <summary>Wetterschutzgitter: Rahmen mit schrägen Lamellen.</summary>
    public static HvacSymbolData Wetterschutzgitter()
    {
        const double w = M / 4, h = M;
        var z = new Zeichnung().Rahmen(0, 0, w, h).Schraffur45(0, 0, w, h, abstand: 6);
        return Apparat(w, h, z);
    }

    /// <summary>Regenhut: Rahmen, darin ein Rohrstutzen mit abgesetztem Dach.</summary>
    public static HvacSymbolData Regenhut()
    {
        const double w = M / 2, h = M, mitte = w / 2;
        const double traufe = 15.0, first = 7.5;    // Dach
        const double stutzen = 3.5, rand = 20.5;    // halbe Rohrbreite, Oberkante Rohr
        var z = new Zeichnung().Rahmen(0, 0, w, h)
            .Linie(2, traufe, mitte, first).Linie(mitte, first, w - 2, traufe).Linie(2, traufe, w - 2, traufe)
            .Linie(mitte - stutzen, traufe, mitte - stutzen, h)
            .Linie(mitte + stutzen, traufe, mitte + stutzen, h)
            .Linie(mitte - stutzen, rand, mitte + stutzen, rand);
        return Apparat(w, h, z);
    }

    /// <summary>Breite eines Klappenstreifens der Mischkammer, als Anteil ihrer Kantenlänge.</summary>
    internal const double MischboxStreifen = 0.25;

    /// <summary>
    /// Achse der äusseren Klappe im oberen Streifen der Mischkammer, als Anteil der Kantenlänge
    /// von links. Dort setzt die Umluftlinie an.
    /// </summary>
    internal const double MischboxUmluftAchse = MischboxStreifen + 0.75 * (1 - MischboxStreifen);

    /// <summary>
    /// Mischkammer: Quadrat mit Klappenstreifen oben und links (je zwei gegenläufige Klappen)
    /// und Strömungspfeilen in die Kammer.
    /// </summary>
    public static HvacSymbolData Mischbox()
    {
        const double s = M * MischboxStreifen;  // Streifenbreite
        const double mitte = s + (M - s) / 2;   // Trennung der beiden Klappen eines Streifens
        const double k1 = s + (M - s) / 4;      // Achse der ersten Klappe
        const double k2 = s + 3 * (M - s) / 4;  // Achse der zweiten Klappe
        const double blatt = 4.8;

        var z = new Zeichnung()
            // Aussenkontur (die Ecke oben links bleibt offen)
            .Linie(s, 0, M, 0).Linie(M, 0, M, M).Linie(M, M, 0, M).Linie(0, M, 0, s)
            // Streifen
            .Linie(0, s, M, s).Linie(s, 0, s, M)
            // Trennstege mit Strömungspfeil
            .Linie(mitte, 0, mitte, M / 2).Pfeilspitze(mitte, M / 2, 90, laenge: 9, halbeBreite: 1.2)
            .Linie(0, mitte, M / 2, mitte).Pfeilspitze(M / 2, mitte, 0, laenge: 9, halbeBreite: 1.2)
            // Klappen im oberen Streifen
            .Achse(k1, s / 2).Strahl(k1, s / 2, 45, -blatt, blatt)
            .Achse(k2, s / 2).Strahl(k2, s / 2, -45, -blatt, blatt)
            // Klappen im linken Streifen
            .Achse(s / 2, k1).Strahl(s / 2, k1, 45, -blatt, blatt)
            .Achse(s / 2, k2).Strahl(s / 2, k2, -45, -blatt, blatt);
        return Apparat(M, M, z);
    }

    /// <summary>Leerteil: leerer Rahmen.</summary>
    public static HvacSymbolData Leerteil()
    {
        const double w = M / 2, h = M;
        return Apparat(w, h, new Zeichnung().Rahmen(0, 0, w, h));
    }

    // ── Klappen ──────────────────────────────────────────────────────────────

    /// <summary>Einstellklappe: ein Drehpunkt mit schrägem Klappenblatt.</summary>
    public static HvacSymbolData Einstellklappe()
    {
        const double w = M / 4, h = M;
        var z = new Zeichnung().Rahmen(0, 0, w, h)
            .Achse(w / 2, h / 2).Strahl(w / 2, h / 2, 45, -4.8, 4.8);
        return Apparat(w, h, z);
    }

    /// <summary>Jalousieklappe: zwei seitliche Drehpunkte mit abgehenden Lamellen.</summary>
    public static HvacSymbolData Jalousieklappe()
    {
        const double w = M / 4, h = M;
        var z = new Zeichnung().Rahmen(0, 0, w, h);
        foreach (double y in new[] { 7.0, 25.0 })
            z.Achse(w / 4, y).Strahl(w / 4, y, 60, AchseAussen, AchseAussen + 7);
        return Apparat(w, h, z);
    }

    /// <summary>Gliederklappe gleichlaufend: zwei Drehpunkte, Blätter parallel.</summary>
    public static HvacSymbolData GliederklappeGleichlauf() => Gliederklappe(gegenlaeufig: false);

    /// <summary>Gliederklappe gegenlaufend: zwei Drehpunkte, Blätter gegensinnig.</summary>
    public static HvacSymbolData GliederklappeGegenlauf() => Gliederklappe(gegenlaeufig: true);

    private static HvacSymbolData Gliederklappe(bool gegenlaeufig)
    {
        const double w = M / 4, h = M;
        double oben = h / 4, unten = 3 * h / 4;
        var z = new Zeichnung().Rahmen(0, 0, w, h)
            .Achse(w / 2, oben).Linie(0, oben + w / 2, w, oben - w / 2)
            .Achse(w / 2, unten);
        if (gegenlaeufig)
            z.Linie(0, unten - w / 2, w, unten + w / 2);
        else
            z.Linie(0, unten + w / 2, w, unten - w / 2);
        return Apparat(w, h, z);
    }

    /// <summary>Brandschutzklappe: Rahmen mit schräg stehendem Klappenblatt und Auslösemarke.</summary>
    public static HvacSymbolData Brandschutzklappe()
    {
        const double w = M / 2, h = M;
        const double halbeLaenge = 14.5, halbeDicke = 1.3, markenAbstand = 1.1;

        // Blatt liegt in Richtung der Rahmendiagonale (oben links → unten rechts).
        double len = Math.Sqrt(w * w + h * h);
        double ux = w / len, uy = h / len;      // Längsrichtung
        double nx = -uy, ny = ux;               // Querrichtung
        double cx = w / 2, cy = h / 2;

        Point Ecke(double laengs, double quer) =>
            new(cx + laengs * ux + quer * nx, cy + laengs * uy + quer * ny);

        var z = new Zeichnung().Rahmen(0, 0, w, h)
            .Linie(Ecke(-halbeLaenge, -halbeDicke), Ecke(halbeLaenge, -halbeDicke))
            .Linie(Ecke(halbeLaenge, -halbeDicke), Ecke(halbeLaenge, halbeDicke))
            .Linie(Ecke(halbeLaenge, halbeDicke), Ecke(-halbeLaenge, halbeDicke))
            .Linie(Ecke(-halbeLaenge, halbeDicke), Ecke(-halbeLaenge, -halbeDicke));
        for (int i = -1; i <= 1; i++)
            z.Linie(Ecke(i * markenAbstand, -halbeDicke), Ecke(i * markenAbstand, halbeDicke));
        return Apparat(w, h, z);
    }

    // ── Wärmerückgewinnung ───────────────────────────────────────────────────
    // Die WRG-Symbole füllen ihre Zone exakt (kein Rand). Die Anschlusshöhen bei
    // WrgAnschluss / (WrgSeite − WrgAnschluss) werden vom Schema-Layout verwendet
    // (SchemaViewModel.Layout: WrgInnerLineTopFrac / WrgInnerLineBotFrac).

    /// <summary>Seitenlänge der WRG-Zone im Symbolraum (zwei Module).</summary>
    public const double WrgSeite = 2 * M;

    /// <summary>Abstand der Anschlusslinien von Ober- und Unterkante.</summary>
    public const double WrgAnschluss = M / 8;

    /// <summary>Breite des Rotor-Symbols.</summary>
    public const double WrgRotorBreite = 24.0;

    /// <summary>Plattentauscher: Quadrat mit Raute, Anschlussstutzen und Kreuzstrom-Diagonalen.</summary>
    public static HvacSymbolData WrgPlatte()
    {
        const double s = WrgSeite, e = WrgAnschluss, m = s / 2;
        const double luecke = 5.5; // Aussparung um den Kreuzungspunkt

        var z = new Zeichnung().Rahmen(0, 0, s, s)
            // Raute
            .Linie(m, 0, s, m).Linie(s, m, m, s).Linie(m, s, 0, m).Linie(0, m, m, 0)
            // Anschlussstutzen
            .Linie(0, e, e, e).Linie(s - e, e, s, e).Linie(0, s - e, e, s - e).Linie(s - e, s - e, s, s - e)
            // Diagonalen von den Stutzen zur Mitte
            .Linie(e, e, m - luecke, m - luecke).Linie(s - e, e, m + luecke, m - luecke)
            .Linie(e, s - e, m - luecke, m + luecke).Linie(s - e, s - e, m + luecke, m + luecke);
        return Zonenfuellend(s, s, z);
    }

    /// <summary>Rotationswärmetauscher: stehendes Rechteck mit Anschlusslinien und Mittelachse.</summary>
    public static HvacSymbolData WrgRotor()
    {
        const double w = WrgRotorBreite, h = WrgSeite, e = WrgAnschluss;
        var z = new Zeichnung().Rahmen(0, 0, w, h)
            .Linie(0, e, w, e).Linie(0, h - e, w, h - e)
            .Linie(0, h / 2, w, h / 2);
        return Zonenfuellend(w, h, z);
    }

    /// <summary>Kreislaufverbund-Register: Rahmen mit Kreuz.</summary>
    public static HvacSymbolData WrgKvs()
    {
        const double w = M / 2, h = M;
        var z = new Zeichnung().Rahmen(0, 0, w, h).Linie(0, h, w, 0).Linie(0, 0, w, h);
        return Zonenfuellend(w, h, z);
    }

    // ── Befeuchter ───────────────────────────────────────────────────────────

    /// <summary>Luftwäscher mit einem Düsenstock.</summary>
    public static HvacSymbolData BefeuchterLuftwaescher() => Luftwaescher(zweiterStock: null, zweiteRichtung: 0);

    /// <summary>Luftwäscher mit zwei gleichsinnig sprühenden Düsenstöcken.</summary>
    public static HvacSymbolData BefeuchterLuftwaescherGleich2() => Luftwaescher(zweiterStock: 16, zweiteRichtung: +1);

    /// <summary>Luftwäscher mit zwei gegeneinander sprühenden Düsenstöcken.</summary>
    public static HvacSymbolData BefeuchterLuftwaescherGegen2() => Luftwaescher(zweiterStock: 19, zweiteRichtung: -1);

    private static HvacSymbolData Luftwaescher(double? zweiterStock, int zweiteRichtung)
    {
        const double h = 39.0; // Kammer (M) + Zulauf nach unten
        var duesen = new[] { 6.0, 15.0, 24.0 };

        var z = new Zeichnung().Rahmen(0, 0, M, M)
            .Lamellen()
            .Linie(0, 29, M, 29)                       // Wasserspiegel der Wanne
            .Duesenstock(4.5, 6, h, +1, duesen);
        if (zweiterStock is { } x)
            z.Duesenstock(x, 6, h, zweiteRichtung, duesen);
        return Apparat(M, h, z);
    }

    /// <summary>Dampfbefeuchter: Dampflanze mit zwei Austritten und Dampferzeuger.</summary>
    public static HvacSymbolData BefeuchterDampf()
    {
        var z = new Zeichnung().Rahmen(0, 0, M, M)
            .Lamellen()
            .Linie(4.5, 6, 4.5, 29.5)
            .Kreis(4.5, 31.75, 2.25);
        foreach (double y in new[] { 6.0, 23.0 })
            z.Linie(4.5, y, 10.5, y - 1.75).Linie(4.5, y, 10.5, y + 1.75).Halbkreis(12, y, 2.6, nachRechts: true);
        return Apparat(M, M, z);
    }

    /// <summary>Mattenbefeuchter: Rahmen mit Diagonale (Matte), Wasserzulauf von oben und Sprühkopf.</summary>
    public static HvacSymbolData BefeuchterMatten()
    {
        const double zulauf = 8.0;          // Überstand des Wasserzulaufs nach oben
        const double h = zulauf + M;
        const double kopfX = 9, kopfY = zulauf + 9, kopfR = 6.5;

        var z = new Zeichnung().Rahmen(0, zulauf, M, M)
            .Linie(0, h, M, zulauf)
            .Linie(kopfX, 0, kopfX, zulauf + 2.5)
            .PfeilspitzeGeschlossen(kopfX, zulauf, 90, laenge: 4.5, halbeBreite: 2.0)
            .Pfeilspitze(kopfX, zulauf, 90, laenge: 4.5, halbeBreite: 1.0)
            .Kreis(kopfX, kopfY, kopfR);
        foreach (double grad in new[] { -45.0, 0.0, 45.0 })
            z.Strahl(kopfX, kopfY, grad, kopfR + 0.1, kopfR + 4.8);
        return Apparat(M, h, z);
    }

    // ── Filter ───────────────────────────────────────────────────────────────

    /// <summary>Feinstaubfilter: Rahmen mit Filterwinkel.</summary>
    public static HvacSymbolData FilterFeinstaub()
    {
        const double w = M / 2, h = M;
        return Apparat(w, h, new Zeichnung().Filterwinkel(w, h));
    }

    /// <summary>Elektrofilter: Filterwinkel mit Blitzpfeil.</summary>
    public static HvacSymbolData FilterElektro()
    {
        const double w = M / 2, h = M;
        var a = new Point(8.5, 12);
        var b = new Point(3.5, 20.5);
        var c = new Point(8, 18.5);
        var d = new Point(3, 27);
        double richtung = Math.Atan2(d.Y - c.Y, d.X - c.X) * 180 / Math.PI;

        var z = new Zeichnung().Filterwinkel(w, h)
            .Linie(a, b).Linie(b, c).Linie(c, d)
            .PfeilspitzeGeschlossen(d.X, d.Y, richtung, laenge: 3.6, halbeBreite: 1.1);
        return Apparat(w, h, z);
    }

    /// <summary>Fettfilter: Filterwinkel mit Wellenlinie.</summary>
    public static HvacSymbolData FilterFett()
    {
        const double w = M / 2, h = M;
        const double r = 3.0, x = 6.0;
        var z = new Zeichnung().Filterwinkel(w, h)
            .Halbkreis(x, h / 2 - r, r, nachRechts: true)
            .Halbkreis(x, h / 2 + r, r, nachRechts: true)
            .Halbkreis(x, h / 2, r, nachRechts: false);
        return Apparat(w, h, z);
    }

    // ── Fühler ───────────────────────────────────────────────────────────────

    public static HvacSymbolData Temperaturfuehler() => Kanalfuehler("T");
    public static HvacSymbolData Druckfuehler() => Kanalfuehler("p");
    public static HvacSymbolData FeuchtefuehlerRelativ() => Kanalfuehler("r.F.", SchriftKlein);
    public static HvacSymbolData FeuchtefuehlerAbsolut() => Kanalfuehler("X");
    public static HvacSymbolData Luftgeschwindigkeitsfuehler() => Kanalfuehler("V");
    public static HvacSymbolData Drehzahlmesser() => Kanalfuehler("n");

    public static HvacSymbolData Luftqualitaetsfuehler() => Kanalfuehler("Q");
    public static HvacSymbolData Raumtemperaturfuehler() => Raumfuehler("RT");

    /// <summary>Höhe des Kanalfühlers in Symbolmassen (Kopf und Messstiel).</summary>
    internal const double KanalfuehlerHoehe = 18.0;

    /// <summary>
    /// Temperaturfühler an einem Apparat (Wasserseite) statt im Kanal: mit dem Kopf unten und dem
    /// Messstiel nach oben, oder stehend mit verlängertem Stiel.
    /// </summary>
    /// <param name="hoehe">Gesamthöhe in Symbolmassen; der Kopf bleibt gleich gross.</param>
    public static HvacSymbolData TemperaturfuehlerAmApparat(bool stielOben, double hoehe = KanalfuehlerHoehe)
        => Kanalfuehler("T", stielOben: stielOben, h: Math.Max(KanalfuehlerHoehe, hoehe));

    /// <summary>Kanalfühler: Kreis mit Kennbuchstabe und Messstiel nach unten (oder nach oben).</summary>
    private static HvacSymbolData Kanalfuehler(
        string kennzeichen, double schrift = SchriftNormal, bool stielOben = false, double h = KanalfuehlerHoehe)
    {
        const double d = 7.5, r = d / 2;
        double mitte = stielOben ? h - r : r;
        var z = new Zeichnung().Kreis(r, mitte, r);
        z = stielOben ? z.Linie(r, 0, r, h - d) : z.Linie(r, d, r, h);
        return Apparat(d, h, z.Text(r, mitte, kennzeichen, schrift));
    }

    /// <summary>Raumfühler: Kreis mit Kennbuchstabe, ohne Stiel.</summary>
    private static HvacSymbolData Raumfuehler(string kennzeichen)
    {
        const double d = 9.0, r = d / 2;
        return Apparat(d, d, new Zeichnung().Kreis(r, r, r).Text(r, r, kennzeichen, SchriftNormal));
    }

    /// <summary>Aussentemperaturfühler: schraffierte Aussenwand mit Fühlerkreis davor.</summary>
    public static HvacSymbolData Aussentemperaturfuehler()
    {
        const double w = 30.0, h = 48.0, wand = 12.0, r = 9.0;
        var z = new Zeichnung()
            .Linie(wand, 0, wand, h)
            .Schraffur45(0, 0, wand, h, abstand: 7.5)
            .Kreis(wand + r, h / 2, r)
            .Text(wand + r, h / 2, "AT", 7.0);
        return Apparat(w, h, z);
    }

    /// <summary>Differenzdruckfühler: Kreis mit Δp, zwei Messleitungen nach unten.</summary>
    public static HvacSymbolData Differenzdruckfuehler() => Differenzdruck(alsKasten: false);

    // ── Wächter / Thermostate ────────────────────────────────────────────────

    public static HvacSymbolData Thermostat() => Kanalwaechter("T");
    public static HvacSymbolData Hygrostat() => Kanalwaechter("r.F.", SchriftKlein);
    public static HvacSymbolData Drehzahlwaechter() => Kanalwaechter("n");
    public static HvacSymbolData Stroemungswaechter() => Kanalwaechter("Sw", SchriftKlein);
    public static HvacSymbolData Frequenzumformer() => Kanalwaechter("Fu", SchriftKlein);

    /// <summary>Kanalwächter: Kästchen mit Kennbuchstabe und Stiel nach unten.</summary>
    private static HvacSymbolData Kanalwaechter(string kennzeichen, double schrift = SchriftNormal)
    {
        const double a = 6.25, h = 18.0;
        var z = new Zeichnung().Rahmen(0, 0, a, a).Linie(a / 2, a, a / 2, h).Text(a / 2, a / 2, kennzeichen, schrift);
        return Apparat(a, h, z);
    }

    /// <summary>Raumthermostat: Kästchen mit Kennbuchstaben, ohne Stiel.</summary>
    public static HvacSymbolData Raumthermostat()
    {
        const double a = 9.0;
        return Apparat(a, a, new Zeichnung().Rahmen(0, 0, a, a).Text(a / 2, a / 2, "RT", SchriftNormal));
    }

    /// <summary>
    /// Frostschutzthermostat: Kapillarfeld über die Kanalhöhe, darunter das Gerätekästchen „FS".
    /// </summary>
    public static HvacSymbolData Frostschutzthermostat()
    {
        const double w = 9.0, kasten = 9.0, kastenOben = 46.0, h = kastenOben + kasten;
        var z = new Zeichnung().Rahmen(0, 0, w, M)
            .Linie(w / 2, 3.6, w / 2, kastenOben)
            .Rahmen(0, kastenOben, w, kasten)
            .Text(w / 2, kastenOben + kasten / 2, "FS", 4.75);
        return Apparat(w, h, z);
    }

    /// <summary>Differenzdruckwächter: Kästchen mit Δp, zwei Messleitungen nach unten.</summary>
    public static HvacSymbolData Differenzdruckwaechter() => Differenzdruck(alsKasten: true);

    private static HvacSymbolData Differenzdruck(bool alsKasten)
    {
        const double w = 32.0, h = 32.5, kopf = 4.5; // halbe Kopfbreite
        const double cx = w / 2, cy = kopf;

        var z = new Zeichnung();
        if (alsKasten)
            z.Rahmen(cx - kopf, 0, 2 * kopf, 2 * kopf);
        else
            z.Kreis(cx, cy, kopf);

        z.Linie(cx - kopf, cy, 0, cy).Linie(0, cy, 0, h)        // linke Messleitung
         .Linie(cx + kopf, cy, w, cy).Linie(w, cy, w, h)        // rechte Messleitung
         // Δ
         .Linie(14.2, 2.7, 15.5, 6.3).Linie(15.5, 6.3, 12.9, 6.3).Linie(12.9, 6.3, 14.2, 2.7)
         .Text(17.7, cy, "p", SchriftNormal);

        // Kreisloser Kasten: Anschlusspunkt = Mitte des Kopfes, Andocken an die Kastenkante.
        return alsKasten
            ? Apparat(w, h, z, markerAnchor: new Point(cx, cy), markerHalfWidth: kopf)
            : Apparat(w, h, z);
    }

    /// <summary>Grösste Kastenseite des spreizenden Differenzdruckwächters.</summary>
    internal const double SpannKastenMax = 22.0;

    /// <summary>
    /// Spreizende ("∏") Variante des Differenzdruckwächters, dynamisch auf die Ziel-Footprint
    /// (<paramref name="w"/>×<paramref name="h"/>) gebaut. WICHTIG: Der Kasten (Δ + „p")
    /// bleibt QUADRATISCH/unverzerrt und mittig oben — nur die beiden Arme/Schenkel spannen über die
    /// Apparatbreite und reichen runter auf die Spur. Die ViewBox = Footprint (1:1, uniform) → keine
    /// Verzerrung von Kasten und Schrift. Gedacht für den fix über Ventilator/Filter platzierten Δp-Wächter.
    /// </summary>
    /// <param name="schenkelRechts">Unterkante des rechten Schenkels, wenn die beiden Abgriffe nicht
    /// auf derselben Spur liegen (Wärmerückgewinnung); <c>null</c> = beide reichen bis unten.</param>
    public static HvacSymbolData DifferenzdruckwaechterSpannend(double w, double h, double? schenkelRechts = null)
    {
        double box = Math.Clamp(0.32 * h, 14.0, SpannKastenMax); // quadratische Kastenseite
        double cx = w / 2.0;
        double boxLeft = cx - box / 2.0;
        double boxRight = cx + box / 2.0;
        double armY = box / 2.0;                        // Arme treten auf Kastenmitte aus

        // Δ und „p" als Bruchteile der Kastenseite → unverzerrt.
        double Bx(double f) => boxLeft + f * box;
        double By(double f) => f * box;

        var z = new Zeichnung()
            .Rahmen(boxLeft, 0, box, box)
            // Δ
            .Linie(Bx(0.30), By(0.30), Bx(0.445), By(0.70))
            .Linie(Bx(0.445), By(0.70), Bx(0.155), By(0.70))
            .Linie(Bx(0.155), By(0.70), Bx(0.30), By(0.30))
            // Arme links/rechts auf Kastenmitte bis an die Footprint-Kanten
            .Linie(boxLeft, armY, 0, armY)
            .Linie(boxRight, armY, w, armY)
            // Schenkel runter auf die Spur (Footprint-Unterkante)
            .Linie(0, armY, 0, h)
            .Linie(w, armY, w, schenkelRechts ?? h)
            .TextLinksOben(Bx(0.58), By(0.28), "p", 0.42 * box);

        return new HvacSymbolData
        {
            ViewBoxWidth = w,
            ViewBoxHeight = h,
            StretchMode = SymbolStretchMode.UniformOnly, // ViewBox = Footprint → Massstab 1:1
            FitMode = SymbolFitMode.Uniform,
            FillFactor = 1.0,
            PaddingLeft = 0.0,
            PaddingRight = 0.0,
            PaddingTop = 0.0,
            PaddingBottom = 0.0,
            RequiresBackgroundFill = false,
            MarkerAnchor = new Point(cx, armY),
            MarkerHalfWidth = box / 2.0,
            Lines = z.Linien,
            Arcs = z.Boegen,
            Polylines = z.Zuege,
            Texts = z.Texte,
        };
    }

    // ── Antriebe, Regler, Bediengeräte ───────────────────────────────────────

    /// <summary>Motorantrieb: Kästchen mit eingeschriebenem Kreis „M" und Wirklinie nach unten.</summary>
    public static HvacSymbolData Motor() => Antrieb(9.0, zusatz: null);

    /// <summary>Motorantrieb Auf/Zu.</summary>
    public static HvacSymbolData Motor10() => Antrieb(10.5, zusatz: "1/0");

    /// <summary>Motorantrieb stetig.</summary>
    public static HvacSymbolData MotorStetig() => Antrieb(10.25, zusatz: "Stetig");

    private static HvacSymbolData Antrieb(double breite, string? zusatz)
    {
        const double a = 9.0, h = 17.0;
        var z = new Zeichnung().Rahmen(0, 0, a, a).Kreis(a / 2, a / 2, a / 2)
            .Linie(a / 2, a, a / 2, h)
            .Text(a / 2, a / 2, "M", SchriftNormal);
        // Der Zusatz steht rechts neben dem Symbol (beginnt an der ViewBox-Kante).
        if (zusatz is not null)
            z.TextLinksOben(breite, 3.1, zusatz, 2.85);
        return Apparat(breite, h, z);
    }

    /// <summary>Handantrieb: T-Griff.</summary>
    public static HvacSymbolData AntriebVonHand()
    {
        const double w = 10.0, h = 15.0;
        return Apparat(w, h, new Zeichnung().Linie(0, 0, w, 0).Linie(w / 2, 0, w / 2, h));
    }

    /// <summary>Regler: liegender Kasten mit Eingangsdreieck.</summary>
    public static HvacSymbolData Regler()
    {
        const double w = 20.0, h = 10.0;
        var z = new Zeichnung().Rahmen(0, 0, w, h).Linie(0, 0, h / 2, h / 2).Linie(0, h, h / 2, h / 2);
        return Apparat(w, h, z);
    }

    /// <summary>Einsteller / Sollwertgeber: Kasten mit schräg durchgehendem Stellpfeil.</summary>
    public static HvacSymbolData EinstellerSollwertgeber()
    {
        const double w = 15.5, h = 11.0;
        var start = new Point(0, 8.8);
        var spitze = new Point(13.4, 0);
        double richtung = Math.Atan2(spitze.Y - start.Y, spitze.X - start.X) * 180 / Math.PI;

        var z = new Zeichnung().Rahmen(3.5, 3, 12, 8)
            .Linie(start, spitze)
            .PfeilspitzeGeschlossen(spitze.X, spitze.Y, richtung, laenge: 3.6, halbeBreite: 1.0);
        return Apparat(w, h, z);
    }

    /// <summary>Schaltuhr: Kasten mit Zifferblatt und zwei Zeigern.</summary>
    public static HvacSymbolData Schaltuhr()
    {
        const double w = 12.0, h = 8.0, r = 2.6;
        var z = new Zeichnung().Rahmen(0, 0, w, h)
            .Kreis(w / 2, h / 2, r)
            .Linie(w / 2, h / 2, w / 2, h / 2 - r)          // Minutenzeiger
            .Linie(w / 2, h / 2, w / 2 + 0.65 * r, h / 2);  // Stundenzeiger
        return Apparat(w, h, z);
    }

    // ── Aufbau der Symboldaten ───────────────────────────────────────────────

    /// <summary>Standard-Symbol: kleiner Rand in der Zielbox, weisse Hintergrundfüllung.</summary>
    private static HvacSymbolData Apparat(
        double w, double h, Zeichnung z,
        SymbolBackgroundShape fuellform = SymbolBackgroundShape.Rectangle,
        Point? markerAnchor = null,
        double markerHalfWidth = 0)
        => new()
        {
            ViewBoxWidth = w,
            ViewBoxHeight = h,
            StretchMode = SymbolStretchMode.UniformOnly,
            FitMode = SymbolFitMode.Uniform,
            FillFactor = 0.92,
            PaddingLeft = 0.04,
            PaddingRight = 0.04,
            PaddingTop = 0.04,
            PaddingBottom = 0.04,
            RequiresBackgroundFill = true,
            BackgroundFillShape = fuellform,
            MarkerAnchor = markerAnchor,
            MarkerHalfWidth = markerHalfWidth,
            Lines = z.Linien,
            Arcs = z.Boegen,
            Polylines = z.Zuege,
            Texts = z.Texte,
        };

    /// <summary>Symbol, das seine Zone ohne Rand exakt füllt (WRG).</summary>
    private static HvacSymbolData Zonenfuellend(double w, double h, Zeichnung z)
        => new()
        {
            ViewBoxWidth = w,
            ViewBoxHeight = h,
            StretchMode = SymbolStretchMode.UniformOnly,
            FitMode = SymbolFitMode.Uniform,
            FillFactor = 1,
            PaddingLeft = 0,
            PaddingRight = 0,
            PaddingTop = 0,
            PaddingBottom = 0,
            RequiresBackgroundFill = true,
            Lines = z.Linien,
            Arcs = z.Boegen,
            Polylines = z.Zuege,
            Texts = z.Texte,
        };

    private static double Rad(double grad) => grad * Math.PI / 180.0;

    /// <summary>
    /// Kleiner Zeichenstift: sammelt Grundformen. Winkel in Grad, 0° = nach rechts,
    /// positive Winkel drehen nach unten (Bildschirmkoordinaten).
    /// </summary>
    private sealed class Zeichnung
    {
        public List<SymbolLine> Linien { get; } = new();
        public List<SymbolArc> Boegen { get; } = new();
        public List<SymbolPolyline> Zuege { get; } = new();
        public List<SymbolText> Texte { get; } = new();

        public Zeichnung Linie(double x1, double y1, double x2, double y2)
        {
            Linien.Add(new SymbolLine(new Point(x1, y1), new Point(x2, y2)));
            return this;
        }

        public Zeichnung Linie(Point von, Point bis)
        {
            Linien.Add(new SymbolLine(von, bis));
            return this;
        }

        public Zeichnung Rahmen(double x, double y, double w, double h)
            => Linie(x, y, x + w, y).Linie(x + w, y, x + w, y + h).Linie(x + w, y + h, x, y + h).Linie(x, y + h, x, y);

        public Zeichnung Kreis(double cx, double cy, double r)
        {
            Boegen.Add(new SymbolArc(new Point(cx, cy), r, r, 0, 360));
            return this;
        }

        /// <summary>Drehpunkt einer Klappe (zwei konzentrische Kreise).</summary>
        public Zeichnung Achse(double cx, double cy) => Kreis(cx, cy, AchseAussen).Kreis(cx, cy, AchseInnen);

        /// <summary>Strecke auf dem Strahl durch (x, y) in Richtung <paramref name="grad"/>, zwischen zwei Abständen.</summary>
        public Zeichnung Strahl(double x, double y, double grad, double von, double bis)
        {
            double dx = Math.Cos(Rad(grad)), dy = Math.Sin(Rad(grad));
            return Linie(x + von * dx, y + von * dy, x + bis * dx, y + bis * dy);
        }

        /// <summary>Offene Pfeilspitze: zwei Flanken von der Spitze zurück.</summary>
        public Zeichnung Pfeilspitze(double x, double y, double grad, double laenge, double halbeBreite)
        {
            var (links, rechts) = PfeilBasis(x, y, grad, laenge, halbeBreite);
            return Linie(x, y, links.X, links.Y).Linie(x, y, rechts.X, rechts.Y);
        }

        /// <summary>Geschlossene Pfeilspitze: zwei Flanken und die Basis.</summary>
        public Zeichnung PfeilspitzeGeschlossen(double x, double y, double grad, double laenge, double halbeBreite)
        {
            var (links, rechts) = PfeilBasis(x, y, grad, laenge, halbeBreite);
            return Pfeilspitze(x, y, grad, laenge, halbeBreite).Linie(links, rechts);
        }

        private static (Point Links, Point Rechts) PfeilBasis(double x, double y, double grad, double laenge, double halbeBreite)
        {
            double dx = Math.Cos(Rad(grad)), dy = Math.Sin(Rad(grad));
            double bx = x - laenge * dx, by = y - laenge * dy;
            return (new Point(bx + halbeBreite * dy, by - halbeBreite * dx),
                    new Point(bx - halbeBreite * dy, by + halbeBreite * dx));
        }

        /// <summary>Halbkreis um (cx, cy), nach rechts oder links gewölbt.</summary>
        public Zeichnung Halbkreis(double cx, double cy, double r, bool nachRechts)
        {
            const int schritte = 24;
            double richtung = nachRechts ? 1 : -1;
            var punkte = new List<Point>(schritte + 1);
            for (int i = 0; i <= schritte; i++)
            {
                double t = -90.0 + 180.0 * i / schritte;
                punkte.Add(new Point(cx + richtung * r * Math.Cos(Rad(t)), cy + r * Math.Sin(Rad(t))));
            }
            Zuege.Add(new SymbolPolyline(punkte, Closed: false));
            return this;
        }

        /// <summary>
        /// Schraffur unter 45° (nach rechts steigend), auf das Rechteck beschnitten.
        /// <paramref name="abstand"/> ist der senkrechte Abstand zweier Linien.
        /// </summary>
        public Zeichnung Schraffur45(double x, double y, double w, double h, double abstand)
        {
            // Linienschar: px + py = c
            for (double c = x + y + abstand / 2; c < x + w + y + h; c += abstand)
            {
                double xa = Math.Max(x, c - (y + h));
                double xb = Math.Min(x + w, c - y);
                if (xb - xa > 1e-9)
                    Linie(xa, c - xa, xb, c - xb);
            }
            return this;
        }

        /// <summary>Vier senkrechte Lamellen des Tropfenabscheiders am Austritt einer Befeuchterkammer.</summary>
        public Zeichnung Lamellen()
        {
            for (double x = 24; x <= 33; x += 3)
                Linie(x, 0, x, M);
            return this;
        }

        /// <summary>Düsenstock: Steigleitung mit Sprühdüsen in Richtung <paramref name="richtung"/> (+1 rechts, −1 links).</summary>
        public Zeichnung Duesenstock(double x, double oben, double unten, int richtung, IEnumerable<double> duesen)
        {
            Linie(x, oben, x, unten);
            foreach (double y in duesen)
                Linie(x, y, x + richtung * 3, y - 0.9).Linie(x, y, x + richtung * 3, y + 0.9);
            return this;
        }

        /// <summary>Rahmen mit Filterwinkel („&gt;" über die ganze Höhe).</summary>
        public Zeichnung Filterwinkel(double w, double h)
            => Rahmen(0, 0, w, h).Linie(0, 0, w, h / 2).Linie(w, h / 2, 0, h);

        /// <summary>Beschriftung, mittig auf (cx, cy).</summary>
        public Zeichnung Text(double cx, double cy, string text, double hoehe)
            => TextLinksOben(cx - TextBreite(text, hoehe) / 2, cy - hoehe / 2, text, hoehe);

        /// <summary>Beschriftung mit Einfügepunkt oben links.</summary>
        public Zeichnung TextLinksOben(double x, double y, string text, double hoehe)
        {
            Texte.Add(new SymbolText(new Point(x, y), text, hoehe, SymbolTextAnchor.TopLeft));
            return this;
        }

        /// <summary>Näherung der Laufweite in der Symbolschrift (Arial), damit Text mittig sitzt.</summary>
        private static double TextBreite(string text, double hoehe)
        {
            double summe = 0;
            foreach (char c in text)
            {
                summe += c switch
                {
                    'M' => 0.833,
                    'Q' => 0.778,
                    'R' or 'w' => 0.722,
                    'A' or 'S' or 'V' or 'X' => 0.667,
                    'F' or 'T' => 0.611,
                    'r' => 0.333,
                    '.' or '/' or 't' => 0.278,
                    'i' => 0.222,
                    _ => 0.556,
                };
            }
            return summe * hoehe;
        }
    }
}
