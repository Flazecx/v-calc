using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lueftungstool.Core.Domain.Tender;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Lueftungstool.Wpf.ViewModels.Tender;

/// <summary>
/// ViewModel for the catalog position create/edit dialog.
/// <para>
/// Holds editable copies of all <see cref="TenderCatalogPosition"/> fields,
/// validates required fields, and writes back to the domain object on save.
/// </para>
/// <para>
/// This ViewModel is strictly catalog-data only. It does not reference schema,
/// MSRL, material, calculation, or any other project data source.
/// </para>
/// </summary>
public partial class TenderCatalogPositionEditViewModel : ObservableObject
{
    // ── required fields ───────────────────────────────────────────────────────

    [ObservableProperty] private string _positionNumber = "";
    [ObservableProperty] private string _bkpCode = "";
    [ObservableProperty] private string _title = "";
    [ObservableProperty] private string _tenderText = "";
    [ObservableProperty] private string _unit = "";

    // ── optional fields ───────────────────────────────────────────────────────

    [ObservableProperty] private string _npkChapterHint = "";
    [ObservableProperty] private string _defaultQuantityText = "";
    [ObservableProperty] private string _printRemarks = "";
    [ObservableProperty] private string _internalRemarks = "";

    // ── LV output metadata ────────────────────────────────────────────────────

    /// <summary>Optional label before unit/quantity line, e.g. Fläche, Anzahl, Länge.</summary>
    [ObservableProperty] private string _quantityLabel = "";
    /// <summary>Controls whether EP/Total placeholders are rendered in the output.</summary>
    [ObservableProperty] private bool _showPriceFields = true;
    /// <summary>Placeholder text for the unit price field.</summary>
    [ObservableProperty] private string _unitPricePlaceholder = TenderPricePlaceholder.Default;
    /// <summary>Placeholder text for the total price field.</summary>
    [ObservableProperty] private string _totalPricePlaceholder = TenderPricePlaceholder.Default;

    /// <summary>Comma-separated tags string. Mapped to/from <see cref="TenderCatalogPosition.Tags"/>.</summary>
    [ObservableProperty] private string _tagsText = "";

    [ObservableProperty] private bool _isFavorite;
    [ObservableProperty] private bool _isArchived;

    // ── validation error messages ─────────────────────────────────────────────

    [ObservableProperty] private string _positionNumberError = "";
    [ObservableProperty] private string _bkpCodeError = "";
    [ObservableProperty] private string _titleError = "";
    [ObservableProperty] private string _tenderTextError = "";
    [ObservableProperty] private string _unitError = "";
    [ObservableProperty] private string _defaultQuantityError = "";

    /// <summary>
    /// Non-blocking informational warning shown when a duplicate PositionNumber is detected.
    /// Does not prevent saving; catalog IDs remain the primary identity.
    /// </summary>
    [ObservableProperty] private string _duplicatePositionNumberWarning = "";

    // ── duplicate-check data ──────────────────────────────────────────────────

    /// <summary>
    /// Optional list of existing position numbers used to show the duplicate warning.
    /// Set this before calling <see cref="Validate"/> or triggering validation.
    /// Comparison is case-insensitive.
    /// </summary>
    public IReadOnlyList<string>? ExistingPositionNumbers { get; set; }

    // ── state ─────────────────────────────────────────────────────────────────

    /// <summary>True after the user clicked Save and all validation passed.</summary>
    public bool IsSaved { get; private set; }

    /// <summary>Raised when the dialog should close (Save confirmed or Cancel).</summary>
    public event EventHandler? RequestClose;

    // ── public API ────────────────────────────────────────────────────────────

    /// <summary>
    /// Populates the observable properties from an existing <see cref="TenderCatalogPosition"/>.
    /// </summary>
    public void LoadFrom(TenderCatalogPosition position)
    {
        PositionNumber      = position.PositionNumber;
        BkpCode             = position.BkpCode;
        Title               = position.Title;
        TenderText          = position.TenderText;
        Unit                = position.Unit;
        NpkChapterHint      = position.NpkChapterHint ?? "";
        DefaultQuantityText = position.DefaultQuantity.HasValue
            ? position.DefaultQuantity.Value.ToString("G", CultureInfo.CurrentCulture)
            : "";
        PrintRemarks        = position.PrintRemarks ?? "";
        InternalRemarks     = position.InternalRemarks ?? "";
        QuantityLabel       = position.QuantityLabel ?? "";
        ShowPriceFields     = position.ShowPriceFields;
        UnitPricePlaceholder  = position.UnitPricePlaceholder;
        TotalPricePlaceholder = position.TotalPricePlaceholder;
        TagsText            = position.Tags.Count > 0 ? string.Join(", ", position.Tags) : "";
        IsFavorite          = position.IsFavorite;
        IsArchived          = position.IsArchived;
    }

    /// <summary>
    /// Validates the current field values.
    /// Sets error message properties for each invalid field.
    /// </summary>
    /// <returns><c>true</c> if all required fields are valid; otherwise <c>false</c>.</returns>
    public bool Validate()
    {
        bool valid = true;

        if (string.IsNullOrWhiteSpace(PositionNumber))
        {
            PositionNumberError = "Die Positionsnummer darf nicht leer sein.";
            DuplicatePositionNumberWarning = "";
            valid = false;
        }
        else
        {
            PositionNumberError = "";

            // Non-blocking duplicate check: show a warning but do not block saving.
            if (ExistingPositionNumbers != null
                && ExistingPositionNumbers.Any(n =>
                    string.Equals(n, PositionNumber.Trim(), StringComparison.OrdinalIgnoreCase)))
            {
                DuplicatePositionNumberWarning =
                    "Hinweis: Es existiert bereits eine Katalogposition mit dieser Positionsnummer.";
            }
            else
            {
                DuplicatePositionNumberWarning = "";
            }
        }

        if (string.IsNullOrWhiteSpace(BkpCode))
        {
            BkpCodeError = "Der BKP-Code darf nicht leer sein.";
            valid = false;
        }
        else
        {
            BkpCodeError = "";
        }

        if (string.IsNullOrWhiteSpace(Title))
        {
            TitleError = "Die Bezeichnung darf nicht leer sein.";
            valid = false;
        }
        else
        {
            TitleError = "";
        }

        if (string.IsNullOrWhiteSpace(TenderText))
        {
            TenderTextError = "Der Ausschreibungstext darf nicht leer sein.";
            valid = false;
        }
        else
        {
            TenderTextError = "";
        }

        if (string.IsNullOrWhiteSpace(Unit))
        {
            UnitError = "Die Einheit darf nicht leer sein.";
            valid = false;
        }
        else
        {
            UnitError = "";
        }

        if (!string.IsNullOrWhiteSpace(DefaultQuantityText))
        {
            if (!double.TryParse(DefaultQuantityText,
                    NumberStyles.Any, CultureInfo.CurrentCulture, out double qty))
            {
                DefaultQuantityError = "Die Standardmenge muss eine gültige Zahl sein.";
                valid = false;
            }
            else if (qty < 0)
            {
                DefaultQuantityError = "Die Standardmenge darf nicht negativ sein.";
                valid = false;
            }
            else
            {
                DefaultQuantityError = "";
            }
        }
        else
        {
            DefaultQuantityError = "";
        }

        // Apply defaults for empty price placeholders when ShowPriceFields is true.
        // Saving is never blocked by empty placeholders.
        if (ShowPriceFields)
        {
            UnitPricePlaceholder  = ResolvePricePlaceholder(UnitPricePlaceholder);
            TotalPricePlaceholder = ResolvePricePlaceholder(TotalPricePlaceholder);
        }

        return valid;
    }

    /// <summary>
    /// Writes the current observable-property values back into <paramref name="position"/>.
    /// Call only after <see cref="Validate"/> returns <c>true</c>.
    /// </summary>
    public void ApplyTo(TenderCatalogPosition position)
    {
        position.PositionNumber   = PositionNumber.Trim();
        position.BkpCode          = BkpCode.Trim();
        position.Title            = Title.Trim();
        position.TenderText       = TenderText.Trim();
        position.Unit             = Unit.Trim();
        position.NpkChapterHint   = string.IsNullOrWhiteSpace(NpkChapterHint) ? null : NpkChapterHint.Trim();
        position.DefaultQuantity  = string.IsNullOrWhiteSpace(DefaultQuantityText)
            ? null
            : double.Parse(DefaultQuantityText, CultureInfo.CurrentCulture);
        position.PrintRemarks     = string.IsNullOrWhiteSpace(PrintRemarks) ? null : PrintRemarks.Trim();
        position.InternalRemarks  = string.IsNullOrWhiteSpace(InternalRemarks) ? null : InternalRemarks.Trim();
        position.QuantityLabel    = string.IsNullOrWhiteSpace(QuantityLabel) ? null : QuantityLabel.Trim();
        position.ShowPriceFields  = ShowPriceFields;
        position.UnitPricePlaceholder  = ResolvePricePlaceholder(UnitPricePlaceholder);
        position.TotalPricePlaceholder = ResolvePricePlaceholder(TotalPricePlaceholder);
        position.Tags             = TagsText
            .Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(t => t.Trim())
            .Where(t => !string.IsNullOrEmpty(t))
            .ToList();
        position.IsFavorite  = IsFavorite;
        position.IsArchived  = IsArchived;
    }

    // ── commands ──────────────────────────────────────────────────────────────

    /// <summary>
    /// Validates all fields and, if valid, marks the dialog as saved and requests close.
    /// Invalid data prevents saving.
    /// </summary>
    [RelayCommand]
    private void Save()
    {
        if (!Validate()) return;

        IsSaved = true;
        RequestClose?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Cancels the dialog without saving. Does not validate.
    /// </summary>
    [RelayCommand]
    private void Cancel()
    {
        IsSaved = false;
        RequestClose?.Invoke(this, EventArgs.Empty);
    }

    // ── helpers ───────────────────────────────────────────────────────────────

    /// <summary>
    /// Returns <paramref name="value"/> trimmed if non-empty, otherwise returns <see cref="TenderPricePlaceholder.Default"/>.
    /// </summary>
    private static string ResolvePricePlaceholder(string? value)
        => string.IsNullOrWhiteSpace(value) ? TenderPricePlaceholder.Default : value.Trim();
}
