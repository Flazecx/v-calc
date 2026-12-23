namespace Lueftungstool.Core.Domain.Tender;

/// <summary>
/// Represents one printable tender position for later report output.
/// </summary>
public sealed record TenderPositionSnapshot(
    string PositionNumber,
    string BkpCode,
    string Title,
    string TenderText,
    double Quantity,
    string Unit,
    string? PrintRemarks,
    bool IsOptional,
    string? QuantityLabel,
    bool ShowPriceFields,
    string UnitPricePlaceholder,
    string TotalPricePlaceholder
);

/// <summary>
/// Represents one grouped tender chapter for later report output.
/// </summary>
public sealed record TenderChapterSnapshot(
    string BkpCode,
    string Title,
    IReadOnlyList<TenderPositionSnapshot> Positions
);

/// <summary>
/// Represents all printable tender data for one Anlage.
/// </summary>
public sealed record TenderSnapshot(
    string AnlageName,
    IReadOnlyList<TenderChapterSnapshot> Chapters
);
