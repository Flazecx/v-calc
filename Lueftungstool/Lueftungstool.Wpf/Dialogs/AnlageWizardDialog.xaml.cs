using System.Windows;
using Lueftungstool.Wpf.Models;

namespace Lueftungstool.Wpf.Dialogs;

/// <summary>
/// Anlagen-Schnellstart-Assistent: erfasst die Eckdaten (WRG, Heizen/Kühlen/
/// Befeuchten, Umluft, Frostschutz) und liefert daraus
/// <see cref="AnlageTemplateOptions"/>. Das eigentliche Anwenden übernimmt
/// <c>SchemaViewModel.ApplyAnlageTemplate</c>.
/// </summary>
public partial class AnlageWizardDialog : DialogBase
{
    public AnlageTemplateOptions? Result { get; private set; }

    public AnlageWizardDialog()
    {
        InitializeComponent();
    }

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        Result = new AnlageTemplateOptions
        {
            Wrg = WrgBox.SelectedIndex switch
            {
                1 => WrgTyp.Plattentauscher,
                2 => WrgTyp.Rotationswaermetauscher,
                3 => WrgTyp.KVS,
                _ => null,
            },
            Heizen     = HeizenBox.IsChecked == true,
            Kuehlen    = KuehlenBox.IsChecked == true,
            Befeuchten = BefeuchtenBox.IsChecked == true,
            Umluft     = UmluftBox.IsChecked == true,
            Frostschutz = FrostschutzBox.IsChecked == true,
        };

        DialogResult = true;
    }
}
