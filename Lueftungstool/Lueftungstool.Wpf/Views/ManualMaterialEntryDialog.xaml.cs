using Lueftungstool.Wpf.ViewModels;
using System.Windows;

using Lueftungstool.Wpf.Dialogs;

namespace Lueftungstool.Wpf.Views;

/// <summary>
/// Interaction logic for ManualMaterialEntryDialog.xaml
/// </summary>
public partial class ManualMaterialEntryDialog : DialogBase
{
    public ManualMaterialEntryViewModel ViewModel => (ManualMaterialEntryViewModel)DataContext;

    public ManualMaterialEntryDialog()
    {
        InitializeComponent();
        DataContext = new ManualMaterialEntryViewModel();
    }

    private void OnOkClick(object sender, RoutedEventArgs e)
    {
        if (ViewModel.Validate())
        {
            DialogResult = true;
            Close();
        }
        else
        {
            MessageBox.Show(
                "Bitte geben Sie mindestens eine Menge > 0 und entweder eine Bezeichnung oder Hersteller/Typ an.",
                "UngÃ¼ltige Eingabe",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
