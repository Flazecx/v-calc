using System.Windows;
using Lueftungstool.Wpf.Models;

namespace Lueftungstool.Wpf.Dialogs;

/// <summary>
/// Folgefenster des Startfensters: erfasst die Kern-Projektdaten für ein
/// neues Projekt. Nur der Projektname ist Pflicht — alles Weitere kann
/// später im Projektdaten-Tab ergänzt werden.
/// </summary>
public partial class NewProjectDialog : DialogBase
{
    public NewProjectData? Result { get; private set; }

    public NewProjectDialog()
    {
        InitializeComponent();

        Loaded += (_, _) => ProjektNameBox.Focus();
    }

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        var name = ProjektNameBox.Text.Trim();
        if (name.Length == 0)
        {
            MessageBox.Show(this, "Bitte einen Projektnamen eingeben.", "Neues Projekt",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            ProjektNameBox.Focus();
            return;
        }

        Result = new NewProjectData(
            name,
            NullIfEmpty(StandortBox.Text),
            NullIfEmpty(PlzBox.Text),
            NullIfEmpty(SachbearbeiterBox.Text));

        DialogResult = true;
    }

    private static string? NullIfEmpty(string text)
    {
        var trimmed = text.Trim();
        return trimmed.Length == 0 ? null : trimmed;
    }
}
