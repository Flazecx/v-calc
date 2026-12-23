using Lueftungstool.Core.Domain.Tender;
using Lueftungstool.Wpf.Persistence.Tender;

namespace Lueftungstool.Wpf.Services.Tender;

/// <summary>
/// Provides mapping between tender domain models and their persistence DTOs.
/// Mapping is tolerant of null/missing fields from older or incomplete files.
/// </summary>
public static class TenderPositionMapper
{
    /// <summary>
    /// Converts a <see cref="TenderCatalogPosition"/> to a <see cref="TenderCatalogPositionDto"/> for persistence.
    /// </summary>
    public static TenderCatalogPositionDto ToDto(TenderCatalogPosition model)
    {
        return new TenderCatalogPositionDto
        {
            Id = model.Id,
            PositionNumber = model.PositionNumber,
            BkpCode = model.BkpCode,
            NpkChapterHint = model.NpkChapterHint,
            Title = model.Title,
            TenderText = model.TenderText,
            InternalRemarks = model.InternalRemarks,
            PrintRemarks = model.PrintRemarks,
            Unit = model.Unit,
            DefaultQuantity = model.DefaultQuantity,
            QuantityLabel = model.QuantityLabel,
            ShowPriceFields = model.ShowPriceFields,
            UnitPricePlaceholder = model.UnitPricePlaceholder,
            TotalPricePlaceholder = model.TotalPricePlaceholder,
            Tags = model.Tags.Count > 0 ? new List<string>(model.Tags) : null,
            IsFavorite = model.IsFavorite,
            IsArchived = model.IsArchived,
            CreatedUtc = model.CreatedUtc,
            ModifiedUtc = model.ModifiedUtc
        };
    }

    /// <summary>
    /// Converts a <see cref="TenderCatalogPositionDto"/> to a <see cref="TenderCatalogPosition"/>.
    /// Null string values are mapped to empty strings; null tag lists map to empty lists.
    /// </summary>
    public static TenderCatalogPosition FromDto(TenderCatalogPositionDto dto)
    {
        return new TenderCatalogPosition
        {
            Id = dto.Id,
            PositionNumber = dto.PositionNumber ?? "",
            BkpCode = dto.BkpCode ?? "",
            NpkChapterHint = dto.NpkChapterHint,
            Title = dto.Title ?? "",
            TenderText = dto.TenderText ?? "",
            InternalRemarks = dto.InternalRemarks,
            PrintRemarks = dto.PrintRemarks,
            Unit = dto.Unit ?? "",
            DefaultQuantity = dto.DefaultQuantity,
            QuantityLabel = dto.QuantityLabel,
            ShowPriceFields = dto.ShowPriceFields ?? true,
            UnitPricePlaceholder = ResolvePlaceholder(dto.UnitPricePlaceholder),
            TotalPricePlaceholder = ResolvePlaceholder(dto.TotalPricePlaceholder),
            Tags = dto.Tags != null ? new List<string>(dto.Tags) : new List<string>(),
            IsFavorite = dto.IsFavorite,
            IsArchived = dto.IsArchived,
            CreatedUtc = dto.CreatedUtc == default ? DateTime.UtcNow : dto.CreatedUtc,
            ModifiedUtc = dto.ModifiedUtc == default ? DateTime.UtcNow : dto.ModifiedUtc
        };
    }

    /// <summary>
    /// Converts an <see cref="AssignedTenderPosition"/> to an <see cref="AssignedTenderPositionDto"/> for persistence.
    /// </summary>
    public static AssignedTenderPositionDto ToDto(AssignedTenderPosition model)
    {
        return new AssignedTenderPositionDto
        {
            AssignedId = model.AssignedId,
            SourceCatalogId = model.SourceCatalogId,
            PositionNumber = model.PositionNumber,
            BkpCode = model.BkpCode,
            NpkChapterHint = model.NpkChapterHint,
            Title = model.Title,
            TenderText = model.TenderText,
            InternalRemarks = model.InternalRemarks,
            PrintRemarks = model.PrintRemarks,
            Quantity = model.Quantity,
            Unit = model.Unit,
            QuantityLabel = model.QuantityLabel,
            ShowPriceFields = model.ShowPriceFields,
            UnitPricePlaceholder = model.UnitPricePlaceholder,
            TotalPricePlaceholder = model.TotalPricePlaceholder,
            SortOrder = model.SortOrder,
            IsIncluded = model.IsIncluded,
            IsOptional = model.IsOptional,
            IsLocallyModified = model.IsLocallyModified
        };
    }

    /// <summary>
    /// Converts an <see cref="AssignedTenderPositionDto"/> to an <see cref="AssignedTenderPosition"/>.
    /// Null string values are mapped to empty strings.
    /// </summary>
    public static AssignedTenderPosition FromDto(AssignedTenderPositionDto dto)
    {
        return new AssignedTenderPosition
        {
            AssignedId = dto.AssignedId,
            SourceCatalogId = dto.SourceCatalogId,
            PositionNumber = dto.PositionNumber ?? "",
            BkpCode = dto.BkpCode ?? "",
            NpkChapterHint = dto.NpkChapterHint,
            Title = dto.Title ?? "",
            TenderText = dto.TenderText ?? "",
            InternalRemarks = dto.InternalRemarks,
            PrintRemarks = dto.PrintRemarks,
            Quantity = dto.Quantity,
            Unit = dto.Unit ?? AssignedTenderPosition.DefaultUnit,
            QuantityLabel = dto.QuantityLabel,
            ShowPriceFields = dto.ShowPriceFields ?? true,
            UnitPricePlaceholder = ResolvePlaceholder(dto.UnitPricePlaceholder),
            TotalPricePlaceholder = ResolvePlaceholder(dto.TotalPricePlaceholder),
            SortOrder = dto.SortOrder,
            IsIncluded = dto.IsIncluded,
            IsOptional = dto.IsOptional,
            IsLocallyModified = dto.IsLocallyModified
        };
    }

    /// <summary>
    /// Returns <paramref name="value"/> if non-empty, otherwise returns <see cref="TenderPricePlaceholder.Default"/>.
    /// Used for backward-compatible loading of older files that lack placeholder values.
    /// </summary>
    private static string ResolvePlaceholder(string? value)
        => string.IsNullOrEmpty(value) ? TenderPricePlaceholder.Default : value;
}
