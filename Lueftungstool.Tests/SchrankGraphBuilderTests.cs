using Lueftungstool.Core.Domain;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services.Elektro;

namespace Lueftungstool.Tests;

/// <summary>
/// Tests für die Ableitung des Schaltschrank-Anschlussgraphen (Schrank ↔ Geräte)
/// und dessen deterministisches Layout. Siehe docs/SCHALTSCHRANK_KONZEPT.md.
/// </summary>
public class SchrankGraphBuilderTests
{
    private static SchrankGeraetInfo Geraet(int id, Medium medium, double x, string? name = null)
        => new(id, name ?? $"Gerät {id}", medium, x);

    private static SchrankIoInfo Io(
        int? deviceId,
        IoSignalArt signal = IoSignalArt.AI,
        IoKategorie kategorie = IoKategorie.Sensor,
        string tag = "T-01",
        bool schrankFunktion = false)
        => new(Guid.NewGuid(), tag, "Bezeichnung", signal, kategorie, deviceId, schrankFunktion);

    // ── Knotenbildung ────────────────────────────────────────────────────────

    [Fact]
    public void Geraet_ohne_Anschluss_bekommt_keinen_Knoten()
    {
        var geraete = new[] { Geraet(1, Medium.Zuluft, 100), Geraet(2, Medium.Zuluft, 200) };
        var ios = new[] { Io(1) };

        var graph = SchrankGraphBuilder.Build(ios, geraete);

        Assert.Single(graph.Nodes.Where(n => n.Kind == SchrankNodeKind.Geraet));
        Assert.Equal(1, graph.Nodes.Single(n => n.Kind == SchrankNodeKind.Geraet).DeviceId);
    }

    [Fact]
    public void Schrankknoten_existiert_auch_ohne_jeden_Anschluss()
    {
        var graph = SchrankGraphBuilder.Build([], []);

        Assert.Single(graph.Nodes);
        Assert.Equal(SchrankNodeKind.Schrank, graph.Schrank.Kind);
        Assert.Empty(graph.Kanten);
    }

    [Fact]
    public void Sammelknoten_entsteht_nur_bei_anlagenweiten_Anschluessen()
    {
        var geraete = new[] { Geraet(1, Medium.Zuluft, 100) };

        var ohne = SchrankGraphBuilder.Build(new[] { Io(1) }, geraete);
        Assert.DoesNotContain(ohne.Nodes, n => n.Kind == SchrankNodeKind.Anlagenweit);

        var mit = SchrankGraphBuilder.Build(new[] { Io(1), Io(null) }, geraete);
        Assert.Contains(mit.Nodes, n => n.Kind == SchrankNodeKind.Anlagenweit);
        Assert.Equal(
            SchrankGraphBuilder.AnlagenweitNodeId,
            mit.Kanten.Single(k => k.Tag == "T-01" && k.NachNodeId == SchrankGraphBuilder.AnlagenweitNodeId).NachNodeId);
    }

    // ── Reihenfolge ──────────────────────────────────────────────────────────

    [Fact]
    public void Geraete_sind_nach_Luftweg_dann_SchemaX_geordnet()
    {
        // Bewusst in falscher Reihenfolge eingegeben.
        var geraete = new[]
        {
            Geraet(4, Medium.Fortluft, 50),
            Geraet(2, Medium.Zuluft, 300),
            Geraet(1, Medium.Zuluft, 100),
            Geraet(3, Medium.Aussenluft, 900),
        };
        var ios = geraete.Select(g => Io(g.DeviceId)).ToArray();

        var reihenfolge = SchrankGraphBuilder.Build(ios, geraete)
            .Nodes.Where(n => n.Kind == SchrankNodeKind.Geraet)
            .Select(n => n.DeviceId)
            .ToList();

        // AUL(3) → ZUL nach X(1, 2) → FOL(4)
        Assert.Equal(new int?[] { 3, 1, 2, 4 }, reihenfolge);
    }

    [Fact]
    public void Gleiche_Position_wird_ueber_DeviceId_stabil_entschieden()
    {
        var geraete = new[] { Geraet(7, Medium.Zuluft, 100), Geraet(3, Medium.Zuluft, 100) };
        var ios = geraete.Select(g => Io(g.DeviceId)).ToArray();

        var reihenfolge = SchrankGraphBuilder.Build(ios, geraete)
            .Nodes.Where(n => n.Kind == SchrankNodeKind.Geraet)
            .Select(n => n.DeviceId)
            .ToList();

        Assert.Equal(new int?[] { 3, 7 }, reihenfolge);
    }

    // ── Verwaiste Anschlüsse ─────────────────────────────────────────────────

    [Fact]
    public void Anschluss_auf_geloeschtes_Geraet_landet_in_Verwaist_und_nicht_im_Bild()
    {
        var geraete = new[] { Geraet(1, Medium.Zuluft, 100) };
        var ios = new[] { Io(1, tag: "gut"), Io(99, tag: "verwaist") };

        var graph = SchrankGraphBuilder.Build(ios, geraete);

        Assert.Equal("gut", Assert.Single(graph.Kanten).Tag);
        Assert.Equal("verwaist", Assert.Single(graph.Verwaist).Tag);
        Assert.DoesNotContain(graph.Nodes, n => n.DeviceId == 99);
    }

    // ── Bündel-Badge ─────────────────────────────────────────────────────────

    [Fact]
    public void SignalZusammenfassung_zaehlt_in_fester_Reihenfolge()
    {
        var geraete = new[] { Geraet(1, Medium.Zuluft, 100) };
        var ios = new[]
        {
            Io(1, IoSignalArt.DO), Io(1, IoSignalArt.AI),
            Io(1, IoSignalArt.AI), Io(1, IoSignalArt.AI),
            Io(1, IoSignalArt.DO),
        };

        var graph = SchrankGraphBuilder.Build(ios, geraete);

        Assert.Equal("3 AI · 2 DO", graph.SignalZusammenfassung(SchrankGraphBuilder.GeraetNodeId(1)));
    }

    [Fact]
    public void SignalZusammenfassung_ist_leer_ohne_Anschluesse()
    {
        var graph = SchrankGraphBuilder.Build([], []);
        Assert.Equal("", graph.SignalZusammenfassung(SchrankGraphBuilder.SchrankNodeId));
    }

    // ── Layout ───────────────────────────────────────────────────────────────

    [Fact]
    public void Layout_ist_bei_gleicher_Eingabe_reproduzierbar()
    {
        var geraete = new[] { Geraet(1, Medium.Zuluft, 100), Geraet(2, Medium.Abluft, 200) };
        var ios = new[] { Io(1), Io(2), Io(null) };

        var a = SchrankGraphBuilder.Build(ios, geraete);
        var b = SchrankGraphBuilder.Build(ios, geraete);
        SchrankLayout.Compute(a);
        SchrankLayout.Compute(b);

        Assert.Equal(a.CanvasWidth, b.CanvasWidth);
        Assert.Equal(a.CanvasHeight, b.CanvasHeight);
        Assert.Equal(
            a.Nodes.Select(n => (n.Id, n.X, n.Y)),
            b.Nodes.Select(n => (n.Id, n.X, n.Y)));
    }

    [Fact]
    public void Layout_stellt_Schrank_links_neben_die_Geraetespalte()
    {
        var geraete = new[] { Geraet(1, Medium.Zuluft, 100) };
        var graph = SchrankGraphBuilder.Build(new[] { Io(1) }, geraete);

        SchrankLayout.Compute(graph);

        var schrank = graph.Schrank;
        var geraet = graph.Nodes.Single(n => n.Kind == SchrankNodeKind.Geraet);

        Assert.True(schrank.X + schrank.Width < geraet.X,
            "Schrank muss vollständig links der Gerätespalte liegen.");
        Assert.True(schrank.Height >= SchrankLayout.SchrankMinHeight);
    }

    [Fact]
    public void Layout_ueberlappt_Geraetezeilen_nicht()
    {
        var geraete = Enumerable.Range(1, 6).Select(i => Geraet(i, Medium.Zuluft, i * 100)).ToArray();
        var ios = geraete.Select(g => Io(g.DeviceId)).Concat(new[] { Io(null) }).ToArray();

        var graph = SchrankGraphBuilder.Build(ios, geraete);
        SchrankLayout.Compute(graph);

        var zeilen = graph.Nodes
            .Where(n => n.Kind != SchrankNodeKind.Schrank)
            .OrderBy(n => n.Y)
            .ToList();

        for (int i = 1; i < zeilen.Count; i++)
            Assert.True(zeilen[i].Y >= zeilen[i - 1].Y + zeilen[i - 1].Height,
                $"Knoten {zeilen[i].Id} überlappt {zeilen[i - 1].Id}.");

        // Alles liegt innerhalb der gemeldeten Canvas-Grösse.
        Assert.All(graph.Nodes, n =>
        {
            Assert.True(n.X + n.Width <= graph.CanvasWidth);
            Assert.True(n.Y + n.Height <= graph.CanvasHeight);
        });
    }
}
