using Lueftungstool.Wpf.ViewModels;
using Lueftungstool.Wpf.Views;
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Lueftungstool.Wpf.Utilities;

public static class ReportVisualSnapshot
{
    public static byte[]? CaptureSchemaCanvasPng(double dpi = 144)
    {
        // Application.Current.MainWindow kann während eines modalen Dialogs
        // auf das Dialog-Fenster zeigen. Wir suchen stattdessen explizit
        // das Fenster mit einem TabControl (= das echte Hauptfenster).
        var main = Application.Current?.Windows
            .OfType<Window>()
            .FirstOrDefault(w => FindVisualChild<TabControl>(w) != null);

        if (main is null)
        {
            System.Diagnostics.Debug.WriteLine("[Snapshot] FAIL: No window with TabControl found");
            return null;
        }

        TabControl? outerTabs = null;
        TabControl? innerTabs = null;
        TabItem? schemaTab = null;
        object? oldOuterSelection = null;
        object? oldInnerSelection = null;

        try
        {
            outerTabs = FindVisualChild<TabControl>(main);
            if (outerTabs is null) { System.Diagnostics.Debug.WriteLine("[Snapshot] FAIL: outerTabs not found"); return null; }

            oldOuterSelection = outerTabs.SelectedItem;
            var selectedOuterItem = outerTabs.SelectedItem;
            if (selectedOuterItem is null) { System.Diagnostics.Debug.WriteLine("[Snapshot] FAIL: no outer tab selected"); return null; }

            System.Diagnostics.Debug.WriteLine($"[Snapshot] outerTabs.SelectedItem = {selectedOuterItem.GetType().Name}");

            main.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            outerTabs.UpdateLayout();

            var outerContentPresenter = FindVisualChild<ContentPresenter>(outerTabs);
            if (outerContentPresenter is null) { System.Diagnostics.Debug.WriteLine("[Snapshot] FAIL: outerContentPresenter not found"); return null; }

            innerTabs = FindVisualChildInSubtree<TabControl>(outerContentPresenter);
            if (innerTabs is null)
            {
                System.Diagnostics.Debug.WriteLine("[Snapshot] innerTabs not found via ContentPresenter, trying fallback...");
                var allTabs = FindAllVisualChildren<TabControl>(main).ToList();
                System.Diagnostics.Debug.WriteLine($"[Snapshot] Total TabControls found: {allTabs.Count}");
                innerTabs = allTabs.Skip(1).FirstOrDefault();
            }

            if (innerTabs is null) { System.Diagnostics.Debug.WriteLine("[Snapshot] FAIL: innerTabs not found (even with fallback)"); return null; }

            System.Diagnostics.Debug.WriteLine($"[Snapshot] innerTabs found, Items.Count = {innerTabs.Items.Count}, SelectedIndex = {innerTabs.SelectedIndex}");

            oldInnerSelection = innerTabs.SelectedItem;

            schemaTab = innerTabs.Items.OfType<TabItem>()
                .FirstOrDefault(t =>
                    string.Equals(t.Header?.ToString(), "Schema", StringComparison.OrdinalIgnoreCase)
                    || t.Content is SchemaView);

            if (schemaTab is null)
            {
                System.Diagnostics.Debug.WriteLine("[Snapshot] schemaTab not found by header/content, searching SchemaView directly...");
                // Log all tab headers for diagnostics
                foreach (var item in innerTabs.Items.OfType<TabItem>())
                    System.Diagnostics.Debug.WriteLine($"[Snapshot]   TabItem Header={item.Header?.GetType().Name}:'{item.Header}', Content={item.Content?.GetType().Name}");

                var schemaView = FindVisualChild<SchemaView>(main);
                if (schemaView is null) { System.Diagnostics.Debug.WriteLine("[Snapshot] FAIL: SchemaView not found in visual tree"); return null; }

                System.Diagnostics.Debug.WriteLine($"[Snapshot] SchemaView found directly, IsLoaded={schemaView.IsLoaded}, ActualWidth={schemaView.ActualWidth}, ActualHeight={schemaView.ActualHeight}");
                return CaptureSchemaViewDirectly(schemaView, main, dpi);
            }

            if (!ReferenceEquals(innerTabs.SelectedItem, schemaTab))
            {
                innerTabs.SelectedItem = schemaTab;
                innerTabs.UpdateLayout();
                main.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            }

            var schemaView2 = schemaTab.Content as SchemaView ?? FindVisualChild<SchemaView>(schemaTab);
            if (schemaView2 is null)
            {
                schemaView2 = FindVisualChild<SchemaView>(main);
            }

            if (schemaView2 is null) { System.Diagnostics.Debug.WriteLine("[Snapshot] FAIL: SchemaView not found after tab selection"); return null; }

            return CaptureSchemaViewDirectly(schemaView2, main, dpi);
        }
        finally
        {
            if (innerTabs is not null && oldInnerSelection is not null && !ReferenceEquals(innerTabs.SelectedItem, oldInnerSelection))
                innerTabs.SelectedItem = oldInnerSelection;

            if (outerTabs is not null && oldOuterSelection is not null && !ReferenceEquals(outerTabs.SelectedItem, oldOuterSelection))
                outerTabs.SelectedItem = oldOuterSelection;
        }
    }

    private static byte[]? CaptureSchemaViewDirectly(SchemaView schemaView, Window main, double dpi)
    {
        var canvas = schemaView.FindName("SchemaCanvas") as FrameworkElement;
        if (canvas is null) { System.Diagnostics.Debug.WriteLine("[Snapshot] FAIL: SchemaCanvas not found by FindName"); return null; }

        schemaView.UpdateLayout();
        canvas.UpdateLayout();
        main.Dispatcher.Invoke(() => { }, DispatcherPriority.Render);

        double w = canvas.ActualWidth > 0 ? canvas.ActualWidth : canvas.Width;
        double h = canvas.ActualHeight > 0 ? canvas.ActualHeight : canvas.Height;

        System.Diagnostics.Debug.WriteLine($"[Snapshot] SchemaCanvas: ActualWidth={canvas.ActualWidth}, ActualHeight={canvas.ActualHeight}, Width={canvas.Width}, Height={canvas.Height} → w={w}, h={h}");

        if (w <= 0 || h <= 0) { System.Diagnostics.Debug.WriteLine("[Snapshot] FAIL: SchemaCanvas has zero dimensions"); return null; }

        var bytes = RenderToPngBytes(canvas, w, h, dpi * 2, Colors.White);
        System.Diagnostics.Debug.WriteLine($"[Snapshot] OK: rendered {bytes.Length} bytes");
        return bytes;
    }

    // Backward compat
    public static byte[]? CaptureHxPlotPng(double dpi = 144)
        => CaptureHxPlotPng(useWinter: null, dpi: dpi);

    /// <summary>
    /// HX Snapshot (Sommer/Winter via useWinter)
    /// useWinter: true=Winter, false=Sommer, null=aktueller Zustand
    /// </summary>
    public static byte[]? CaptureHxPlotPng(bool? useWinter, double dpi = 144)
    {
        var main = Application.Current?.Windows
            .OfType<Window>()
            .FirstOrDefault(w => FindVisualChild<TabControl>(w) != null);

        if (main is null) return null;

        TabControl? outerTabs = null;
        TabControl? innerTabs = null;
        TabItem? hxTab = null;
        object? oldOuterSelection = null;
        object? oldInnerSelection = null;

        bool? oldUseWinter = null;
        SchemaViewModel? vm = null;

        try
        {
            // Find the outer top-level TabControl
            outerTabs = FindVisualChild<TabControl>(main);
            if (outerTabs is null) return null;

            oldOuterSelection = outerTabs.SelectedItem;

            // Wait for content to render
            main.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            outerTabs.UpdateLayout();

            // Find the inner TabControl
            var outerContentPresenter = FindVisualChild<ContentPresenter>(outerTabs);
            innerTabs = outerContentPresenter is not null
                ? FindVisualChildInSubtree<TabControl>(outerContentPresenter)
                : null;

            if (innerTabs is null)
            {
                innerTabs = FindAllVisualChildren<TabControl>(main)
                    .Skip(1)
                    .FirstOrDefault();
            }

            if (innerTabs is null) return null;

            oldInnerSelection = innerTabs.SelectedItem;

            // Find the HX tab in the inner TabControl
            hxTab = innerTabs.Items.OfType<TabItem>()
                .FirstOrDefault(t =>
                    string.Equals(t.Header?.ToString(), "HX (T-x)", StringComparison.OrdinalIgnoreCase)
                    || t.Content is HxView);

            if (hxTab is null)
            {
                // Try to find HxView directly
                var hxView = FindVisualChild<HxView>(main);
                if (hxView is null) return null;
                return CaptureHxViewDirectly(hxView, main, useWinter, dpi);
            }

            // Select the HX tab if not already selected
            if (!ReferenceEquals(innerTabs.SelectedItem, hxTab))
            {
                innerTabs.SelectedItem = hxTab;
                innerTabs.UpdateLayout();
                main.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            }

            var hxView2 = hxTab.Content as HxView ?? FindVisualChild<HxView>(hxTab);
            if (hxView2 is null)
            {
                hxView2 = FindVisualChild<HxView>(main);
            }

            if (hxView2 is null) return null;

            return CaptureHxViewDirectly(hxView2, main, useWinter, dpi);
        }
        finally
        {
            if (vm is not null && oldUseWinter.HasValue && vm.UseWinter != oldUseWinter.Value)
                vm.UseWinter = oldUseWinter.Value;

            if (innerTabs is not null && oldInnerSelection is not null && !ReferenceEquals(innerTabs.SelectedItem, oldInnerSelection))
                innerTabs.SelectedItem = oldInnerSelection;

            if (outerTabs is not null && oldOuterSelection is not null && !ReferenceEquals(outerTabs.SelectedItem, oldOuterSelection))
                outerTabs.SelectedItem = oldOuterSelection;
        }
    }

    private static byte[]? CaptureHxViewDirectly(HxView hxView, Window main, bool? useWinter, double dpi)
    {
        SchemaViewModel? vm = hxView.DataContext as SchemaViewModel;
        bool? oldUseWinter = null;

        try
        {
            if (vm is not null)
            {
                oldUseWinter = vm.UseWinter;

                if (useWinter.HasValue && vm.UseWinter != useWinter.Value)
                {
                    vm.UseWinter = useWinter.Value;
                    main.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
                }
            }

            hxView.UpdateLayout();
            main.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

            // Force redraw via Reflection
            try
            {
                var mi = typeof(HxView).GetMethod("RedrawCore", BindingFlags.Instance | BindingFlags.NonPublic);
                mi?.Invoke(hxView, null);
                main.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            }
            catch (Exception ex)
            {
                Serilog.Log.Debug(ex, "Hx-Redraw per Reflection fehlgeschlagen, Snapshot nutzt letzten Stand");
            }

            var plotCanvas = hxView.FindName("PlotCanvas") as FrameworkElement;
            if (plotCanvas is null) return null;

            plotCanvas.UpdateLayout();
            main.Dispatcher.Invoke(() => { }, DispatcherPriority.Render);

            double w = plotCanvas.ActualWidth > 0 ? plotCanvas.ActualWidth : 600;
            double h = plotCanvas.ActualHeight > 0 ? plotCanvas.ActualHeight : 600;

            if (w <= 0 || h <= 0)
                return null;

            return RenderToPngBytes(plotCanvas, w, h, dpi * 2, Colors.White);
        }
        finally
        {
            if (vm is not null && oldUseWinter.HasValue && vm.UseWinter != oldUseWinter.Value)
                vm.UseWinter = oldUseWinter.Value;
        }
    }

    /// <summary>
    /// Finds all TabControls in the visual tree (for nested tab scenarios).
    /// </summary>
    private static IEnumerable<TabControl> FindAllVisualChildren<T>(DependencyObject root) where T : DependencyObject
    {
        var queue = new Queue<DependencyObject>();
        queue.Enqueue(root);

        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            int count = VisualTreeHelper.GetChildrenCount(current);

            for (int i = 0; i < count; i++)
            {
                var child = VisualTreeHelper.GetChild(current, i);
                if (child is TabControl tc)
                    yield return tc;
                queue.Enqueue(child);
            }
        }
    }

    /// <summary>
    /// Finds a child of type T within a specific subtree (not from root).
    /// </summary>
    private static T? FindVisualChildInSubtree<T>(DependencyObject parent) where T : DependencyObject
    {
        int count = VisualTreeHelper.GetChildrenCount(parent);
        for (int i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T t) return t;
            var result = FindVisualChildInSubtree<T>(child);
            if (result is not null) return result;
        }
        return null;
    }

    // --- Existing helper methods below (keep as-is) ---

    private static byte[] RenderToPngBytes(Visual visual, double logicalWidth, double logicalHeight, double dpi, Color background)
    {
        var scale = dpi / 96.0;
        var pixelW = (int)Math.Ceiling(logicalWidth * scale);
        var pixelH = (int)Math.Ceiling(logicalHeight * scale);

        if (pixelW <= 0 || pixelH <= 0)
            return Array.Empty<byte>();

        var rtb = new RenderTargetBitmap(pixelW, pixelH, dpi, dpi, PixelFormats.Pbgra32);

        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            dc.DrawRectangle(new SolidColorBrush(background), null, new Rect(0, 0, logicalWidth, logicalHeight));

            var vb = new VisualBrush(visual)
            {
                Stretch = Stretch.Fill,
                AlignmentX = AlignmentX.Left,
                AlignmentY = AlignmentY.Top
            };

            dc.DrawRectangle(vb, null, new Rect(0, 0, logicalWidth, logicalHeight));
        }

        rtb.Render(dv);

        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(rtb));

        using var ms = new MemoryStream();
        enc.Save(ms);
        return ms.ToArray();
    }

    internal static T? FindVisualChild<T>(DependencyObject root) where T : DependencyObject
    {
        int count = VisualTreeHelper.GetChildrenCount(root);
        for (int i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T t) return t;
            var rec = FindVisualChild<T>(child);
            if (rec is not null) return rec;
        }
        return null;
    }

    private static T? FindVisualParent<T>(DependencyObject child) where T : DependencyObject
    {
        var parent = VisualTreeHelper.GetParent(child);
        while (parent is not null)
        {
            if (parent is T t) return t;
            parent = VisualTreeHelper.GetParent(parent);
        }
        return null;
    }
}