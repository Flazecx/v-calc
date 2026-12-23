using System.Windows;

namespace Lueftungstool.Wpf.Dialogs;

public partial class ApparateBibliothekDialog : DialogBase
{
    public ApparateBibliothekDialog()
    {
        InitializeComponent();
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
