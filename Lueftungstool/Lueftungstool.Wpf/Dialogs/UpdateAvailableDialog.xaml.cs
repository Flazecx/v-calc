using System.Windows;
using System.Diagnostics;
using Lueftungstool.Wpf.Services;
using Lueftungstool.Wpf.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Serilog;

namespace Lueftungstool.Wpf.Dialogs;

/// <summary>
/// Dialog für Update-Benachrichtigungen. Lädt das Setup in-App herunter und
/// verifiziert es per SHA256; ohne Hash im Manifest Fallback auf den Browser.
/// </summary>
public partial class UpdateAvailableDialog : DialogBase
{
    private readonly UpdateInfo _updateInfo;

    public UpdateAvailableDialog(UpdateInfo updateInfo)
    {
        InitializeComponent();
        _updateInfo = updateInfo;
        DataContext = this;

        VersionLabel.Text = $"Version {updateInfo.Version} verfügbar";
        ReleaseNotesTextBox.Text = updateInfo.ReleaseNotes ?? "Keine Notizen";
        RequiredWarning.Visibility = updateInfo.IsRequired ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void OnDownload_Click(object sender, RoutedEventArgs e)
    {
        // Ohne SHA256 im Manifest kein In-App-Download (unverifizierte EXE
        // automatisch zu starten wäre fahrlässig) — Browser-Fallback.
        if (string.IsNullOrWhiteSpace(_updateInfo.SHA256Hash) ||
            string.IsNullOrWhiteSpace(_updateInfo.DownloadUrl))
        {
            OpenInBrowser();
            return;
        }

        // Die Installation beendet das Programm. Ungespeicherte Änderungen vorher klären –
        // danach wird ohne weitere Rückfrage beendet.
        var hauptfenster = App.Services.GetService<MainViewModel>();
        if (hauptfenster != null && !hauptfenster.SchliessenErlaubt())
            return;

        DownloadButton.IsEnabled = false;
        ProgressPanel.Visibility = Visibility.Visible;
        try
        {
            var service = new UpdateDownloadService();
            var setupPath = await service.DownloadAndVerifyAsync(
                _updateInfo,
                new Progress<double>(p => DownloadProgress.Value = p * 100));

            ProgressLabel.Text = "Download verifiziert — Installation wird gestartet…";
            Log.Information("Update {Version} heruntergeladen und verifiziert: {Path}",
                _updateInfo.Version, setupPath);

            Process.Start(new ProcessStartInfo
            {
                FileName = setupPath,
                UseShellExecute = true
            });

            // App beenden, damit der Installer die EXE ersetzen kann.
            Application.Current.Shutdown();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Update-Download fehlgeschlagen");
            // Das Programm läuft weiter: beim nächsten Schliessen wieder nachfragen.
            hauptfenster?.SchliessenWiderrufen();
            ProgressPanel.Visibility = Visibility.Collapsed;
            DownloadButton.IsEnabled = true;
            MessageBox.Show(
                $"Das Update konnte nicht heruntergeladen werden:\n{ex.Message}\n\n" +
                "Sie können das Update auch manuell von der Projektseite laden.",
                "Update fehlgeschlagen", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void OpenInBrowser()
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = _updateInfo.DownloadUrl,
                UseShellExecute = true
            });

            DialogResult = true;
            Close();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Fehler beim Öffnen des Downloads: {ex.Message}");
        }
    }

    private void OnRemind_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private void OnIgnore_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = null;
        Close();
    }
}
