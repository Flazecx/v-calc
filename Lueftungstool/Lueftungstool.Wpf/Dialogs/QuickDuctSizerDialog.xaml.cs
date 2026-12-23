using System.Windows;

namespace Lueftungstool.Wpf.Dialogs;

public partial class QuickDuctSizerDialog : DialogBase
{
    public QuickDuctSizerDialog()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            if (DataContext is ViewModels.QuickDuctSizerViewModel vm)
                vm.Calculate();
        };
    }
}
