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

    /// <param name="rooms">Räume der Anlage; angeboten werden die zugewiesenen.</param>
    /// <param name="zuluft">Hat die Anlage Zuluft?</param>
    /// <param name="abluft">Hat die Anlage Abluft?</param>
    public AddRoomLinkDialog(IReadOnlyList<RoomAssignmentViewModel> rooms, bool zuluft = true, bool abluft = true)
    {
        InitializeComponent();

        RbZul.IsEnabled = zuluft;
        RbAbl.IsEnabled = abluft;
        RbZul.IsChecked = zuluft;
        RbAbl.IsChecked = !zuluft;

        RoomCombo.ItemsSource = rooms.Where(r => r.IsAssigned).ToList();

        if (RoomCombo.Items.Count > 0)
            RoomCombo.SelectedIndex = 0;
    }

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        if (RoomCombo.SelectedItem is not RoomAssignmentViewModel room)
        {
            MessageBox.Show("Bitte einen Raum auswählen.", "Hinweis",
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
