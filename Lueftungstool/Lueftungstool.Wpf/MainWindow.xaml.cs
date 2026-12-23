using Lueftungstool.Wpf.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
namespace Lueftungstool.Wpf;
public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        DataContext = App.Services.GetRequiredService<MainViewModel>();

        // Kleine Laptops (z. B. 1366×768, oft mit 125–150 % DPI): nie grösser
        // als die Arbeitsfläche öffnen und auf knappen Bildschirmen direkt
        // maximiert starten, sonst liegt die Statusleiste unter der Taskleiste.
        var work = SystemParameters.WorkArea;
        MinWidth = Math.Min(1000, work.Width);
        MinHeight = Math.Min(620, work.Height);
        if (Width > work.Width) Width = work.Width;
        if (Height > work.Height) Height = work.Height;
        if (work.Width <= 1400 || work.Height <= 860)
            WindowState = WindowState.Maximized;

        Closing += MainWindow_Closing;
    }

    /// <summary>
    /// Schliessen des Hauptfensters: Bei ungespeicherten Änderungen wird nachgefragt; «Abbrechen»
    /// lässt das Fenster offen.
    /// </summary>
    private void MainWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (Vm is { } vm && !vm.SchliessenErlaubt())
            e.Cancel = true;
    }

    private MainViewModel? Vm => DataContext as MainViewModel;

    // ── Schema: DXF-Export (Button im Schema-Tab-Header neben "Anlage: …") ──
    private void ExportSchemaDxf_Click(object sender, RoutedEventArgs e)
    {
        var schema = Vm?.Schema;
        if (schema is null) return;

        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Schema als DXF exportieren",
            Filter = "DXF-Dateien (*.dxf)|*.dxf",
            DefaultExt = ".dxf",
            FileName = "Schema",
        };
        Services.StartOrdner.FuerExport(dlg);

        if (dlg.ShowDialog() != true) return;

        try
        {
            var exporter = new Lueftungstool.Wpf.Services.Schema.DxfExportService();
            var meta = new Lueftungstool.Wpf.Services.Schema.SchemaDxfMeta(
                ProjektName:    Vm?.AnlagenInfo?.ProjektName,
                Anlage:         Vm?.CurrentAnlageName,
                Standort:       Vm?.AnlagenInfo?.AnlagenStandort,
                Sachbearbeiter: Vm?.AnlagenInfo?.Sachbearbeiter,
                Datum:          System.DateTime.Now.ToString("dd.MM.yyyy"),
                Massstab:       null);
            exporter.Export(schema, dlg.FileName, meta);
            MessageBox.Show($"DXF-Datei erfolgreich gespeichert:\n{dlg.FileName}",
                "Export erfolgreich", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (System.Exception ex)
        {
            MessageBox.Show($"Fehler beim DXF-Export:\n{ex.Message}",
                "Export fehlgeschlagen", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    // ── Schnellsuche / Befehlspalette (Ctrl+K) ──────────────────────────────

    private void QuickSearchOverlay_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.NewValue is true)
        {
            // Nach dem Einblenden den Suchfeld-Fokus setzen (Layout muss erst stehen).
            Dispatcher.InvokeAsync(() =>
            {
                QuickSearchBox.Focus();
                QuickSearchBox.SelectAll();
            });
        }
    }

    private void QuickSearchBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        var qs = Vm?.QuickSearch;
        if (qs is null) return;

        switch (e.Key)
        {
            case Key.Down:   qs.MoveSelection(1);  e.Handled = true; break;
            case Key.Up:     qs.MoveSelection(-1); e.Handled = true; break;
            case Key.Enter:  qs.ActivateSelected(); e.Handled = true; break;
            case Key.Escape: qs.Close();            e.Handled = true; break;
        }
    }

    private void QuickSearchList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        => Vm?.QuickSearch.ActivateSelected();

    private void QuickSearch_BackgroundClick(object sender, MouseButtonEventArgs e)
        => Vm?.QuickSearch.Close();

    private static readonly Regex _rxPercent = new(@"^[0-9\.,]+$");
    private static readonly Regex _rxNumber = new(@"^[0-9\.,-]+$");

    private void PercentOnly_PreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        if (sender is not TextBox tb) return;

        if (!_rxPercent.IsMatch(e.Text)) { e.Handled = true; return; }

        if (e.Text is "." or ",")
            if (tb.Text.Contains('.') || tb.Text.Contains(','))
                e.Handled = true;
    }

    private void PercentOnly_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Space) e.Handled = true;
    }

    private void PercentOnly_Pasting(object sender, DataObjectPastingEventArgs e)
    {
        if (!e.SourceDataObject.GetDataPresent(DataFormats.Text, true))
        { e.CancelCommand(); return; }

        var paste = (e.SourceDataObject.GetData(DataFormats.Text) as string ?? "").Trim();
        if (paste.Length == 0) return;

        if (!Regex.IsMatch(paste, @"^[0-9\.,]+$")) { e.CancelCommand(); return; }

        int dots = 0, commas = 0;
        foreach (var c in paste) { if (c == '.') dots++; else if (c == ',') commas++; }
        if (dots + commas > 1) e.CancelCommand();
    }

    private void NumberOnly_PreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        if (sender is not TextBox tb) return;

        if (!_rxNumber.IsMatch(e.Text)) { e.Handled = true; return; }

        if (e.Text.Contains('-'))
        {
            if (tb.SelectionStart != 0 || tb.Text.Contains('-'))
            { e.Handled = true; return; }
        }

        if (e.Text is "." or ",")
            if (tb.Text.Contains('.') || tb.Text.Contains(','))
                e.Handled = true;
    }

    private void NumberOnly_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        // Steuer-/Navigationskeys erlauben
        if (e.Key is Key.Back or Key.Delete or Key.Tab or Key.Enter or Key.Left or Key.Right or Key.Home or Key.End)
            return;

        // Ctrl-Kombinationen (Copy/Paste etc.)
        if ((Keyboard.Modifiers & ModifierKeys.Control) != 0)
            return;

        // NumPad-Ziffern erlauben (NumLock an)
        if (e.Key >= Key.NumPad0 && e.Key <= Key.NumPad9)
            return;

        // normale Ziffern erlauben
        if (e.Key >= Key.D0 && e.Key <= Key.D9)
            return;

        // Dezimaltrennzeichen: numpad decimal / punkt / komma
        if (e.Key is Key.Decimal or Key.OemPeriod or Key.OemComma)
            return;

        // Alles andere blocken (z.B. Space)
        e.Handled = true;
    }



    private void NumberOnly_Pasting(object sender, DataObjectPastingEventArgs e)
    {
        if (!e.SourceDataObject.GetDataPresent(DataFormats.Text, true))
        { e.CancelCommand(); return; }

        var paste = (e.SourceDataObject.GetData(DataFormats.Text) as string ?? "").Trim();
        if (paste.Length == 0) return;

        if (!Regex.IsMatch(paste, @"^[0-9\.,-]+$")) { e.CancelCommand(); return; }

        int dots = 0, commas = 0;
        foreach (var c in paste) { if (c == '.') dots++; else if (c == ',') commas++; }
        if (dots + commas > 1) e.CancelCommand();
    }

    private void GeschosseGrid_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (sender is not DataGrid dg) return;

        // Enter soll wie Tab zur nächsten Zelle springen
        if (e.Key == Key.Enter)
        {
            e.Handled = true;

            // Edit sauber übernehmen
            dg.CommitEdit(DataGridEditingUnit.Cell, true);
            dg.CommitEdit(DataGridEditingUnit.Row, true);

            // Fokus zur nächsten Zelle
            dg.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next));
        }
    }

    private void SchemaView_Loaded(object sender, RoutedEventArgs e)
    {

    }
    private void TableTextBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;

        e.Handled = true;
        if (sender is UIElement el)
            el.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next));
    }

    private void PressureView_Loaded(object sender, RoutedEventArgs e)
    {

    }

    private void RecentProjects_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is not ListBox lb || lb.SelectedItem is null) return;

        // Ensure the double-click hit a ListBoxItem, not empty space
        if (e.OriginalSource is DependencyObject source &&
            FindVisualParent<ListBoxItem>(source) != null &&
            DataContext is MainViewModel vm &&
            vm.OpenSelectedRecentProjectCommand.CanExecute(null))
        {
            vm.OpenSelectedRecentProjectCommand.Execute(null);
        }
    }

    private static T? FindVisualParent<T>(DependencyObject child) where T : DependencyObject
    {
        var current = child;
        while (current != null)
        {
            if (current is T found)
                return found;
            current = System.Windows.Media.VisualTreeHelper.GetParent(current);
        }
        return null;
    }

    private void MenuItem_Shortcuts_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Lueftungstool.Wpf.Dialogs.ShortcutsDialog { Owner = this };
        dlg.ShowDialog();
    }

    // App-weiter AI-Assistent (vormals Sub-Tab in "Funktion & Regelung").
    // Nicht-modal + Einzelinstanz, damit man parallel weiterarbeiten kann.
    private Lueftungstool.Wpf.Dialogs.AiAssistantDialog? _aiAssistant;
    private void OpenAiAssistant_Click(object sender, RoutedEventArgs e)
    {
        if (_aiAssistant != null)
        {
            _aiAssistant.Activate();
            return;
        }
        _aiAssistant = new Lueftungstool.Wpf.Dialogs.AiAssistantDialog { Owner = this };
        _aiAssistant.Closed += (_, _) => _aiAssistant = null;
        _aiAssistant.Show();
    }

    private void MenuItem_Einstellungen_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Lueftungstool.Wpf.Dialogs.SettingsDialog { Owner = this };
        dlg.ShowDialog();
    }

    // Icon neben der Glocke: Änderungsprotokoll (Issue #432).
    private void OpenChangeLog_Click(object sender, RoutedEventArgs e)
    {
        if (Vm is null) return;
        var dlg = new Lueftungstool.Wpf.Dialogs.ChangeLogDialog(Vm.ChangeLog) { Owner = this };
        dlg.ShowDialog();
    }


}

