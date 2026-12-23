using Lueftungstool.Wpf.Dialogs;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.ViewModels;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Lueftungstool.Core.PressureLoss;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Threading;
namespace Lueftungstool.Wpf.Views;
using System.ComponentModel;
using System.Windows.Threading;

public partial class PressureView : UserControl
{
    private bool _columnRefreshPending;
    private bool _columnWidthHooked;

    public PressureView()
    {
        InitializeComponent();
        Loaded += (_, __) =>
        {
            HookColumnWidthChangedOnce();
            if (DataContext is SchemaViewModel vm) SelectAvailableSideTabs(vm.DuctLoss);
            Redraw();
        };
        {
            HookColumnWidthSync(SupplyGrid);
            HookColumnWidthSync(ExhaustGrid);
        };
        DataContextChanged += (_, __) => { HookVm(); Redraw(); };
    }

    private void HookColumnWidthSync(DataGrid grid)
    {
        if (grid == null) return;

        foreach (var col in grid.Columns)
        {
            if (_colOwner.ContainsKey(col)) continue;

            _colOwner[col] = grid;

            // Width-Änderungen beobachten (wenn User Spalte zieht)
            _colWidthDp.AddValueChanged(col, ColumnWidthChanged);
        }
    }

    private void ColumnWidthChanged(object? sender, EventArgs e)
    {
        if (_syncingColumns) return;
        if (sender is not DataGridColumn srcCol) return;

        if (!_colOwner.TryGetValue(srcCol, out var srcGrid)) return;

        var dstGrid = ReferenceEquals(srcGrid, SupplyGrid) ? ExhaustGrid : SupplyGrid;
        if (dstGrid is null) return;

        var key = GetColumnKey(srcCol);
        var dstCol = dstGrid.Columns.FirstOrDefault(c => GetColumnKey(c) == key);
        if (dstCol is null) return;

        try
        {
            _syncingColumns = true;

            dstCol.Width = srcCol.Width;
            dstCol.MinWidth = srcCol.MinWidth;
            dstCol.MaxWidth = srcCol.MaxWidth;

            dstGrid.UpdateLayout();
        }
        finally
        {
            _syncingColumns = false;
        }
    }

    void HookVm()
    {
        if (DataContext is not SchemaViewModel vm) return;

        vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(SchemaViewModel.SelectedPressureProfile)
             || e.PropertyName == nameof(SchemaViewModel.SelectedPressureProfileName)
             || e.PropertyName == nameof(SchemaViewModel.PressureSupply)
             || e.PropertyName == nameof(SchemaViewModel.PressureExhaust))
            {
                Redraw();
            }
        };

        // «nur Zuluft» / «nur Abluft»: Es gibt nur eine Luftseite – deren Reiter wählen
        vm.DuctLoss.PropertyChanged += (_, e) =>
        {
            if (!ReferenceEquals(DataContext, vm)) return;

            if (e.PropertyName is nameof(DuctLossViewModel.HasSupply) or nameof(DuctLossViewModel.HasExhaust))
                SelectAvailableSideTabs(vm.DuctLoss);
        };

        SelectAvailableSideTabs(vm.DuctLoss);
    }

    /// <summary>
    /// Wählt in beiden Reiter-Gruppen (Druckverlust, hydraulischer Abgleich) die vorhandene
    /// Luftseite, falls der gewählte Reiter mit der Anlagenart entfallen ist.
    /// </summary>
    private void SelectAvailableSideTabs(DuctLossViewModel ductLoss)
    {
        SelectAvailableSideTab(SideTabs, SupplyTab, ExhaustTab, ductLoss);
        SelectAvailableSideTab(BalanceSideTabs, BalanceSupplyTab, BalanceExhaustTab, ductLoss);
    }

    private static void SelectAvailableSideTab(TabControl tabs, TabItem supply, TabItem exhaust, DuctLossViewModel ductLoss)
    {
        if (tabs is null) return;

        // Auch ohne bisherige Auswahl (Reiter noch nicht aufgebaut) die vorhandene Seite wählen
        if (!ductLoss.HasSupply && ductLoss.HasExhaust && !ReferenceEquals(tabs.SelectedItem, exhaust))
            tabs.SelectedItem = exhaust;
        else if (!ductLoss.HasExhaust && ductLoss.HasSupply && !ReferenceEquals(tabs.SelectedItem, supply))
            tabs.SelectedItem = supply;
    }

    private void DuctGrid_BeginningEdit(object sender, DataGridBeginningEditEventArgs e)
    {
        if (e.Row?.Item is not DuctSegmentViewModel r) return;

        // Bei TextColumns können wir den Binding-Pfad auslesen (WidthM/HeightM/...)
        var path = GetBoundPath(e.Column);
        var header = e.Column.Header?.ToString() ?? "";

        if (!IsEditAllowed(r, path, header))
            e.Cancel = true;
    }
    private void DuctGrid_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        // DELETE: ausgewählte Zeile löschen (nur manuelle Zeilen)
        if (e.Key == Key.Delete)
        {
            if (sender is not DataGrid gDel) return;

            // Edit sauber committen (falls gerade in einer Zelle)
            gDel.CommitEdit(DataGridEditingUnit.Cell, true);
            gDel.CommitEdit(DataGridEditingUnit.Row, true);

            // Aktuelle/selektierte Zeile holen
            var toDelete = gDel.SelectedItem as DuctSegmentViewModel
                           ?? gDel.CurrentItem as DuctSegmentViewModel;
            if (toDelete is null) { e.Handled = true; return; }

            // Auto-Zeilen aus Schema: nicht löschbar
            if (DataContext is not SchemaViewModel svmDel) { e.Handled = true; return; }

            svmDel.DuctLoss.TryRemoveRow(toDelete);

            e.Handled = true;
            return; // wichtig: nicht in Tab-Logik reinlaufen
        }

        if (e.Key != Key.Tab) return;
        if ((Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift) return; // Shift+Tab -> rückwärts, nichts tun

        if (sender is not DataGrid grid) return;
        if (grid.CurrentCell.Column is null) return;
        if (grid.CurrentItem is null) return;

        // Nur wenn wir im letzten sichtbaren Column sind
        var row = grid.CurrentItem as DuctSegmentViewModel;
        if (row is null) return;

        DataGridColumn? lastEditableCol = null;

        foreach (var col in grid.Columns.Where(c => c.Visibility == Visibility.Visible))
        {
            // globale ReadOnly-Columns überspringen
            if (col.IsReadOnly) continue;

            var path = GetBoundPath(col);
            var header = col.Header?.ToString() ?? "";

            if (IsEditAllowed(row, path, header))
                lastEditableCol = col;
        }

        if (lastEditableCol is null) return;
        if (!ReferenceEquals(grid.CurrentCell.Column, lastEditableCol)) return;


        // Nur wenn wir in der letzten Zeile sind
        int rowIndex = grid.Items.IndexOf(grid.CurrentItem);
        if (rowIndex < 0 || rowIndex != grid.Items.Count - 1) return;

        // Aktuelle Eingabe committen
        grid.CommitEdit(DataGridEditingUnit.Cell, true);
        grid.CommitEdit(DataGridEditingUnit.Row, true);

        if (DataContext is not SchemaViewModel svm) return;

        // Neue Zeile hinzufügen (Supply oder Exhaust)
        if (ReferenceEquals(grid.ItemsSource, svm.DuctLoss.SupplySegments))
            svm.DuctLoss.AddSupplyCommand.Execute(null);
        else if (ReferenceEquals(grid.ItemsSource, svm.DuctLoss.ExhaustSegments))
            svm.DuctLoss.AddExhaustCommand.Execute(null);
        else
            return;

        e.Handled = true;

        // Fokus auf neue Zeile setzen (nach UI-Update)
        grid.Dispatcher.BeginInvoke(new Action(() =>
        {
            var newItem = grid.Items.Count > 0 ? grid.Items[grid.Items.Count - 1] : null;
            if (newItem is not DuctSegmentViewModel rNew) return;

            // erste editierbare Spalte wählen: bevorzugt VdotM3h, sonst erste erlaubte
            DataGridColumn? targetCol = null;

            foreach (var col in grid.Columns.Where(c => c.Visibility == System.Windows.Visibility.Visible))
            {
                var path = GetBoundPath(col);
                var header = col.Header?.ToString() ?? "";

                // bevorzugt Volumenstrom-Spalte
                if (path == nameof(DuctSegmentViewModel.VdotM3h))
                {
                    targetCol = col;
                    break;
                }

                if (IsEditAllowed(rNew, path, header))
                {
                    targetCol ??= col;
                }
            }

            targetCol ??= grid.Columns.FirstOrDefault(c => c.Visibility == System.Windows.Visibility.Visible);
            if (targetCol is null) return;

            grid.SelectedItem = rNew;
            grid.CurrentCell = new DataGridCellInfo(rNew, targetCol);
            grid.ScrollIntoView(rNew, targetCol);
            grid.BeginEdit();
        }), DispatcherPriority.Background);
    }

    private static string? GetBoundPath(DataGridColumn col)
    {
        if (col is DataGridBoundColumn bc && bc.Binding is Binding b && b.Path != null)
            return b.Path.Path;

        return null; // TemplateColumn -> keine Binding-Info
    }

    private static bool IsEditAllowed(DuctSegmentViewModel r, string? path, string header)
    {
        if (r.IsAutoFromSchema)
        {
            // optional: V̇ in Auto-Zeilen erlauben (Teilstränge)
            if (path == nameof(DuctSegmentViewModel.VdotM3h)) return true;

            return false;
        }

        // Immer erlauben: Typ wählen
        if (header == "Typ") return true;

        // Immer erlauben: Volumenstrom
        if (path == nameof(DuctSegmentViewModel.VdotM3h)) return true;

        // Δp Gerät nur bei Typ Gerät
        if (path == nameof(DuctSegmentViewModel.DeviceDpPa))
            return r.ItemType == DuctItemType.Geraet;

        // Bei Gerät: alles andere sperren (Material, Geometrie, L, ζ, ε)
        if (r.ItemType == DuctItemType.Geraet)
            return false;

        // Material-Spalte ist TemplateColumn -> über Header steuern
        if (header == "Material")
            return true;

        // Rohr: b/h sperren
        if (r.ItemType == DuctItemType.Rohr)
        {
            if (path == nameof(DuctSegmentViewModel.WidthM)) return false;
            if (path == nameof(DuctSegmentViewModel.HeightM)) return false;
            return true;
        }

        // Kanal: D sperren
        if (r.ItemType == DuctItemType.Kanal)
        {
            if (path == nameof(DuctSegmentViewModel.DiameterM)) return false;
            return true;
        }

        return true;
    }
    private void DuctGrid_CellEditEnding(object sender, DataGridCellEditEndingEventArgs e)
    {
        if (DataContext is not SchemaViewModel vm) return;
        if (sender is not DataGrid grid) return;

        // Nur bei Commit reagieren
        if (e.EditAction != DataGridEditAction.Commit) return;

        // Welche Property wurde editiert?
        var path = GetBoundPath(e.Column);

        // Zeilen-VM holen
        if (e.Row?.Item is not DuctSegmentViewModel row) return;

        // Wert vor dem Übernehmen festhalten: Die Volumenstrom-Automatik endet nur, wenn
        // sich der Wert wirklich ändert – nicht schon beim blossen Verlassen der Zelle.
        var vdotBefore = row.VdotM3h;

        // Wichtig: WPF committed den Wert erst NACH diesem Event in die Property.
        // Darum im Dispatcher.
        grid.Dispatcher.BeginInvoke(new Action(() =>
        {
            // Wenn User V̇ manuell ändert -> ab jetzt kein Default-Override mehr
            if (path == nameof(DuctSegmentViewModel.VdotM3h) && Math.Abs(row.VdotM3h - vdotBefore) > 1e-9)
                row.AutoVdot = false;

            vm.DuctLoss.RecalcAll();
        }), DispatcherPriority.Background);
    }

    private bool _syncingColumns;
    private readonly Dictionary<DataGridColumn, DataGrid> _colOwner = new();
    private static readonly DependencyPropertyDescriptor _colWidthDp =
        DependencyPropertyDescriptor.FromProperty(DataGridColumn.WidthProperty, typeof(DataGridColumn));

    private void DuctGrid_ColumnReordered(object sender, DataGridColumnEventArgs e)
    {
        if (_syncingColumns) return;
        if (sender is not DataGrid src) return;

        // Quelle -> Ziel bestimmen
        var dst = ReferenceEquals(src, SupplyGrid) ? ExhaustGrid : SupplyGrid;
        if (dst is null) return;

        SyncColumnOrder(src, dst);
        HookColumnWidthSync(SupplyGrid);
        HookColumnWidthSync(ExhaustGrid);
    }

    private void SyncColumnOrder(DataGrid src, DataGrid dst)
    {
        try
        {
            _syncingColumns = true;

            // Quelle nach aktueller DisplayIndex-Reihenfolge sortieren
            var srcOrdered = src.Columns
                .OrderBy(c => c.DisplayIndex)
                .ToList();

            // Ziel-Spalten per Key auffindbar machen
            var dstByKey = dst.Columns.ToDictionary(GetColumnKey);

            // DisplayIndex 1:1 übertragen (unique 0..n-1)
            for (int i = 0; i < srcOrdered.Count; i++)
            {
                var srcCol = srcOrdered[i];
                var key = GetColumnKey(srcCol);

                if (dstByKey.TryGetValue(key, out var dstCol))
                {
                    dstCol.DisplayIndex = i;

                    // Breiten gleich mitziehen
                    dstCol.Width = srcCol.Width;
                    dstCol.MinWidth = srcCol.MinWidth;
                    dstCol.MaxWidth = srcCol.MaxWidth;
                }
            }
            dst.UpdateLayout();
        }
        finally
        {
            _syncingColumns = false;
        }
    }

    private static string GetColumnKey(DataGridColumn col)
    {
        var header = (col.Header?.ToString() ?? "").Trim();

        // Für BoundColumns: Binding-Path nehmen, für TemplateColumns bleibt path null
        string? path = null;
        if (col is DataGridBoundColumn bc && bc.Binding is Binding b && b.Path != null)
            path = b.Path.Path;

        // Kombination aus Typ + Header + BindingPath ist stabil und eindeutig
        return $"{col.GetType().Name}|{header}|{path}";
    }
    private void HookColumnWidthChangedOnce()
    {
        if (_columnWidthHooked) return;
        _columnWidthHooked = true;

        HookGridColumnWidth(SupplyGrid);
        HookGridColumnWidth(ExhaustGrid);
    }

    private void HookGridColumnWidth(DataGrid? grid)
    {
        if (grid == null) return;

        foreach (var col in grid.Columns)
        {
            var dpd = DependencyPropertyDescriptor.FromProperty(DataGridColumn.WidthProperty, typeof(DataGridColumn));
            dpd?.AddValueChanged(col, (_, __) => RequestColumnRefresh());
        }
    }

    private void RequestColumnRefresh()
    {
        // Während Drag/AutoFit feuern Width-Änderungen sehr häufig -> wir coalescen auf 1 Refresh
        if (_columnRefreshPending) return;
        _columnRefreshPending = true;

        Dispatcher.BeginInvoke(new Action(() =>
        {
            _columnRefreshPending = false;

            // Commit, damit keine "Geisterwerte" im Grid hängen bleiben
            CommitBothGrids();

            // Optional: Recalc, damit Anzeige sicher konsistent ist
            if (DataContext is SchemaViewModel vm)
                vm.DuctLoss.RecalcAll();

            SupplyGrid?.Items.Refresh();
            ExhaustGrid?.Items.Refresh();
        }), DispatcherPriority.Background);
    }

    private void ZetaHilfe_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement fe) return;
        if (fe.Tag is not DuctSegmentViewModel seg) return;
        if (seg.IsAutoFromSchema || seg.ItemType == DuctItemType.Geraet) return;

        // cancel any edit the click may have started
        FindAncestor<DataGrid>(fe)?.CancelEdit();

        var dlg = new ZetaHelperDialog { Owner = Window.GetWindow(this) };
        if (dlg.ShowDialog() != true) return;

        seg.ZetaSum = dlg.ResultZeta;

        if (DataContext is SchemaViewModel vm)
            vm.DuctLoss.RecalcAll();
    }

    private static T? FindAncestor<T>(DependencyObject? element) where T : DependencyObject
    {
        while (element is not null)
        {
            if (element is T t) return t;
            element = System.Windows.Media.VisualTreeHelper.GetParent(element);
        }
        return null;
    }


    private void OpenQuickDuctSizer_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new QuickDuctSizerDialog
        {
            Owner = Window.GetWindow(this)
        };

        // Mit dem Luftzustand der Anlage beginnen (im Dialog weiterhin frei änderbar)
        if (dlg.DataContext is QuickDuctSizerViewModel sizer && DataContext is SchemaViewModel schema)
        {
            sizer.AltitudeM = schema.Anlagenhoehe_m;
            sizer.AirTempC = schema.DuctLoss.AirTempC;
        }

        dlg.Show();
    }

    private void CommitBothGrids()
    {
        CommitGrid(SupplyGrid);
        CommitGrid(ExhaustGrid);
    }

    private static void CommitGrid(DataGrid? grid)
    {
        if (grid == null) return;
        grid.CommitEdit(DataGridEditingUnit.Cell, true);
        grid.CommitEdit(DataGridEditingUnit.Row, true);
    }


}
