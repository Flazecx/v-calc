using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services.Import;
using Lueftungstool.Wpf.Services.Import.Models;
using Lueftungstool.Wpf.Utilities;
using Lueftungstool.Wpf.Views;
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;

namespace Lueftungstool.Wpf.ViewModels;

/// <summary>
/// ViewModel for the per-Anlage Material workspace.
/// Provides a central interface for material import, review, manual entry, and list management.
/// </summary>
public partial class MaterialWorkspaceViewModel : ObservableObject
{
    private readonly AnlageContentVm _anlageContent;
    private readonly IImportSessionService _importSessionService;

    /// <summary>Reference to the parent Anlage content ViewModel.</summary>
    public AnlageContentVm AnlageContent => _anlageContent;

    /// <summary>Import session service for this Anlage.</summary>
    public IImportSessionService ImportSessionService => _importSessionService;

    /// <summary>Number of imported material positions.</summary>
    public int ImportedPositionsCount => _anlageContent.ImportedMaterialPositions.Count;

    /// <summary>Number of pending review positions.</summary>
    public int PendingReviewCount => _anlageContent.ImportedMaterialPositions.Count(p => p.ReviewDecision == MaterialReviewDecision.PendingReview);

    /// <summary>Number of accepted imported positions.</summary>
    public int AcceptedImportCount => _anlageContent.ImportedMaterialPositions.Count(p => p.ReviewDecision == MaterialReviewDecision.Accepted);

    /// <summary>Number of rejected imported positions.</summary>
    public int RejectedImportCount => _anlageContent.ImportedMaterialPositions.Count(p => p.ReviewDecision == MaterialReviewDecision.Rejected);

    /// <summary>Number of manual material positions.</summary>
    public int ManualPositionsCount => _anlageContent.ManualMaterialPositions.Count;

    /// <summary>Total number of authoritative material positions (accepted imports + manual).</summary>
    public int AuthoritativeTotalCount => AcceptedImportCount + ManualPositionsCount;

    /// <summary>Authoritative material list (accepted imports + manual positions).</summary>
    public IEnumerable<MaterialPosition> AuthoritativeMaterialList
    {
        get
        {
            var acceptedImports = _anlageContent.ImportedMaterialPositions
                .Where(p => p.ReviewDecision == MaterialReviewDecision.Accepted)
                .Select(p => p.Position);
            return acceptedImports.Concat(_anlageContent.ManualMaterialPositions);
        }
    }

    public MaterialWorkspaceViewModel(AnlageContentVm anlageContent, IImportSessionService? importSessionService = null)
    {
        _anlageContent = anlageContent ?? throw new ArgumentNullException(nameof(anlageContent));
        _importSessionService = importSessionService ?? new ImportSessionService();

        // Listen to collection changes to update counts
        _anlageContent.ImportedMaterialPositions.CollectionChanged += (s, e) =>
        {
            OnPropertyChanged(nameof(ImportedPositionsCount));
            OnPropertyChanged(nameof(PendingReviewCount));
            OnPropertyChanged(nameof(AcceptedImportCount));
            OnPropertyChanged(nameof(RejectedImportCount));
            OnPropertyChanged(nameof(AuthoritativeTotalCount));
            OnPropertyChanged(nameof(AuthoritativeMaterialList));
        };

        _anlageContent.ManualMaterialPositions.CollectionChanged += (s, e) =>
        {
            OnPropertyChanged(nameof(ManualPositionsCount));
            OnPropertyChanged(nameof(AuthoritativeTotalCount));
            OnPropertyChanged(nameof(AuthoritativeMaterialList));
        };
    }

    /// <summary>
    /// Imports material data from a CAD Excel file.
    /// </summary>
    [RelayCommand]
    private async Task ImportFromCadAsync()
    {
        try
        {
            // Show file picker
            var openFileDialog = new OpenFileDialog
            {
                Filter = "Excel Files (*.xlsx)|*.xlsx|All Files (*.*)|*.*",
                Title = "CAD-Excel Material Import"
            };

            if (openFileDialog.ShowDialog() != true)
            {
                return; // User cancelled
            }

            var filePath = openFileDialog.FileName;

            // Import the session (use stable AnlageId as identifier)
            var session = await _importSessionService.ImportCadExcelAsync(filePath, _anlageContent.AnlageId);

            // Normalize the session into material positions
            var normalizedPositions = _importSessionService.NormalizeSession(session.Id);

            if (normalizedPositions.Count == 0)
            {
                MessageBox.Show(
                    "Keine Materialpositionen gefunden.\n\nBitte überprüfen Sie die Excel-Datei.",
                    "Import-Warnung",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            // Add normalized positions to the imported collection
            foreach (var position in normalizedPositions)
            {
                _anlageContent.ImportedMaterialPositions.Add(position);
            }

            // Show success message and offer to open review dialog
            var result = MessageBox.Show(
                $"Import erfolgreich!\n\n{normalizedPositions.Count} Positionen importiert.\n\nMöchten Sie die Import-Review öffnen?",
                "Import erfolgreich",
                MessageBoxButton.YesNo,
                MessageBoxImage.Information);

            if (result == MessageBoxResult.Yes)
            {
                await OpenReviewDialogAsync();
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Import fehlgeschlagen:\n\n{ex.Message}",
                "Import-Fehler",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    /// <summary>
    /// Opens the material import review dialog.
    /// </summary>
    [RelayCommand]
    private async Task OpenReviewDialogAsync()
    {
        if (_anlageContent.ImportedMaterialPositions.Count == 0)
        {
            MessageBox.Show(
                "Keine importierten Materialpositionen vorhanden.\n\nBitte importieren Sie zuerst eine CAD-Excel-Datei.",
                "Keine Daten",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        var reviewViewModel = new MaterialImportReviewViewModel(_anlageContent.ImportedMaterialPositions);
        var reviewDialog = new MaterialImportReviewDialog
        {
            DataContext = reviewViewModel,
            Owner = WindowHelper.FindMainWindow()
        };

        var result = reviewDialog.ShowDialog();

        if (result == true && reviewViewModel.IsConfirmed)
        {
            // Update the positions with the review results
            var updatedPositions = reviewViewModel.GetUpdatedPositions();

            // Clear and rebuild the collection with updated positions
            _anlageContent.ImportedMaterialPositions.Clear();
            foreach (var position in updatedPositions)
            {
                _anlageContent.ImportedMaterialPositions.Add(position);
            }

            // Force update of all counts
            OnPropertyChanged(nameof(ImportedPositionsCount));
            OnPropertyChanged(nameof(PendingReviewCount));
            OnPropertyChanged(nameof(AcceptedImportCount));
            OnPropertyChanged(nameof(RejectedImportCount));
            OnPropertyChanged(nameof(AuthoritativeTotalCount));
            OnPropertyChanged(nameof(AuthoritativeMaterialList));
        }

        await Task.CompletedTask;
    }

    /// <summary>
    /// Opens the manual material entry dialog to add a new position.
    /// </summary>
    [RelayCommand]
    private void AddManualPosition()
    {
        var entryViewModel = new ManualMaterialEntryViewModel
        {
            AnlageId = _anlageContent.AnlageId
        };

        var entryDialog = new ManualMaterialEntryDialog
        {
            DataContext = entryViewModel,
            Owner = WindowHelper.FindMainWindow()
        };

        var result = entryDialog.ShowDialog();

        if (result == true && entryViewModel.IsConfirmed)
        {
            if (!entryViewModel.Validate())
            {
                MessageBox.Show(
                    "Ungültige Eingabe. Bitte überprüfen Sie die Felder.",
                    "Validierungsfehler",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            var newPosition = entryViewModel.CreateMaterialPosition();
            _anlageContent.ManualMaterialPositions.Add(newPosition);
        }
    }

    /// <summary>
    /// Opens the manual material entry dialog to edit an existing position.
    /// </summary>
    [RelayCommand]
    private void EditManualPosition(MaterialPosition position)
    {
        if (position == null) return;

        var entryViewModel = new ManualMaterialEntryViewModel
        {
            AnlageId = _anlageContent.AnlageId
        };

        // Load the existing position for editing
        entryViewModel.LoadExistingPosition(position);

        var entryDialog = new ManualMaterialEntryDialog
        {
            DataContext = entryViewModel,
            Owner = WindowHelper.FindMainWindow()
        };

        var result = entryDialog.ShowDialog();

        if (result == true && entryViewModel.IsConfirmed)
        {
            if (!entryViewModel.Validate())
            {
                MessageBox.Show(
                    "Ungültige Eingabe. Bitte überprüfen Sie die Felder.",
                    "Validierungsfehler",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            var updatedPosition = entryViewModel.CreateMaterialPosition();

            // Find and replace the old position with the updated one
            var index = _anlageContent.ManualMaterialPositions.IndexOf(position);
            if (index >= 0)
            {
                _anlageContent.ManualMaterialPositions[index] = updatedPosition;
            }
        }
    }

    /// <summary>
    /// Removes a manual material position.
    /// </summary>
    [RelayCommand]
    private void RemoveManualPosition(MaterialPosition position)
    {
        if (position == null) return;

        var result = MessageBox.Show(
            $"Möchten Sie die Materialposition wirklich löschen?\n\n{position.Designation}",
            "Position löschen",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (result == MessageBoxResult.Yes)
        {
            _anlageContent.ManualMaterialPositions.Remove(position);
        }
    }

    /// <summary>
    /// Removes an imported material position.
    /// </summary>
    [RelayCommand]
    private void RemoveImportedPosition(ImportedMaterialPosition position)
    {
        if (position == null) return;

        var result = MessageBox.Show(
            $"Möchten Sie die importierte Position wirklich löschen?\n\n{position.Position.Designation}",
            "Position löschen",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (result == MessageBoxResult.Yes)
        {
            _anlageContent.ImportedMaterialPositions.Remove(position);
        }
    }
}
