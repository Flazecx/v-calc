using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lueftungstool.Core.FloorPlan;
using Lueftungstool.Wpf.Dialogs;
using Lueftungstool.Wpf.Persistence;
using Lueftungstool.Wpf.Services;
using Lueftungstool.Wpf.Utilities;
using Lueftungstool.Wpf.Services.Schema;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;

namespace Lueftungstool.Wpf.ViewModels.FloorPlan;

public enum GrundrissEditMode { None, DrawRoom }

public partial class GrundrissViewModel : ObservableObject
{
    private readonly RoomsViewModel _roomsVm;
    private ImportedFloorPlan? _floorPlanData;
    private bool _syncingSelection;

    // Beim Import gewählte Skalierung – für Flächenberechnung gemerkt und im Projekt persistiert.
    private double _unitScaleToMm = 1.0;

    /// <summary>Beim Import gewählte Einheiten-Skalierung (für Persistenz).</summary>
    public double UnitScaleToMm => _unitScaleToMm;

    // ── Rendering Data ───────────────────────────────────────────────────────

    public ObservableCollection<FloorPlanLine> Lines { get; } = new();
    public ObservableCollection<GrundrissRoomVm> Rooms { get; } = new();

    /// <summary>Ziehbare Eckpunkt-Griffe des ausgewählten Raums (nur bei <see cref="IsEditingVertices"/>).</summary>
    public ObservableCollection<VertexHandleVm> VertexHandles { get; } = new();

    // ── State ────────────────────────────────────────────────────────────────

    [ObservableProperty] private GrundrissRoomVm? selectedRoom;
    [ObservableProperty] private GrundrissRoomVm? hoveredRoom;
    [ObservableProperty] private double zoomLevel = 1.0;
    [ObservableProperty] private bool showLabels = true;
    [ObservableProperty] private bool hasFloorPlan;
    [ObservableProperty] private GrundrissEditMode editMode;
    [ObservableProperty] private bool isDrawing;

    /// <summary>True, wenn die Eckpunkte des ausgewählten Raums bearbeitet werden (Griffe sichtbar).</summary>
    [ObservableProperty] private bool isEditingVertices;

    /// <summary>True, während eine Trennlinie für den Raum-Split gesetzt wird (zwei Klicks).</summary>
    [ObservableProperty] private bool isSplitting;

    /// <summary>True, während ein Partner-Raum für das Verschmelzen angeklickt wird.</summary>
    [ObservableProperty] private bool isMerging;

    private (double X, double Y)? _splitFirstPoint;

    /// <summary>True während die KI-Raumbuch-Erstellung läuft (steuert das Busy-Overlay).</summary>
    [ObservableProperty] private bool isAiBusy;

    /// <summary>Ob die KI-Raumerkennung verfügbar ist (siehe <see cref="AiFeatures"/>).</summary>
    public bool IsAiRaumbuchEnabled => AiFeatures.IsEnabled;

    public PointCollection DrawingPoints { get; } = new();

    partial void OnEditModeChanged(GrundrissEditMode value)
    {
        IsDrawing = value == GrundrissEditMode.DrawRoom;
        if (!IsDrawing) SnapIndicatorVisible = false;
    }

    // Canvas dimensions for coordinate transform
    [ObservableProperty] private double canvasWidth = 800;
    [ObservableProperty] private double canvasHeight = 600;

    // Floor plan transform parameters
    private double _scale = 1.0;
    private double _minX, _minY;
    private double _canvasH;

    /// <summary>
    /// Canvas-Transformation für Übernutzer (Leitungsnetz-Tab):
    /// canvas = ((roh − MinX) · Scale, CanvasH − (roh − MinY) · Scale).
    /// </summary>
    public (double Scale, double MinX, double MinY, double CanvasH) CanvasTransform
        => (_scale, _minX, _minY, _canvasH);

    // ── Room-to-Raumbuch Link ────────────────────────────────────────────────

    private readonly Dictionary<string, GrundrissRoomVm> _roomIdToVm = new();

    // RoomIds des letzten Raumbuch-Imports – für „letzten Import rückgängig".
    private List<string> _lastCreatedRoomIds = new();

    // Generische/leere Raumnamen ("", "Raum", "Raum 3", "5") für die Auto-Nummerierung.
    private static readonly System.Text.RegularExpressions.Regex GenericRoomNameRx =
        new(@"^\s*(raum\s*)?\d*\s*$",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase
            | System.Text.RegularExpressions.RegexOptions.Compiled);

    private static bool IsGenericRoomName(string? name) =>
        string.IsNullOrWhiteSpace(name) || GenericRoomNameRx.IsMatch(name);

    partial void OnSelectedRoomChanged(GrundrissRoomVm? value)
    {
        foreach (var r in Rooms)
            r.IsSelected = ReferenceEquals(r, value);

        if (value == null) IsEditingVertices = false;
        OnPropertyChanged(nameof(CanEditVertices));
        RebuildVertexHandles();

        if (_syncingSelection || value == null) return;
        _syncingSelection = true;
        try
        {
            var match = _roomsVm.Rooms.FirstOrDefault(r => r.RoomId == value.RoomId);
            if (match != null)
                _roomsVm.SelectedRoom = match;
        }
        finally { _syncingSelection = false; }
    }

    public GrundrissViewModel(RoomsViewModel roomsVm)
    {
        _roomsVm = roomsVm;
        _roomsVm.PropertyChanged += RoomsVm_PropertyChanged;
    }

    private void RoomsVm_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(RoomsViewModel.SelectedRoom)) return;
        if (_syncingSelection) return;

        _syncingSelection = true;
        try
        {
            var selected = _roomsVm.SelectedRoom;
            if (selected != null && _roomIdToVm.TryGetValue(selected.RoomId, out var vm))
                SelectedRoom = vm;
        }
        finally { _syncingSelection = false; }
    }

    // ── Commands ─────────────────────────────────────────────────────────────

    /// <summary>Rückfrage vor dem Löschen (Text, Titel). Null = keine Rückfrage (z.B. in Tests);
    /// wird von GrundrissView verdrahtet.</summary>
    public Func<string, string, bool>? Rueckfrage { get; set; }

    private string UmrissAnzahl => Rooms.Count == 1 ? "1 Raumumriss" : $"{Rooms.Count} Raumumrisse";

    [RelayCommand]
    private void ImportDxf()
    {
        if (Rooms.Count > 0 && Rueckfrage is { } frage
            && !frage($"Ein neuer Plan ersetzt den bisherigen. {UmrissAnzahl} gehen dabei verloren; die Räume im Raumbuch bleiben.",
                "Grundriss ersetzen"))
            return;

        var wizardVm = new DxfImportWizardViewModel();

        var owner = WindowHelper.FindMainWindow();
        var dlg = new DxfImportWizardDialog(wizardVm) { Owner = owner };

        if (dlg.ShowDialog() != true) return;

        _floorPlanData = wizardVm.ImportedPlan;
        if (_floorPlanData == null) return;

        // Skalierung für die Flächenberechnung der gezeichneten Räume festhalten.
        _unitScaleToMm = wizardVm.UnitScaleToMm;

        BuildVisualization(_floorPlanData,
            Array.Empty<RoomMappingVm>(), Array.Empty<RoomRowViewModel>());
    }

    [RelayCommand]
    private void RemoveFloorPlan()
    {
        if (Rooms.Count > 0 && Rueckfrage is { } frage
            && !frage($"Den Plan entfernen? {UmrissAnzahl} gehen dabei verloren; die Räume im Raumbuch bleiben.",
                "Grundriss entfernen"))
            return;

        _floorPlanData = null;
        _snapIndex = null;
        SnapIndicatorVisible = false;
        Lines.Clear();
        Rooms.Clear();
        _roomIdToVm.Clear();
        HasFloorPlan = false;
        SelectedRoom = null;
    }

    // ── Raumbuch aus Grundriss ───────────────────────────────────────────────

    /// <summary>
    /// KI-Raumerkennung aus einem <b>Bild</b> des Grundrisses (Vision-Modell) – layer- und
    /// linienunabhängig, für Pläne, bei denen die deterministische Erkennung scheitert. Rendert
    /// den Plan, lässt die KI Räume samt Polygon erkennen und rechnet diese in Plankoordinaten/
    /// Flächen zurück. Geometrie ist näherungsweise und im Review/Editing korrigierbar.
    /// </summary>
    [RelayCommand]
    private async Task GenerateVisionRaumbuchAsync()
    {
        if (IsAiBusy) return;

        var owner = WindowHelper.FindMainWindow();
        if (_floorPlanData == null || !HasFloorPlan || _floorPlanData.Lines.Count == 0)
        {
            MessageBox.Show(owner,
                "Bitte zuerst einen Grundriss importieren.",
                "KI-Raumerkennung", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        // Plan-Bounding-Box aus den Linien.
        double minX = double.MaxValue, minY = double.MaxValue;
        double maxX = double.MinValue, maxY = double.MinValue;
        foreach (var l in _floorPlanData.Lines)
        {
            minX = Math.Min(minX, Math.Min(l.X1, l.X2));
            maxX = Math.Max(maxX, Math.Max(l.X1, l.X2));
            minY = Math.Min(minY, Math.Min(l.Y1, l.Y2));
            maxY = Math.Max(maxY, Math.Max(l.Y1, l.Y2));
        }

        var transform = new PlanImageTransform(minX, minY, maxX, maxY);
        var png = FloorPlanImageRenderer.RenderToPng(_floorPlanData.Lines, _floorPlanData.Texts, transform);

        var availableNutzungen = _roomsVm.Nutzungsarten
            .Concat(DefaultNutzungsKatalog.CategoryNames)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        AiRaumbuchVisionResult result;
        IsAiBusy = true;
        try
        {
            result = await AiRaumbuchVisionService.GenerateAsync(
                png, transform, _unitScaleToMm, availableNutzungen, CancellationToken.None);
        }
        finally
        {
            IsAiBusy = false;
        }

        if (!result.Success)
        {
            MessageBox.Show(owner,
                result.ErrorMessage ?? "Die KI-Raumerkennung ist fehlgeschlagen.",
                "KI-Raumerkennung", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var liveNutzungen = _roomsVm.Nutzungsarten.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var mappings = new List<RoomMappingVm>();
        foreach (var vr in result.Rooms)
        {
            mappings.Add(new RoomMappingVm(new DetectedRoomVm(vr.Room), vr.Nutzung)
            {
                Persons = vr.Persons ?? 0,
                AiNote = vr.Note,
                Confidence = vr.Confidence,
                IsNewNutzung = !string.IsNullOrWhiteSpace(vr.Nutzung) && !liveNutzungen.Contains(vr.Nutzung!)
            });
        }

        ShowReviewAndApply(mappings, "KI-Raumerkennung aus dem Plan (Vision)", result.Remaining, owner);
    }

    private void ShowReviewAndApply(
        List<RoomMappingVm> mappings, string header, int? remaining, Window? owner)
    {
        var liveNutzungen = _roomsVm.Nutzungsarten.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var comboNutzungen = liveNutzungen
            .Concat(mappings.Select(m => m.SelectedNutzung).Where(n => !string.IsNullOrWhiteSpace(n))!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var reviewVm = new RaumbuchReviewViewModel(
            mappings, comboNutzungen!, header, remaining, _roomsVm.GeschossVorschlaege,
            vdotEstimator: _roomsVm.EstimateDesignVdot);
        var dlg = new RaumbuchReviewDialog(reviewVm) { Owner = owner };
        if (dlg.ShowDialog() != true) return;

        var approved = reviewVm.GetApprovedMappings();
        if (approved.Count == 0) return;

        var geschoss = reviewVm.Geschoss?.Trim() ?? "";
        var height = reviewVm.StoreyHeightM;

        // Duplikat-Schutz: bereits vorhandene Räume (gleicher Name, ähnliche Fläche, gleiches
        // Geschoss) überspringen, damit erneutes Erstellen keine Doppel-Einträge erzeugt.
        var toCreate = new List<RoomMappingVm>();
        int skipped = 0;
        foreach (var m in approved)
        {
            bool exists = _roomsVm.Rooms.Any(r =>
                string.Equals(r.Name?.Trim(), m.FinalName?.Trim(), StringComparison.OrdinalIgnoreCase)
                && Math.Abs(r.Area_m2 - m.AreaM2) < 0.5
                && string.Equals((r.Geschoss ?? string.Empty).Trim(), geschoss, StringComparison.OrdinalIgnoreCase));
            if (exists) { skipped++; continue; }
            toCreate.Add(m);
        }

        if (toCreate.Count == 0)
        {
            MessageBox.Show(owner,
                "Alle Räume sind in diesem Geschoss bereits im Raumbuch vorhanden.",
                "Raumbuch", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        ApplyAutoNumbering(toCreate, geschoss);
        var created = _roomsVm.BatchCreateFromFloorPlan(toCreate, geschoss, height);
        SetLastCreated(created);
        BuildVisualization(_floorPlanData!, toCreate, created);

        if (skipped > 0)
        {
            MessageBox.Show(owner,
                $"{skipped} bereits vorhandene Raum/Räume wurden übersprungen.",
                "Raumbuch", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    // ── Auto-Nummerierung & Batch-Undo ────────────────────────────────────────

    /// <summary>
    /// Vergibt generischen/leeren Raumnamen eine fortlaufende, pro Geschoss eindeutige Nummer
    /// ("Raum 1", "Raum 2", …), damit wiederholte Importe keine Doppelnamen erzeugen.
    /// Echte Namen (z.B. „Büro") bleiben unverändert.
    /// </summary>
    private void ApplyAutoNumbering(IReadOnlyList<RoomMappingVm> mappings, string geschoss)
    {
        var g = geschoss.Trim();
        int seq = 1 + _roomsVm.Rooms.Count(r =>
            string.Equals((r.Geschoss ?? string.Empty).Trim(), g, StringComparison.OrdinalIgnoreCase)
            && IsGenericRoomName(r.Name));

        foreach (var m in mappings)
        {
            if (m.WillCreate && IsGenericRoomName(m.FinalName))
                m.FinalName = $"Raum {seq++}";
        }
    }

    private void SetLastCreated(IEnumerable<RoomRowViewModel> created)
    {
        _lastCreatedRoomIds = created.Select(r => r.RoomId).ToList();
        OnPropertyChanged(nameof(CanUndoLastRaumbuch));
    }

    /// <summary>Ob der letzte Raumbuch-Import rückgängig gemacht werden kann.</summary>
    public bool CanUndoLastRaumbuch => _lastCreatedRoomIds.Count > 0;

    /// <summary>Entfernt alle Räume des letzten Raumbuch-Imports in einem Schritt.</summary>
    [RelayCommand]
    private void UndoLastRaumbuch()
    {
        if (_lastCreatedRoomIds.Count == 0) return;

        foreach (var id in _lastCreatedRoomIds)
        {
            var rb = _roomsVm.Rooms.FirstOrDefault(r => r.RoomId == id);
            if (rb != null) _roomsVm.Rooms.Remove(rb);

            if (_roomIdToVm.TryGetValue(id, out var gvm))
            {
                if (ReferenceEquals(SelectedRoom, gvm)) SelectedRoom = null;
                Rooms.Remove(gvm);
                _roomIdToVm.Remove(id);
            }
        }

        _lastCreatedRoomIds = new();
        OnPropertyChanged(nameof(CanUndoLastRaumbuch));
    }

    [RelayCommand]
    private void ZoomIn() => ZoomLevel = Math.Min(10.0, ZoomLevel * 1.25);

    [RelayCommand]
    private void ZoomOut() => ZoomLevel = Math.Max(0.1, ZoomLevel / 1.25);

    [RelayCommand]
    private void ZoomFit() => ZoomLevel = 1.0;

    // ── Linien-Snap ──────────────────────────────────────────────────────────

    // Fangradius in Bildschirm-Pixeln; wird pro Abfrage durch den Zoom geteilt,
    // damit sich das Einrasten bei jeder Zoomstufe gleich anfühlt.
    private const double SnapTolerancePx = 8.0;

    private LineSnapIndex? _snapIndex;

    /// <summary>Fangpunkt-Markierung (Canvas-Koordinaten), sichtbar solange die Maus einrastet.</summary>
    [ObservableProperty] private bool snapIndicatorVisible;
    [ObservableProperty] private double snapIndicatorX;
    [ObservableProperty] private double snapIndicatorY;

    private void RebuildSnapIndex()
    {
        _snapIndex = Lines.Count > 0
            ? new LineSnapIndex(Lines.Select(l => (l.X1, l.Y1, l.X2, l.Y2)))
            : null;
    }

    /// <summary>Rastet den Canvas-Punkt auf die nächste Planlinie ein (Endpunkt vor Lotpunkt).</summary>
    public Point SnapCanvasPoint(Point canvasPoint)
    {
        if (_snapIndex != null
            && _snapIndex.TrySnap(canvasPoint.X, canvasPoint.Y,
                SnapTolerancePx / Math.Max(ZoomLevel, 0.01), out var snap))
            return new Point(snap.X, snap.Y);
        return canvasPoint;
    }

    /// <summary>
    /// Aktualisiert die Fangpunkt-Markierung während der Mausbewegung. Nur im Zeichen- und
    /// Formbearbeitungs-Modus aktiv, sonst wird die Markierung ausgeblendet.
    /// </summary>
    public void UpdateSnapIndicator(Point canvasPoint)
    {
        if (_snapIndex == null || (!IsDrawing && !IsEditingVertices))
        {
            SnapIndicatorVisible = false;
            return;
        }

        if (_snapIndex.TrySnap(canvasPoint.X, canvasPoint.Y,
                SnapTolerancePx / Math.Max(ZoomLevel, 0.01), out var snap))
        {
            SnapIndicatorX = snap.X;
            SnapIndicatorY = snap.Y;
            SnapIndicatorVisible = true;
        }
        else
        {
            SnapIndicatorVisible = false;
        }
    }

    // ── Drawing Mode ────────────────────────────────────────────────────────

    [RelayCommand]
    private void StartDrawRoom()
    {
        DrawingPoints.Clear();
        OnPropertyChanged(nameof(DrawingPoints));
        EditMode = GrundrissEditMode.DrawRoom;
    }

    [RelayCommand]
    private void CancelDrawRoom()
    {
        DrawingPoints.Clear();
        OnPropertyChanged(nameof(DrawingPoints));
        EditMode = GrundrissEditMode.None;
        SnapIndicatorVisible = false;
    }

    public void AddDrawingPoint(Point canvasPoint)
    {
        if (EditMode != GrundrissEditMode.DrawRoom) return;
        DrawingPoints.Add(SnapCanvasPoint(canvasPoint));
        OnPropertyChanged(nameof(DrawingPoints));
    }

    /// <summary>Die gezeichneten Punkte als Polygon in den Rohkoordinaten des Plans.</summary>
    internal List<(double X, double Y)> DrawnRawPolygon()
    {
        var rawPolygon = new List<(double X, double Y)>();
        foreach (var pt in DrawingPoints)
            rawPolygon.Add(RawFromCanvas(pt));
        return rawPolygon;
    }

    /// <summary>
    /// Fläche eines Polygons aus Rohkoordinaten des Plans in m², gerechnet mit dem Massstab des
    /// Plans (Zeichnungseinheit → mm) und auf 0.01 m² gerundet. Eine Stelle für gezeichnete,
    /// bearbeitete und geteilte Räume – sonst weicht die Fläche eines gezeichneten Raums von der
    /// eines bearbeiteten um das Quadrat des Massstabs ab.
    /// </summary>
    internal double AreaOfRawPolygon_m2(IReadOnlyList<(double X, double Y)> rawPolygon)
        => Math.Round(Math.Abs(PolygonMath.ComputeAreaM2(rawPolygon, _unitScaleToMm)), 2);

    [RelayCommand]
    private void FinishDrawRoom()
    {
        if (EditMode != GrundrissEditMode.DrawRoom || DrawingPoints.Count < 3)
        {
            CancelDrawRoom();
            return;
        }

        var rawPolygon = DrawnRawPolygon();
        double areaM2 = AreaOfRawPolygon_m2(rawPolygon);
        string suggestedName = $"Raum {Rooms.Count + 1}";

        // Leave drawing mode before the modal prompt so the dashed preview clears.
        DrawingPoints.Clear();
        OnPropertyChanged(nameof(DrawingPoints));
        EditMode = GrundrissEditMode.None;

        var dlg = new DrawnRoomDialog(areaM2, _roomsVm.Nutzungsarten, suggestedName)
        {
            Owner = WindowHelper.FindMainWindow()
        };
        if (dlg.ShowDialog() != true) return;

        var name = string.IsNullOrWhiteSpace(dlg.RoomName) ? suggestedName : dlg.RoomName.Trim();
        var nutzung = string.IsNullOrWhiteSpace(dlg.SelectedNutzung) ? null : dlg.SelectedNutzung.Trim();

        var roomRow = _roomsVm.CreateRoomFromDrawing(name, nutzung, areaM2);

        var roomVm = new GrundrissRoomVm(name, areaM2, rawPolygon)
        {
            RoomId = roomRow.RoomId,
            Nutzung = nutzung
        };
        roomVm.UpdateTransformedPoints(_scale, _minX, _minY, _canvasH);
        Rooms.Add(roomVm);
        _roomIdToVm[roomRow.RoomId] = roomVm;
        SelectedRoom = roomVm;
    }

    [RelayCommand]
    private void DeleteSelectedRoom()
    {
        if (SelectedRoom == null) return;

        var roomId = SelectedRoom.RoomId;
        var raumbuchRoom = _roomsVm.Rooms.FirstOrDefault(r => r.RoomId == roomId);
        if (Rueckfrage is { } frage
            && !frage($"«{raumbuchRoom?.Name ?? SelectedRoom.Name}» im Plan und im Raumbuch löschen? Das lässt sich nicht rückgängig machen.",
                "Raum löschen"))
            return;

        // Ein verschmolzener Raum hat mehrere Umrisse
        _roomIdToVm.Remove(roomId);
        SelectedRoom = null;
        foreach (var umriss in Rooms.Where(r => r.RoomId == roomId).ToList())
            Rooms.Remove(umriss);

        if (raumbuchRoom != null)
            _roomsVm.Rooms.Remove(raumbuchRoom);
    }

    // ── Vertex-Editing (Polygon korrigieren) ─────────────────────────────────

    /// <summary>Ob die Formbearbeitung verfügbar ist (ein Raum muss ausgewählt sein).</summary>
    public bool CanEditVertices => SelectedRoom != null;

    partial void OnIsEditingVerticesChanged(bool value)
    {
        RebuildVertexHandles();
        if (!value) SnapIndicatorVisible = false;
    }

    /// <summary>Wandelt einen Canvas-Punkt (vor Zoom-Transform) zurück in Rohkoordinaten.</summary>
    public (double X, double Y) RawFromCanvas(Point canvasPoint)
        => (canvasPoint.X / _scale + _minX, (_canvasH - canvasPoint.Y) / _scale + _minY);

    private void RebuildVertexHandles()
    {
        VertexHandles.Clear();
        if (!IsEditingVertices || SelectedRoom == null) return;

        var pts = SelectedRoom.PolygonPoints;
        for (int i = 0; i < pts.Count; i++)
            VertexHandles.Add(new VertexHandleVm(i, pts[i].X, pts[i].Y));
    }

    /// <summary>Verschiebt den Eckpunkt während des Ziehens (Canvas-Koordinaten, mit Linien-Snap).</summary>
    public void MoveSelectedVertex(int index, Point canvasPoint)
    {
        var room = SelectedRoom;
        if (room == null || index < 0 || index >= room.RawPolygon.Count) return;

        room.RawPolygon[index] = RawFromCanvas(SnapCanvasPoint(canvasPoint));
        ApplyPolygonEdit(room, rebuildHandles: false);

        // Nur den gezogenen Griff nachführen – die Collection bleibt stehen, damit der
        // Maus-Capture während des Ziehens nicht verloren geht.
        if (index < VertexHandles.Count)
        {
            var p = room.PolygonPoints[index];
            VertexHandles[index].X = p.X;
            VertexHandles[index].Y = p.Y;
        }
    }

    /// <summary>Fügt am nächstgelegenen Kanten-Punkt einen Eckpunkt ein (Canvas-Koordinaten).</summary>
    public void InsertVertexInSelected(Point canvasPoint)
    {
        var room = SelectedRoom;
        if (room == null) return;

        var raw = RawFromCanvas(canvasPoint);
        var newPoly = PolygonEditing.InsertVertexOnNearestEdge(room.RawPolygon, raw);
        ReplacePolygon(room, newPoly);
    }

    /// <summary>Entfernt den Eckpunkt; ignoriert, wenn weniger als 3 übrig blieben.</summary>
    public void DeleteSelectedVertex(int index)
    {
        var room = SelectedRoom;
        if (room == null) return;

        var newPoly = PolygonEditing.RemoveVertexAt(room.RawPolygon, index);
        if (newPoly == null) return; // Polygon braucht mindestens 3 Eckpunkte
        ReplacePolygon(room, newPoly);
    }

    private void ReplacePolygon(GrundrissRoomVm room, List<(double X, double Y)> newPoly)
    {
        room.RawPolygon.Clear();
        room.RawPolygon.AddRange(newPoly);
        ApplyPolygonEdit(room, rebuildHandles: true);
    }

    /// <summary>
    /// Übernimmt das geänderte Polygon: Fläche neu berechnen (mit der Import-Skalierung),
    /// den verknüpften Raumbuch-Raum (Fläche + Volumen) mitziehen und die Darstellung aktualisieren.
    /// </summary>
    private void ApplyPolygonEdit(GrundrissRoomVm room, bool rebuildHandles)
    {
        var area = AreaOfRawPolygon_m2(room.RawPolygon);

        var rb = _roomsVm.Rooms.FirstOrDefault(r => r.RoomId == room.RoomId);
        if (rb != null)
        {
            // Volumen proportional zur bisherigen Geschosshöhe halten.
            if (rb.Area_m2 > 0.001 && rb.RoomVolume_m3 > 0)
            {
                var height = rb.RoomVolume_m3 / rb.Area_m2;
                rb.RoomVolume_m3 = Math.Round(area * height, 1);
            }
            rb.Area_m2 = area;
        }

        room.AreaM2 = area;
        room.UpdateTransformedPoints(_scale, _minX, _minY, _canvasH);

        if (rebuildHandles) RebuildVertexHandles();
    }

    // ── Split / Merge ─────────────────────────────────────────────────────────

    [RelayCommand]
    private void StartSplitRoom()
    {
        if (SelectedRoom == null) return;
        IsEditingVertices = false;
        IsMerging = false;
        _splitFirstPoint = null;
        IsSplitting = true;
    }

    [RelayCommand]
    private void StartMergeRooms()
    {
        if (SelectedRoom == null) return;
        IsEditingVertices = false;
        IsSplitting = false;
        _splitFirstPoint = null;
        IsMerging = true;
    }

    [RelayCommand]
    private void CancelSplitMerge()
    {
        IsSplitting = false;
        IsMerging = false;
        _splitFirstPoint = null;
    }

    /// <summary>Nimmt einen Trennlinien-Klick entgegen (zwei Klicks = Trennlinie).</summary>
    public void AddSplitPoint(Point canvasPoint)
    {
        if (!IsSplitting || SelectedRoom == null) return;

        var raw = RawFromCanvas(canvasPoint);
        if (_splitFirstPoint == null)
        {
            _splitFirstPoint = raw;
            return;
        }

        var first = _splitFirstPoint.Value;
        _splitFirstPoint = null;
        IsSplitting = false;
        ApplySplit(SelectedRoom, first, raw);
    }

    /// <summary>Verschmilzt den ausgewählten Raum mit dem angeklickten Partner-Raum.</summary>
    public void MergeWith(GrundrissRoomVm? partner)
    {
        if (!IsMerging || SelectedRoom == null) return;
        IsMerging = false;

        if (partner == null || ReferenceEquals(partner, SelectedRoom)
            || partner.RoomId == SelectedRoom.RoomId)
            return;

        ApplyMerge(SelectedRoom, partner);
    }

    private void ApplySplit(GrundrissRoomVm room, (double X, double Y) p1, (double X, double Y) p2)
    {
        var split = PolygonEditing.SplitByChord(room.RawPolygon, p1, p2);
        if (split == null)
        {
            MessageBox.Show(WindowHelper.FindMainWindow(),
                "Die Trennlinie muss den Raum durchqueren und genau zwei Aussenkanten schneiden.",
                "Raum teilen", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var (polyA, polyB) = split.Value;
        var areaA = AreaOfRawPolygon_m2(polyA);
        var areaB = AreaOfRawPolygon_m2(polyB);

        var rbA = _roomsVm.Rooms.FirstOrDefault(r => r.RoomId == room.RoomId);
        int totalPersons = rbA?.Persons ?? 0;
        var totalArea = areaA + areaB;
        int personsA = totalArea > 0.001 ? (int)Math.Round(totalPersons * areaA / totalArea) : totalPersons;
        int personsB = Math.Max(0, totalPersons - personsA);
        double height = (rbA != null && rbA.Area_m2 > 0.001 && rbA.RoomVolume_m3 > 0)
            ? rbA.RoomVolume_m3 / rbA.Area_m2 : 0;

        // Teil A bleibt der ursprüngliche Raum.
        room.RawPolygon.Clear();
        room.RawPolygon.AddRange(polyA);
        room.AreaM2 = areaA;
        if (rbA != null)
        {
            rbA.Area_m2 = areaA;
            rbA.Persons = personsA;
            if (height > 0) rbA.RoomVolume_m3 = Math.Round(areaA * height, 1);
        }
        room.UpdateTransformedPoints(_scale, _minX, _minY, _canvasH);

        // Teil B wird ein neuer Raum (gleiche Nutzung/Geschoss).
        var nameB = $"{room.Name} (2)";
        var rbB = _roomsVm.CreateRoomFromDrawing(nameB, room.Nutzung, areaB);
        rbB.Persons = personsB;
        rbB.Geschoss = rbA?.Geschoss ?? "";
        if (height > 0) rbB.RoomVolume_m3 = Math.Round(areaB * height, 1);

        var gB = new GrundrissRoomVm(nameB, areaB, polyB)
        {
            RoomId = rbB.RoomId,
            Nutzung = room.Nutzung
        };
        gB.UpdateTransformedPoints(_scale, _minX, _minY, _canvasH);
        Rooms.Add(gB);
        _roomIdToVm[rbB.RoomId] = gB;

        RebuildVertexHandles();
    }

    private void ApplyMerge(GrundrissRoomVm a, GrundrissRoomVm b)
    {
        var rbA = _roomsVm.Rooms.FirstOrDefault(r => r.RoomId == a.RoomId);
        var rbB = _roomsVm.Rooms.FirstOrDefault(r => r.RoomId == b.RoomId);

        if (rbA != null && rbB != null)
        {
            rbA.Area_m2 = Math.Round(rbA.Area_m2 + rbB.Area_m2, 2);
            rbA.RoomVolume_m3 = Math.Round(rbA.RoomVolume_m3 + rbB.RoomVolume_m3, 1);
            rbA.Persons += rbB.Persons;
            _roomsVm.Rooms.Remove(rbB);
        }

        // Beide Grundriss-Polygone gehören jetzt zu Raum A (Teilflächen bleiben sichtbar).
        _roomIdToVm.Remove(b.RoomId);
        b.RoomId = a.RoomId;
        b.Name = a.Name;
        b.Nutzung = a.Nutzung;

        SelectedRoom = a;
        RebuildVertexHandles();
    }

    // ── Visualization ────────────────────────────────────────────────────────

    private void BuildVisualization(
        ImportedFloorPlan plan,
        IReadOnlyList<RoomMappingVm> mappings,
        IReadOnlyList<RoomRowViewModel> createdRooms)
    {
        Lines.Clear();
        Rooms.Clear();
        _roomIdToVm.Clear();

        // Compute bounding box
        _minX = double.MaxValue;
        _minY = double.MaxValue;
        foreach (var line in plan.Lines)
        {
            if (line.X1 < _minX) _minX = line.X1;
            if (line.X2 < _minX) _minX = line.X2;
            if (line.Y1 < _minY) _minY = line.Y1;
            if (line.Y2 < _minY) _minY = line.Y2;
        }
        if (_minX == double.MaxValue) { _minX = 0; _minY = 0; }

        _scale = plan.OriginalWidthMm > 0 ? CanvasWidth / plan.OriginalWidthMm : 1.0;
        _canvasH = plan.OriginalHeightMm * _scale;
        CanvasHeight = _canvasH > 0 ? _canvasH : 600;

        // Lines
        foreach (var line in plan.Lines)
        {
            Lines.Add(new FloorPlanLine(
                (line.X1 - _minX) * _scale,
                _canvasH - (line.Y1 - _minY) * _scale,
                (line.X2 - _minX) * _scale,
                _canvasH - (line.Y2 - _minY) * _scale,
                line.Layer));
        }


        // Rooms
        for (int i = 0; i < mappings.Count && i < createdRooms.Count; i++)
        {
            var mapping = mappings[i];
            var roomRow = createdRooms[i];

            var roomVm = new GrundrissRoomVm(mapping.FinalName, mapping.AreaM2, mapping.Polygon)
            {
                RoomId = roomRow.RoomId,
                Nutzung = mapping.SelectedNutzung
            };

            roomVm.UpdateTransformedPoints(_scale, _minX, _minY, _canvasH);
            Rooms.Add(roomVm);
            _roomIdToVm[roomRow.RoomId] = roomVm;
        }

        RebuildSnapIndex();
        HasFloorPlan = true;
    }

    // ── Persistence Support ──────────────────────────────────────────────────

    public ImportedFloorPlan? FloorPlanData => _floorPlanData;

    public void RestoreFromData(
        ImportedFloorPlan plan,
        IReadOnlyList<(string RoomId, string Name, string? Nutzung, double AreaM2, List<(double X, double Y)> Polygon)> rooms,
        double unitScaleToMm = 1.0)
    {
        _floorPlanData = plan;
        _unitScaleToMm = unitScaleToMm > 0 ? unitScaleToMm : 1.0;
        Lines.Clear();
        Rooms.Clear();
        _roomIdToVm.Clear();

        _minX = double.MaxValue;
        _minY = double.MaxValue;
        foreach (var line in plan.Lines)
        {
            if (line.X1 < _minX) _minX = line.X1;
            if (line.X2 < _minX) _minX = line.X2;
            if (line.Y1 < _minY) _minY = line.Y1;
            if (line.Y2 < _minY) _minY = line.Y2;
        }
        if (_minX == double.MaxValue) { _minX = 0; _minY = 0; }

        _scale = plan.OriginalWidthMm > 0 ? CanvasWidth / plan.OriginalWidthMm : 1.0;
        _canvasH = plan.OriginalHeightMm * _scale;
        CanvasHeight = _canvasH > 0 ? _canvasH : 600;

        foreach (var line in plan.Lines)
        {
            Lines.Add(new FloorPlanLine(
                (line.X1 - _minX) * _scale,
                _canvasH - (line.Y1 - _minY) * _scale,
                (line.X2 - _minX) * _scale,
                _canvasH - (line.Y2 - _minY) * _scale,
                line.Layer));
        }

        foreach (var (roomId, name, nutzung, area, polygon) in rooms)
        {
            var roomVm = new GrundrissRoomVm(name, area, polygon)
            {
                RoomId = roomId,
                Nutzung = nutzung
            };
            roomVm.UpdateTransformedPoints(_scale, _minX, _minY, _canvasH);
            Rooms.Add(roomVm);
            _roomIdToVm[roomId] = roomVm;
        }

        RebuildSnapIndex();
        HasFloorPlan = true;
    }
}
