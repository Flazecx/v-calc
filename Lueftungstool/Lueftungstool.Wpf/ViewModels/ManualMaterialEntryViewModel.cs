using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lueftungstool.Wpf.Models;
using System.Collections.Generic;
using System.Linq;

namespace Lueftungstool.Wpf.ViewModels;

/// <summary>
/// ViewModel for the manual material entry dialog.
/// Manages template selection, template-specific field visibility, and MaterialPosition creation.
/// </summary>
public partial class ManualMaterialEntryViewModel : ObservableObject
{
    /// <summary>List of all available component templates.</summary>
    public IReadOnlyList<MaterialComponentTemplate> AvailableTemplates { get; }

    /// <summary>Currently selected template.</summary>
    [ObservableProperty]
    private MaterialComponentTemplate? _selectedTemplate;

    /// <summary>Entry data being edited.</summary>
    [ObservableProperty]
    private ManualMaterialEntryData _entryData;

    /// <summary>Indicates whether the dialog was confirmed (OK clicked).</summary>
    public bool IsConfirmed { get; private set; }

    /// <summary>Optional Anlage ID for the material position.</summary>
    public string? AnlageId { get; set; }

    /// <summary>Optional Room ID for the material position.</summary>
    public string? RoomId { get; set; }

    /// <summary>The existing position ID when editing (null when creating new).</summary>
    public Guid? ExistingPositionId { get; set; }

    /// <summary>Indicates whether this is edit mode (true) or create mode (false).</summary>
    public bool IsEditMode => ExistingPositionId.HasValue;

    public ManualMaterialEntryViewModel()
    {
        AvailableTemplates = MaterialComponentTemplateRegistry.GetAllTemplates();
        _entryData = new ManualMaterialEntryData();

        // Select the first template by default
        if (AvailableTemplates.Count > 0)
        {
            SelectedTemplate = AvailableTemplates[0];
            EntryData.TemplateType = AvailableTemplates[0].Type;
        }
    }

    /// <summary>
    /// Loads an existing MaterialPosition for editing.
    /// </summary>
    public void LoadExistingPosition(MaterialPosition position)
    {
        ExistingPositionId = position.Id;
        AnlageId = position.AnlageId;
        RoomId = position.RoomId;

        // Load data from position
        EntryData = ManualMaterialEntryData.FromMaterialPosition(position);

        // Select the appropriate template
        var template = MaterialComponentTemplateRegistry.GetTemplate(EntryData.TemplateType);
        SelectedTemplate = template;

        // Notify UI of edit mode
        OnPropertyChanged(nameof(IsEditMode));
    }

    partial void OnSelectedTemplateChanged(MaterialComponentTemplate? value)
    {
        if (value != null)
        {
            // Update entry data with new template
            EntryData.TemplateType = value.Type;
            EntryData.Unit = value.DefaultUnit;

            // Clear template-specific fields that are not relevant for the new template
            if (!value.HasDimensionFields) EntryData.DimensionText = null;
            if (!value.HasMediumField) EntryData.Medium = null;
            if (!value.HasLocationField) EntryData.Location = null;
            if (!value.HasVolumeFlowField) EntryData.VolumeFlow = null;
            if (!value.HasPressureDropField) EntryData.PressureDrop = null;
            if (!value.HasSoundField) EntryData.SoundLevel = null;
            if (!value.HasFireRatingField) EntryData.FireRating = null;
            if (!value.HasActuationTypeField) EntryData.ActuationType = null;
            if (!value.HasInstallationContextField) EntryData.InstallationContext = null;

            // Notify all field visibility properties
            OnPropertyChanged(nameof(ShowDimensionFields));
            OnPropertyChanged(nameof(ShowMediumField));
            OnPropertyChanged(nameof(ShowLocationField));
            OnPropertyChanged(nameof(ShowVolumeFlowField));
            OnPropertyChanged(nameof(ShowPressureDropField));
            OnPropertyChanged(nameof(ShowSoundField));
            OnPropertyChanged(nameof(ShowFireRatingField));
            OnPropertyChanged(nameof(ShowActuationTypeField));
            OnPropertyChanged(nameof(ShowInstallationContextField));
        }
    }

    // === Field visibility properties based on selected template ===

    public bool ShowDimensionFields => SelectedTemplate?.HasDimensionFields ?? false;
    public bool ShowMediumField => SelectedTemplate?.HasMediumField ?? false;
    public bool ShowLocationField => SelectedTemplate?.HasLocationField ?? false;
    public bool ShowVolumeFlowField => SelectedTemplate?.HasVolumeFlowField ?? false;
    public bool ShowPressureDropField => SelectedTemplate?.HasPressureDropField ?? false;
    public bool ShowSoundField => SelectedTemplate?.HasSoundField ?? false;
    public bool ShowFireRatingField => SelectedTemplate?.HasFireRatingField ?? false;
    public bool ShowActuationTypeField => SelectedTemplate?.HasActuationTypeField ?? false;
    public bool ShowInstallationContextField => SelectedTemplate?.HasInstallationContextField ?? false;

    /// <summary>
    /// Validates the current entry data.
    /// </summary>
    public bool Validate()
    {
        // At minimum, we need a quantity > 0
        if (EntryData.Quantity <= 0)
            return false;

        // If no custom designation is provided, we need at least manufacturer or type code
        if (string.IsNullOrWhiteSpace(EntryData.Designation))
        {
            if (string.IsNullOrWhiteSpace(EntryData.Manufacturer) &&
                string.IsNullOrWhiteSpace(EntryData.TypeCode))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Creates a MaterialPosition from the current entry data.
    /// </summary>
    public MaterialPosition CreateMaterialPosition()
    {
        return EntryData.ToMaterialPosition(AnlageId, RoomId, ExistingPositionId);
    }

    /// <summary>
    /// Confirms the entry (OK button).
    /// </summary>
    [RelayCommand]
    private void Confirm()
    {
        if (Validate())
        {
            IsConfirmed = true;
        }
    }

    /// <summary>
    /// Cancels the entry (Cancel button).
    /// </summary>
    [RelayCommand]
    private void Cancel()
    {
        IsConfirmed = false;
    }
}
