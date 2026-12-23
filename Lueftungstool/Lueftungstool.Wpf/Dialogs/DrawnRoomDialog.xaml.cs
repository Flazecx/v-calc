using Lueftungstool.Core.FloorPlan;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Windows;

namespace Lueftungstool.Wpf.Dialogs;

public partial class DrawnRoomDialog : DialogBase
{
    public string RoomName { get; set; }
    public string? SelectedNutzung { get; set; }
    public string AreaText { get; }
    public ObservableCollection<string> Nutzungsarten { get; }

    public DrawnRoomDialog(double areaM2, IEnumerable<string> nutzungsarten, string suggestedName)
    {
        Nutzungsarten = new ObservableCollection<string>(nutzungsarten);
        RoomName = suggestedName;
        SelectedNutzung = NutzungGuesser.GuessNutzung(suggestedName);
        AreaText = $"{areaM2:F1} mÂ²";
        DataContext = this;
        InitializeComponent();

        Loaded += (_, __) =>
        {
            NameBox.Focus();
            NameBox.SelectAll();
        };
    }

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
        Close();
    }
}
