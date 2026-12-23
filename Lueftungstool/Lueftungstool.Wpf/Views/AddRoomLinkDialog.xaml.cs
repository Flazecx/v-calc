using Lueftungstool.Wpf.ViewModels;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

using Lueftungstool.Wpf.Dialogs;

namespace Lueftungstool.Wpf.Views;

public partial class AddRoomLinkDialog : DialogBase
{
    public RoomAssignmentViewModel? SelectedRoom { get; private set; }
    public Medium SelectedMedium { get; private set; }

    public AddRoomLinkDialog(IReadOnlyList<RoomAssignmentViewModel> rooms)
    {
        InitializeComponent();

        RoomCombo.ItemsSource = rooms.Where(r => r.IsAssigned).ToList();

        if (RoomCombo.Items.Count > 0)
            RoomCombo.SelectedIndex = 0;
    }

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        if (RoomCombo.SelectedItem is not RoomAssignmentViewModel room)
        {
            MessageBox.Show("Bitte einen Raum auswÃ¤hlen.", "Hinweis",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        SelectedRoom = room;
        SelectedMedium = RbZul.IsChecked == true ? Medium.Zuluft : Medium.Abluft;
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }
}
