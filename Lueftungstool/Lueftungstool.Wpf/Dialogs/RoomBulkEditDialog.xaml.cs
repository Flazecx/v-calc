using Lueftungstool.Wpf.Dialogs;
using Lueftungstool.Wpf.ViewModels;
using System.Windows;

namespace Lueftungstool.Wpf.Views;

public partial class RoomBulkEditDialog : DialogBase
{
    public RoomBulkEditDialog(RoomBulkEditViewModel vm)
    {
        InitializeComponent();
        DataContext = vm;
    }

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
        Close();
    }
}
