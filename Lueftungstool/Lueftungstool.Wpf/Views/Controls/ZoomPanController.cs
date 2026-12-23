using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Lueftungstool.Wpf.Views.Controls;

/// <summary>
/// Bündelt Zoom (Mausrad, zur Cursorposition verankert) und Pan (mittlere Maustaste)
/// für einen <see cref="ScrollViewer"/>, dessen Inhalt über einen
/// <see cref="ScaleTransform"/> als <c>LayoutTransform</c> skaliert wird.
/// </summary>
/// <remarks>
/// <para>
/// Ersetzt die zuvor drei- bzw. zweifach kopierte Zoom-/Pan-Logik in
/// <c>SchemaView</c>, <c>GrundrissView</c> und dem Schaltschrank-Tab.
/// </para>
/// <para>
/// Bewusst ein Helfer und <b>kein</b> templated Control: die betroffenen Views
/// skalieren gezielt nur den inneren <see cref="Canvas"/>, nicht den umgebenden
/// <see cref="Border"/>. Ein Control mit eigenem Template würde den Rahmen
/// mitskalieren (1-px-Strich würde bei 400 % vier Pixel breit) und damit das
/// bestehende Erscheinungsbild verändern.
/// </para>
/// <para>
/// Der Controller hängt seine Handler im Konstruktor selbst an den ScrollViewer;
/// in XAML dürfen für diese Events <b>keine</b> zusätzlichen Handler stehen,
/// sonst wird doppelt gezoomt.
/// </para>
/// </remarks>
public sealed class ZoomPanController
{
    private readonly ScrollViewer _scroller;
    private readonly Func<double> _getZoom;
    private readonly Action<double> _setZoom;

    private bool _isPanning;
    private Point _panStart;
    private double _panOffsetX, _panOffsetY;

    /// <summary>Kleinster zulässiger Zoomfaktor.</summary>
    public double Min { get; init; } = 0.3;

    /// <summary>Grösster zulässiger Zoomfaktor.</summary>
    public double Max { get; init; } = 4.0;

    /// <summary>Multiplikator je Mausrad-Raste bzw. Zoom-Schritt.</summary>
    public double Step { get; init; } = 1.1;

    /// <summary>
    /// Wenn <c>true</c>, zoomt das Mausrad nur bei gedrückter Strg-Taste; ohne
    /// Strg scrollt der ScrollViewer normal weiter. Für Ansichten nötig, in
    /// denen vertikales Scrollen die Hauptnavigation ist (Schema).
    /// </summary>
    public bool RequireCtrlForWheel { get; init; }

    /// <summary>Wenn <c>false</c>, bleibt die mittlere Maustaste unbelegt.</summary>
    public bool EnablePan { get; init; } = true;

    /// <summary>Wird nach jeder Zoomänderung mit dem neuen Faktor ausgelöst (z. B. für ein Prozent-Label).</summary>
    public event Action<double>? ZoomChanged;

    /// <summary>Aktueller Zoomfaktor.</summary>
    public double Zoom => _getZoom();

    /// <summary>
    /// Direkter Modus: der Controller setzt <see cref="ScaleTransform.ScaleX"/> und
    /// <see cref="ScaleTransform.ScaleY"/> selbst. Für Transforms ohne Binding.
    /// </summary>
    public ZoomPanController(ScrollViewer scroller, ScaleTransform transform)
        : this(scroller,
               () => transform.ScaleX,
               z => { transform.ScaleX = z; transform.ScaleY = z; })
    {
    }

    /// <summary>
    /// Gebundener Modus: Lesen und Schreiben laufen über Delegates, damit der
    /// Zoomfaktor im ViewModel liegen kann (Grundriss: <c>ZoomLevel</c> wird auch
    /// für die zoomkompensierte Snap-Toleranz gebraucht).
    /// </summary>
    public ZoomPanController(ScrollViewer scroller, Func<double> getZoom, Action<double> setZoom)
    {
        _scroller = scroller ?? throw new ArgumentNullException(nameof(scroller));
        _getZoom = getZoom ?? throw new ArgumentNullException(nameof(getZoom));
        _setZoom = setZoom ?? throw new ArgumentNullException(nameof(setZoom));

        scroller.PreviewMouseWheel += OnPreviewMouseWheel;
        scroller.PreviewMouseDown += OnPreviewMouseDown;
        scroller.PreviewMouseMove += OnPreviewMouseMove;
        scroller.PreviewMouseUp += OnPreviewMouseUp;

        // Ohne das bliebe _isPanning hängen, wenn die Capture anderweitig verloren
        // geht (Alt+Tab, Kontextmenü) — die Ansicht würde danach ohne gedrückte
        // Taste weiterschieben.
        scroller.LostMouseCapture += (_, _) => _isPanning = false;
    }

    // ── Zoom ─────────────────────────────────────────────────────────────────

    /// <summary>Zoomt einen Schritt hinein, verankert an der Viewport-Mitte.</summary>
    public void ZoomIn() => ZoomCenter(Step);

    /// <summary>Zoomt einen Schritt heraus, verankert an der Viewport-Mitte.</summary>
    public void ZoomOut() => ZoomCenter(1.0 / Step);

    /// <summary>Setzt den Zoom auf 100 %.</summary>
    public void Reset() => SetZoom(1.0);

    /// <summary>Zoomt um <paramref name="factor"/>, verankert an der Viewport-Mitte.</summary>
    public void ZoomCenter(double factor)
        => ZoomAt(factor, new Point(_scroller.ViewportWidth / 2.0, _scroller.ViewportHeight / 2.0));

    /// <summary>
    /// Zoomt um <paramref name="factor"/> und hält den Inhaltspunkt unter
    /// <paramref name="viewportPoint"/> (Koordinaten relativ zum ScrollViewer) fest.
    /// </summary>
    public void ZoomAt(double factor, Point viewportPoint)
    {
        double oldZoom = Math.Max(_getZoom(), 1e-6);
        double newZoom = Math.Clamp(oldZoom * factor, Min, Max);
        if (Math.Abs(newZoom - oldZoom) < 1e-6) return;

        // Inhaltspunkt (vor dem Zoom) unter der Maus
        double contentX = (_scroller.HorizontalOffset + viewportPoint.X) / oldZoom;
        double contentY = (_scroller.VerticalOffset + viewportPoint.Y) / oldZoom;

        SetZoom(newZoom);
        _scroller.UpdateLayout();

        // Offset so setzen, dass derselbe Inhaltspunkt unter der Maus bleibt
        _scroller.ScrollToHorizontalOffset(contentX * newZoom - viewportPoint.X);
        _scroller.ScrollToVerticalOffset(contentY * newZoom - viewportPoint.Y);
    }

    /// <summary>Setzt den Zoom absolut (auf <see cref="Min"/>/<see cref="Max"/> geklemmt).</summary>
    public void SetZoom(double z)
    {
        z = Math.Clamp(z, Min, Max);
        _setZoom(z);
        ZoomChanged?.Invoke(z);
    }

    private void OnPreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (RequireCtrlForWheel && (Keyboard.Modifiers & ModifierKeys.Control) != ModifierKeys.Control)
            return;

        e.Handled = true;
        ZoomAt(e.Delta > 0 ? Step : 1.0 / Step, e.GetPosition(_scroller));
    }

    // ── Pan ──────────────────────────────────────────────────────────────────

    private void OnPreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (!EnablePan || e.MiddleButton != MouseButtonState.Pressed) return;

        _isPanning = true;
        _panStart = e.GetPosition(_scroller);
        _panOffsetX = _scroller.HorizontalOffset;
        _panOffsetY = _scroller.VerticalOffset;
        _scroller.CaptureMouse();
        e.Handled = true;
    }

    private void OnPreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (!_isPanning) return;

        var pos = e.GetPosition(_scroller);
        _scroller.ScrollToHorizontalOffset(_panOffsetX - (pos.X - _panStart.X));
        _scroller.ScrollToVerticalOffset(_panOffsetY - (pos.Y - _panStart.Y));
        e.Handled = true;
    }

    private void OnPreviewMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isPanning) return;

        _isPanning = false;
        _scroller.ReleaseMouseCapture();
        e.Handled = true;
    }
}
