using Lueftungstool.Wpf.ViewModels.FloorPlan;
using System.Windows;

namespace Lueftungstool.Wpf.Dialogs;

public partial class RaumbuchReviewDialog : DialogBase
{
    public RaumbuchReviewViewModel ViewModel { get; }

    public RaumbuchReviewDialog(RaumbuchReviewViewModel vm)
    {
        ViewModel = vm;
        DataContext = vm;
        InitializeComponent();
    }

    private void Apply_Click(object sender, RoutedEventArgs e)
    {
        // Offene Zelleditierungen festschreiben, bevor der Dialog schließt.
        if (System.Windows.Input.FocusManager.GetFocusedElement(this) is FrameworkElement fe)
            fe.MoveFocus(new System.Windows.Input.TraversalRequest(
                System.Windows.Input.FocusNavigationDirection.Next));

        DialogResult = true;
        Close();
    }
}
