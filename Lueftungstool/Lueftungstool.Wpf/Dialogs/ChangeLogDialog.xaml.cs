using System.Windows;
using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Wpf.Dialogs;

/// <summary>
/// Zeigt das projektbezogene Änderungsprotokoll (Issue #432) als Tabelle:
/// Name · Datum/Uhrzeit · Tab · Feld/Änderung · Wert alt · Wert neu.
/// Erreichbar über das Icon neben der Glocke.
/// </summary>
public partial class ChangeLogDialog : DialogBase
{
    public ChangeLogDialog(ChangeLogViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }

    private void BtnClear_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is ChangeLogViewModel vm)
            vm.ClearCommand.Execute(null);
    }

    private void BtnClose_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
        Close();
    }
}
