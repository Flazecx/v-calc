using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services.Schema;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace Lueftungstool.Wpf.ViewModels;

public partial class SchemaViewModel
{
    // ── Regelkreis-Overlay: Lage der Regler und Wege der Signallinien ──
    //
    // Die Regler stehen in einer Reihe über dem Gerät (sie sitzen im Schaltschrank, nicht im
    // Luftstrom), jeder möglichst über seinem Stellglied. Die Signallinien laufen rechtwinklig um
    // Apparate und MSRL-Symbole herum (SignalFuehrung).

    private const double ReglerReiheAbstand = 14.0;   // Reihe ↔ Gehäuse bzw. oberstes Symbol
    private const double ReglerAusgangVorlauf = 5.0;  // Linie tritt so weit seitlich aus, bevor sie abbiegt

    /// <summary>Alles, was im Schema gezeichnet ist und keine Signallinie verdecken darf.</summary>
    private sealed record SchemaBelegung(List<Rect> Symbole, List<Strecke> Strecken);

    /// <summary>Gezeichnete Fläche eines Reglers mit linker oberer Ecke der 48×18-Box.</summary>
    internal static Rect ReglerFlaeche(double left, double top)
        => HvacSymbolRenderer.TransformViewBoxBounds(HvacSchemaSymbols.Regler(), new Rect(left, top, ReglerWidth, ReglerHeight));

    private static Rect GezeichneteFlaeche(DeviceViewModel d)
    {
        var symbol = SchemaSymbolLibrary.TryGet(d.CustomSymbolId) ?? HvacSymbolGeometry.GetSymbol(d.Typ, d.Bauart);
        return HvacSymbolRenderer.TransformViewBoxBounds(symbol,
            new Rect(d.X + 2, d.Y + 2, Math.Max(0, d.Width - 4), Math.Max(0, d.Height - 4)));
    }

    // Kasten des Δp-Wächters samt beider Messleitungen gilt nicht als Fläche: dazwischen steht der Apparat.
    private static Rect GezeichneteFlaeche(IoPointViewModel p)
    {
        if (p.IsSpanning)
        {
            var (x, y) = p.ConnectionAnchor();
            double r = p.HeadRadiusX();
            return new Rect(x - r, y - r, 2 * r, 2 * r);
        }

        var box = new Rect(p.CanvasLeft, p.CanvasTop, p.RenderWidth, p.RenderHeight);
        return p.GetRenderSymbol() is { } symbol ? HvacSymbolRenderer.TransformViewBoxBounds(symbol, box) : box;
    }

    /// <summary>Zusatz «Stetig» bzw. «1/0» rechts neben dem Motor.</summary>
    private static Rect? MotorBeschriftung(IoPointViewModel p)
    {
        if (p.GetRenderSymbol() is not { } symbol) return null;
        var zusatz = HvacSymbolRenderer
            .TransformTexts(symbol, new Rect(p.CanvasLeft, p.CanvasTop, p.RenderWidth, p.RenderHeight))
            .FirstOrDefault(t => t.Anchor == SymbolTextAnchor.TopLeft);
        return zusatz.Text is null
            ? null
            : new Rect(zusatz.Position.X, zusatz.Position.Y, zusatz.Text.Length * zusatz.Height * 0.5, zusatz.Height);
    }

    private SchemaBelegung ErmittleBelegung()
    {
        var symbole = new List<Rect>();
        var strecken = new List<Strecke>();

        symbole.AddRange(Devices.Select(GezeichneteFlaeche));
        symbole.AddRange(RoomLinks.Select(r => new Rect(r.X, r.Y, 46, 26)));
        if (WrgEnabled && WrgWidth > 0) symbole.Add(new Rect(WrgX, WrgY, WrgWidth, WrgHeight));

        foreach (var p in IoPoints.Where(p => !p.IsSchaltschrankFunktion))
        {
            symbole.Add(GezeichneteFlaeche(p));
            if (p.IsSpanning && p.SpanningSymbol is { } buegel)
                strecken.AddRange(buegel.Lines
                    .Where(l => l.End.X <= 0 || l.End.X >= p.SpanWidth) // Arme und Messleitungen, nicht der Kasten
                    .Select(l => new Strecke(p.CanvasLeft + l.Start.X, p.CanvasTop + l.Start.Y,
                        p.CanvasLeft + l.End.X, p.CanvasTop + l.End.Y)));
            else if (MotorBeschriftung(p) is { } text)
                symbole.Add(text);
        }

        // Kanäle: dürfen gekreuzt werden, aber keine Signallinie läuft auf ihnen.
        foreach (double y in IsUnidirectional ? new[] { 100.0 } : new[] { 50.0, 150.0 })
            strecken.Add(new Strecke(15, y, 1275, y));
        strecken.AddRange(UmluftLinks.Select(u => new Strecke(u.X1, u.Y1, u.X2, u.Y2)));

        if (GeraetRahmenVisible && GeraetWidth > 0)
        {
            double rechts = GeraetX + GeraetWidth, unten = GeraetY + GeraetHeight;
            strecken.Add(new Strecke(GeraetX, GeraetY, rechts, GeraetY));
            strecken.Add(new Strecke(GeraetX, unten, rechts, unten));
            strecken.Add(new Strecke(GeraetX, GeraetY, GeraetX, unten));
            strecken.Add(new Strecke(rechts, GeraetY, rechts, unten));
            symbole.Add(new Rect(GeraetX + 13, GeraetY, Math.Min(130, Math.Max(0, GeraetWidth - 13)), 17)); // Titel

            // Ziehpunkte in den Kantenmitten
            double mx = GeraetX + GeraetWidth / 2, my = GeraetY + GeraetHeight / 2;
            foreach (var (x, y) in new[] { (mx, GeraetY), (mx, unten), (GeraetX, my), (rechts, my) })
                symbole.Add(new Rect(x - 5, y - 5, 10, 10));
        }

        return new SchemaBelegung(symbole, strecken);
    }

    /// <summary>
    /// Höhe der Reglerreihe: über dem Gerät; reicht der Platz dort nicht (von Hand hochgezogenes
    /// Gehäuse), im Gehäuse über den Symbolen, sonst unter dem Gerät.
    /// </summary>
    private double ReglerReiheOben(SchemaBelegung belegung)
    {
        bool rahmen = GeraetRahmenVisible && GeraetWidth > 0;
        var gezeichnet = belegung.Symbole.Where(r => !rahmen || r.Top > GeraetY + 0.5).ToList();
        double symbolOben = gezeichnet.Select(r => r.Top).DefaultIfEmpty(0).Min();
        double symbolUnten = gezeichnet.Select(r => r.Bottom).DefaultIfEmpty(SchemaBandHeight).Max();

        double oben = (rahmen ? Math.Min(GeraetY, symbolOben) : symbolOben) - ReglerReiheAbstand - ReglerHeight;
        if (oben >= -SchemaTopPad + 6) return oben;

        double innen = symbolOben - ReglerReiheAbstand - ReglerHeight;
        if (rahmen && innen >= GeraetY + 22) return innen;

        double unten = Math.Max(symbolUnten, rahmen ? GeraetY + GeraetHeight : symbolUnten) + ReglerReiheAbstand;
        return unten <= SchemaBandHeight + SchemaBottomPad - ReglerHeight - 6 ? unten : -SchemaTopPad + 6;
    }

    // ── Anschlüsse ────────────────────────────────────────────────────────────

    /// <summary>Anschluss am Regler: Eingang an der Dreieckseite, Ausgang gegenüber.</summary>
    private static Anschluss ReglerAnschluss(Rect flaeche, bool rechts)
        => new(new Point(rechts ? flaeche.Right : flaeche.Left, flaeche.Top + flaeche.Height / 2),
            rechts ? Anschlussseite.Rechts : Anschlussseite.Links);

    /// <summary>
    /// Anschlüsse an einem MSRL-Symbol: am Kopf (Motorkasten, Fühlerkreis), nie am Stiel. Die
    /// versetzten Anschlüsse nimmt die zweite Linie, wenn sich zwei Regelkreise ein Symbol teilen.
    /// </summary>
    private static List<Anschluss> SymbolAnschluesse(IoPointViewModel p)
    {
        const double versatz = 4.5;
        var (x, y) = p.ConnectionAnchor();
        double r = p.HeadRadiusX();
        var flaeche = GezeichneteFlaeche(p);

        // Glyphen ohne Kreis (z. B. Frostschutzthermostat): Kanten der gezeichneten Fläche.
        bool kreis = p.GetRenderSymbol()?.Arcs.Any(a => Math.Abs(a.SweepAngleDeg - 360) < 0.01) == true;
        double links = kreis ? x - r : flaeche.Left, rechts = kreis ? x + r : flaeche.Right;
        double oben = kreis ? y - r : flaeche.Top;

        // Der Motorkreis steckt in einem Kasten – dort bleibt die Kante gerade, beim Fühler ist sie rund.
        double bogen = kreis && p.IsSensor ? r - Math.Sqrt(Math.Max(0, r * r - versatz * versatz)) : 0;

        var liste = new List<Anschluss>
        {
            new(new Point(x, oben), Anschlussseite.Oben),
            new(new Point(links, y), Anschlussseite.Links),
        };
        if (MotorBeschriftung(p) is { } text)
        {
            // Rechts steht «Stetig»: Die Linie läuft darüber oder darunter vorbei.
            liste.Add(new Anschluss(new Point(rechts, text.Top - SignalFuehrung.Freiraum), Anschlussseite.Rechts, 5));
            liste.Add(new Anschluss(new Point(rechts, text.Bottom + SignalFuehrung.Freiraum), Anschlussseite.Rechts, 5));
        }
        else
        {
            liste.Add(new Anschluss(new Point(rechts, y), Anschlussseite.Rechts, 5));
        }
        if (rechts - links < 3 * versatz) return liste;

        foreach (double v in new[] { -versatz, versatz })
        {
            liste.Add(new Anschluss(new Point(x + v, oben + bogen), Anschlussseite.Oben, 3));
            liste.Add(new Anschluss(new Point(links + bogen, y + v), Anschlussseite.Links, 3));
        }
        return liste;
    }

    /// <summary>Anschlüsse direkt am Apparat (Stellglied ohne eigenes Symbol, z. B. Ventilator).</summary>
    private static List<Anschluss> ApparatAnschluesse(Rect f, bool rund)
    {
        double x = f.X + f.Width / 2, seitlich = f.Width * 0.35;
        double bogen = rund ? f.Width / 2 - Math.Sqrt(f.Width * f.Width / 4 - seitlich * seitlich) : 0;
        var liste = new List<Anschluss>
        {
            new(new Point(x, f.Top), Anschlussseite.Oben),
            new(new Point(x, f.Bottom), Anschlussseite.Unten, 5),
        };
        foreach (double v in new[] { -seitlich, seitlich })
        {
            liste.Add(new Anschluss(new Point(x + v, f.Top + bogen), Anschlussseite.Oben, 3));
            liste.Add(new Anschluss(new Point(x + v, f.Bottom - bogen), Anschlussseite.Unten, 8));
        }
        return liste;
    }

    /// <summary>Anschlüsse eines Stellglieds: am Antrieb, sonst am Apparat, sonst an der Wärmerückgewinnung.</summary>
    private List<Anschluss> StellgliedAnschluesse(int? deviceId)
    {
        if (deviceId is int d)
        {
            if (IoPoints.FirstOrDefault(p => p.AttachedDeviceId == d && p.Type is IoPointType.ValveActuator
                    or IoPointType.DamperActuator or IoPointType.EcDriveSetpoint) is { } antrieb)
                return SymbolAnschluesse(antrieb);
            if (Devices.FirstOrDefault(x => x.Id == d) is { } apparat)
                return ApparatAnschluesse(GezeichneteFlaeche(apparat), apparat.Typ == ApparatTyp.Ventilator);
        }
        else if (WrgActuator() is { } antrieb)
        {
            return SymbolAnschluesse(antrieb);
        }

        return WrgWidth > 0 ? ApparatAnschluesse(new Rect(WrgX, WrgY, WrgWidth, WrgHeight), rund: false) : new();
    }

    // ── Messgrössen ───────────────────────────────────────────────────────────

    /// <summary>
    /// Fühler eines Regelkreises, gewählt nach der Messgrösse – nicht der nächstbeste Fühler am
    /// Apparat. Leer, wenn die Anlage dafür keinen Fühler hat.
    /// </summary>
    internal IReadOnlyList<IoPointViewModel> RegelkreisFuehler(Regelkreis kreis)
    {
        IEnumerable<IoPointViewModel> In(Medium m, params IoPointType[] typen) => IoPoints.Where(p =>
            typen.Contains(p.Type) && Devices.FirstOrDefault(d => d.Id == p.AttachedDeviceId)?.Medium == m);
        static bool ImRaum(IoPointViewModel p) => p.Type == IoPointType.RoomTemperatureSensor
            || p.Funktion.Contains("Raum", StringComparison.OrdinalIgnoreCase);
        static bool Aussen(IoPointViewModel p) => p.Type == IoPointType.OutdoorTemperatureSensor
            || p.Funktion.Contains("Aussen", StringComparison.OrdinalIgnoreCase);

        var fuehler = new List<IoPointViewModel>();
        void Nimm(IEnumerable<IoPointViewModel> auswahl) => fuehler.AddRange(auswahl.Take(1));

        int? apparat = kreis.Messgroesse?.DeviceId;
        switch (kreis.Regelgroesse)
        {
            case Regelgroesse.Zulufttemperatur:
            case Regelgroesse.Taupunkt:
                Nimm(In(Medium.Zuluft, IoPointType.TemperatureSensor)
                    .Where(p => !ImRaum(p) && !Aussen(p))
                    .OrderBy(p => p.AttachedDeviceId != apparat));
                if (kreis.KaskadeFuehrung != null)
                    Nimm(In(Medium.Zuluft, IoPointType.TemperatureSensor, IoPointType.RoomTemperatureSensor).Where(ImRaum));
                break;

            case Regelgroesse.Feuchte:
            case Regelgroesse.MaxZuluftfeuchte:
                Nimm(In(Medium.Zuluft, IoPointType.HumiditySensor)
                    .OrderBy(ImRaum).ThenBy(p => p.AttachedDeviceId != apparat));
                break;

            case Regelgroesse.Volumenstrom when kreis.SollwertEinheit == "Pa":
                // Jeder druckgeregelte Ventilator hat seinen eigenen Fühler.
                foreach (var stellglied in kreis.Stellglieder)
                    Nimm(IoPoints.Where(p => p.AttachedDeviceId == stellglied.DeviceId
                        && p.Type is IoPointType.PressureSensor or IoPointType.AirflowSensor));
                break;

            case Regelgroesse.Volumenstrom:
                Nimm(IoPoints.Where(p => p.Type == IoPointType.AirQualitySensor));
                break;

            case Regelgroesse.Frostschutz when kreis.Messgroesse?.SensorSubtype == SensorSubtype.Frost:
                Nimm(IoPoints.Where(p => p.Type == IoPointType.FrostProtectionThermostat));
                break;

            case Regelgroesse.Frostschutz: // Vereisungsschutz der Wärmerückgewinnung
                Nimm(IoPoints.Where(p => p.Type == IoPointType.TemperatureSensor && LuftwegDesFuehlers(p) == Medium.Fortluft));
                break;
        }
        return fuehler;
    }

    // ── Aufbau ────────────────────────────────────────────────────────────────

    /// <summary>Selbsttätige Lage je Regelkreis (linke obere Ecke) – Bezug für das Verschieben von Hand.</summary>
    private readonly Dictionary<string, Point> _reglerAutoLage = new();

    /// <summary>Alle Masse, aus denen die aktuellen Signallinien entstanden sind.</summary>
    private List<double> _linienStand = new();

    private void SetzeReglerUndLinien()
    {
        var belegung = ErmittleBelegung();
        double reihe = ReglerReiheOben(belegung);

        var kreise = _regelkreisModelle
            .Select(k => (
                Kreis: k,
                Ziele: k.Stellglieder.Select(s => StellgliedAnschluesse(s.DeviceId)).Where(z => z.Count > 0).ToList(),
                Fuehler: RegelkreisFuehler(k).Select(SymbolAnschluesse).ToList()))
            .ToList();

        // Der Eingang (Dreieck) zeigt zum Fühler, der Ausgang steht über dem Stellglied. Bei mehreren
        // Stellgliedern steht der Regler auf der Fühlerseite und weicht den anderen aus.
        double rand = ReglerFlaeche(0, 0).Left; // Luft zwischen 48er-Box und gezeichnetem Kasten
        var wunsch = new List<double>();
        var gewicht = new List<double>();
        var eingangRechts = new List<bool>();
        foreach (var (_, ziele, fuehler) in kreise)
        {
            var zielX = ziele.Select(z => z[0].Punkt.X).ToList();
            double mitte = zielX.Count > 0 ? zielX.Average() : SchemaBandWidth / 2;
            bool rechts = fuehler.Count > 0 && fuehler.Average(f => f[0].Punkt.X) > mitte;
            double x = zielX.Count == 0 ? mitte : rechts || fuehler.Count == 0 ? zielX.Max() : zielX.Min();
            eingangRechts.Add(rechts);
            bool verteilt = zielX.Count > 1 && zielX.Max() - zielX.Min() > ReglerWidth / 2;
            gewicht.Add(verteilt ? 0.05 : 1);
            double lage = rechts ? x + ReglerAusgangVorlauf - rand : x - ReglerAusgangVorlauf + rand - ReglerWidth;
            wunsch.Add(!verteilt ? lage : rechts ? lage + 0.1 : lage - 0.1); // bei Gleichstand aussen
        }
        var lagen = ReglerReihe.Verteile(wunsch, gewicht, ReglerWidth, 0, SchemaBandWidth - ReglerWidth);

        _reglerAutoLage.Clear();
        var flaechen = new List<Rect>();
        for (int i = 0; i < kreise.Count; i++)
        {
            var kreis = kreise[i].Kreis;
            _reglerAutoLage[kreis.Key] = new Point(lagen[i], reihe);

            var versatz = _regelkreisOffsets.GetValueOrDefault(kreis.Key);
            var (left, top) = BegrenzeRegler(lagen[i] + versatz.X, reihe + versatz.Y);
            flaechen.Add(ReglerFlaeche(left, top));

            // In-place aktualisieren: Ein neu erzeugter Knoten verlöre beim Ziehen die Maus.
            var knoten = Regelkreise.FirstOrDefault(r => r.Key == kreis.Key);
            if (knoten is null) Regelkreise.Add(knoten = new RegelkreisViewModel { Key = kreis.Key });
            knoten.ReglerLeft = left;
            knoten.ReglerTop = top;
            knoten.EingangRechts = eingangRechts[i];
            knoten.Kuerzel = kreis.ReglerKuerzel;
            knoten.IstBegrenzer = kreis.IstBegrenzer;
            knoten.Tooltip = BuildRegelkreisTooltip(kreis);
        }

        // Knoten entfernen, deren Regelkreis es nicht mehr gibt.
        for (int i = Regelkreise.Count - 1; i >= 0; i--)
            if (!_reglerAutoLage.ContainsKey(Regelkreise[i].Key)) Regelkreise.RemoveAt(i);

        // Je Regelkreis zwei Netze: Ausgang zu den Stellgliedern, Eingang vom Fühler.
        var netze = new List<(Regelkreis Kreis, bool VomFuehler, Anschluss Von, List<List<Anschluss>> Nach, double Weite)>();
        for (int i = 0; i < kreise.Count; i++)
        {
            var (kreis, ziele, fuehler) = kreise[i];
            foreach (var (eingang, nach) in new[] { (false, ziele), (true, fuehler) })
            {
                if (nach.Count == 0) continue;
                var von = ReglerAnschluss(flaechen[i], rechts: eingang == eingangRechts[i]);
                netze.Add((kreis, eingang, von, nach.OrderBy(n => Weite(von, n)).ToList(), nach.Sum(n => Weite(von, n))));
            }
        }

        // Beim Ziehen kommen mehrere Meldungen je Mausbewegung: Ohne neue Masse bleiben die Linien.
        var stand = new List<double>();
        void Lege(params double[] werte) => stand.AddRange(werte);
        foreach (var r in belegung.Symbole.Concat(flaechen)) Lege(r.X, r.Y, r.Width, r.Height);
        foreach (var l in belegung.Strecken) Lege(l.X1, l.Y1, l.X2, l.Y2);
        foreach (var n in netze)
        {
            Lege(n.Kreis.IstBegrenzer ? 1 : 0, n.Nach.Count);
            foreach (var a in n.Nach.SelectMany(z => z).Append(n.Von)) Lege(a.Punkt.X, a.Punkt.Y, (int)a.Seite);
        }
        if (stand.SequenceEqual(_linienStand)) return;
        _linienStand = stand;
        RegelkreisLinks.Clear();
        if (netze.Count == 0) return;

        // Kurze Netze zuerst: Sie bekommen den geraden Weg, die langen weichen aus.
        netze = netze.OrderBy(n => n.Weite).ToList();

        var stuetzen = netze.SelectMany(n => n.Nach.SelectMany(z => z).Append(n.Von)).Select(a => a.Punkt).ToList();
        foreach (var f in flaechen)
        {
            stuetzen.Add(new Point(f.Left - ReglerAusgangVorlauf, f.Top - ReglerAusgangVorlauf));
            stuetzen.Add(new Point(f.Right + ReglerAusgangVorlauf, f.Bottom + ReglerAusgangVorlauf));
        }
        double links = Math.Max(2, stuetzen.Min(p => p.X) - 40), rechtsAussen = Math.Min(SchemaBandWidth - 2, stuetzen.Max(p => p.X) + 40);
        var bereich = new Rect(new Point(links, -SchemaTopPad + 2), new Point(rechtsAussen, SchemaBandHeight + SchemaBottomPad - 2));
        var fuehrung = new SignalFuehrung(bereich, belegung.Symbole.Concat(flaechen).ToList(), belegung.Strecken, stuetzen);

        // Vor jedem Regler bleibt der Austritt für die eigene Linie frei.
        for (int n = 0; n < netze.Count; n++)
        {
            var (punkt, seite, _) = netze[n].Von;
            double x = punkt.X + (seite == Anschlussseite.Rechts ? ReglerAusgangVorlauf : -ReglerAusgangVorlauf);
            fuehrung.Reserviere(n, new Strecke(x, punkt.Y - ReglerHeight, x, punkt.Y + ReglerHeight));
        }

        for (int n = 0; n < netze.Count; n++)
        {
            var netz = netze[n];
            var wege = fuehrung.FuehreNetz(n, netz.Von, netz.Nach);
            for (int z = 0; z < wege.Length; z++)
                RegelkreisLinks.Add(new RegelkreisLink
                {
                    Key = netz.Kreis.Key,
                    VomFuehler = netz.VomFuehler,
                    Points = new System.Windows.Media.PointCollection(wege[z] ?? DirekterWeg(netz.Von.Punkt, netz.Nach[z][0].Punkt)),
                    IstBegrenzer = netz.Kreis.IstBegrenzer,
                });
        }

        static double Weite(Anschluss von, List<Anschluss> nach)
            => nach.Min(n => Math.Abs(n.Punkt.X - von.Punkt.X) + Math.Abs(n.Punkt.Y - von.Punkt.Y));
    }

    // Kein freier Weg (Regler von Hand auf ein Symbol gezogen): waagrecht, dann senkrecht.
    private static Point[] DirekterWeg(Point von, Point nach) => new[] { von, new Point(nach.X, von.Y), nach };

    // Regler dürfen ins obere und untere Polster, aber nicht aus dem Blatt.
    private static (double Left, double Top) BegrenzeRegler(double left, double top) => (
        Math.Clamp(left, 0, SchemaBandWidth - ReglerWidth),
        Math.Clamp(top, -SchemaTopPad, SchemaBandHeight + SchemaBottomPad - ReglerHeight));
}
