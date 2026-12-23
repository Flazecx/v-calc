using Lueftungstool.Core.Acoustics;
using Lueftungstool.Wpf.ViewModels;
using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Collections.Specialized;
using System.Threading.Tasks;

namespace Lueftungstool.Wpf.Views;

public partial class SoundView : UserControl
{

    private sealed record PendingFocus(int DeviceId, SoundRowKind Kind, int ColDisplayIndex);
    private PendingFocus? _pendingFocus;

    private INotifyCollectionChanged? _soundRowsNotify;

    private void TryRestorePendingFocus(DataGrid grid)
    {
        var pf = _pendingFocus;
        if (pf is null) return;

        // wir versuchen genau diese Zeile wiederzufinden (nach RecalcSound() neu gebaut)
        var row = grid.Items.OfType<SoundRowVm>()
            .FirstOrDefault(r => r.Device.Id == pf.DeviceId && r.Kind == pf.Kind);
        if (row is null) return; // noch nicht wieder aufgebaut -> später nochmals versuchen
        var col = grid.Columns.FirstOrDefault(c => c.DisplayIndex == pf.ColDisplayIndex);
        if (col is null) return; // Spalten noch nicht stabil -> später nochmals versuchen
        // Fokus erneut setzen (nachdem Grid stabil ist)
        FocusCell(grid, row, col);

        _pendingFocus = null;
    }

    public SoundView()
    {
        InitializeComponent();

        Loaded += (_, _) => AttachSoundRowsListener();
        Unloaded += (_, _) => DetachSoundRowsListener();
        DataContextChanged += (_, _) => AttachSoundRowsListener();
    }

    private void AttachSoundRowsListener()
    {
        DetachSoundRowsListener();

        if (DataContext is SchemaViewModel vm)
        {
            _soundRowsNotify = vm.SoundRows;
            _soundRowsNotify.CollectionChanged += SoundRows_CollectionChanged;
        }
    }

    private void DetachSoundRowsListener()
    {
        if (_soundRowsNotify != null)
            _soundRowsNotify.CollectionChanged -= SoundRows_CollectionChanged;

        _soundRowsNotify = null;
    }

    private void SoundRows_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (_pendingFocus is null) return;

        // Nach RecalcSound() werden Items neu aufgebaut -> Fokus wiederherstellen
        SoundGrid.Dispatcher.BeginInvoke(new Action(() => TryRestorePendingFocus(SoundGrid)),
            System.Windows.Threading.DispatcherPriority.Input);
    }


    private void CommitEditsBeforeToolbarAction()
    {
        // 1) Aktuelles fokussiertes Control ins Binding zurückschreiben
        UpdateSourceFromFocusedElement();

        // 2) Falls DataGrid gerade am Editieren ist: Cell + Row committen
        SoundGrid.CommitEdit(DataGridEditingUnit.Cell, true);
        SoundGrid.CommitEdit(DataGridEditingUnit.Row, true);
    }

    private void ToolbarButton_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        CommitEditsBeforeToolbarAction();
        // e.Handled NICHT setzen, sonst läuft der Command nicht.
    }

    private void StrangCombo_DropDownClosed(object? sender, EventArgs e)
    {
        CommitEditsBeforeToolbarAction();
    }

    // Wichtig für "− Zeile" / CanExecute:
    // Bei SelectionUnit=CellOrRowHeader folgt SelectedItem nicht immer dem CurrentCell.
    // -> wir synchronisieren SelectedItem aktiv, damit SelectedSoundRow im VM immer stimmt.
    private void SoundGrid_CurrentCellChanged(object sender, EventArgs e)
    {
        if (sender is not DataGrid grid) return;
        if (grid.CurrentItem is null) return;

        if (!Equals(grid.SelectedItem, grid.CurrentItem))
            grid.SelectedItem = grid.CurrentItem;
    }

    private void SoundGrid_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Tab) return;
        if (sender is not DataGrid grid) return;

        var dir = (Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift ? -1 : 1;

        // Aktuelle Zelle finden (ohne vorher Bindings zu committen -> sonst RecalcSound() mitten im Handler)
        var focused = Keyboard.FocusedElement as DependencyObject;
        var cell = FindVisualParent<DataGridCell>(focused) ?? FindCurrentCell(grid);
        if (cell?.Column is null) return;

        var item = cell.DataContext;
        if (item is null) return;

        int rowIndex = grid.Items.IndexOf(item);
        int colIndex = grid.Columns.IndexOf(cell.Column);
        if (rowIndex < 0 || colIndex < 0) return;

        if (!TryFindNextTabStop(grid, rowIndex, colIndex, dir, out var nextRow, out var nextCol))
            return; // am Ende -> Standard-Tab darf rausgehen

        // Guard gegen Collection-Änderungen (RecalcSound kann Items neu bauen)
        if (nextRow < 0 || nextRow >= grid.Items.Count) return;
        if (nextCol < 0 || nextCol >= grid.Columns.Count) return;

        var nextItem = grid.Items[nextRow];
        var nextColumn = grid.Columns[nextCol];
        e.Handled = true;

        // Ziel merken (damit wir nach RecalcSound() wieder exakt in der richtigen Spalte landen)
        if (nextItem is SoundRowVm r)
        {
            _pendingFocus = new PendingFocus(r.Device.Id, r.Kind, nextColumn.DisplayIndex);
        }
        else
        {
            _pendingFocus = null;
        }

        FocusCell(grid, nextItem, nextColumn);
        _ = ClearPendingFocusIfStillSetAsync();

        e.Handled = true;

    }

    private static void UpdateSourceFromFocusedElement()
    {
        if (Keyboard.FocusedElement is TextBox tb)
        {
            tb.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
            return;
        }

        if (Keyboard.FocusedElement is ComboBox cb)
        {
            cb.GetBindingExpression(ComboBox.SelectedValueProperty)?.UpdateSource();
            cb.GetBindingExpression(ComboBox.TextProperty)?.UpdateSource();
            return;
        }

        if (Keyboard.FocusedElement is CheckBox chk)
        {
            chk.GetBindingExpression(CheckBox.IsCheckedProperty)?.UpdateSource();
        }
    }

    private static bool TryFindNextTabStop(DataGrid grid, int rowIndex, int colIndex, int dir, out int nextRow, out int nextCol)
    {
        nextRow = -1;
        nextCol = -1;

        int r = rowIndex;
        int c = colIndex;

        // Maximalversuche (verhindert Endlosschleifen)
        int max = Math.Max(1, grid.Items.Count * Math.Max(1, grid.Columns.Count));

        for (int i = 0; i < max; i++)
        {
            int cols = grid.Columns.Count;
            int rows = grid.Items.Count;
            if (cols == 0 || rows == 0) return false;

            c += dir;

            if (c >= cols) { c = 0; r++; }
            if (c < 0) { c = cols - 1; r--; }

            // Zeilen-Ende erreicht
            rows = grid.Items.Count; // nochmal holen, falls sich was geändert hat
            if (r >= rows || r < 0) return false;

            cols = grid.Columns.Count; // nochmal holen, falls sich was geändert hat
            if (c >= cols || c < 0) continue;

            var col = grid.Columns[c];
            if (col.Visibility != Visibility.Visible) continue;
            if (col.IsReadOnly) continue;

            // Item erst JETZT holen (nach aktuellen Counts)
            if (r < 0 || r >= grid.Items.Count) continue;
            var item = grid.Items[r];

            if (IsCellTabbable(grid, item, col))
            {
                nextRow = r;
                nextCol = c;
                return true;
            }
        }

        return false;
    }

    private static bool IsCellTabbable(DataGrid grid, object item, DataGridColumn col)
    {
        // sicherstellen, dass Visuals existieren
        grid.ScrollIntoView(item, col);
        grid.UpdateLayout();

        var content = col.GetCellContent(item) as FrameworkElement;
        if (content is null) return false;

        var target = FindFocusableChild(content);
        if (target is null) return false;

        if (target.Visibility != Visibility.Visible) return false;
        if (!target.IsEnabled) return false;
        if (!target.Focusable) return false;

        // Attached Property (funktioniert auch bei FrameworkElement)
        if (!KeyboardNavigation.GetIsTabStop(target)) return false;

        return true;

    }

    private static void FocusCell(DataGrid grid, object item, DataGridColumn col)
    {
        grid.CurrentCell = new DataGridCellInfo(item, col);

        grid.ScrollIntoView(item, col);
        grid.UpdateLayout();

        // Edit-Mode erzwingen, damit der Cursor direkt im Textfeld sitzt
        grid.BeginEdit();

        // Editing-Element ist oft erst nach Layout/BeginEdit wirklich im VisualTree -> 1 Tick später
        grid.Dispatcher.BeginInvoke(new Action(() =>
        {
            // Cell-Content (FrameworkElement) holen
            var content = col.GetCellContent(item) as FrameworkElement;
            if (content is null)
            {
                grid.Focus();
                return;
            }

            // In der Zelle das erste fokussierbare Element (meist TextBox) finden
            var target = FindFirstFocusableChild(content);
            if (target is null)
            {
                grid.Focus();
                return;
            }

            Keyboard.Focus(target);

            if (target is TextBox tb)
                tb.SelectAll();

        }), System.Windows.Threading.DispatcherPriority.Input);
    }
    private static IInputElement? FindFirstFocusableChild(DependencyObject root)
    {
        if (root is null) return null;

        // Wenn root selbst schon fokussierbar ist
        if (root is UIElement ui && ui.Focusable && ui.IsEnabled && ui.Visibility == Visibility.Visible)
            return ui;

        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);

            var found = FindFirstFocusableChild(child);
            if (found is not null)
                return found;
        }

        return null;
    }

    private static T? FindVisualParent<T>(DependencyObject? child) where T : DependencyObject
    {
        while (child != null)
        {
            if (child is T t) return t;
            child = VisualTreeHelper.GetParent(child);
        }
        return null;
    }

    private static DataGridCell? FindCurrentCell(DataGrid grid)
    {
        // Fallback, falls wir keinen Parent vom Focus finden
        if (grid.CurrentCell.Column is null || grid.CurrentItem is null) return null;

        grid.ScrollIntoView(grid.CurrentItem, grid.CurrentCell.Column);
        grid.UpdateLayout();

        var content = grid.CurrentCell.Column.GetCellContent(grid.CurrentItem) as DependencyObject;
        return FindVisualParent<DataGridCell>(content);
    }

    private static FrameworkElement? FindFocusableChild(DependencyObject root)
    {
        // zuerst root selbst prüfen
        if (root is FrameworkElement fe && fe.Focusable)
            return fe;

        int count = VisualTreeHelper.GetChildrenCount(root);
        for (int i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            var found = FindFocusableChild(child);
            if (found != null) return found;
        }

        return null;
    }
    private async Task ClearPendingFocusIfStillSetAsync()
    {
        // Wenn kein RecalcSound() kommt, bleibt _pendingFocus sonst hängen
        await Task.Delay(600);
        _pendingFocus = null;
    }

}
