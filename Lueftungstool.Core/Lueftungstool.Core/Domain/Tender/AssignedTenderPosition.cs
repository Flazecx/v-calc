namespace Lueftungstool.Core.Domain.Tender;

/// <summary>
/// Represents one tender position assigned manually to one Anlage.
/// This is a snapshot/copy of the catalog position at the time of assignment —
/// not a live reference to the global catalog position.
/// </summary>
public sealed class AssignedTenderPosition
{
    /// <summary>Default unit used when no unit is specified.</summary>
    public const string DefaultUnit = "Stk";
    public Guid AssignedId { get; set; } = Guid.NewGuid();
    public Guid? SourceCatalogId { get; set; }

    public string PositionNumber { get; set; } = "";
    public string BkpCode { get; set; } = "";
    public string? NpkChapterHint { get; set; }

    public string Title { get; set; } = "";
    public string TenderText { get; set; } = "";

    /// <summary>Internal note; must never be printed.</summary>
    public string? InternalRemarks { get; set; }
    /// <summary>Printable remark.</summary>
    public string? PrintRemarks { get; set; }

    public double Quantity { get; set; } = 1.0;
    public string Unit { get; set; } = DefaultUnit;

    /// <summary>Optional label before unit/quantity line, e.g. Fläche, Anzahl, Länge.</summary>
    public string? QuantityLabel { get; set; }
    /// <summary>Controls whether EP/Total placeholders are rendered in the output.</summary>
    public bool ShowPriceFields { get; set; } = true;
    /// <summary>Placeholder text for the unit price field in LV-style output.</summary>
    public string UnitPricePlaceholder { get; set; } = TenderPricePlaceholder.Default;
    /// <summary>Placeholder text for the total price field in LV-style output.</summary>
    public string TotalPricePlaceholder { get; set; } = TenderPricePlaceholder.Default;

    public int SortOrder { get; set; }

    public bool IsIncluded { get; set; } = true;
    public bool IsOptional { get; set; }
    /// <summary>True if the assigned position was changed after assignment.</summary>
    public bool IsLocallyModified { get; set; }

    /// <summary>
    /// Creates an <see cref="AssignedTenderPosition"/> from a <see cref="TenderCatalogPosition"/>,
    /// copying all relevant values into a new snapshot object.
    /// </summary>
    public static AssignedTenderPosition CreateAssignedFromCatalog(
        TenderCatalogPosition source,
        int sortOrder)
    {
        return new AssignedTenderPosition
        {
            AssignedId = Guid.NewGuid(),
            SourceCatalogId = source.Id,

            PositionNumber = source.PositionNumber,
            BkpCode = source.BkpCode,
            NpkChapterHint = source.NpkChapterHint,

            Title = source.Title,
            TenderText = source.TenderText,

            InternalRemarks = source.InternalRemarks,
            PrintRemarks = source.PrintRemarks,

            Quantity = source.DefaultQuantity ?? 1.0,
            Unit = string.IsNullOrWhiteSpace(source.Unit) ? DefaultUnit : source.Unit,

            QuantityLabel = source.QuantityLabel,
            ShowPriceFields = source.ShowPriceFields,
            UnitPricePlaceholder = source.UnitPricePlaceholder,
            TotalPricePlaceholder = source.TotalPricePlaceholder,

            SortOrder = sortOrder,

            IsIncluded = true,
            IsOptional = false,
            IsLocallyModified = false
        };
    }
}
