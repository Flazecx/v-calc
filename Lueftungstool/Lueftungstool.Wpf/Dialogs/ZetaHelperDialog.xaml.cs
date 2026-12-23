using Lueftungstool.Wpf.ViewModels;
using System.Windows;

namespace Lueftungstool.Wpf.Dialogs;

public partial class ZetaHelperDialog : DialogBase
{
    public double ResultZeta { get; private set; }

    public ZetaHelperDialog()
    {
        InitializeComponent();
        DataContext = new ZetaHelperViewModel();
    }

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is ZetaHelperViewModel vm)
            ResultZeta = vm.TotalZeta;

        DialogResult = true;
        Close();
    }
}
