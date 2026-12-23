using Lueftungstool.Wpf.ViewModels.Elektro;
using Lueftungstool.Wpf.Views.Controls;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace Lueftungstool.Wpf.Views;

/// <summary>
/// Schaltschrank-Board: Anschlussübersicht Schrank ↔ Geräte.
/// Siehe docs/SCHALTSCHRANK_KONZEPT.md.
/// </summary>
public partial class SchaltschrankView : UserControl
{
    private readonly ZoomPanController _zoomPan;

    public SchaltschrankView()
    {
        InitializeComponent();

        // Anders als im Schema ist das Rad hier direkt der Zoom — auf dem Board
        // gibt es kein langes vertikales Scrollen, das man erhalten müsste.
        _zoomPan = new ZoomPanController(BoardScroller, BoardZoom)
        {
            Min = 0.3,
            Max = 3.0,
            Step = 1.1,
        };
        _zoomPan.ZoomChanged += z =>
        {
            if (ZoomLabel != null) ZoomLabel.Text = $"{z * 100:0}%";
        };
    }

    private SchaltschrankViewModel? Vm => DataContext as SchaltschrankViewModel;

    private void ZoomIn_Click(object sender, RoutedEventArgs e) => _zoomPan.ZoomIn();
    private void ZoomOut_Click(object sender, RoutedEventArgs e) => _zoomPan.ZoomOut();
    private void ZoomReset_Click(object sender, RoutedEventArgs e) => _zoomPan.Reset();

    /// <summary>
    /// Verschiebt einen Knoten. Der Thumb sitzt unterhalb der LayoutTransform,
    /// die Deltas sind daher bereits Inhaltskoordinaten — nicht durch den Zoom teilen.
    /// </summary>
    private void Node_DragDelta(object sender, DragDeltaEventArgs e)
    {
        if (Vm == null) return;
        if (sender is not FrameworkElement { DataContext: SchrankNodeVm node }) return;

        Vm.ApplyDrag(node, e.HorizontalChange, e.VerticalChange);
    }

    private void Node_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (Vm == null) return;
        if (sender is not FrameworkElement { DataContext: SchrankNodeVm node }) return;

        Vm.SelectedNode = node;
    }

    /// <summary>Überfahren hebt den Signalweg dieses Knotens hervor und dunkelt den Rest ab.</summary>
    private void Node_MouseEnter(object sender, MouseEventArgs e)
    {
        if (Vm == null) return;
        if (sender is not FrameworkElement { DataContext: SchrankNodeVm node }) return;

        Vm.HoveredNode = node;
    }

    private void Node_MouseLeave(object sender, MouseEventArgs e)
    {
        if (Vm == null) return;
        if (sender is not FrameworkElement { DataContext: SchrankNodeVm node }) return;

        // Nur zurücknehmen, wenn nicht schon ein anderer Knoten übernommen hat.
        if (ReferenceEquals(Vm.HoveredNode, node)) Vm.HoveredNode = null;
    }

    /// <summary>Klick auf freie Fläche hebt die Auswahl auf.</summary>
    private void BoardCanvas_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (Vm != null && ReferenceEquals(e.OriginalSource, BoardCanvas))
            Vm.SelectedNode = null;
    }
}
