using System.Windows;
using Lueftungstool.Wpf.Models;

namespace Lueftungstool.Wpf.Dialogs;

public partial class IoEntryAddDialog : DialogBase
{
    public IoEntry? Result { get; private set; }

    public IoEntryAddDialog()
    {
        InitializeComponent();
    }

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        var tag = TagBox.Text.Trim();
        if (string.IsNullOrEmpty(tag))
        {
            MessageBox.Show("Tag ist erforderlich.", "Validierung", MessageBoxButton.OK, MessageBoxImage.Warning);
            TagBox.Focus();
            return;
        }

        var ioTyp = SignalTypCombo.SelectedIndex switch
        {
            0 => ("DI", IoRichtung.Eingang, IoSignalTyp.Digital),
            1 => ("DO", IoRichtung.Ausgang, IoSignalTyp.Digital),
            2 => ("AI", IoRichtung.Eingang, IoSignalTyp.Analog),
            3 => ("AO", IoRichtung.Ausgang, IoSignalTyp.Analog),
            _ => ("DI", IoRichtung.Eingang, IoSignalTyp.Digital),
        };

        var kategorie = KategorieCombo.SelectedIndex switch
        {
            0 => IoKategorie.Sensor,
            1 => IoKategorie.Aktor,
            2 => IoKategorie.Freigabe,
            3 => IoKategorie.Stoerung,
            4 => IoKategorie.Verriegelung,
            5 => IoKategorie.Betriebsart,
            _ => IoKategorie.Sensor,
        };

        Result = new IoEntry
        {
            Tag = tag,
            Bezeichnung = BezeichnungBox.Text.Trim(),
            Richtung = ioTyp.Item2,
            Signal = ioTyp.Item3,
            Kategorie = kategorie,
            Apparat = ApparatBox.Text.Trim(),
            Einheit = EinheitBox.Text.Trim(),
            Bemerkung = BemerkungBox.Text.Trim(),
            Origin = IoEntryOrigin.ManuallyAdded,
        };

        DialogResult = true;
    }
}
