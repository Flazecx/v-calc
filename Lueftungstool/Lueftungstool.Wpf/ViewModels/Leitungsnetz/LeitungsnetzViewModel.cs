using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lueftungstool.Core.DuctNetwork;
using Lueftungstool.Wpf.Persistence;
using Lueftungstool.Wpf.ViewModels.FloorPlan;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Linq;
using CoreMedium = Lueftungstool.Core.Domain.Medium;

namespace Lueftungstool.Wpf.ViewModels.Leitungsnetz;

/// <summary>Aktives Werkzeug im Leitungsnetz-Tab.</summary>
public enum LeitungsnetzTool { Auswahl, Auslass, Festpunkt, Zeichnen, Loeschen }

/// <summary>Render-VM eines Knotens (Canvas-Koordinaten).</summary>
public partial class LeitungsnetzNodeVm : ObservableObject
{
    public string Id { get; init; } = "";
    public DuctNodeKind Kind { get; init; }
    public bool IsZuluft { get; init; }
    [ObservableProperty] private double canvasX;
    [ObservableProperty] private double canvasY;
    [ObservableProperty] private string vdotText = "";
    [ObservableProperty] private bool isSelected;

    public bool IsAuslass => Kind == DuctNodeKind.Auslass;
    public bool IsFestpunkt => Kind == DuctNodeKind.Festpunkt;
}

/// <summary>Render-VM einer Leitung (Canvas-Koordinaten).</summary>
public sealed class LeitungsnetzEdgeVm
{
    public string Id { get; init; } = "";
    public bool IsZuluft { get; init; }
    public double X1 { get; init; }
    public double Y1 { get; init; }
    public double X2 { get; init; }
    public double Y2 { get; init; }

    /// <summary>Teil des massgebenden Strangs (dickere Darstellung).</summary>
    public bool IsCritical { get; init; }
}

/// <summary>Anzeigezeile einer Teilstrecke (inkl. Phase-3-Berechnung).</summary>
public sealed record TeilstreckeRowVm(
    string Id,
    string DimensionText,
    double LengthM,
    double Vdot_m3h,
    double VelocityMps,
    double DpTotalPa,
    bool IsMassgebend,
    bool VelocityExceeded);

/// <summary>Anzeigezeile eines Strangs (Festpunkt → Endauslass).</summary>
public sealed record StrangRowVm(string Text, bool IsMassgebend);

/// <summary>
/// Aufmass-Zeile fürs Material: Leitungslänge je Dimension und Medium. Rund mit Durchmesser,
/// eckig mit Breite und Höhe; ohne beides hat die Strecke keine Dimension (Volumenstrom fehlt).
/// </summary>
public sealed record AufmassRohr(
    string Medium, double DiameterM, double LengthM, int BogenCount,
    double WidthM = 0, double HeightM = 0)
{
    public bool IstEckig => DiameterM <= 0 && WidthM > 0 && HeightM > 0;
    public bool OhneDimension => DiameterM <= 0 && !IstEckig;
}

/// <summary>
/// Ergänzung zum Aufmass je Medium: T-Stücke an den Abzweigen des gerechneten Netzes und die
/// Länge gezeichneter Leitungen, die nicht gerechnet werden konnten (kein Festpunkt, Ring).
/// </summary>
public sealed record AufmassZusatz(string Medium, int TStuecke, double NichtBerechnetM);

/// <summary>Auto-Beschriftung einer Teilstrecke im Canvas (Dimension + V̇ am Strang).</summary>
public sealed record LeitungsnetzLabelVm(double CanvasX, double CanvasY, string Text, bool IsZuluft);

/// <summary>Durchbruch-Marker im Canvas (Ort + Tooltip).</summary>
public sealed record DurchbruchMarkerVm(double CanvasX, double CanvasY, string Tip);

/// <summary>
/// ViewModel des Leitungsnetz-Tabs (per Anlage; docs/LEITUNGSNETZ_KONZEPT.md):
/// Auslässe/Festpunkte auf dem Grundriss setzen, 1-Strich-Leitungen zeichnen
/// (Ortho-Snap), getrennte ZUL-/ABL-Netze; Analyse (Teilstrecken/V̇/Issues)
/// läuft nach jeder Änderung über <see cref="DuctRouteGraph"/>.
/// Modell-Koordinaten in realen Metern (Roh-Plan × Massstab) — 3D-ready.
/// </summary>
public partial class LeitungsnetzViewModel : ObservableObject
{
    private readonly GrundrissViewModel? _grundriss;
    private readonly RoomsViewModel? _rooms;

    /// <summary>Klick-Toleranz für Knoten-Treffer [Canvas-px].</summary>
    private const double NodeHitRadius = 10.0;

    /// <summary>Klick-Toleranz für Leitungs-Treffer [Canvas-px].</summary>
    private const double EdgeHitRadius = 6.0;

    public DuctNetworkModel ZuluftNetz { get; } = new() { Medium = CoreMedium.Zuluft };
    public DuctNetworkModel AbluftNetz { get; } = new() { Medium = CoreMedium.Abluft };

    public LeitungsnetzViewModel(GrundrissViewModel? grundriss, RoomsViewModel? rooms)
    {
        _grundriss = grundriss;
        _rooms = rooms;

        // Selbst-Cleanup: Auslässe gelöschter Räume mitentfernen (Lektion RoomLinks).
        if (_rooms != null)
            _rooms.Rooms.CollectionChanged += OnRoomsChanged;
    }

    /// <summary>Grundriss-Referenz für die Hintergrund-Anzeige (Lines/Canvas-Grösse).</summary>
    public GrundrissViewModel? Grundriss => _grundriss;

    public bool HasFloorPlan => _grundriss?.HasFloorPlan == true;

    // ── Werkzeuge / Zustand ───────────────────────────────────────────────────

    [ObservableProperty] private LeitungsnetzTool activeTool = LeitungsnetzTool.Auswahl;

    /// <summary>false = Zuluft (aktives Netz beim Setzen/Zeichnen).</summary>
    [ObservableProperty] private bool isAbluftAktiv;

    /// <summary>Montagehöhe für neue Knoten [m] (Z-Koordinate, 3D-ready).</summary>
    [ObservableProperty] private double montagehoeheM = StartMontagehoeheM;

    /// <summary>Montagehöhe, mit der ein neues Netz beginnt [m] (frei gewählter Startwert).</summary>
    public const double StartMontagehoeheM = 2.8;

    [ObservableProperty] private string statusText =
        "Werkzeug wählen: Auslass/Festpunkt setzen, dann Leitungen zeichnen.";

    [ObservableProperty] private LeitungsnetzNodeVm? selectedNode;

    /// <summary>Während des Zeichnens: Id des zuletzt gesetzten Kettenknotens.</summary>
    private string? _chainLastNodeId;

    /// <summary>True, solange eine Zeichenkette aktiv ist. Nicht gebunden – Test-Zugriffspunkt.</summary>
    public bool IsDrawingChain => _chainLastNodeId != null;

    partial void OnActiveToolChanged(LeitungsnetzTool value)
    {
        EndChain();
        StatusText = value switch
        {
            LeitungsnetzTool.Auslass => "Klick in einen Raum setzt einen Auslass (V̇-Vorschlag aus dem Raumbuch).",
            LeitungsnetzTool.Festpunkt => "Klick setzt einen Festpunkt (Steigzone/Geräteanschluss) — Netz-Startpunkt.",
            LeitungsnetzTool.Zeichnen => "Am ersten Knoten klicken, dann weiterklicken (Ortho-Snap). Rechtsklick beendet die Kette.",
            LeitungsnetzTool.Loeschen => "Klick auf Knoten oder Leitung löscht das Element.",
            _ => "Knoten anklicken, um V̇/Label/Höhe zu bearbeiten.",
        };
    }

    partial void OnIsAbluftAktivChanged(bool value) => EndChain();

    partial void OnSelectedNodeChanged(LeitungsnetzNodeVm? value)
    {
        foreach (var n in NodeVms) n.IsSelected = ReferenceEquals(n, value);
        var node = value == null ? null : FindNode(value.Id).Node;
        EditVdotText = node?.Vdot_m3h > 0 ? node.Vdot_m3h.ToString("0") : "";
        EditLabel = node?.Label ?? "";
        EditZText = node?.Z_m.ToString("0.0#") ?? "";
        OnPropertyChanged(nameof(HasSelectedNode));
        OnPropertyChanged(nameof(SelectedNodeIsAuslass));
    }

    // ── Auswahl-Editor ───────────────────────────────────────────────────────

    public bool HasSelectedNode => SelectedNode != null;
    public bool SelectedNodeIsAuslass => SelectedNode?.Kind == DuctNodeKind.Auslass;

    [ObservableProperty] private string editVdotText = "";
    [ObservableProperty] private string editLabel = "";
    [ObservableProperty] private string editZText = "";

    [RelayCommand]
    private void ApplyNodeEdit()
    {
        if (SelectedNode == null) return;
        var (node, _) = FindNode(SelectedNode.Id);
        if (node == null) return;

        if (double.TryParse(EditVdotText.Replace(',', '.'),
                System.Globalization.NumberStyles.Any,
                System.Globalization.CultureInfo.InvariantCulture, out var v) && v >= 0)
            node.Vdot_m3h = v;
        node.Label = string.IsNullOrWhiteSpace(EditLabel) ? null : EditLabel.Trim();
        if (double.TryParse(EditZText.Replace(',', '.'),
                System.Globalization.NumberStyles.Any,
                System.Globalization.CultureInfo.InvariantCulture, out var z))
            node.Z_m = z;

        RebuildAndAnalyze();
    }

    // ── Render-Collections ───────────────────────────────────────────────────

    public ObservableCollection<LeitungsnetzNodeVm> NodeVms { get; } = new();
    public ObservableCollection<LeitungsnetzEdgeVm> EdgeVms { get; } = new();
    public ObservableCollection<TeilstreckeRowVm> Teilstrecken { get; } = new();
    public ObservableCollection<StrangRowVm> StrangRows { get; } = new();
    public ObservableCollection<string> IssueTexts { get; } = new();

    /// <summary>Kanten des massgebenden Strangs (für das Render-Highlight).</summary>
    private readonly HashSet<string> _criticalEdgeIds = new();

    // Letzte Berechnungsergebnisse je Medium (für die 3D-Szene).
    private DuctCalcResult? _lastCalcZul;
    private DuctCalcResult? _lastCalcAbl;

    [ObservableProperty] private string summaryText = "";

    /// <summary>
    /// Die Rechenwerte der letzten Analyse im Klartext (ζ, Auslass, Druckgefälle) – damit im Tab
    /// und im Bericht steht, womit gerechnet wurde.
    /// </summary>
    [ObservableProperty] private string annahmenText = "";

    public bool HasStraenge => StrangRows.Count > 0;

    // ── Übergabe an den Druckverlust-Tab ─────────────────────────────────────

    /// <summary>
    /// Vorgaben der Netzberechnung aus der Anlage (Höhe über Meer, Lufttemperatur,
    /// Betriebsstunden), damit Leitungsnetz und Druckverlust-Tab mit demselben
    /// Luftzustand rechnen. Ohne Anbindung gelten die Standardvorgaben.
    /// </summary>
    public Func<DuctCalcOptions>? CalcOptionsProvider { get; set; }

    private DuctLossViewModel? _druckverlust;

    /// <summary>
    /// Druckverlust-Tab derselben Anlage als Ziel der Übergabe. Das Leitungsnetz schreibt
    /// dort nur auf den Knopf «Ergebnis übernehmen» hinein; von selbst meldet es lediglich,
    /// ob die übernommenen Zeilen noch zum Netz passen.
    /// </summary>
    public DuctLossViewModel? Druckverlust
    {
        get => _druckverlust;
        set
        {
            if (ReferenceEquals(_druckverlust, value)) return;

            if (_druckverlust != null)
            {
                _druckverlust.PropertyChanged -= OnDruckverlustChanged;
                _druckverlust.RichtwerteGeaendert -= OnRichtwerteGeaendert;
                _druckverlust.GetLeitungsnetzRows = null;
            }

            _druckverlust = value;

            if (_druckverlust != null)
            {
                _druckverlust.GetLeitungsnetzRows = isSupply => isSupply ? TransferRowsZuluft : TransferRowsAbluft;
                _druckverlust.PropertyChanged += OnDruckverlustChanged;
                _druckverlust.RichtwerteGeaendert += OnRichtwerteGeaendert;
                _druckverlust.RefreshLeitungsnetzHinweis();
            }

            ErgebnisUebernehmenCommand.NotifyCanExecuteChanged();
        }
    }

    /// <summary>Massgebender Zuluft-Strang als Zeilen für die Druckverlust-Tabelle (leer = kein Strang).</summary>
    public IReadOnlyList<DuctTransferRow> TransferRowsZuluft { get; private set; } = Array.Empty<DuctTransferRow>();

    /// <summary>Massgebender Abluft-Strang als Zeilen für die Druckverlust-Tabelle (leer = kein Strang).</summary>
    public IReadOnlyList<DuctTransferRow> TransferRowsAbluft { get; private set; } = Array.Empty<DuctTransferRow>();

    /// <summary>Rückmeldung der letzten Übergabe (leer = noch nichts übernommen).</summary>
    [ObservableProperty] private string uebernahmeText = "";

    // Neue Richtgeschwindigkeiten in den eigenen Vorgaben: Vorschlags-Dimensionen neu bestimmen.
    private void OnRichtwerteGeaendert(object? sender, System.EventArgs e) => RebuildAndAnalyze();

    // Ändert sich der Luftzustand der Anlage, rechnet das Netz mit den neuen Werten nach.
    private void OnDruckverlustChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(DuctLossViewModel.AirDensityKgM3))
            RebuildAndAnalyze();

        // Mit der Anlagenart entfällt eine Luftseite: der Knopf folgt
        if (e.PropertyName is nameof(DuctLossViewModel.HasSupply) or nameof(DuctLossViewModel.HasExhaust))
            ErgebnisUebernehmenCommand.NotifyCanExecuteChanged();
    }

    private bool CanErgebnisUebernehmen()
        => _druckverlust != null
           && ((_druckverlust.HasSupply && TransferRowsZuluft.Count > 0)
               || (_druckverlust.HasExhaust && TransferRowsAbluft.Count > 0));

    /// <summary>
    /// Trägt den massgebenden Strang je Luftseite als Zeilen in den Druckverlust-Tab ein.
    /// Zuvor übernommene Zeilen werden ersetzt, eigene Zeilen dort bleiben stehen. Eine
    /// Luftseite ohne Strang bleibt unberührt, ebenso eine Luftseite, die es in der
    /// Anlagenart nicht gibt (nur Zuluft / nur Abluft).
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanErgebnisUebernehmen))]
    private void ErgebnisUebernehmen()
    {
        if (_druckverlust is null) return;

        var parts = new List<string>();
        if (_druckverlust.HasSupply && TransferRowsZuluft.Count > 0)
        {
            var n = _druckverlust.ApplyLeitungsnetz(isSupply: true, TransferRowsZuluft);
            parts.Add($"Zuluft {n} Zeilen ({_maxDpZul:0} Pa)");
        }
        if (_druckverlust.HasExhaust && TransferRowsAbluft.Count > 0)
        {
            var n = _druckverlust.ApplyLeitungsnetz(isSupply: false, TransferRowsAbluft);
            parts.Add($"Abluft {n} Zeilen ({_maxDpAbl:0} Pa)");
        }

        // Ein Netz für eine Luftseite, die es in der Anlagenart nicht gibt, wird nicht eingetragen
        var skipped = new List<string>();
        if (!_druckverlust.HasSupply && TransferRowsZuluft.Count > 0) skipped.Add("Zuluft");
        if (!_druckverlust.HasExhaust && TransferRowsAbluft.Count > 0) skipped.Add("Abluft");
        var skippedText = skipped.Count == 0
            ? ""
            : $" {string.Join(", ", skipped)} nicht übernommen: Diese Luftseite gibt es in der Anlagenart nicht.";

        UebernahmeText = parts.Count == 0
            ? skippedText.TrimStart()
            : "In den Druckverlust-Tab übernommen: " + string.Join(", ", parts)
              + ". Die Strecke vom Gerät bis zum Festpunkt dort von Hand ergänzen."
              + skippedText;
    }

    // Druckverlust des massgebenden Strangs je Luftseite aus der letzten Analyse.
    private double _maxDpZul;
    private double _maxDpAbl;

    /// <summary>Auto-Beschriftung: Dimension + V̇ am Teilstrecken-Mittelpunkt.</summary>
    public ObservableCollection<LeitungsnetzLabelVm> LabelVms { get; } = new();

    /// <summary>Beschriftung im Canvas ein-/ausblenden.</summary>
    [ObservableProperty] private bool showLabels = true;

    /// <summary>Wand-Durchbrüche (Leitung × Raumgrenze) als Canvas-Marker.</summary>
    public ObservableCollection<DurchbruchMarkerVm> DurchbruchVms { get; } = new();

    /// <summary>Durchbruchsliste (Textzeilen fürs Panel).</summary>
    public ObservableCollection<string> DurchbruchTexts { get; } = new();

    public bool HasDurchbrueche => DurchbruchTexts.Count > 0;

    /// <summary>Zuletzt gefundene Durchbrüche (Meter) — für den DXF-Export.</summary>
    private List<Durchbruch> _durchbrueche = new();

    // ── Koordinaten: Canvas ↔ Roh-Plan ↔ Meter ───────────────────────────────

    /// <summary>Meter je Roh-Planeinheit (Massstab des Grundriss-Imports).</summary>
    private double MetersPerUnit =>
        _grundriss != null && _grundriss.UnitScaleToMm > 0
            ? _grundriss.UnitScaleToMm / 1000.0
            : 1.0;

    private (double RawX, double RawY) RawFromCanvas(double cx, double cy)
    {
        if (_grundriss == null) return (cx, cy);
        var (s, minX, minY, h) = _grundriss.CanvasTransform;
        if (s <= 0) return (cx, cy);
        return (cx / s + minX, (h - cy) / s + minY);
    }

    private (double Cx, double Cy) CanvasFromMeters(double xM, double yM)
    {
        var u = MetersPerUnit;
        var rawX = xM / u;
        var rawY = yM / u;
        if (_grundriss == null) return (rawX, rawY);
        var (s, minX, minY, h) = _grundriss.CanvasTransform;
        if (s <= 0) return (rawX, rawY);
        return ((rawX - minX) * s, h - (rawY - minY) * s);
    }

    private (double XM, double YM) MetersFromCanvas(double cx, double cy)
    {
        var (rawX, rawY) = RawFromCanvas(cx, cy);
        var u = MetersPerUnit;
        return (rawX * u, rawY * u);
    }

    // ── Canvas-Interaktion (vom Code-behind aufgerufen; testbar) ─────────────

    public void CanvasClick(double cx, double cy)
    {
        switch (ActiveTool)
        {
            case LeitungsnetzTool.Auslass: PlaceAuslass(cx, cy); break;
            case LeitungsnetzTool.Festpunkt: PlaceFestpunkt(cx, cy); break;
            case LeitungsnetzTool.Zeichnen: DrawClick(cx, cy); break;
            case LeitungsnetzTool.Loeschen: DeleteClick(cx, cy); break;
            default: SelectClick(cx, cy); break;
        }
    }

    /// <summary>Rechtsklick/Escape: aktive Zeichenkette beenden.</summary>
    public void EndChain()
    {
        _chainLastNodeId = null;
    }

    private DuctNetworkModel ActiveNet => IsAbluftAktiv ? AbluftNetz : ZuluftNetz;

    private void PlaceAuslass(double cx, double cy)
    {
        var (xM, yM) = MetersFromCanvas(cx, cy);
        var (rawX, rawY) = RawFromCanvas(cx, cy);

        var room = HitRoom(rawX, rawY);
        var vdot = SuggestVdot(room);
        var count = ActiveNet.Nodes.Count(n =>
            n.Kind == DuctNodeKind.Auslass && n.RoomId != null && n.RoomId == room?.RoomId);

        ActiveNet.Nodes.Add(new DuctNode
        {
            X_m = xM,
            Y_m = yM,
            Z_m = MontagehoeheM,
            Kind = DuctNodeKind.Auslass,
            RoomId = room?.RoomId,
            Vdot_m3h = vdot,
            Label = room != null ? $"{room.Name} A{count + 1}" : "Auslass",
        });

        StatusText = room != null
            ? $"Auslass in „{room.Name}“ gesetzt ({vdot:0} m³/h Vorschlag)."
            : "Auslass ausserhalb eines erkannten Raums gesetzt — V̇ manuell erfassen.";
        RebuildAndAnalyze();
    }

    private void PlaceFestpunkt(double cx, double cy)
    {
        var (xM, yM) = MetersFromCanvas(cx, cy);
        ActiveNet.Nodes.Add(new DuctNode
        {
            X_m = xM,
            Y_m = yM,
            Z_m = MontagehoeheM,
            Kind = DuctNodeKind.Festpunkt,
            Label = "Festpunkt",
        });
        StatusText = "Festpunkt gesetzt (Steigzone/Geräteanschluss).";
        RebuildAndAnalyze();
    }

    private void DrawClick(double cx, double cy)
    {
        var hit = HitNode(cx, cy);

        if (_chainLastNodeId == null)
        {
            if (hit == null)
            {
                StatusText = "Zeichnen beginnt an einem bestehenden Knoten (Festpunkt/Auslass/Punkt).";
                return;
            }
            _chainLastNodeId = hit.Id;
            StatusText = "Kette begonnen — weiterklicken; Rechtsklick beendet.";
            return;
        }

        var (last, _) = FindNode(_chainLastNodeId);
        if (last == null) { EndChain(); return; }

        string targetId;
        if (hit != null && hit.Id != _chainLastNodeId)
        {
            targetId = hit.Id; // an bestehenden Knoten anschliessen
        }
        else
        {
            // Neuer Zwischenpunkt mit Ortho-Snap relativ zum letzten Knoten.
            var (lastCx, lastCy) = CanvasFromMeters(last.X_m, last.Y_m);
            var dx = Math.Abs(cx - lastCx);
            var dy = Math.Abs(cy - lastCy);
            var (sx, sy) = dx >= dy ? (cx, lastCy) : (lastCx, cy);

            var (xM, yM) = MetersFromCanvas(sx, sy);
            var node = new DuctNode
            {
                X_m = xM, Y_m = yM, Z_m = last.Z_m, Kind = DuctNodeKind.Punkt,
            };
            ActiveNet.Nodes.Add(node);
            targetId = node.Id;
        }

        ActiveNet.Edges.Add(new DuctEdge { FromNodeId = _chainLastNodeId, ToNodeId = targetId });
        _chainLastNodeId = targetId;
        RebuildAndAnalyze();
    }

    private void DeleteClick(double cx, double cy)
    {
        var node = HitNode(cx, cy);
        if (node != null)
        {
            var (model, net) = FindNode(node.Id);
            if (model != null && net != null)
            {
                net.Edges.RemoveAll(e => e.FromNodeId == model.Id || e.ToNodeId == model.Id);
                net.Nodes.Remove(model);
                if (_chainLastNodeId == model.Id) EndChain();
                if (SelectedNode?.Id == model.Id) SelectedNode = null;
                RebuildAndAnalyze();
            }
            return;
        }

        var edge = HitEdge(cx, cy);
        if (edge != null)
        {
            ZuluftNetz.Edges.RemoveAll(e => e.Id == edge.Id);
            AbluftNetz.Edges.RemoveAll(e => e.Id == edge.Id);
            RebuildAndAnalyze();
        }
    }

    private void SelectClick(double cx, double cy)
        => SelectedNode = HitNode(cx, cy);

    // ── Hit-Tests / Lookups ──────────────────────────────────────────────────

    private LeitungsnetzNodeVm? HitNode(double cx, double cy)
        => NodeVms
            .Select(n => (Vm: n, Dist: Math.Sqrt(Math.Pow(n.CanvasX - cx, 2) + Math.Pow(n.CanvasY - cy, 2))))
            .Where(t => t.Dist <= NodeHitRadius)
            .OrderBy(t => t.Dist)
            .Select(t => t.Vm)
            .FirstOrDefault();

    private LeitungsnetzEdgeVm? HitEdge(double cx, double cy)
        => EdgeVms.FirstOrDefault(e =>
            DistancePointToSegment(cx, cy, e.X1, e.Y1, e.X2, e.Y2) <= EdgeHitRadius);

    private static double DistancePointToSegment(
        double px, double py, double x1, double y1, double x2, double y2)
    {
        var dx = x2 - x1; var dy = y2 - y1;
        var lenSq = dx * dx + dy * dy;
        if (lenSq < 1e-12) return Math.Sqrt(Math.Pow(px - x1, 2) + Math.Pow(py - y1, 2));
        var t = Math.Clamp(((px - x1) * dx + (py - y1) * dy) / lenSq, 0, 1);
        return Math.Sqrt(Math.Pow(px - (x1 + t * dx), 2) + Math.Pow(py - (y1 + t * dy), 2));
    }

    private (DuctNode? Node, DuctNetworkModel? Net) FindNode(string id)
    {
        var n = ZuluftNetz.Nodes.FirstOrDefault(x => x.Id == id);
        if (n != null) return (n, ZuluftNetz);
        n = AbluftNetz.Nodes.FirstOrDefault(x => x.Id == id);
        return (n, n != null ? AbluftNetz : null);
    }

    private GrundrissRoomVm? HitRoom(double rawX, double rawY)
        => _grundriss?.Rooms.FirstOrDefault(r => PointInPolygon(rawX, rawY, r.RawPolygon));

    private static bool PointInPolygon(double x, double y, IReadOnlyList<(double X, double Y)> poly)
    {
        if (poly.Count < 3) return false;
        bool inside = false;
        for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
        {
            if (poly[i].Y > y != poly[j].Y > y
                && x < (poly[j].X - poly[i].X) * (y - poly[i].Y) / (poly[j].Y - poly[i].Y) + poly[i].X)
                inside = !inside;
        }
        return inside;
    }

    /// <summary>
    /// V̇-Vorschlag für einen neuen Auslass: Rest des Raum-Volumenstroms
    /// (ZUL: Zuluft-, ABL: Abluft-Anteil) abzüglich bereits gesetzter Auslässe.
    /// </summary>
    private double SuggestVdot(GrundrissRoomVm? room)
    {
        if (room == null || _rooms == null) return 0;
        var row = _rooms.Rooms.FirstOrDefault(r => r.RoomId == room.RoomId);
        if (row == null) return 0;

        var roomVdot = IsAbluftAktiv ? row.ExtractAirflowToSystem_m3h : row.SupplyAirflow_m3h;
        if (roomVdot <= 0) roomVdot = row.Qv_m3h;

        var placed = ActiveNet.Nodes
            .Where(n => n.Kind == DuctNodeKind.Auslass && n.RoomId == room.RoomId)
            .Sum(n => n.Vdot_m3h);

        return Math.Max(0, Math.Round(roomVdot - placed));
    }

    // ── Rebuild + Analyse ────────────────────────────────────────────────────

    private void RebuildAndAnalyze()
    {
        // Erst rechnen (bestimmt den massgebenden Strang), dann rendern (Highlight).
        RunAnalyze();
        RebuildVisuals();
    }

    /// <summary>Baut die Render-Collections aus beiden Netzen neu (Netze sind klein).</summary>
    public void RebuildVisuals()
    {
        var selectedId = SelectedNode?.Id;
        NodeVms.Clear();
        EdgeVms.Clear();

        foreach (var (net, isZul) in new[] { (ZuluftNetz, true), (AbluftNetz, false) })
        {
            var byId = net.Nodes.ToDictionary(n => n.Id);
            foreach (var e in net.Edges)
            {
                if (!byId.TryGetValue(e.FromNodeId, out var a)
                    || !byId.TryGetValue(e.ToNodeId, out var b)) continue;
                var (x1, y1) = CanvasFromMeters(a.X_m, a.Y_m);
                var (x2, y2) = CanvasFromMeters(b.X_m, b.Y_m);
                EdgeVms.Add(new LeitungsnetzEdgeVm
                {
                    Id = e.Id, IsZuluft = isZul, X1 = x1, Y1 = y1, X2 = x2, Y2 = y2,
                    IsCritical = _criticalEdgeIds.Contains(e.Id),
                });
            }

            foreach (var n in net.Nodes)
            {
                var (cx, cy) = CanvasFromMeters(n.X_m, n.Y_m);
                NodeVms.Add(new LeitungsnetzNodeVm
                {
                    Id = n.Id,
                    Kind = n.Kind,
                    IsZuluft = isZul,
                    CanvasX = cx,
                    CanvasY = cy,
                    VdotText = n.Kind == DuctNodeKind.Auslass ? $"{n.Vdot_m3h:0}" : "",
                });
            }
        }

        if (selectedId != null)
            SelectedNode = NodeVms.FirstOrDefault(n => n.Id == selectedId);
    }

    /// <summary>
    /// Analysiert und berechnet beide Netze (Teilstrecken mit Dimension/v/Δp,
    /// Stränge mit massgebendem Strang + Abgleich, Issues) und füllt die Anzeigen.
    /// </summary>
    public void RunAnalyze()
    {
        Teilstrecken.Clear();
        StrangRows.Clear();
        IssueTexts.Clear();
        LabelVms.Clear();
        DurchbruchVms.Clear();
        DurchbruchTexts.Clear();
        _criticalEdgeIds.Clear();
        _durchbrueche = new List<Durchbruch>();
        TransferRowsZuluft = Array.Empty<DuctTransferRow>();
        TransferRowsAbluft = Array.Empty<DuctTransferRow>();
        _lastCalcZul = null;      // ein geleertes Netz darf kein altes Ergebnis ins Aufmass tragen
        _lastCalcAbl = null;

        // Luftzustand und Betriebsstunden der Anlage; ζ-Richtwerte sind eigene Vorgaben.
        var options = CalcOptionsProvider?.Invoke() ?? new DuctCalcOptions();
        AnnahmenText = BuildAnnahmenText(options);

        double totalZul = 0, totalAbl = 0, maxDpZul = 0, maxDpAbl = 0;

        // Raumgrenzen (Meter) für die Durchbruchsplanung.
        var u = MetersPerUnit;
        var roomPolygonsM = _grundriss?.Rooms
            .Where(r => r.RawPolygon.Count >= 3)
            .Select(r => (IReadOnlyList<(double X, double Y)>)r.RawPolygon
                .Select(p => (p.X * u, p.Y * u)).ToList())
            .ToList() ?? new List<IReadOnlyList<(double X, double Y)>>();

        foreach (var (net, code) in new[] { (ZuluftNetz, "ZUL"), (AbluftNetz, "ABL") })
        {
            if (net.Nodes.Count == 0) continue;
            var route = DuctRouteGraph.Analyze(net);

            foreach (var issue in route.Issues)
                IssueTexts.Add($"{code}: {issue.Message}");

            // Phase-3-Physik: ζ-Richtwerte als Vorgabe, Luftzustand der Anlage.
            var calc = DuctNetworkCalculator.Calculate(net, route, options);
            var tsById = calc.Teilstrecken.ToDictionary(c => c.Teilstrecke.Id);

            var transferRows = DuctNetworkTransfer.BuildRows(net, calc, options);
            if (code == "ZUL") TransferRowsZuluft = transferRows;
            else TransferRowsAbluft = transferRows;

            var massgebendeTs = new HashSet<string>();
            foreach (var strang in calc.Straenge)
            {
                var label = string.IsNullOrWhiteSpace(strang.AuslassLabel)
                    ? "Auslass" : strang.AuslassLabel;
                StrangRows.Add(strang.IsMassgebend
                    ? new StrangRowVm($"● {code} {label}: {strang.DpPa:0} Pa — massgebender Strang", true)
                    : new StrangRowVm($"{code} {label}: {strang.DpPa:0} Pa · Abgleich +{strang.AbgleichDpPa:0} Pa", false));

                if (!strang.IsMassgebend) continue;
                foreach (var tsId in strang.TeilstreckenIds)
                {
                    massgebendeTs.Add(tsId);
                    if (tsById.TryGetValue(tsId, out var c))
                        foreach (var edgeId in c.Teilstrecke.EdgeIds)
                            _criticalEdgeIds.Add(edgeId);
                }
            }

            var edgeDiameters = new Dictionary<string, double>();
            var nodesById = net.Nodes.ToDictionary(n => n.Id);

            foreach (var c in calc.Teilstrecken)
            {
                var dim = c.DiameterM > 0
                    ? $"Ø{c.DiameterM * 1000:0}" + (c.IsFixedDimension ? " (fest)" : "")
                    : c.IsFixedDimension ? EckigText(c, net) : "—";
                Teilstrecken.Add(new TeilstreckeRowVm(
                    Id: $"{code} {c.Teilstrecke.Id}",
                    DimensionText: dim,
                    LengthM: c.Teilstrecke.LengthM,
                    Vdot_m3h: c.Teilstrecke.Vdot_m3h,
                    VelocityMps: c.VelocityMps,
                    DpTotalPa: c.DpTotalPa,
                    IsMassgebend: massgebendeTs.Contains(c.Teilstrecke.Id),
                    VelocityExceeded: c.VelocityExceeded));

                // Gleichwertiger Rund-Ø (eckig → flächengleich) für die Durchbrüche. Ohne Dimension
                // bleibt die Kante aussen vor: Die Durchbruchgrösse ist dann offen.
                var effDia = c.DiameterM > 0
                    ? c.DiameterM
                    : c.AreaM2 > 0 ? Math.Sqrt(4 * c.AreaM2 / Math.PI) : 0.0;
                if (effDia > 0)
                    foreach (var edgeId in c.Teilstrecke.EdgeIds)
                        edgeDiameters[edgeId] = effDia;

                // Auto-Beschriftung am Längen-Mittelpunkt der Teilstrecke.
                var mid = PathMidpoint(c.Teilstrecke.NodeIds, nodesById);
                if (mid != null)
                {
                    var (lx, ly) = CanvasFromMeters(mid.Value.X, mid.Value.Y);
                    LabelVms.Add(new LeitungsnetzLabelVm(
                        lx, ly, $"{dim} · {c.Teilstrecke.Vdot_m3h:0}", code == "ZUL"));
                }
            }

            // Durchbruchsplanung light: Leitungen × Raumgrenzen.
            if (roomPolygonsM.Count > 0)
            {
                var funde = DurchbruchFinder.Find(net, code, roomPolygonsM, edgeDiameters);
                _durchbrueche.AddRange(funde);
                foreach (var db in funde)
                {
                    var (dx, dy) = CanvasFromMeters(db.X_m, db.Y_m);
                    var tip = db.OpeningDiameterM > 0
                        ? $"{db.Medium}: Kanal Ø{db.DuctDiameterM * 1000:0} → "
                          + $"Durchbruch Ø{db.OpeningDiameterM * 1000:0} (H {db.Z_m:0.0#} m)"
                        : $"{db.Medium}: Leitung ohne Dimension → Durchbruchgrösse offen (H {db.Z_m:0.0#} m)";
                    DurchbruchVms.Add(new DurchbruchMarkerVm(dx, dy, tip));
                    DurchbruchTexts.Add(tip);
                }
            }

            if (code == "ZUL") { totalZul = route.TotalVdot_m3h; maxDpZul = calc.MaxDpPa; _lastCalcZul = calc; }
            else { totalAbl = route.TotalVdot_m3h; maxDpAbl = calc.MaxDpPa; _lastCalcAbl = calc; }
        }

        var laenge = Teilstrecken.Sum(t => t.LengthM);
        SummaryText = $"ZUL {totalZul:0} m³/h / {maxDpZul:0} Pa · "
            + $"ABL {totalAbl:0} m³/h / {maxDpAbl:0} Pa · "
            + $"{Teilstrecken.Count} Teilstrecken · {laenge:0.0} m Leitung";
        OnPropertyChanged(nameof(HasIssues));
        OnPropertyChanged(nameof(HasStraenge));
        OnPropertyChanged(nameof(HasDurchbrueche));

        // Der Druckverlust-Tab erfährt nur, ob seine übernommenen Zeilen noch passen.
        _maxDpZul = maxDpZul;
        _maxDpAbl = maxDpAbl;
        ErgebnisUebernehmenCommand.NotifyCanExecuteChanged();
        _druckverlust?.RefreshLeitungsnetzHinweis();
    }

    /// <summary>Breite × Höhe einer fest eckig dimensionierten Teilstrecke.</summary>
    private static string EckigText(TeilstreckeCalc c, DuctNetworkModel net)
    {
        var kante = c.Teilstrecke.EdgeIds.Count > 0
            ? net.Edges.FirstOrDefault(e => e.Id == c.Teilstrecke.EdgeIds[0])
            : null;
        return kante is { WidthM: > 0, HeightM: > 0 }
            ? $"{kante.WidthM * 1000:0}×{kante.HeightM * 1000:0} (fest)"
            : "eckig (fest)";
    }

    private static string BuildAnnahmenText(DuctCalcOptions o)
    {
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        string Z(double w) => w.ToString("0.##", inv);
        return $"Gerechnet mit ζ Bogen 90° = {Z(o.ZetaBogen90)}, ζ T-Stück Abzweig = {Z(o.ZetaTAbzweig)}, "
             + $"Durchgang = {Z(o.ZetaTDurchgang)}, {Z(o.AuslassDpPa)} Pa je Auslass und höchstens "
             + $"{Z(o.MaxRPaPerM)} Pa/m für den Dimensionsvorschlag. Die Werte stehen unter "
             + "«Daten → Eigene Vorgaben».";
    }

    /// <summary>Punkt auf halber Pfadlänge (für die Auto-Beschriftung).</summary>
    private static (double X, double Y)? PathMidpoint(
        IReadOnlyList<string> nodeIds, Dictionary<string, DuctNode> nodesById)
    {
        var pts = nodeIds.Where(nodesById.ContainsKey).Select(id => nodesById[id]).ToList();
        if (pts.Count < 2) return null;

        double total = 0;
        for (int i = 1; i < pts.Count; i++)
            total += Dist2D(pts[i - 1], pts[i]);
        if (total < 1e-9) return (pts[0].X_m, pts[0].Y_m);

        var half = total / 2;
        double walked = 0;
        for (int i = 1; i < pts.Count; i++)
        {
            var seg = Dist2D(pts[i - 1], pts[i]);
            if (walked + seg >= half && seg > 1e-9)
            {
                var t = (half - walked) / seg;
                return (pts[i - 1].X_m + t * (pts[i].X_m - pts[i - 1].X_m),
                        pts[i - 1].Y_m + t * (pts[i].Y_m - pts[i - 1].Y_m));
            }
            walked += seg;
        }
        return (pts[^1].X_m, pts[^1].Y_m);
    }

    private static double Dist2D(DuctNode a, DuctNode b)
        => Math.Sqrt(Math.Pow(b.X_m - a.X_m, 2) + Math.Pow(b.Y_m - a.Y_m, 2));

    // ── Schacht-Erkennung → Festpunkt-Vorschlag ──────────────────────────────

    /// <summary>
    /// Schlägt Festpunkte aus dem Grundriss vor: Räume, deren Name nach
    /// Schacht/Steigzone klingt, bekommen im aktiven Netz einen Festpunkt am
    /// Raum-Schwerpunkt (falls dort noch keiner liegt).
    /// </summary>
    [RelayCommand]
    private void SchachtFestpunkteVorschlagen()
    {
        if (_grundriss == null || _grundriss.Rooms.Count == 0)
        {
            StatusText = "Keine Grundriss-Räume vorhanden — zuerst Räume im Grundriss-Tab erkennen.";
            return;
        }

        var u = MetersPerUnit;
        int neu = 0;
        foreach (var room in _grundriss.Rooms.Where(r => IsSchachtName(r.Name)))
        {
            var xM = room.RawCentroid.X * u;
            var yM = room.RawCentroid.Y * u;

            var schonDa = ActiveNet.Nodes.Any(n =>
                n.Kind == DuctNodeKind.Festpunkt
                && Math.Sqrt(Math.Pow(n.X_m - xM, 2) + Math.Pow(n.Y_m - yM, 2)) < 1.0);
            if (schonDa) continue;

            ActiveNet.Nodes.Add(new DuctNode
            {
                X_m = xM,
                Y_m = yM,
                Z_m = MontagehoeheM,
                Kind = DuctNodeKind.Festpunkt,
                Label = room.Name,
            });
            neu++;
        }

        StatusText = neu > 0
            ? $"{neu} Festpunkt(e) aus Schacht-Räumen vorgeschlagen ({(IsAbluftAktiv ? "ABL" : "ZUL")})."
            : "Keine neuen Schacht-Räume gefunden (Namen mit „Schacht“/„Steigzone“).";
        if (neu > 0) RebuildAndAnalyze();
    }

    /// <summary>Raumname klingt nach Schacht/Steigzone.</summary>
    internal static bool IsSchachtName(string? name)
        => !string.IsNullOrWhiteSpace(name)
           && System.Text.RegularExpressions.Regex.IsMatch(
               name, "schacht|steigzone|steigstrang|steigleitung",
               System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    public bool HasIssues => IssueTexts.Count > 0;

    // ── 3D-Szene (Phase 5: WebView2 + three.js über demselben Graph) ─────────

    /// <summary>
    /// Baut die 3D-Szene als JSON (Meter, Z-up): Grundriss-Linien auf z = 0,
    /// Leitungen als Rohre mit Dimension aus der Berechnung (massgebender Strang
    /// voll deckend), Auslässe/Festpunkte als Symbole. Konsumiert von
    /// <c>leitungsnetz-3d.html</c> via <c>window.setScene(json)</c>.
    /// </summary>
    public string BuildSceneJson()
    {
        // Grundriss auf z=0 (Canvas → Meter über dieselbe Transformation wie das Modell).
        var planLines = new List<object>();
        if (_grundriss?.HasFloorPlan == true)
        {
            foreach (var l in _grundriss.Lines)
            {
                var (x1, y1) = MetersFromCanvas(l.X1, l.Y1);
                var (x2, y2) = MetersFromCanvas(l.X2, l.Y2);
                planLines.Add(new { x1, y1, x2, y2 });
            }
        }

        var ducts = new List<object>();
        foreach (var (net, calc, isZul) in new[]
                 { (ZuluftNetz, _lastCalcZul, true), (AbluftNetz, _lastCalcAbl, false) })
        {
            if (calc == null) continue;
            var nodesById = net.Nodes.ToDictionary(n => n.Id);
            var massgebend = calc.Straenge
                .Where(s => s.IsMassgebend)
                .SelectMany(s => s.TeilstreckenIds)
                .ToHashSet();

            foreach (var c in calc.Teilstrecken)
            {
                var pts = c.Teilstrecke.NodeIds
                    .Where(nodesById.ContainsKey)
                    .Select(id => nodesById[id])
                    .Select(n => new[] { n.X_m, n.Y_m, n.Z_m })
                    .ToList();
                if (pts.Count < 2) continue;

                // Eckige Kanäle: gleichwertiger Rund-Ø für die Darstellung.
                var d = c.DiameterM > 0
                    ? c.DiameterM
                    : c.AreaM2 > 0 ? Math.Sqrt(4 * c.AreaM2 / Math.PI) : 0.2;

                ducts.Add(new { pts, d, zul = isZul, crit = massgebend.Contains(c.Teilstrecke.Id) });
            }
        }

        var nodes = new List<object>();
        foreach (var (net, isZul) in new[] { (ZuluftNetz, true), (AbluftNetz, false) })
        {
            foreach (var n in net.Nodes.Where(n => n.Kind != DuctNodeKind.Punkt))
                nodes.Add(new
                {
                    x = n.X_m, y = n.Y_m, z = n.Z_m,
                    kind = n.Kind.ToString(), zul = isZul,
                });
        }

        return System.Text.Json.JsonSerializer.Serialize(new { planLines, ducts, nodes });
    }

    // ── Aufmass + DXF-Export (Phase 6) ───────────────────────────────────────

    /// <summary>
    /// Kanal-Aufmass aus der letzten Berechnung: Leitungslängen je Dimension und Medium
    /// (rund mit Ø, eckig mit Breite × Höhe), Bogen-Anzahl, Auslass-Stückzahlen.
    /// </summary>
    public (IReadOnlyList<AufmassRohr> Rohre, int AuslaesseZuluft, int AuslaesseAbluft) BuildAufmass()
    {
        var rohre = new List<AufmassRohr>();
        foreach (var (calc, netz, code) in new[]
                 {
                     (_lastCalcZul, ZuluftNetz, "ZUL"),
                     (_lastCalcAbl, AbluftNetz, "ABL"),
                 })
        {
            if (calc == null) continue;
            var kanten = netz.Edges.ToDictionary(e => e.Id);

            // Je Teilstrecke die Dimension, wie sie gerechnet wurde: rund (Vorschlag oder fest),
            // eckig (fest) – oder keine, wenn der Strecke der Volumenstrom fehlt.
            var strecken = calc.Teilstrecken
                .Where(t => t.Teilstrecke.LengthM > 0.001)
                .Select(t =>
                {
                    double d = 0, b = 0, h = 0;
                    if (t.DiameterM > 0)
                    {
                        d = Math.Round(t.DiameterM * 1000) / 1000.0;
                    }
                    else if (t.Teilstrecke.EdgeIds.Count > 0
                             && kanten.TryGetValue(t.Teilstrecke.EdgeIds[0], out var kante)
                             && kante is { WidthM: > 0, HeightM: > 0 })
                    {
                        b = Math.Round(kante.WidthM!.Value * 1000) / 1000.0;
                        h = Math.Round(kante.HeightM!.Value * 1000) / 1000.0;
                    }
                    return (Calc: t, D: d, B: b, H: h);
                });

            foreach (var g in strecken
                         .GroupBy(s => (s.D, s.B, s.H))
                         .OrderBy(g => g.Key.D <= 0 && g.Key.B <= 0)      // ohne Dimension zuletzt
                         .ThenBy(g => g.Key.D <= 0)                        // rund vor eckig
                         .ThenBy(g => g.Key.D).ThenBy(g => g.Key.B).ThenBy(g => g.Key.H))
            {
                rohre.Add(new AufmassRohr(
                    Medium: code,
                    DiameterM: g.Key.D,
                    LengthM: g.Sum(s => s.Calc.Teilstrecke.LengthM),
                    BogenCount: g.Sum(s => s.Calc.BogenCount),
                    WidthM: g.Key.B,
                    HeightM: g.Key.H));
            }
        }

        return (rohre,
            ZuluftNetz.Nodes.Count(n => n.Kind == DuctNodeKind.Auslass),
            AbluftNetz.Nodes.Count(n => n.Kind == DuctNodeKind.Auslass));
    }

    /// <summary>
    /// Ergänzung zum Aufmass aus der letzten Berechnung: T-Stücke und die Länge der Leitungen,
    /// die in keiner gerechneten Teilstrecke vorkommen. Je Medium höchstens ein Eintrag.
    /// </summary>
    public IReadOnlyList<AufmassZusatz> BuildAufmassZusatz()
    {
        var zusatz = new List<AufmassZusatz>();
        foreach (var (calc, netz, code) in new[]
                 {
                     (_lastCalcZul, ZuluftNetz, "ZUL"),
                     (_lastCalcAbl, AbluftNetz, "ABL"),
                 })
        {
            // An einem Abzweig beginnen mindestens zwei Strecken: n abgehende Strecken sind n − 1 T-Stücke.
            var tStuecke = calc?.Teilstrecken
                .Where(t => t.TStueck != TStueckArt.Keines)
                .GroupBy(t => t.Teilstrecke.FromNodeId)
                .Sum(g => Math.Max(1, g.Count() - 1)) ?? 0;

            // Gezeichnete Leitungen ausserhalb der Berechnung (Netzteil ohne Festpunkt, Ring):
            // Ihre Länge gehört trotzdem ins Aufmass.
            var gerechnet = calc?.Teilstrecken
                .SelectMany(t => t.Teilstrecke.EdgeIds)
                .ToHashSet() ?? new HashSet<string>();
            var knoten = new Dictionary<string, DuctNode>();
            foreach (var n in netz.Nodes) knoten[n.Id] = n;

            var offen = 0.0;
            foreach (var kante in netz.Edges)
            {
                if (gerechnet.Contains(kante.Id)) continue;
                if (!knoten.TryGetValue(kante.FromNodeId, out var a)
                    || !knoten.TryGetValue(kante.ToNodeId, out var b)) continue;
                var dx = a.X_m - b.X_m;
                var dy = a.Y_m - b.Y_m;
                var dz = a.Z_m - b.Z_m;
                offen += Math.Sqrt(dx * dx + dy * dy + dz * dz);
            }

            if (tStuecke > 0 || offen > 0.001)
                zusatz.Add(new AufmassZusatz(code, tStuecke, offen));
        }

        return zusatz;
    }

    /// <summary>Exportiert die 1-Strich-Skizze als DXF (Layer je Medium, mm, 3D).</summary>
    [RelayCommand]
    private void ExportDxf()
    {
        if (ZuluftNetz.Nodes.Count == 0 && AbluftNetz.Nodes.Count == 0)
        {
            StatusText = "DXF-Export: kein Leitungsnetz vorhanden.";
            return;
        }

        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Leitungsnetz als DXF exportieren",
            Filter = "DXF-Dateien (*.dxf)|*.dxf|Alle Dateien (*.*)|*.*",
            FileName = "leitungsnetz.dxf",
            DefaultExt = ".dxf",
        };
        Services.StartOrdner.FuerExport(dlg);
        if (dlg.ShowDialog() != true) return;

        try
        {
            var dxf = Services.Leitungsnetz.LeitungsnetzDxfExporter.Build(
                ZuluftNetz, AbluftNetz, _durchbrueche);
            using var fs = System.IO.File.Create(dlg.FileName);
            dxf.Save(fs);
            StatusText = $"DXF exportiert: {dlg.FileName}";
        }
        catch (Exception ex)
        {
            StatusText = $"DXF-Export fehlgeschlagen: {ex.Message}";
            Serilog.Log.Warning(ex, "Leitungsnetz-DXF-Export fehlgeschlagen: {File}", dlg.FileName);
        }
    }

    // ── Raum-Löschung: zugehörige Auslässe entfernen ─────────────────────────

    private void OnRoomsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.OldItems == null) return;
        var removedIds = e.OldItems.OfType<RoomRowViewModel>().Select(r => r.RoomId).ToHashSet();
        if (removedIds.Count == 0) return;

        bool changed = false;
        foreach (var net in new[] { ZuluftNetz, AbluftNetz })
        {
            var orphans = net.Nodes
                .Where(n => n.RoomId != null && removedIds.Contains(n.RoomId))
                .ToList();
            foreach (var n in orphans)
            {
                net.Edges.RemoveAll(ed => ed.FromNodeId == n.Id || ed.ToNodeId == n.Id);
                net.Nodes.Remove(n);
                changed = true;
            }
        }
        if (changed) RebuildAndAnalyze();
    }

    // ── Persistenz ───────────────────────────────────────────────────────────

    public LeitungsnetzDto ToDto() => new()
    {
        Zuluft = NetToDto(ZuluftNetz),
        Abluft = NetToDto(AbluftNetz),
        MontagehoeheM = MontagehoeheM,
    };

    public void ApplyDto(LeitungsnetzDto? dto)
    {
        // Die Höhe, auf der zuletzt gezeichnet wurde: Wer nach dem Öffnen weiterzeichnet, bleibt auf
        // derselben Ebene und erzeugt keine ungewollten senkrechten Stücke.
        MontagehoeheM = dto?.MontagehoeheM is double h && double.IsFinite(h) ? h : StartMontagehoeheM;
        ZuluftNetz.Nodes.Clear(); ZuluftNetz.Edges.Clear();
        AbluftNetz.Nodes.Clear(); AbluftNetz.Edges.Clear();
        if (dto != null)
        {
            NetFromDto(dto.Zuluft, ZuluftNetz);
            NetFromDto(dto.Abluft, AbluftNetz);
        }
        EndChain();
        SelectedNode = null;
        RebuildAndAnalyze();
    }

    private static DuctNetDto NetToDto(DuctNetworkModel net) => new()
    {
        Nodes = net.Nodes.Select(n => new DuctNodeDto
        {
            Id = n.Id, X_m = n.X_m, Y_m = n.Y_m, Z_m = n.Z_m,
            Kind = n.Kind.ToString(), RoomId = n.RoomId,
            Vdot_m3h = n.Vdot_m3h, Label = n.Label,
        }).ToList(),
        Edges = net.Edges.Select(e => new DuctEdgeDto
        {
            Id = e.Id, FromNodeId = e.FromNodeId, ToNodeId = e.ToNodeId,
            DiameterM = e.DiameterM, WidthM = e.WidthM, HeightM = e.HeightM,
        }).ToList(),
    };

    private static void NetFromDto(DuctNetDto? dto, DuctNetworkModel net)
    {
        if (dto == null) return;
        foreach (var n in dto.Nodes)
        {
            Enum.TryParse<DuctNodeKind>(n.Kind, out var kind);
            net.Nodes.Add(new DuctNode
            {
                Id = string.IsNullOrEmpty(n.Id) ? Guid.NewGuid().ToString("N") : n.Id,
                X_m = n.X_m, Y_m = n.Y_m, Z_m = n.Z_m,
                Kind = kind, RoomId = n.RoomId,
                Vdot_m3h = n.Vdot_m3h, Label = n.Label,
            });
        }
        foreach (var e in dto.Edges)
        {
            net.Edges.Add(new DuctEdge
            {
                Id = string.IsNullOrEmpty(e.Id) ? Guid.NewGuid().ToString("N") : e.Id,
                FromNodeId = e.FromNodeId, ToNodeId = e.ToNodeId,
                DiameterM = e.DiameterM, WidthM = e.WidthM, HeightM = e.HeightM,
            });
        }
    }
}
