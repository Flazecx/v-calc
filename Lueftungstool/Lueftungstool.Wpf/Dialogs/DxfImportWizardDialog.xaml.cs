using Lueftungstool.Wpf.ViewModels.FloorPlan;
using System.Windows;

namespace Lueftungstool.Wpf.Dialogs;

public partial class DxfImportWizardDialog : DialogBase
{
    public DxfImportWizardViewModel ViewModel { get; }

    public DxfImportWizardDialog(DxfImportWizardViewModel vm)
    {
        ViewModel = vm;
        DataContext = vm;
        InitializeComponent();
    }

    private void Finish_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
        Close();
    }

    private void ScaleMm_Click(object sender, RoutedEventArgs e) => ViewModel.UnitScaleToMm = 1.0;
    private void ScaleCm_Click(object sender, RoutedEventArgs e) => ViewModel.UnitScaleToMm = 10.0;
    private void ScaleM_Click(object sender, RoutedEventArgs e) => ViewModel.UnitScaleToMm = 1000.0;
    private void ScaleInch_Click(object sender, RoutedEventArgs e) => ViewModel.UnitScaleToMm = 25.4;
    private void ScaleFoot_Click(object sender, RoutedEventArgs e) => ViewModel.UnitScaleToMm = 304.8;
}
