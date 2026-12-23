using Lueftungstool.Wpf.Dialogs;
using Lueftungstool.Wpf.Persistence.Tender;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;

namespace Lueftungstool.Wpf.Views.Tender;

/// <summary>
/// Kleiner Dialog für das Vorlagen-System der Vorblätter — zwei Modi:
/// "Als Vorlage speichern" (Namenseingabe, Überschreib-Hinweis) und
/// "Vorlage anwenden" (Auswahl-Liste mit Löschen).
/// Aufruf über die statischen Helfer <see cref="ShowSaveDialog"/> /
/// <see cref="ShowApplyDialog"/>, verdrahtet als Invoker-Delegates am
/// <c>VorblaetterViewModel</c> (Tests stubben die Delegates direkt).
/// </summary>
public partial class VorblattVorlageDialog : DialogBase
{
    private readonly ObservableCollection<VorblattVorlageDto> _vorlagen = new();
    private readonly Func<Guid, Task>? _deleteAsync;
    private bool _saveMode;

    private VorblattVorlageDialog(Func<Guid, Task>? deleteAsync = null)
    {
        _deleteAsync = deleteAsync;
        InitializeComponent();
        Owner = ResolveOwner();
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
    }

    /// <summary>Ergebnis im Speichern-Modus (gewählter Name) — null bei Abbruch.</summary>
    public string? ResultName { get; private set; }

    /// <summary>Ergebnis im Anwenden-Modus (gewählte Vorlage) — null bei Abbruch.</summary>
    public VorblattVorlageDto? ResultVorlage { get; private set; }

    // ── Statische Helfer ──

    /// <summary>Zeigt den Speichern-Dialog; liefert den Namen oder null (Abbruch).</summary>
    public static string? ShowSaveDialog(string defaultName)
    {
        var dlg = new VorblattVorlageDialog
        {
            Title = "Als Vorlage speichern",
            _saveMode = true
        };
        dlg.SavePanel.Visibility = Visibility.Visible;
        dlg.NameBox.Text = defaultName;
        dlg.OkButton.Content = "Speichern";
        dlg.Loaded += (_, _) => { dlg.NameBox.Focus(); dlg.NameBox.SelectAll(); };

        return dlg.ShowDialog() == true ? dlg.ResultName : null;
    }

    /// <summary>
    /// Zeigt den Anwenden-Dialog; liefert die gewählte Vorlage oder null (Abbruch).
    /// <paramref name="deleteAsync"/> löscht eine Vorlage dauerhaft aus dem Store.
    /// </summary>
    public static VorblattVorlageDto? ShowApplyDialog(
        IReadOnlyList<VorblattVorlageDto> vorlagen,
        Func<Guid, Task>? deleteAsync = null)
    {
        var dlg = new VorblattVorlageDialog(deleteAsync)
        {
            Title = "Vorlage anwenden"
        };
        dlg.ApplyPanel.Visibility = Visibility.Visible;
        dlg.DeleteButton.Visibility = deleteAsync != null ? Visibility.Visible : Visibility.Collapsed;
        foreach (var v in vorlagen)
            dlg._vorlagen.Add(v);
        dlg.VorlagenList.ItemsSource = dlg._vorlagen;
        dlg.VorlagenList.SelectedIndex = vorlagen.Count > 0 ? 0 : -1;
        dlg.OkButton.Content = "Anwenden";

        return dlg.ShowDialog() == true ? dlg.ResultVorlage : null;
    }

    // ── Handler ──

    private void OkButton_Click(object sender, RoutedEventArgs e)
    {
        if (_saveMode)
        {
            var name = NameBox.Text?.Trim();
            if (string.IsNullOrWhiteSpace(name))
            {
                NameBox.Focus();
                return;
            }
            ResultName = name;
        }
        else
        {
            if (VorlagenList.SelectedItem is not VorblattVorlageDto chosen)
                return;
            ResultVorlage = chosen;
        }

        DialogResult = true;
        Close();
    }

    private void VorlagenList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (VorlagenList.SelectedItem is VorblattVorlageDto)
            OkButton_Click(sender, e);
    }

    private async void DeleteButton_Click(object sender, RoutedEventArgs e)
    {
        if (_deleteAsync == null || VorlagenList.SelectedItem is not VorblattVorlageDto chosen)
            return;

        if (MessageBox.Show(
                $"Vorlage „{chosen.Name}“ endgültig löschen?",
                "Vorlage löschen",
                MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            return;

        try
        {
            await _deleteAsync(chosen.Id);
            _vorlagen.Remove(chosen);
            if (_vorlagen.Count > 0)
                VorlagenList.SelectedIndex = 0;
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Löschen fehlgeschlagen:\n{ex.Message}", "Vorlage löschen",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    /// <summary>
    /// Ermittelt das aktive Fenster als Owner — nie blind MainWindow verwenden,
    /// da dieses während ShowDialog() auf einen modalen Dialog zeigen kann.
    /// </summary>
    private static Window? ResolveOwner()
    {
        var windows = Application.Current?.Windows.OfType<Window>().ToList();
        if (windows == null || windows.Count == 0)
            return null;
        return windows.FirstOrDefault(w => w.IsActive) ?? windows.FirstOrDefault(w => w.IsVisible);
    }
}
