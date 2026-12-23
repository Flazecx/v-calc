using Lueftungstool.Wpf.ViewModels.Tender;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace Lueftungstool.Wpf.Views.Tender;

/// <summary>
/// Vorblätter-Tab (Kapitel "Ausschreibung"): Master-Detail-Editor —
/// links die Kapitelliste, rechts die bearbeitbaren Felder des gewählten Kapitels.
/// </summary>
public partial class VorblaetterView : UserControl
{
    public VorblaetterView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.OldValue is VorblaetterViewModel oldVm)
            oldVm.RequestTitleFocus -= OnRequestTitleFocus;
        if (e.NewValue is VorblaetterViewModel newVm)
            newVm.RequestTitleFocus += OnRequestTitleFocus;
    }

    private void OnRequestTitleFocus(object? sender, System.EventArgs e)
    {
        // Nach dem Layout-Pass fokussieren — das Titelfeld wird durch die
        // Kapitel-Selektion gerade erst sichtbar.
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            if (TitleEditor.IsVisible)
            {
                TitleEditor.Focus();
                TitleEditor.SelectAll();
            }
        });
    }
}
