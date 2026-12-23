namespace Lueftungstool.Wpf.Persistence.Tender;

/// <summary>
/// Serializable DTO for persisting a <see cref="global::Lueftungstool.Core.Domain.Tender.AssignedTenderPosition"/>.
/// </summary>
public sealed class AssignedTenderPositionDto
{
    public Guid AssignedId { get; set; }
    public Guid? SourceCatalogId { get; set; }

    public string? PositionNumber { get; set; }
    public string? BkpCode { get; set; }
    public string? NpkChapterHint { get; set; }

    public string? Title { get; set; }
    public string? TenderText { get; set; }

    public string? InternalRemarks { get; set; }
    public string? PrintRemarks { get; set; }

    public double Quantity { get; set; }
    public string? Unit { get; set; }

    public string? QuantityLabel { get; set; }
    public bool? ShowPriceFields { get; set; }
    public string? UnitPricePlaceholder { get; set; }
    public string? TotalPricePlaceholder { get; set; }

    public int SortOrder { get; set; }

    public bool IsIncluded { get; set; }
    public bool IsOptional { get; set; }
    public bool IsLocallyModified { get; set; }
}
