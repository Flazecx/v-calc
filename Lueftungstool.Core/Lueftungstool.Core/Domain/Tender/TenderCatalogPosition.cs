namespace Lueftungstool.Core.Domain.Tender;

/// <summary>
/// Represents one reusable global tender catalog position.
/// </summary>
public sealed class TenderCatalogPosition
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string PositionNumber { get; set; } = "";
    public string BkpCode { get; set; } = "";
    public string? NpkChapterHint { get; set; }

    public string Title { get; set; } = "";
    public string TenderText { get; set; } = "";

    /// <summary>Internal planner note; must never be printed.</summary>
    public string? InternalRemarks { get; set; }
    /// <summary>Remark allowed for output.</summary>
    public string? PrintRemarks { get; set; }

    public string Unit { get; set; } = "";
    public double? DefaultQuantity { get; set; }

    /// <summary>Optional label before unit/quantity line, e.g. Fläche, Anzahl, Länge.</summary>
    public string? QuantityLabel { get; set; }
    /// <summary>Controls whether EP/Total placeholders are rendered in the output.</summary>
    public bool ShowPriceFields { get; set; } = true;
    /// <summary>Placeholder text for the unit price field in LV-style output.</summary>
    public string UnitPricePlaceholder { get; set; } = TenderPricePlaceholder.Default;
    /// <summary>Placeholder text for the total price field in LV-style output.</summary>
    public string TotalPricePlaceholder { get; set; } = TenderPricePlaceholder.Default;

    public List<string> Tags { get; set; } = new();

    public bool IsFavorite { get; set; }
    public bool IsArchived { get; set; }

    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    public DateTime ModifiedUtc { get; set; } = DateTime.UtcNow;
}
