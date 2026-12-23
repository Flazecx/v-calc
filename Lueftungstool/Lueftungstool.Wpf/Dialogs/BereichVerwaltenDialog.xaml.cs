using Lueftungstool.Wpf.Dialogs;
using Lueftungstool.Wpf.ViewModels;
using System.Windows;

namespace Lueftungstool.Wpf.Views;

public partial class BereichVerwaltenDialog : DialogBase
{
    private readonly BereichVerwaltenViewModel _vm;

    public BereichVerwaltenDialog(BereichVerwaltenViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
    }

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        if (!_vm.Validate(out var error))
        {
            MessageBox.Show(error, "Bereiche verwalten",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        DialogResult = true;
        Close();
    }
}
