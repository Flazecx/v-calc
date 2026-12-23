using Lueftungstool.Wpf.Dialogs;
using Lueftungstool.Wpf.ViewModels;
using System.Windows;
using System.Windows.Controls;

namespace Lueftungstool.Wpf.Views;

public partial class SystemSizingView : UserControl
{
    public SystemSizingView()
    {
        InitializeComponent();
        DataContextChanged += (_, args) =>
        {
            if (args.NewValue is SystemSizingViewModel vm)
                vm.Rueckfrage = (text, titel) => StyledMessageDialog.ShowConfirmation(text, titel, Window.GetWindow(this));
        };
    }
}
