using System.Windows;
using System.Windows.Controls;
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

    public AnlageWizardDialog(AnlagenArt anlagenArt = AnlagenArt.ZuUndAbluft)
    {
        InitializeComponent();
        if (anlagenArt == AnlagenArt.ZuUndAbluft) return;

        // Wärmerückgewinnung und Umluft verbinden beide Luftwege, die Luftbehandlung sitzt in der
        // Zuluft: Was die Anlagenart nicht hergibt, steht nicht zur Wahl.
        WrgBox.SelectedIndex = 0;
        WrgBox.IsEnabled = false;
        Sperre(UmluftBox);

        bool nurZuluft = anlagenArt == AnlagenArt.NurZuluft;
        if (!nurZuluft)
            foreach (var box in new[] { HeizenBox, KuehlenBox, BefeuchtenBox, FrostschutzBox })
                Sperre(box);

        AnlagenArtHinweis.Text = nurZuluft
            ? "Anlagenart «nur Zuluft»: ohne Abluft gibt es keine Wärmerückgewinnung und keine Umluft."
            : "Anlagenart «nur Abluft»: Der Assistent legt Filter, Ventilator, Schalldämpfer und Regenhut an. "
              + "Wärmerückgewinnung, Luftbehandlung und Umluft brauchen eine Zuluft.";
        AnlagenArtHinweis.Visibility = Visibility.Visible;

        static void Sperre(CheckBox box)
        {
            box.IsChecked = false;
            box.IsEnabled = false;
        }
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
