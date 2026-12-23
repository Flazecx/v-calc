using Lueftungstool.Wpf.Dialogs;
using Lueftungstool.Wpf.ViewModels.FloorPlan;
using Lueftungstool.Wpf.Views.Controls;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Lueftungstool.Wpf.Views;

public partial class GrundrissView : UserControl
{
    public GrundrissView()
    {
        InitializeComponent();

        DataContextChanged += (_, args) =>
        {
            if (args.NewValue is GrundrissViewModel vm)
                vm.Rueckfrage = (text, titel) => StyledMessageDialog.ShowConfirmation(text, titel, Window.GetWindow(this));
        };

        // Zoom + Pan über den gemeinsamen ZoomPanController. Der Zoomfaktor bleibt
        // im ViewModel: er wird auch für die zoomkompensierte Snap-Toleranz
        // (SnapTolerancePx / ZoomLevel) und für das Prozent-Label gebraucht.
        // Kein Feld nötig — der ScrollViewer hält die Instanz über seine Handler.
        // Neu gegenüber vorher: das Rad zoomt jetzt zur Cursorposition statt zur
        // linken oberen Ecke.
        _ = new ZoomPanController(
            FloorPlanScroller,
            () => Vm?.ZoomLevel ?? 1.0,
            z => { if (Vm != null) Vm.ZoomLevel = z; })
        {
            Min = 0.1,
            Max = 10.0,
            Step = 1.15,
        };
    }

    private GrundrissViewModel? Vm => DataContext as GrundrissViewModel;

    // ── Hover Detection ──────────────────────────────────────────────────────

    private void Canvas_MouseMove(object sender, MouseEventArgs e)
    {
        if (Vm == null) return;

        var pos = e.GetPosition(FloorPlanCanvas);
        Vm.UpdateSnapIndicator(pos);

        var hitRoom = HitTestRoom(pos);

        if (Vm.HoveredRoom != hitRoom)
        {
            if (Vm.HoveredRoom != null) Vm.HoveredRoom.IsHovered = false;
            if (hitRoom != null) hitRoom.IsHovered = true;
            Vm.HoveredRoom = hitRoom;
        }
    }

    // ── Click Selection / Drawing ───────────────────────────────────────────

    private void Canvas_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (Vm == null) return;

        var pos = e.GetPosition(FloorPlanCanvas);

        if (Vm.EditMode == ViewModels.FloorPlan.GrundrissEditMode.DrawRoom)
        {
            if (e.ClickCount == 2)
            {
                Vm.FinishDrawRoomCommand.Execute(null);
                e.Handled = true;
                return;
            }

            Vm.AddDrawingPoint(pos);
            e.Handled = true;
            return;
        }

        // Raum teilen: zwei Klicks bilden die Trennlinie.
        if (Vm.IsSplitting)
        {
            Vm.AddSplitPoint(pos);
            e.Handled = true;
            return;
        }

        // Verschmelzen: angeklickten Partner-Raum bestimmen.
        if (Vm.IsMerging)
        {
            Vm.MergeWith(HitTestRoom(pos));
            e.Handled = true;
            return;
        }

        // Formbearbeitung: Doppelklick im Raum fügt einen Eckpunkt ein.
        if (Vm.IsEditingVertices && Vm.SelectedRoom != null && e.ClickCount == 2)
        {
            Vm.InsertVertexInSelected(pos);
            e.Handled = true;
            return;
        }

        var hitRoom = HitTestRoom(pos);
        Vm.SelectedRoom = hitRoom;
    }

    // ── Vertex Editing ───────────────────────────────────────────────────────

    private int _dragVertexIndex = -1;

    private void VertexHandle_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (Vm == null) return;
        if (sender is FrameworkElement fe && fe.DataContext is VertexHandleVm vh)
        {
            _dragVertexIndex = vh.Index;
            fe.CaptureMouse();
            e.Handled = true;
        }
    }

    private void VertexHandle_MouseMove(object sender, MouseEventArgs e)
    {
        if (Vm == null || _dragVertexIndex < 0) return;
        if (e.LeftButton != MouseButtonState.Pressed) return;

        var pos = e.GetPosition(FloorPlanCanvas);
        Vm.UpdateSnapIndicator(pos);
        Vm.MoveSelectedVertex(_dragVertexIndex, pos);
        e.Handled = true;
    }

    private void VertexHandle_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_dragVertexIndex < 0) return;
        if (sender is FrameworkElement fe) fe.ReleaseMouseCapture();
        _dragVertexIndex = -1;
        e.Handled = true;
    }

    private void VertexHandle_MouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (Vm == null) return;
        if (sender is FrameworkElement fe && fe.DataContext is VertexHandleVm vh)
        {
            Vm.DeleteSelectedVertex(vh.Index);
            e.Handled = true;
        }
    }

    private void UserControl_KeyDown(object sender, KeyEventArgs e)
    {
        if (Vm == null) return;

        if (e.Key == Key.Escape && Vm.EditMode == ViewModels.FloorPlan.GrundrissEditMode.DrawRoom)
        {
            Vm.CancelDrawRoomCommand.Execute(null);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && (Vm.IsSplitting || Vm.IsMerging))
        {
            Vm.CancelSplitMergeCommand.Execute(null);
            e.Handled = true;
        }
    }

    // ── Hit Testing ──────────────────────────────────────────────────────────

    private GrundrissRoomVm? HitTestRoom(Point pos)
    {
        if (Vm == null) return null;

        foreach (var room in Vm.Rooms)
        {
            if (room.PolygonPoints.Count < 3) continue;

            if (IsPointInPolygon(pos, room.PolygonPoints))
                return room;
        }

        return null;
    }

    private static bool IsPointInPolygon(Point point, PointCollection polygon)
    {
        bool inside = false;
        int j = polygon.Count - 1;

        for (int i = 0; i < polygon.Count; i++)
        {
            var pi = polygon[i];
            var pj = polygon[j];

            if ((pi.Y > point.Y) != (pj.Y > point.Y) &&
                point.X < (pj.X - pi.X) * (point.Y - pi.Y) / (pj.Y - pi.Y) + pi.X)
            {
                inside = !inside;
            }

            j = i;
        }

        return inside;
    }
}
