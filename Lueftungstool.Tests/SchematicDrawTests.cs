using Lueftungstool.Core.Domain;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services.Elektro;
using Lueftungstool.Wpf.ViewModels.Elektro;
using Lueftungstool.Wpf.Views.Controls;
using System.Windows;

namespace Lueftungstool.Tests;

/// <summary>
/// Tests für die Zeichen-Geometrie technischer Schemata: Kreuzungssprünge und
/// die Staffelung der Kabelkorridore.
/// </summary>
public class SchematicDrawTests
{
    private static (Point A, Point B) Seg(double x1, double y1, double x2, double y2)
        => (new Point(x1, y1), new Point(x2, y2));

    // ── Kreuzungssprünge ─────────────────────────────────────────────────────

    [Fact]
    public void Waagrechtes_Segment_springt_ueber_kreuzende_Senkrechte()
    {
        var hops = SchematicDraw.HopsOnHorizontalSegment(
            new Point(0, 100), new Point(200, 100),
            [Seg(120, 50, 120, 150)]);

        var hop = Assert.Single(hops);
        Assert.Equal(120, hop.X, 3);
        Assert.Equal(100, hop.Y, 3);
    }

    [Fact]
    public void Senkrechtes_Segment_springt_nicht()
    {
        // Konvention: es springt immer nur die waagrechte Leitung, sonst springen
        // an derselben Kreuzung beide.
        var hops = SchematicDraw.HopsOnHorizontalSegment(
            new Point(100, 0), new Point(100, 200),
            [Seg(50, 100, 150, 100)]);

        Assert.Empty(hops);
    }

    [Fact]
    public void Beruehrung_am_Segmentende_ist_kein_Sprung()
    {
        // T-Stoss: dort sitzt ein echter Knoten, keine Kreuzung.
        var hops = SchematicDraw.HopsOnHorizontalSegment(
            new Point(0, 100), new Point(200, 100),
            [Seg(200, 100, 200, 300)]);

        Assert.Empty(hops);
    }

    [Fact]
    public void Senkrechte_die_die_Hoehe_nicht_erreicht_kreuzt_nicht()
    {
        var hops = SchematicDraw.HopsOnHorizontalSegment(
            new Point(0, 100), new Point(200, 100),
            [Seg(120, 10, 120, 60)]);

        Assert.Empty(hops);
    }

    [Fact]
    public void Senkrechte_ausserhalb_der_Laufweite_kreuzt_nicht()
    {
        var hops = SchematicDraw.HopsOnHorizontalSegment(
            new Point(0, 100), new Point(200, 100),
            [Seg(400, 0, 400, 200)]);

        Assert.Empty(hops);
    }

    [Fact]
    public void Zu_dicht_beieinanderliegende_Kreuzungen_werden_zusammengefasst()
    {
        // Zwei Sprünge dichter als ihr Durchmesser würden zu einer Welle verschmelzen.
        var hops = SchematicDraw.HopsOnHorizontalSegment(
            new Point(0, 100), new Point(300, 100),
            [Seg(150, 0, 150, 200), Seg(152, 0, 152, 200)]);

        Assert.Single(hops);
    }

    [Fact]
    public void Kreuzung_direkt_an_der_Ecke_wird_uebersprungen()
    {
        // Dort ist kein Platz für Bogen und Ausrundung gleichzeitig.
        var hops = SchematicDraw.HopsOnHorizontalSegment(
            new Point(0, 100), new Point(200, 100),
            [Seg(3, 0, 3, 200), Seg(198, 0, 198, 200)]);

        Assert.Empty(hops);
    }

    [Fact]
    public void Sprungreihenfolge_folgt_der_Laufrichtung()
    {
        (Point, Point)[] fremde = [Seg(60, 0, 60, 200), Seg(140, 0, 140, 200)];

        var rechts = SchematicDraw.HopsOnHorizontalSegment(new Point(0, 100), new Point(200, 100), fremde);
        Assert.Equal([60.0, 140.0], rechts.Select(p => p.X));

        var links = SchematicDraw.HopsOnHorizontalSegment(new Point(200, 100), new Point(0, 100), fremde);
        Assert.Equal([140.0, 60.0], links.Select(p => p.X));
    }

    // ── Pfad und Pfeil ───────────────────────────────────────────────────────

    [Fact]
    public void Pfad_bleibt_in_den_Grenzen_der_Stuetzpunkte()
    {
        Point[] pts = [new(0, 0), new(50, 0), new(50, 80), new(120, 80)];

        var geo = SchematicDraw.BuildPath(pts);

        Assert.False(geo.IsEmpty());
        var b = geo.Bounds;
        Assert.True(b.Left >= -1 && b.Right <= 121, $"Breite ausserhalb: {b}");
        Assert.True(b.Top >= -1 && b.Bottom <= 81, $"Höhe ausserhalb: {b}");
    }

    [Fact]
    public void Pfad_mit_weniger_als_zwei_Punkten_ist_leer()
    {
        Assert.True(SchematicDraw.BuildPath([]).IsEmpty());
        Assert.True(SchematicDraw.BuildPath([new Point(1, 1)]).IsEmpty());
    }

    [Fact]
    public void Pfeilspitze_liegt_hinter_der_Spitze_in_Laufrichtung()
    {
        var geo = SchematicDraw.ArrowHead(new Point(100, 50), new Vector(1, 0), length: 8, halfWidth: 3);

        var b = geo.Bounds;
        Assert.Equal(100, b.Right, 3);          // Spitze
        Assert.Equal(92, b.Left, 3);            // Basis 8 dahinter
        Assert.Equal(6, b.Height, 3);           // 2 × Halbbreite
    }

    // ── Kabelkorridore ───────────────────────────────────────────────────────

    [Fact]
    public void Jede_Kante_bekommt_einen_eigenen_Korridor()
    {
        // Vorher lagen alle senkrechten Läufe auf derselben Mittellinie.
        double vonX = 260, nachX = 660;
        var xs = Enumerable.Range(0, 6)
            .Select(i => SchrankLayout.KorridorX(vonX, nachX, i, 6))
            .ToList();

        Assert.Equal(xs.Count, xs.Distinct().Count());
        Assert.True(xs.SequenceEqual(xs.OrderBy(x => x)), "Korridore müssen monoton laufen.");
        Assert.All(xs, x => Assert.InRange(
            x,
            vonX + SchrankLayout.KorridorRandLinks,
            nachX - SchrankLayout.KorridorRandRechts));
    }

    [Fact]
    public void Einzelne_Kante_laeuft_mittig()
    {
        double x = SchrankLayout.KorridorX(100, 500, 0, 1);
        Assert.Equal(300, x, 3);
    }

    [Fact]
    public void Kabelzone_waechst_mit_der_Anschlusszahl_und_bleibt_begrenzt()
    {
        Assert.Equal(SchrankLayout.SpaltenAbstandMin, SchrankLayout.SpaltenAbstandFuer(0));
        Assert.Equal(SchrankLayout.SpaltenAbstandMax, SchrankLayout.SpaltenAbstandFuer(10_000));
        Assert.True(SchrankLayout.SpaltenAbstandFuer(60) > SchrankLayout.SpaltenAbstandFuer(5));
    }

    [Fact]
    public void Kantenverlauf_nutzt_den_zugewiesenen_Korridor()
    {
        var p = SchrankLayout.KantenPunkte(100, 50, 500, 200, korridorX: 180);

        Assert.Equal(4, p.Length);
        Assert.Equal((100, 50), p[0]);
        Assert.Equal((180, 50), p[1]);
        Assert.Equal((180, 200), p[2]);
        Assert.Equal((500, 200), p[3]);
    }

    [Fact]
    public void Gleiche_Hoehe_bleibt_eine_gerade_Linie()
    {
        var p = SchrankLayout.KantenPunkte(100, 80, 500, 80, korridorX: 180);

        Assert.Equal(2, p.Length);
        Assert.Equal((100, 80), p[0]);
        Assert.Equal((500, 80), p[1]);
    }

    // ── Plankopf ─────────────────────────────────────────────────────────────

    [Fact]
    public void Reservierte_Hoehe_deckt_den_Plankopf_wirklich_ab()
    {
        // Hält die beiden getrennt gepflegten Konstanten zusammen: das Layout hält
        // unten Platz frei, das Blatt zeichnet dort den Plankopf hinein.
        Assert.True(
            SchrankLayout.SchriftfeldReserveHoehe >= SchematicSheet.FeldHoeheMax,
            $"Reserve {SchrankLayout.SchriftfeldReserveHoehe} < Plankopf {SchematicSheet.FeldHoeheMax}");

        Assert.True(SchrankLayout.SchriftfeldBreite >= SchematicSheet.FeldBreite);
    }

    [Fact]
    public void Kein_Knoten_laeuft_in_den_Plankopf()
    {
        var geraete = Enumerable.Range(1, 8)
            .Select(i => new SchrankGeraetInfo(i, $"Gerät {i}", Medium.Zuluft, i * 100))
            .ToArray();
        var ios = geraete
            .Select(g => new SchrankIoInfo(Guid.NewGuid(), $"T-{g.DeviceId}", "", IoSignalArt.AI,
                IoKategorie.Sensor, g.DeviceId, false))
            .Append(new SchrankIoInfo(Guid.NewGuid(), "B-BMA", "", IoSignalArt.DI,
                IoKategorie.Freigabe, null, false))
            .ToArray();

        var graph = SchrankGraphBuilder.Build(ios, geraete);
        SchrankLayout.Compute(graph);

        double plankopfOben = graph.CanvasHeight - SchrankLayout.SchriftfeldReserveHoehe;

        Assert.All(graph.Nodes, n => Assert.True(
            n.Y + n.Height <= plankopfOben,
            $"Knoten {n.Id} reicht bis {n.Y + n.Height}, Plankopf beginnt bei {plankopfOben}."));
    }

    [Fact]
    public void Blatt_ist_nie_schmaler_als_der_Plankopf()
    {
        // Ein Board mit einem einzigen Apparat darf den Plankopf nicht abschneiden.
        var graph = SchrankGraphBuilder.Build(
            [new SchrankIoInfo(Guid.NewGuid(), "T-1", "", IoSignalArt.AI, IoKategorie.Sensor, 1, false)],
            [new SchrankGeraetInfo(1, "Ventilator", Medium.Zuluft, 100)]);
        SchrankLayout.Compute(graph);

        Assert.True(graph.CanvasWidth >= 2 * SchrankLayout.Rand + SchrankLayout.SchriftfeldBreite);
    }

    // ── Beschriftung ─────────────────────────────────────────────────────────

    [Fact]
    public void Buendel_tragen_keine_Leitungsbeschriftung()
    {
        // Die Zusammenfassung steht schon als Badge im Knoten — an der Linie war sie doppelt.
        var buendel = SchrankKanteVm.Buendel("DEV1", 3, "2 AI · 1 DO");

        Assert.Null(((ISchematicEdge)buendel).Label);
        Assert.Equal("2 AI · 1 DO", buendel.SignalLabel);   // Seitenpanel zeigt sie weiter
    }

    [Fact]
    public void Einzeladern_tragen_ihren_Tag_an_der_Leitung()
    {
        var kante = SchrankKanteVm.Einzeln(new AnschlussKante
        {
            VonNodeId = SchrankGraphBuilder.SchrankNodeId,
            NachNodeId = "DEV1",
            Tag = "ZUL1-YF",
            Signal = IoSignalArt.AO,
            Kategorie = IoKategorie.Aktor,
        });

        Assert.Equal("ZUL1-YF", ((ISchematicEdge)kante).Label);
    }

    [Fact]
    public void Befehle_zeigen_zum_Geraet_Meldungen_zurueck_zum_Schrank()
    {
        static SchrankKanteVm Mit(IoSignalArt art) => SchrankKanteVm.Einzeln(new AnschlussKante
        {
            VonNodeId = SchrankGraphBuilder.SchrankNodeId,
            NachNodeId = "DEV1",
            Signal = art,
        });

        Assert.True(Mit(IoSignalArt.AO).ArrowAtEnd);
        Assert.True(Mit(IoSignalArt.DO).ArrowAtEnd);
        Assert.False(Mit(IoSignalArt.AI).ArrowAtEnd);
        Assert.False(Mit(IoSignalArt.DI).ArrowAtEnd);
    }
}
