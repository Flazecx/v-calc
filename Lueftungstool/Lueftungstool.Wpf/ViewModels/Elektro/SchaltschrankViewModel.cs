using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lueftungstool.Wpf.Config;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services.Elektro;
using Lueftungstool.Wpf.Views.Controls;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace Lueftungstool.Wpf.ViewModels.Elektro;

/// <summary>
/// Schaltschrank-Board einer Anlage: zeigt, welche Anschlüsse vom Schrank auf
/// welchen Apparat gehen. Knoten und Kanten werden vollständig aus der IO-Liste
/// abgeleitet; persistiert werden nur Schrank-Stammdaten und Korrektur-Offsets.
/// Siehe docs/SCHALTSCHRANK_KONZEPT.md.
/// </summary>
public partial class SchaltschrankViewModel : ObservableObject
{
    private readonly AnlageViewModel? _anlage;

    /// <summary>Nutzer-Korrekturen auf das berechnete Layout, je Knoten-Id.</summary>
    private readonly Dictionary<string, (double Dx, double Dy)> _offsets = new();

    private SchrankGraph? _graph;
    private bool _suppressRebuild;

    private SchemaViewModel? Schema => _anlage?.Schema;

    public SchaltschrankViewModel(AnlageViewModel? anlage)
    {
        _anlage = anlage;

        // Die IO-Liste wird bei jeder MSRL-Regenerierung neu befüllt; das ist der
        // verlässlichste Anker für „etwas hat sich geändert".
        if (Schema is { } schema)
            schema.IoList.CollectionChanged += OnIoListChanged;

        Rebuild();
    }

    private void OnIoListChanged(object? sender, NotifyCollectionChangedEventArgs e) => Rebuild();

    // ── Schrank-Stammdaten (persistiert) ─────────────────────────────────────

    [ObservableProperty] private string bezeichnung = "Schaltschrank";
    [ObservableProperty] private string standort = "";

    partial void OnBezeichnungChanged(string value) => Rebuild();
    partial void OnStandortChanged(string value) => OnPropertyChanged(nameof(SchriftfeldStandort));

    // ── Ansicht ──────────────────────────────────────────────────────────────

    /// <summary>Einzelne Anschlusslinien statt einer Bündellinie je Gerät.</summary>
    [ObservableProperty] private bool kantenAufgeklappt;

    [ObservableProperty] private bool zeigeAi = true;
    [ObservableProperty] private bool zeigeAo = true;
    [ObservableProperty] private bool zeigeDi = true;
    [ObservableProperty] private bool zeigeDo = true;

    /// <summary>Funktionen, die baulich im Schrank sitzen (Freigabe, Störung, FU, Schaltuhr).</summary>
    [ObservableProperty] private bool zeigeSchrankFunktionen = true;

    [ObservableProperty] private bool zeigeRaster = true;
    [ObservableProperty] private bool zeigeBeschriftung = true;

    partial void OnKantenAufgeklapptChanged(bool value) => RebuildKanten();
    partial void OnZeigeAiChanged(bool value) => RebuildKanten();
    partial void OnZeigeAoChanged(bool value) => RebuildKanten();
    partial void OnZeigeDiChanged(bool value) => RebuildKanten();
    partial void OnZeigeDoChanged(bool value) => RebuildKanten();
    partial void OnZeigeSchrankFunktionenChanged(bool value) => RebuildKanten();

    // ── Legende (dieselben Farbmarken wie die Leitungen) ─────────────────────

    public Brush FarbeAi => SignalPalette.Ai;
    public Brush FarbeAo => SignalPalette.Ao;
    public Brush FarbeDi => SignalPalette.Di;
    public Brush FarbeDo => SignalPalette.Do;

    // ── Schriftfeld ──────────────────────────────────────────────────────────

    public string? SchriftfeldAnlage => _anlage?.Name;
    public string SchriftfeldSchrank => Bezeichnung;
    public string? SchriftfeldStandort => string.IsNullOrWhiteSpace(Standort) ? null : Standort;
    public string SchriftfeldDatum { get; } = DateTime.Now.ToString("dd.MM.yyyy");

    public string SchriftfeldKennzahl => _graph is null
        ? ""
        : $"{_graph.Kanten.Count} Anschlüsse · {_graph.Nodes.Count(n => n.Kind == SchrankNodeKind.Geraet)} Apparate";

    // ── Ergebnis ─────────────────────────────────────────────────────────────

    public ObservableCollection<SchrankNodeVm> Nodes { get; } = new();
    public ObservableCollection<SchrankKanteVm> Kanten { get; } = new();

    /// <summary>Anschlüsse des ausgewählten Knotens (Seitenpanel).</summary>
    public ObservableCollection<SchrankKanteVm> AuswahlAnschluesse { get; } = new();

    [ObservableProperty] private double canvasWidth = 800;
    [ObservableProperty] private double canvasHeight = 600;

    /// <summary>Warnung über verwaiste Anschlüsse; <c>null</c> = alles sauber.</summary>
    [ObservableProperty] private string? hinweis;

    [ObservableProperty] private SchrankNodeVm? selectedNode;

    /// <summary>
    /// Zähler für die Kanten-Ebene: erhöht sich, wenn sich nur Eigenschaften der
    /// Leitungen geändert haben (Abdunkeln bei Hover) und nicht die Sammlung.
    /// </summary>
    [ObservableProperty] private int renderVersion;

    partial void OnSelectedNodeChanged(SchrankNodeVm? oldValue, SchrankNodeVm? newValue)
    {
        if (oldValue != null) oldValue.IsSelected = false;
        if (newValue != null) newValue.IsSelected = true;

        AuswahlAnschluesse.Clear();
        if (newValue == null) return;

        foreach (var k in Kanten.Where(k => k.NachNodeId == newValue.Id && !k.IstBuendel))
            AuswahlAnschluesse.Add(k);

        // Im Bündelmodus stehen die Einzelkanten nicht in Kanten — direkt aus dem
        // Graphen nachladen, damit das Panel trotzdem alle Anschlüsse zeigt.
        if (AuswahlAnschluesse.Count == 0 && _graph != null)
            foreach (var k in SichtbareKanten().Where(k => k.NachNodeId == newValue.Id))
                AuswahlAnschluesse.Add(SchrankKanteVm.Einzeln(k));
    }

    public bool HatKeineAnschluesse => Kanten.Count == 0;

    // ── Hover: Signalweg hervorheben, Rest abdunkeln ─────────────────────────

    private const double GedimmteDeckkraft = 0.16;

    [ObservableProperty] private SchrankNodeVm? hoveredNode;

    partial void OnHoveredNodeChanged(SchrankNodeVm? oldValue, SchrankNodeVm? newValue)
    {
        if (oldValue != null) oldValue.IsHovered = false;
        if (newValue != null) newValue.IsHovered = true;

        ApplyDimming();
    }

    private void ApplyDimming()
    {
        string? fokus = HoveredNode?.Id;

        foreach (var n in Nodes)
        {
            // Der Schrank bleibt immer hell — er ist an jeder Leitung beteiligt.
            bool beteiligt = fokus == null || n.Id == fokus || n.Kind == SchrankNodeKind.Schrank;
            n.DimOpacity = beteiligt ? 1.0 : GedimmteDeckkraft;
        }

        foreach (var k in Kanten)
            k.DimOpacity = fokus == null || k.NachNodeId == fokus ? 1.0 : GedimmteDeckkraft;

        RenderVersion++;
    }

    // ── Aufbau ───────────────────────────────────────────────────────────────

    /// <summary>Leitet Graph und Layout komplett neu ab.</summary>
    [RelayCommand]
    public void Rebuild()
    {
        if (_suppressRebuild) return;

        var schema = Schema;
        if (schema == null)
        {
            _graph = null;
            Nodes.Clear();
            Kanten.Clear();
            AuswahlAnschluesse.Clear();
            Hinweis = null;
            NotifySchriftfeld();
            OnPropertyChanged(nameof(HatKeineAnschluesse));
            return;
        }

        var geraete = schema.Devices
            .Select(d => new SchrankGeraetInfo(d.Id, d.Name, d.Medium, d.X, d.Typ))
            .ToList();

        var ios = schema.IoList
            .Where(e => !e.IsDeactivated)
            .Select(ToIoInfo)
            .ToList();

        _graph = SchrankGraphBuilder.Build(ios, geraete, Bezeichnung);
        SchrankLayout.Compute(_graph);

        CanvasWidth = _graph.CanvasWidth;
        CanvasHeight = _graph.CanvasHeight;

        Hinweis = _graph.Verwaist.Count == 0
            ? null
            : $"{_graph.Verwaist.Count} Anschluss/Anschlüsse zeigen auf ein gelöschtes Gerät "
              + $"({string.Join(", ", _graph.Verwaist.Select(k => k.Tag).Distinct().Take(5))}) "
              + "— IO-Liste prüfen.";

        string? warId = SelectedNode?.Id;

        HoveredNode = null;
        Nodes.Clear();
        foreach (var n in _graph.Nodes)
        {
            var vm = new SchrankNodeVm(n, _graph.SignalZusammenfassung(n.Id));
            if (_offsets.TryGetValue(n.Id, out var off))
            {
                vm.OffsetX = off.Dx;
                vm.OffsetY = off.Dy;
            }
            Nodes.Add(vm);
        }

        RebuildKanten();
        NotifySchriftfeld();

        // Auswahl über die stabile Knoten-Id wiederherstellen.
        SelectedNode = warId == null ? null : Nodes.FirstOrDefault(n => n.Id == warId);
    }

    private void NotifySchriftfeld()
    {
        OnPropertyChanged(nameof(SchriftfeldAnlage));
        OnPropertyChanged(nameof(SchriftfeldSchrank));
        OnPropertyChanged(nameof(SchriftfeldStandort));
        OnPropertyChanged(nameof(SchriftfeldKennzahl));
    }

    private static SchrankIoInfo ToIoInfo(IoEntry e)
    {
        var pointType = SchemaViewModel.IoEntryToIoPointType(e);

        return new SchrankIoInfo(
            e.Id,
            e.Tag,
            e.Bezeichnung,
            SignalArt(e),
            e.Kategorie,
            e.SourceDeviceId,
            IoPointViewModel.IsSchaltschrankFunktionType(pointType));
    }

    private static IoSignalArt SignalArt(IoEntry e) => (e.Richtung, e.Signal) switch
    {
        (IoRichtung.Eingang, IoSignalTyp.Analog) => IoSignalArt.AI,
        (IoRichtung.Ausgang, IoSignalTyp.Analog) => IoSignalArt.AO,
        (IoRichtung.Eingang, IoSignalTyp.Digital) => IoSignalArt.DI,
        _ => IoSignalArt.DO,
    };

    private IEnumerable<AnschlussKante> SichtbareKanten()
    {
        if (_graph == null) return [];

        return _graph.Kanten.Where(k =>
            (ZeigeSchrankFunktionen || !k.IstSchrankFunktion)
            && k.Signal switch
            {
                IoSignalArt.AI => ZeigeAi,
                IoSignalArt.AO => ZeigeAo,
                IoSignalArt.DI => ZeigeDi,
                _ => ZeigeDo,
            });
    }

    private void RebuildKanten()
    {
        Kanten.Clear();
        if (_graph == null)
        {
            OnPropertyChanged(nameof(HatKeineAnschluesse));
            return;
        }

        var sichtbar = SichtbareKanten().ToList();
        var schrank = Nodes.FirstOrDefault(n => n.Kind == SchrankNodeKind.Schrank);
        if (schrank == null) return;

        // Im Bündelmodus eine Linie je Zielknoten, sonst eine je Anschluss.
        var eintraege = KantenAufgeklappt
            ? sichtbar.Select(k => (Ziel: k.NachNodeId, Kante: (AnschlussKante?)k, Anzahl: 1)).ToList()
            : sichtbar.GroupBy(k => k.NachNodeId)
                      .Select(g => (Ziel: g.Key, Kante: (AnschlussKante?)null, Anzahl: g.Count()))
                      .ToList();

        // Nach der senkrechten Lage des Ziels sortieren: dann laufen Schrankabgänge
        // und Korridore in derselben Reihenfolge und es entsteht ein sauberer
        // Fächer statt eines Knäuels. Kreuzungen bleiben die Ausnahme.
        var reihenfolge = Nodes.Select((n, i) => (n.Id, i)).ToDictionary(x => x.Id, x => x.i);
        eintraege = eintraege
            .OrderBy(x => reihenfolge.TryGetValue(x.Ziel, out int i) ? i : int.MaxValue)
            .ThenBy(x => x.Kante?.Signal ?? 0)
            .ThenBy(x => x.Kante?.Tag ?? "", StringComparer.OrdinalIgnoreCase)
            .ToList();

        for (int i = 0; i < eintraege.Count; i++)
        {
            var (ziel, kante, anzahl) = eintraege[i];
            var zielNode = Nodes.FirstOrDefault(n => n.Id == ziel);
            if (zielNode == null) continue;

            var vm = kante != null
                ? SchrankKanteVm.Einzeln(kante)
                : SchrankKanteVm.Buendel(ziel, anzahl, BuendelBeschriftung(ziel, sichtbar));

            Route(vm, schrank, zielNode, i, eintraege.Count);
            Kanten.Add(vm);
        }

        ApplyDimming();
        OnPropertyChanged(nameof(HatKeineAnschluesse));
    }

    private static string BuendelBeschriftung(string zielId, IReadOnlyList<AnschlussKante> sichtbar)
    {
        var counts = sichtbar.Where(k => k.NachNodeId == zielId)
                             .GroupBy(k => k.Signal)
                             .ToDictionary(g => g.Key, g => g.Count());

        var parts = new List<string>(4);
        foreach (var art in new[] { IoSignalArt.AI, IoSignalArt.AO, IoSignalArt.DI, IoSignalArt.DO })
            if (counts.TryGetValue(art, out int n)) parts.Add($"{n} {art}");

        return string.Join(" · ", parts);
    }

    private void Route(SchrankKanteVm kante, SchrankNodeVm schrank, SchrankNodeVm ziel, int index, int anzahl)
    {
        double vonX = schrank.Left + schrank.Width;
        double vonY = SchrankLayout.AbgangY(
            new SchrankNode { Id = schrank.Id, Y = schrank.Top, Height = schrank.Height },
            index, anzahl);
        double nachX = ziel.Left;
        double nachY = ziel.Top + ziel.Height / 2;

        double korridorX = SchrankLayout.KorridorX(vonX, nachX, index, anzahl);

        kante.Points = SchrankLayout
            .KantenPunkte(vonX, vonY, nachX, nachY, korridorX)
            .Select(p => new Point(p.X, p.Y))
            .ToArray();

        kante.NachNodeId = ziel.Id;

        // Beschriftung auf das letzte waagrechte Stück legen, kurz vor dem Zielknoten —
        // dort kreuzen sich die wenigsten Linien.
        kante.LabelPosition = new Point(nachX - 92, nachY - 15);
    }

    // ── Interaktion ──────────────────────────────────────────────────────────

    /// <summary>
    /// Verschiebt einen Knoten. Gespeichert wird nur der Offset gegen die
    /// berechnete Position — bei der nächsten Regenerierung bleibt die Korrektur
    /// erhalten, das Grundlayout aktualisiert sich aber weiterhin selbst.
    /// </summary>
    public void ApplyDrag(SchrankNodeVm node, double dx, double dy)
    {
        node.OffsetX += dx;
        node.OffsetY += dy;
        _offsets[node.Id] = (node.OffsetX, node.OffsetY);
        RebuildKanten();
    }

    [RelayCommand]
    private void LayoutZuruecksetzen()
    {
        _offsets.Clear();
        foreach (var n in Nodes) { n.OffsetX = 0; n.OffsetY = 0; }
        RebuildKanten();
    }

    // ── Persistenz ───────────────────────────────────────────────────────────

    public Persistence.SchaltschrankDto ToDto() => new()
    {
        Bezeichnung = Bezeichnung,
        Standort = Standort,
        KantenAufgeklappt = KantenAufgeklappt,
        NodeOffsets = _offsets
            .Select(kv => new Persistence.SchrankNodeOffsetDto
            {
                NodeKey = kv.Key,
                Dx = kv.Value.Dx,
                Dy = kv.Value.Dy,
            })
            .ToList(),
    };

    public void ApplyDto(Persistence.SchaltschrankDto? dto)
    {
        _suppressRebuild = true;
        try
        {
            _offsets.Clear();
            Bezeichnung = dto?.Bezeichnung is { Length: > 0 } b ? b : "Schaltschrank";
            Standort = dto?.Standort ?? "";
            KantenAufgeklappt = dto?.KantenAufgeklappt ?? false;

            foreach (var o in dto?.NodeOffsets ?? [])
                if (!string.IsNullOrEmpty(o.NodeKey))
                    _offsets[o.NodeKey] = (o.Dx, o.Dy);
        }
        finally
        {
            _suppressRebuild = false;
        }

        Rebuild();
    }
}

/// <summary>Knoten im Board — berechnete Position plus Nutzer-Korrektur.</summary>
public partial class SchrankNodeVm : ObservableObject
{
    public SchrankNodeVm(SchrankNode node, string badge)
    {
        Id = node.Id;
        Kind = node.Kind;
        Label = node.Label;
        DeviceId = node.DeviceId;
        Typ = node.Typ;
        Badge = badge;
        BaseX = node.X;
        BaseY = node.Y;
        Width = node.Width;
        Height = node.Height;
    }

    public string Id { get; }
    public SchrankNodeKind Kind { get; }
    public string Label { get; }
    public int? DeviceId { get; }

    /// <summary>Apparattyp für das Symbol; <c>null</c> bei Schrank und Sammelknoten.</summary>
    public ApparatTyp? Typ { get; }

    public string Badge { get; }

    public double BaseX { get; }
    public double BaseY { get; }
    public double Width { get; }
    public double Height { get; }

    [ObservableProperty] private double offsetX;
    [ObservableProperty] private double offsetY;
    [ObservableProperty] private bool isSelected;
    [ObservableProperty] private bool isHovered;
    [ObservableProperty] private double dimOpacity = 1.0;

    partial void OnOffsetXChanged(double value) => OnPropertyChanged(nameof(Left));
    partial void OnOffsetYChanged(double value) => OnPropertyChanged(nameof(Top));

    public double Left => BaseX + OffsetX;
    public double Top => BaseY + OffsetY;

    public bool IstSchrank => Kind == SchrankNodeKind.Schrank;
    public bool IstGeraet => Kind == SchrankNodeKind.Geraet;

    /// <summary>Zeigt an, dass ein Apparatesymbol gezeichnet werden kann.</summary>
    public bool HatSymbol => Typ.HasValue;

    /// <summary>Apparattyp fürs Control — bei Knoten ohne Symbol ein Platzhalter.</summary>
    public ApparatTyp SymbolTyp => Typ ?? ApparatTyp.Leerteil;
}

/// <summary>Gezeichnete Verbindung — entweder ein einzelner Anschluss oder ein Bündel.</summary>
public partial class SchrankKanteVm : ObservableObject, ISchematicEdge
{
    private static readonly double[] DashStoerung = [4, 3];

    private SchrankKanteVm() { }

    public static SchrankKanteVm Einzeln(AnschlussKante k) => new()
    {
        IoEntryId = k.IoEntryId,
        NachNodeId = k.NachNodeId,
        Tag = k.Tag,
        Bezeichnung = k.Bezeichnung,
        Signal = k.Signal,
        Kategorie = k.Kategorie,
        IstSchrankFunktion = k.IstSchrankFunktion,
        IstBuendel = false,
        Beschriftung = k.Tag,
    };

    public static SchrankKanteVm Buendel(string zielId, int anzahl, string beschriftung) => new()
    {
        NachNodeId = zielId,
        IstBuendel = true,
        Anzahl = anzahl,
        Beschriftung = beschriftung,
    };

    public Guid IoEntryId { get; private init; }
    public string NachNodeId { get; set; } = "";
    public string Tag { get; private init; } = "";
    public string Bezeichnung { get; private init; } = "";
    public IoSignalArt Signal { get; private init; }
    public IoKategorie Kategorie { get; private init; }
    public bool IstSchrankFunktion { get; private init; }
    public bool IstBuendel { get; private init; }
    public int Anzahl { get; private init; }
    public string Beschriftung { get; private init; } = "";

    // ── ISchematicEdge ───────────────────────────────────────────────────────

    public IReadOnlyList<Point> Points { get; set; } = [];
    public Point LabelPosition { get; set; }

    [ObservableProperty] private double dimOpacity = 1.0;

    public Brush Stroke => IstBuendel ? SignalPalette.Buendel : SignalPalette.For(Signal);

    /// <summary>
    /// Strichstärken-Hierarchie: Bündel wachsen mit der Aderzahl, stetige Signale
    /// (analog) laufen kräftiger als binäre. Damit trägt die Linie Information
    /// auch ohne Farbe.
    /// </summary>
    public double StrokeThickness => IstBuendel
        ? Math.Min(4.2, 1.8 + Anzahl * 0.32)
        : Signal is IoSignalArt.AI or IoSignalArt.AO ? 1.5 : 1.15;

    /// <summary>Störmeldungen gestrichelt — sie sind Rückmeldung, kein Steuersignal.</summary>
    public IReadOnlyList<double>? Dashes =>
        !IstBuendel && Kategorie == IoKategorie.Stoerung ? DashStoerung : null;

    /// <summary>
    /// Ausgänge sind Befehle: Pfeil zeigt zum Gerät. Eingänge sind Meldungen:
    /// Pfeil zeigt zurück zum Schrank. Bündel führen beides — dort zeigt der Pfeil
    /// zum Gerät, weil die Bündellinie primär die Zuordnung darstellt.
    /// </summary>
    public bool ArrowAtEnd => IstBuendel || Signal is IoSignalArt.AO or IoSignalArt.DO;

    /// <summary>
    /// Nur Einzeladern werden an der Leitung beschriftet. Ein Bündel trägt seine
    /// Zusammenfassung schon als Badge im Knoten — dieselbe Angabe zusätzlich an
    /// der Linie war doppelt.
    /// </summary>
    public string? Label => IstBuendel ? null : Beschriftung;

    // ── Anzeige ──────────────────────────────────────────────────────────────

    public string SignalLabel => IstBuendel ? Beschriftung : Signal.ToString();

    public string RichtungLabel => ArrowAtEnd ? "Befehl" : "Meldung";

    public string KategorieLabel => Kategorie switch
    {
        IoKategorie.Sensor => "Sensor",
        IoKategorie.Aktor => "Aktor",
        IoKategorie.Freigabe => "Freigabe",
        IoKategorie.Stoerung => "Störung",
        IoKategorie.Verriegelung => "Verriegelung",
        IoKategorie.Betriebsart => "Betriebsart",
        _ => "",
    };
}
