using System.Linq;
using System.Windows;
using System.Windows.Input;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Persistence;
using Lueftungstool.Wpf.Services;

namespace Lueftungstool.Wpf.Dialogs;

/// <summary>
/// Startfenster vor dem MainWindow: Projektwahl statt leerem Programmstart.
/// Liefert eine <see cref="StartProjectChoice"/>, die App.OnStartup nach dem
/// Öffnen des Hauptfensters anwendet. DialogResult false = App beenden.
/// Wird übersprungen bei Doppelklick-Dateiübergabe und Autosave-Recovery.
///
/// Projektwechsel-Modus (<c>projectSwitchMode: true</c>): dasselbe Fenster
/// aus dem laufenden Programm („Datei → Projekte…", Dashboard „Alle…") —
/// „Beenden" wird zu „Abbrechen", „Ohne Projekt starten" entfällt; die
/// Auswahl wendet der Aufrufer (MainViewModel.OpenProjects) an.
/// </summary>
public partial class StartProjectWindow : DialogBase
{
    public StartProjectChoice? Choice { get; private set; }

    public StartProjectWindow() : this(projectSwitchMode: false)
    {
    }

    public StartProjectWindow(bool projectSwitchMode)
    {
        InitializeComponent();

        if (projectSwitchMode)
        {
            Title = "Projekt wechseln";
            CancelButton.Content = "Abbrechen";
            StartEmptyButton.Visibility = Visibility.Collapsed;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ShowInTaskbar = false;
        }

        ReloadRecents();

        var samples = SampleProjectLocator.FindSamples();
        SamplesList.ItemsSource = samples;
        if (samples.Count > 0)
            SamplesCaption.Visibility = Visibility.Visible;
    }

    private void ReloadRecents()
    {
        var recents = ProjectRegistry.Load();
        RecentGrid.ItemsSource = recents;
        EmptyHint.Visibility = recents.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (recents.Count > 0 && RecentGrid.SelectedIndex < 0)
            RecentGrid.SelectedIndex = 0;
    }

    private void CloseWith(StartProjectChoice choice)
    {
        Choice = choice;
        DialogResult = true;
    }

    private void NewProject_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new NewProjectDialog { Owner = this };
        if (dlg.ShowDialog() == true && dlg.Result is not null)
            CloseWith(new StartProjectChoice(StartProjectAction.NewProject, NewProjectData: dlg.Result));
    }

    private void Browse_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "v-calc Projekt (*.vcalc)|*.vcalc|JSON (Legacy) (*.json)|*.json|Alle Dateien (*.*)|*.*",
            Title = "Projekt öffnen",
        };
        Services.StartOrdner.FuerProjekt(dlg);
        if (dlg.ShowDialog(this) == true)
            CloseWith(new StartProjectChoice(StartProjectAction.OpenPath, dlg.FileName));
    }

    private void OpenSelected_Click(object sender, RoutedEventArgs e) => OpenSelectedRecent();

    private void RecentGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e) => OpenSelectedRecent();

    private void OpenSelectedRecent()
    {
        if (RecentGrid.SelectedItem is not ProjectRegistryItem item) return;

        if (!System.IO.File.Exists(item.Path))
        {
            MessageBox.Show(this,
                $"Die Datei wurde nicht gefunden:\n{item.Path}\n\nDer Eintrag wird aus der Liste entfernt.",
                "Projekt öffnen", MessageBoxButton.OK, MessageBoxImage.Warning);
            ProjectRegistry.Remove(item.Path);
            ReloadRecents();
            return;
        }

        CloseWith(new StartProjectChoice(StartProjectAction.OpenPath, item.Path));
    }

    private void RemoveRecent_Click(object sender, RoutedEventArgs e)
    {
        if (RecentGrid.SelectedItem is not ProjectRegistryItem item) return;
        ProjectRegistry.Remove(item.Path);
        ReloadRecents();
    }

    private void Sample_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not SampleProject sample) return;
        CloseWith(new StartProjectChoice(StartProjectAction.OpenSample, sample.Path));
    }

    private void StartEmpty_Click(object sender, RoutedEventArgs e)
        => CloseWith(new StartProjectChoice(StartProjectAction.StartEmpty));
}
