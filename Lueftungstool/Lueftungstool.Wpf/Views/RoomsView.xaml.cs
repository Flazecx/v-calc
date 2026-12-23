using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Lueftungstool.Wpf.Dialogs;
using Lueftungstool.Wpf.Services;
using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Wpf.Views;

public partial class RoomsView : UserControl
{
    public RoomsView()
    {
        InitializeComponent();
        RoomsDataGrid.LayoutUpdated += (_, _) => UpdateBlockLabels();

        DataContextChanged += (_, args) =>
        {
            if (args.OldValue is RoomsViewModel oldVm)
                oldVm.PropertyChanged -= Vm_PropertyChanged;

            if (args.NewValue is RoomsViewModel vm)
            {
                // Sammel-Löschen bestätigen lassen (Löschen ist nicht rückgängig machbar).
                vm.ConfirmBulkDelete = count => StyledMessageDialog.ShowConfirmation(
                    $"{count} Räume wirklich löschen?", "Auswahl löschen", Window.GetWindow(this));

                // Kästchen-Spalte an den (z. B. nach Anlagen-Wechsel) aktuellen Modus angleichen.
                vm.PropertyChanged += Vm_PropertyChanged;
                AnimateCheckColumn(vm.IsSelectionMode);
            }
        };
    }

    // ── Auswahl-Modus: Kästchen-Spalte animiert ein-/ausgleiten lassen ──────

    /// <summary>Animierbare Hilfsbreite; der Callback schreibt sie in die Kästchen-Spalte,
    /// wodurch die Zeilen sichtbar nach rechts/links gleiten.</summary>
    public static readonly DependencyProperty CheckColumnWidthProperty = DependencyProperty.Register(
        nameof(CheckColumnWidth), typeof(double), typeof(RoomsView),
        new PropertyMetadata(0d, static (d, e) =>
        {
            if (d is RoomsView view)
                view.CheckColumn.Width = new DataGridLength((double)e.NewValue);
        }));

    public double CheckColumnWidth
    {
        get => (double)GetValue(CheckColumnWidthProperty);
        set => SetValue(CheckColumnWidthProperty, value);
    }

    private void AnimateCheckColumn(bool show)
    {
        var anim = new DoubleAnimation(show ? 30 : 0, TimeSpan.FromMilliseconds(180))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        BeginAnimation(CheckColumnWidthProperty, anim);
    }

    private void Vm_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(RoomsViewModel.IsSelectionMode) && sender is RoomsViewModel vm)
            AnimateCheckColumn(vm.IsSelectionMode);
    }

    // ── Blocklabels „Eingabe | Berechnungen" unter dem Spalten-Header ────────

    private DataGridColumnHeader? _calcStartHeader;

    /// <summary>
    /// Heftet die Blocklabels direkt unter den grauen Spalten-Header, links bzw.
    /// rechts der Trennlinie des Berechnungsblocks (linke Kante von CalcStartColumn).
    /// Läuft bei jedem Layout-Durchlauf, damit die Labels bei Spalten-Resize,
    /// horizontalem Scrollen und Ein-/Ausblenden immer exakt an der Linie sitzen.
    /// </summary>
    private void UpdateBlockLabels()
    {
        if (CalcStartColumn.Visibility != Visibility.Visible)
        {
            HideBlockLabels();
            return;
        }

        // Header-Element der Ankerspalte suchen (gecacht; nach Ein-/Ausblenden neu suchen).
        var header = _calcStartHeader;
        if (header is null || header.Column != CalcStartColumn || PresentationSource.FromVisual(header) is null)
            _calcStartHeader = header = FindDescendant<DataGridColumnHeader>(RoomsDataGrid, h => h.Column == CalcStartColumn);

        if (header is null || !header.IsVisible)
        {
            HideBlockLabels();
            return;
        }

        Point lineBottom;
        try
        {
            lineBottom = header.TransformToVisual(BlockLabelCanvas).Transform(new Point(0, header.ActualHeight));
        }
        catch (InvalidOperationException)
        {
            HideBlockLabels();
            return;
        }

        // Trennlinie unter die eingefrorenen Spalten gescrollt → ausblenden.
        double frozenRight = 0;
        for (int i = 0; i < RoomsDataGrid.FrozenColumnCount && i < RoomsDataGrid.Columns.Count; i++)
            frozenRight += RoomsDataGrid.Columns[i].ActualWidth;
        if (lineBottom.X <= frozenRight + 4)
        {
            HideBlockLabels();
            return;
        }

        double y = lineBottom.Y + 2;

        Canvas.SetLeft(CalcBlockLabel, lineBottom.X + 4);
        Canvas.SetTop(CalcBlockLabel, y);
        CalcBlockLabel.Visibility = Visibility.Visible;

        // „Eingabe" endet links der Linie; beim allerersten Durchlauf ist ActualWidth
        // noch 0 — der nächste Layout-Durchlauf korrigiert die Position sofort.
        Canvas.SetLeft(InputBlockLabel, lineBottom.X - InputBlockLabel.ActualWidth - 6);
        Canvas.SetTop(InputBlockLabel, y);
        InputBlockLabel.Visibility = Visibility.Visible;
    }

    private void HideBlockLabels()
    {
        InputBlockLabel.Visibility = Visibility.Collapsed;
        CalcBlockLabel.Visibility = Visibility.Collapsed;
    }

    private static T? FindDescendant<T>(DependencyObject root, Func<T, bool> predicate) where T : DependencyObject
    {
        int count = VisualTreeHelper.GetChildrenCount(root);
        for (int i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T match && predicate(match)) return match;
            if (FindDescendant(child, predicate) is { } found) return found;
        }
        return null;
    }

    /// <summary>
    /// Verhindert das ungewollte horizontale Wegscrollen beim Ein-/Ausklappen einer Gruppe.
    /// Der Gruppen-Header (Expander-ToggleButton) ist so breit wie ALLE Spalten zusammen; beim
    /// Fokussieren zieht WPF ihn per BringIntoView nach rechts ins Bild und die Tabelle springt
    /// ganz nach rechts. Wir unterdrücken das nur für die Gruppen-Chrome – BringIntoView für echte
    /// Zellen (z. B. Tastatur-Navigation zu einer Spalte rechts) bleibt erhalten.
    /// </summary>
    private void GroupExpander_RequestBringIntoView(object sender, RequestBringIntoViewEventArgs e)
    {
        if (e.TargetObject is DependencyObject target && FindAncestor<DataGridCell>(target) is null)
            e.Handled = true;
    }

    private static T? FindAncestor<T>(DependencyObject? current) where T : DependencyObject
    {
        while (current is not null)
        {
            if (current is T match) return match;
            current = current is System.Windows.Media.Visual or System.Windows.Media.Media3D.Visual3D
                ? System.Windows.Media.VisualTreeHelper.GetParent(current)
                : LogicalTreeHelper.GetParent(current);
        }
        return null;
    }

    // ── Inline-Zahleneingabe in der Tabelle ─────────────────────────────────

    /// <summary>Nur Ziffern, Dezimaltrenner und Minus in den Zahlen-Eingabefeldern zulassen.</summary>
    private void InputBox_PreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        foreach (var ch in e.Text)
        {
            if (!char.IsDigit(ch) && ch != ',' && ch != '.' && ch != '-')
            {
                e.Handled = true;
                return;
            }
        }
    }

    /// <summary>Beim Fokussieren den ganzen Inhalt markieren, damit Tippen den Wert überschreibt.</summary>
    private void InputBox_GotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (sender is TextBox tb) tb.SelectAll();
    }

    /// <summary>Enter = gleiche Spalte eine Zeile tiefer (Excel-Stil) für zügige Eingabe.</summary>
    private void InputBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        if (sender is not TextBox tb) return;

        var cell = FindAncestor<DataGridCell>(tb);
        var row = FindAncestor<DataGridRow>(tb);
        if (cell is null || row is null) return;

        e.Handled = true;

        // Geänderte Eingabe sofort übernehmen (Binding ist LostFocus-getriggert). Ein unberührtes
        // Feld bleibt, wie es ist: Es zeigt den Wert gerundet an, und die Eingabetaste dient hier
        // auch nur zum Weiterspringen – der angezeigte Text darf dabei nicht zum Wert werden.
        if (tb.GetBindingExpression(TextBox.TextProperty) is { IsDirty: true } ausdruck)
            ausdruck.UpdateSource();

        var column = cell.Column;
        int itemIndex = RoomsDataGrid.Items.IndexOf(row.Item);
        int nextIndex = itemIndex + 1;
        if (itemIndex < 0 || nextIndex >= RoomsDataGrid.Items.Count) return;

        var nextItem = RoomsDataGrid.Items[nextIndex];
        RoomsDataGrid.ScrollIntoView(nextItem, column);

        // Nach dem Layout den Editor in derselben Spalte der nächsten Zeile fokussieren.
        Dispatcher.BeginInvoke(new System.Action(() =>
        {
            if (RoomsDataGrid.ItemContainerGenerator.ContainerFromItem(nextItem) is not DataGridRow nextRow) return;
            var nextCell = GetCellForColumn(nextRow, column);
            var editor = FindDescendant<TextBox>(nextCell);
            if (editor != null) { editor.Focus(); editor.SelectAll(); }
        }), System.Windows.Threading.DispatcherPriority.Background);
    }

    /// <summary>Schnell-Erfassung: Name + Enter legt sofort einen Raum an, Fokus bleibt für den nächsten.</summary>
    private void QuickAddBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        if (sender is not TextBox tb) return;
        if (DataContext is not RoomsViewModel vm) return;

        e.Handled = true;
        if (string.IsNullOrWhiteSpace(tb.Text)) return;

        var room = vm.QuickAddRoom(tb.Text);
        tb.Clear();
        tb.Focus();
        RoomsDataGrid.ScrollIntoView(room);
    }

    private static DataGridCell? GetCellForColumn(DataGridRow row, DataGridColumn column)
    {
        var presenter = FindDescendant<System.Windows.Controls.Primitives.DataGridCellsPresenter>(row);
        if (presenter is null) return null;
        for (int i = 0; i < presenter.Items.Count; i++)
        {
            if (presenter.ItemContainerGenerator.ContainerFromIndex(i) is DataGridCell c && c.Column == column)
                return c;
        }
        return null;
    }

    private static T? FindDescendant<T>(DependencyObject? root) where T : DependencyObject
    {
        if (root is null) return null;
        int count = System.Windows.Media.VisualTreeHelper.GetChildrenCount(root);
        for (int i = 0; i < count; i++)
        {
            var child = System.Windows.Media.VisualTreeHelper.GetChild(root, i);
            if (child is T t) return t;
            var sub = FindDescendant<T>(child);
            if (sub is not null) return sub;
        }
        return null;
    }

    private void RoomsDataGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        // Doppelklick klappt das Detail-Panel unter der Tabelle auf (statt eines separaten Fensters).
        if (DataContext is RoomsViewModel vm && vm.SelectedRoom != null)
            vm.IsDetailExpanded = true;
    }

    private void RoomsDataGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (DataContext is not RoomsViewModel vm) return;

        vm.SelectedRooms.Clear();
        foreach (var item in RoomsDataGrid.SelectedItems)
            if (item is RoomRowViewModel r)
                vm.SelectedRooms.Add(r);
    }

    // ── Drag & Drop: Räume per Griff-Spalte in Bereiche/Geschosse verschieben ─

    private const string RoomsDragFormat = "vcalc/rooms";
    private Point? _dragStart;
    private ScrollViewer? _gridScrollViewer;

    private void DragGrip_MouseDown(object sender, MouseButtonEventArgs e)
    {
        // Nur Startpunkt merken — der Klick läuft normal weiter, damit das DataGrid
        // die Zeilen-Selektion übernimmt (inkl. Strg/Shift-Mehrfachauswahl).
        _dragStart = e.GetPosition(RoomsDataGrid);
    }

    private void DragGrip_MouseMove(object sender, MouseEventArgs e)
    {
        if (_dragStart is not { } start) return;
        if (e.LeftButton != MouseButtonState.Pressed) { _dragStart = null; return; }

        var pos = e.GetPosition(RoomsDataGrid);
        if (Math.Abs(pos.X - start.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(pos.Y - start.Y) < SystemParameters.MinimumVerticalDragDistance)
            return;

        _dragStart = null;
        if (DataContext is not RoomsViewModel vm) return;
        if (FindAncestor<DataGridRow>((DependencyObject)sender)?.Item is not RoomRowViewModel gripRoom) return;

        // Gezogen werden die angehakten Räume; ist die angefasste Zeile nicht angehakt, nur diese.
        var rooms = gripRoom.IsChecked
            ? vm.Rooms.Where(r => r.IsChecked).ToList()
            : new List<RoomRowViewModel> { gripRoom };

        DragDrop.DoDragDrop(RoomsDataGrid, new DataObject(RoomsDragFormat, rooms), DragDropEffects.Move);
    }

    private void GroupHeader_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(RoomsDragFormat) ? DragDropEffects.Move : DragDropEffects.None;
        if (e.Effects == DragDropEffects.Move && sender is DockPanel panel)
            panel.Background = TryFindResource("PrimaryLight") as Brush ?? Brushes.LightSteelBlue;
        e.Handled = true;
    }

    private void GroupHeader_DragLeave(object sender, DragEventArgs e)
    {
        if (sender is DockPanel panel) panel.Background = Brushes.Transparent;
    }

    private void GroupHeader_Drop(object sender, DragEventArgs e)
    {
        e.Handled = true;
        if (sender is not DockPanel panel) return;
        panel.Background = Brushes.Transparent;

        if (DataContext is not RoomsViewModel vm) return;
        if (e.Data.GetData(RoomsDragFormat) is not List<RoomRowViewModel> rooms || rooms.Count == 0) return;
        if (panel.DataContext is not CollectionViewGroup group) return;

        // Bereich = Gruppenname (Rohwert, leer = „ohne Bereich"); Geschoss aus einem
        // Gruppen-Mitglied, da CollectionViewGroup die Eltern-Gruppe nicht kennt.
        var bereich = group.Name as string ?? "";
        var geschoss = group.Items.OfType<RoomRowViewModel>().FirstOrDefault()?.Geschoss;
        if (geschoss is null) return;

        vm.MoveRooms(rooms, geschoss, bereich);
    }

    /// <summary>Gruppen-Dot: hakt alle Räume der Gruppe an bzw. alle ab (wenn schon alle
    /// angehakt waren). Unterdrückt das eigene CheckBox-Toggle — der angezeigte Zustand
    /// kommt ausschliesslich aus dem GroupAllCheckedConverter-Binding.</summary>
    private void GroupCheck_PreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (sender is not FrameworkElement fe || fe.DataContext is not CollectionViewGroup group) return;

        var rooms = group.Items.OfType<RoomRowViewModel>().ToList();
        if (rooms.Count == 0) return;

        bool alleAngehakt = rooms.All(r => r.IsChecked);
        foreach (var r in rooms)
            r.IsChecked = !alleAngehakt;
    }

    /// <summary>„Extras": öffnet das Dropdown-Menü (CSV-Import, Bereichsverwaltung) unter dem Button.</summary>
    // ── Raumbuch ↔ Excel-Round-Trip ─────────────────────────────────────────

    private RaumbuchExcelLinkService? _excelLink;
    private RoomsViewModel? _linkedVm;

    private void ExcelLink_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not RoomsViewModel vm) return;

        _excelLink ??= new RaumbuchExcelLinkService();
        _excelLink.RowsSaved -= OnExcelRowsSaved;
        _excelLink.RowsSaved += OnExcelRowsSaved;
        // VM zum Verknüpfungszeitpunkt festhalten, damit ein späterer Anlagenwechsel
        // nicht die falschen Räume aktualisiert.
        _linkedVm = vm;

        try
        {
            _excelLink.OpenAndLink("current", vm.Rooms.ToList());
            vm.IsExcelLinked = true;
        }
        catch (System.Exception ex)
        {
            StyledMessageDialog.ShowWarning(
                $"Die Tabelle konnte nicht in Excel geöffnet werden:\n{ex.Message}",
                "In Excel bearbeiten", Window.GetWindow(this));
        }
    }

    private void OnExcelRowsSaved(System.Collections.Generic.IReadOnlyList<RaumbuchExcelRow> rows)
    {
        // Läuft bereits auf dem UI-Thread (der Service marshallt via Dispatcher).
        _linkedVm?.UpsertRoomsFromExcel(rows);
    }

    private void ExcelUnlink_Click(object sender, RoutedEventArgs e)
    {
        _excelLink?.Unlink();
        if (_linkedVm is not null) _linkedVm.IsExcelLinked = false;
        _linkedVm = null;
    }

    private void Extras_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button button && button.ContextMenu is { } menu)
        {
            menu.PlacementTarget = button;
            menu.Placement = PlacementMode.Bottom;
            menu.IsOpen = true;
        }
    }

    private void RoomsDataGrid_DragOver(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(RoomsDragFormat))
        {
            e.Effects = DragDropEffects.None;
            e.Handled = true;
            return;
        }

        AutoScrollDuringDrag(e);

        var targetRow = FindAncestor<DataGridRow>(e.OriginalSource as DependencyObject);
        e.Effects = targetRow?.Item is RoomRowViewModel ? DragDropEffects.Move : DragDropEffects.None;
        e.Handled = true;
    }

    private void RoomsDataGrid_Drop(object sender, DragEventArgs e)
    {
        e.Handled = true;
        if (DataContext is not RoomsViewModel vm) return;
        if (e.Data.GetData(RoomsDragFormat) is not List<RoomRowViewModel> rooms || rooms.Count == 0) return;
        if (FindAncestor<DataGridRow>(e.OriginalSource as DependencyObject)?.Item is not RoomRowViewModel target) return;
        if (rooms.Contains(target)) return; // Drop auf eine gezogene Zeile: nichts zu tun

        // Gezogene Räume übernehmen Geschoss + Bereich der Ziel-Zeile.
        vm.MoveRooms(rooms, target.Geschoss, target.Bereich);
    }

    /// <summary>Beim Ziehen nahe der Ober-/Unterkante weiterscrollen (lange, virtualisierte Liste).</summary>
    private void AutoScrollDuringDrag(DragEventArgs e)
    {
        _gridScrollViewer ??= FindDescendant<ScrollViewer>(RoomsDataGrid);
        if (_gridScrollViewer is null) return;

        const double edge = 36, step = 24;
        var y = e.GetPosition(RoomsDataGrid).Y;
        if (y < edge)
            _gridScrollViewer.ScrollToVerticalOffset(_gridScrollViewer.VerticalOffset - step);
        else if (y > RoomsDataGrid.ActualHeight - edge)
            _gridScrollViewer.ScrollToVerticalOffset(_gridScrollViewer.VerticalOffset + step);
    }

    private void BulkEdit_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not RoomsViewModel vm) return;

        // Zentrale Ziel-Weiche: im Auswahl-Modus die angehakten Räume, sonst Grid-Selektion.
        var targets = vm.ActionTargets();

        if (targets.Count == 0)
        {
            MessageBox.Show("Bitte zuerst einen oder mehrere Räume markieren.",
                "Auf Auswahl anwenden", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var dlgVm = new RoomBulkEditViewModel(targets.Count, vm.Nutzungsarten, vm.BereichAuswahl);
        var dlg = new RoomBulkEditDialog(dlgVm) { Owner = Window.GetWindow(this) };
        if (dlg.ShowDialog() == true)
            vm.ApplyBulkEdit(targets, dlgVm.NutzungResult, dlgVm.GeschossResult, dlgVm.BereichResult);
    }

    private void ManageBereiche_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not RoomsViewModel vm) return;

        var dlgVm = new BereichVerwaltenViewModel(vm.Bereiche);
        var dlg = new BereichVerwaltenDialog(dlgVm) { Owner = Window.GetWindow(this) };
        if (dlg.ShowDialog() == true)
            vm.ApplyBereichManagement(dlgVm.FinalList, dlgVm.Renames, dlgVm.Removed);
    }

    private void VolumenAusHoehe_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not RoomsViewModel vm) return;

        const string titel = "Volumen aus lichter Höhe";
        var fenster = Window.GetWindow(this);
        var neu = vm.VolumenAusLichterHoehe();
        if (neu.Count == 0)
        {
            StyledMessageDialog.ShowInfo(
                "Kein Volumen zu ändern. Gerechnet wird bei Räumen mit einer Fläche und einem Geschoss, "
                + "für das in den Projektdaten eine lichte Höhe steht.", titel, fenster);
            return;
        }

        var bleiben = vm.Rooms.Count - neu.Count;
        var frage = (neu.Count == 1 ? "1 Raum bekommt" : $"{neu.Count} Räume bekommen")
            + " das Volumen Fläche × lichte Höhe des Geschosses. Bisherige Werte werden ersetzt."
            + (bleiben == 0 ? "" : bleiben == 1 ? "\n\n1 Raum bleibt unverändert." : $"\n\n{bleiben} Räume bleiben unverändert.");
        if (!StyledMessageDialog.ShowConfirmation(frage, titel, fenster)) return;

        foreach (var (raum, volumen) in neu)
            raum.RoomVolume_m3 = volumen;
    }

    private void ImportCsv_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not RoomsViewModel vm) return;

        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "CSV/Text (*.csv;*.txt)|*.csv;*.txt|Alle Dateien (*.*)|*.*",
            Title = "Räume importieren",
        };
        if (dlg.ShowDialog() != true) return;

        try
        {
            var text = System.IO.File.ReadAllText(dlg.FileName);
            vm.ImportRooms(Lueftungstool.Wpf.Services.Rooms.RoomImportParser.Parse(text));
        }
        catch (System.Exception ex)
        {
            MessageBox.Show($"Import fehlgeschlagen: {ex.Message}", "Import",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    // Spalten-Sortierung: bei aktiver Gruppierung bleiben Geschoss/Bereich führende
    // Sortierkriterien, damit die Gruppenreihenfolge stabil bleibt.
    private void RoomsDataGrid_Sorting(object sender, DataGridSortingEventArgs e)
    {
        if (DataContext is not RoomsViewModel vm) return;

        var path = e.Column.SortMemberPath;
        if (string.IsNullOrEmpty(path)) return;

        var direction = e.Column.SortDirection != ListSortDirection.Ascending
            ? ListSortDirection.Ascending
            : ListSortDirection.Descending;

        foreach (var c in RoomsDataGrid.Columns)
            c.SortDirection = null;
        e.Column.SortDirection = direction;

        vm.ApplyColumnSort(path, direction);
        e.Handled = true;
    }

}
