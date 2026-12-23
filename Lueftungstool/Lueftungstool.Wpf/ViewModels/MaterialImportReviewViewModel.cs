using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lueftungstool.Wpf.Models;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace Lueftungstool.Wpf.ViewModels;

/// <summary>
/// ViewModel for reviewing imported material positions.
/// Provides a list view with filtering and batch accept/reject capabilities.
/// </summary>
public partial class MaterialImportReviewViewModel : ObservableObject
{
    /// <summary>All imported material positions available for review.</summary>
    public ObservableCollection<ImportedMaterialPositionReviewItem> ReviewItems { get; } = new();

    /// <summary>Currently selected item in the list.</summary>
    [ObservableProperty]
    private ImportedMaterialPositionReviewItem? _selectedItem;

    /// <summary>Indicates whether the dialog was confirmed (OK clicked).</summary>
    public bool IsConfirmed { get; private set; }

    /// <summary>Number of pending positions.</summary>
    public int PendingCount => ReviewItems.Count(item => item.ReviewDecision == MaterialReviewDecision.PendingReview);

    /// <summary>Number of accepted positions.</summary>
    public int AcceptedCount => ReviewItems.Count(item => item.ReviewDecision == MaterialReviewDecision.Accepted);

    /// <summary>Number of rejected positions.</summary>
    public int RejectedCount => ReviewItems.Count(item => item.ReviewDecision == MaterialReviewDecision.Rejected);

    public MaterialImportReviewViewModel(IEnumerable<ImportedMaterialPosition> importedPositions)
    {
        foreach (var position in importedPositions)
        {
            ReviewItems.Add(new ImportedMaterialPositionReviewItem(position));
        }

        // Listen to review decision changes to update counts
        foreach (var item in ReviewItems)
        {
            item.PropertyChanged += (s, e) =>
            {
                if (e.PropertyName == nameof(ImportedMaterialPositionReviewItem.ReviewDecision))
                {
                    OnPropertyChanged(nameof(PendingCount));
                    OnPropertyChanged(nameof(AcceptedCount));
                    OnPropertyChanged(nameof(RejectedCount));
                }
            };
        }
    }

    /// <summary>
    /// Accepts the currently selected position.
    /// </summary>
    [RelayCommand]
    private void AcceptSelected()
    {
        if (SelectedItem != null)
        {
            SelectedItem.ReviewDecision = MaterialReviewDecision.Accepted;
            SelectedItem.ReviewNotes = null;
        }
    }

    /// <summary>
    /// Rejects the currently selected position.
    /// </summary>
    [RelayCommand]
    private void RejectSelected()
    {
        if (SelectedItem != null)
        {
            SelectedItem.ReviewDecision = MaterialReviewDecision.Rejected;
        }
    }

    /// <summary>
    /// Accepts all positions that are currently pending review.
    /// </summary>
    [RelayCommand]
    private void AcceptAllPending()
    {
        foreach (var item in ReviewItems.Where(i => i.ReviewDecision == MaterialReviewDecision.PendingReview))
        {
            item.ReviewDecision = MaterialReviewDecision.Accepted;
            item.ReviewNotes = null;
        }
    }

    /// <summary>
    /// Rejects all positions that are currently pending review.
    /// </summary>
    [RelayCommand]
    private void RejectAllPending()
    {
        foreach (var item in ReviewItems.Where(i => i.ReviewDecision == MaterialReviewDecision.PendingReview))
        {
            item.ReviewDecision = MaterialReviewDecision.Rejected;
        }
    }

    /// <summary>
    /// Applies the current review decisions and closes the dialog.
    /// </summary>
    [RelayCommand]
    private void Confirm()
    {
        IsConfirmed = true;
    }

    /// <summary>
    /// Cancels the review and closes the dialog without applying changes.
    /// </summary>
    [RelayCommand]
    private void Cancel()
    {
        IsConfirmed = false;
    }

    /// <summary>
    /// Gets the updated imported material positions with review decisions applied.
    /// </summary>
    public IReadOnlyList<ImportedMaterialPosition> GetUpdatedPositions()
    {
        return ReviewItems.Select(item => item.ToImportedMaterialPosition()).ToList();
    }
}

/// <summary>
/// Wrapper for an imported material position that allows editing the review decision.
/// </summary>
public partial class ImportedMaterialPositionReviewItem : ObservableObject
{
    private readonly ImportedMaterialPosition _originalPosition;

    public CadRowCategory CadCategory => _originalPosition.CadCategory;
    public MaterialMappingStatus MappingStatus => _originalPosition.MappingStatus;
    public string? MappingNotes => _originalPosition.MappingNotes;

    // Material position details for display
    public string Category => _originalPosition.Position.Category;
    public string Designation => _originalPosition.Position.Designation;
    public double Quantity => _originalPosition.Position.Quantity;
    public string Unit => _originalPosition.Position.Unit;
    public string? DimensionText => _originalPosition.Position.DimensionText;
    public string? Manufacturer => _originalPosition.Position.Manufacturer;

    [ObservableProperty]
    private MaterialReviewDecision _reviewDecision;

    [ObservableProperty]
    private string? _reviewNotes;

    public ImportedMaterialPositionReviewItem(ImportedMaterialPosition position)
    {
        _originalPosition = position;
        _reviewDecision = position.ReviewDecision;
        _reviewNotes = position.ReviewNotes;
    }

    /// <summary>
    /// Creates an updated ImportedMaterialPosition with the current review state.
    /// </summary>
    public ImportedMaterialPosition ToImportedMaterialPosition()
    {
        return _originalPosition with
        {
            ReviewDecision = ReviewDecision,
            ReviewedAt = DateTime.UtcNow,
            ReviewNotes = ReviewNotes
        };
    }
}
