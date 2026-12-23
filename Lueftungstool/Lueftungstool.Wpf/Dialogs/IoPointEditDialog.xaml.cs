using Lueftungstool.Wpf.ViewModels;
using System.Windows;

using Lueftungstool.Wpf.Dialogs;

namespace Lueftungstool.Wpf.Views;

public partial class IoPointEditDialog : DialogBase
{
    public IoPointEditDialog(IoPointEditViewModel vm)
    {
        InitializeComponent();
        DataContext = vm;

        Loaded += (_, __) =>
        {
            NameBox.Focus();
            NameBox.SelectAll();
        };
    }

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
        Close();
    }
}
