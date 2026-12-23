using System.Windows;

using Lueftungstool.Wpf.Dialogs;

namespace Lueftungstool.Wpf.Views;

/// <summary>
/// Dialog for reviewing imported material positions.
/// Allows users to accept or reject imported positions before
/// they are included in the authoritative material list.
/// </summary>
public partial class MaterialImportReviewDialog : DialogBase
{
    public MaterialImportReviewDialog()
    {
        InitializeComponent();
    }

    private void OnOkClick(object sender, RoutedEventArgs e)
    {
        var vm = DataContext as ViewModels.MaterialImportReviewViewModel;
        if (vm != null && vm.IsConfirmed)
        {
            DialogResult = true;
            Close();
        }
    }

    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
