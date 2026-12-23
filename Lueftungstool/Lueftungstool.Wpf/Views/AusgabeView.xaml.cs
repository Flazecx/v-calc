using System.Windows;
using System.Windows.Controls;
using Lueftungstool.Wpf.Dialogs;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Wpf.Views;

public partial class AusgabeView : UserControl
{
    public AusgabeView()
    {
        InitializeComponent();
    }

    private SchemaViewModel? GetSchema()
    {
        return (DataContext as FunctionAndControlViewModel)?.Schema;
    }

    /// <summary>Inhaltsverzeichnis-Klick: zum angeklickten Kapitel scrollen.</summary>
    private void TocEntry_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: FunctionBlockViewModel block })
            return;

        int index = DocItems.Items.IndexOf(block);
        if (index < 0) return;

        if (DocItems.ItemContainerGenerator.ContainerFromIndex(index) is FrameworkElement container)
            container.BringIntoView();
    }

    private void IoDataGrid_CellEditEnding(object sender, DataGridCellEditEndingEventArgs e)
    {
        if (e.EditAction != DataGridEditAction.Commit) return;
        if (e.Row.Item is not IoEntry entry) return;

        Dispatcher.BeginInvoke(new System.Action(() =>
        {
            GetSchema()?.RecordIoEntryFieldOverride(entry);
        }));
    }

    private void IoDataGrid_ContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        if (IoDataGrid.SelectedItem is not IoEntry entry)
        {
            e.Handled = true;
            return;
        }

        var menu = new ContextMenu();

        if (!entry.IsDeactivated)
        {
            var deactivate = new MenuItem { Header = "Deaktivieren" };
            deactivate.Click += (_, _) => GetSchema()?.DeactivateIoEntry(entry);
            menu.Items.Add(deactivate);
        }
        else
        {
            var reactivate = new MenuItem { Header = "Reaktivieren" };
            reactivate.Click += (_, _) => GetSchema()?.ReactivateIoEntry(entry);
            menu.Items.Add(reactivate);
        }

        if (entry.Origin == IoEntryOrigin.Overridden)
        {
            menu.Items.Add(new Separator());
            var reset = new MenuItem { Header = "Übersteuerungen zurücksetzen" };
            reset.Click += (_, _) => GetSchema()?.ResetIoEntryOverride(entry);
            menu.Items.Add(reset);
        }

        if (entry.Origin == IoEntryOrigin.ManuallyAdded)
        {
            menu.Items.Add(new Separator());
            var delete = new MenuItem { Header = "Löschen" };
            delete.Click += (_, _) => GetSchema()?.RemoveManualIoEntry(entry.Id);
            menu.Items.Add(delete);
        }

        IoDataGrid.ContextMenu = menu;
    }

    private void AddManualIoEntry_Click(object sender, RoutedEventArgs e)
    {
        var schema = GetSchema();
        if (schema == null) return;

        var dialog = new IoEntryAddDialog();
        dialog.Owner = Window.GetWindow(this);
        if (dialog.ShowDialog() == true && dialog.Result is { } entry)
        {
            schema.AddManualIoEntry(entry);
        }
    }
}
