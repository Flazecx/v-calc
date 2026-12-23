using Lueftungstool.Wpf.ViewModels.Tender;
using System;
using System.Windows;

using Lueftungstool.Wpf.Dialogs;

namespace Lueftungstool.Wpf.Views.Tender;

/// <summary>
/// Interaction logic for TenderCatalogPositionEditDialog.xaml.
/// Code-behind is minimal â€” all business logic lives in
/// <see cref="TenderCatalogPositionEditViewModel"/>.
/// </summary>
public partial class TenderCatalogPositionEditDialog : DialogBase
{
    public TenderCatalogPositionEditDialog(TenderCatalogPositionEditViewModel viewModel)
    {
        DataContext = viewModel;
        InitializeComponent();
        viewModel.RequestClose += OnViewModelRequestClose;
    }

    private void OnViewModelRequestClose(object? sender, EventArgs e)
    {
        if (DataContext is TenderCatalogPositionEditViewModel vm)
            DialogResult = vm.IsSaved;
        Close();
    }
}
