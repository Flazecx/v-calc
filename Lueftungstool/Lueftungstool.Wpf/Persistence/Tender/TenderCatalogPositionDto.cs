namespace Lueftungstool.Wpf.Persistence.Tender;

/// <summary>
/// Serializable DTO for persisting a <see cref="global::Lueftungstool.Core.Domain.Tender.TenderCatalogPosition"/>.
/// </summary>
public sealed class TenderCatalogPositionDto
{
    public Guid Id { get; set; }

    public string? PositionNumber { get; set; }
    public string? BkpCode { get; set; }
    public string? NpkChapterHint { get; set; }

    public string? Title { get; set; }
    public string? TenderText { get; set; }

    public string? InternalRemarks { get; set; }
    public string? PrintRemarks { get; set; }

    public string? Unit { get; set; }
    public double? DefaultQuantity { get; set; }

    public string? QuantityLabel { get; set; }
    public bool? ShowPriceFields { get; set; }
    public string? UnitPricePlaceholder { get; set; }
    public string? TotalPricePlaceholder { get; set; }

    public List<string>? Tags { get; set; }

    public bool IsFavorite { get; set; }
    public bool IsArchived { get; set; }

    public DateTime CreatedUtc { get; set; }
    public DateTime ModifiedUtc { get; set; }
}
