using System.Windows;

using Lueftungstool.Wpf.Dialogs;

namespace Lueftungstool.Wpf.Views;

public partial class NutzungsdatenDialog : DialogBase
{
    public NutzungsdatenDialog()
    {
        InitializeComponent();
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
