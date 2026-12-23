using System.Windows;

namespace Lueftungstool.Wpf.Dialogs;

public partial class PersonendatenDialog : DialogBase
{
    public PersonendatenDialog()
    {
        InitializeComponent();
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
