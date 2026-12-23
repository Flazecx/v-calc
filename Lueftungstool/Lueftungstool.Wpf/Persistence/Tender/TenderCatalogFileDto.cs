using System.Collections.Generic;

namespace Lueftungstool.Wpf.Persistence.Tender;

/// <summary>
/// Versioned root wrapper for the tender catalog JSON file.
/// </summary>
public sealed class TenderCatalogFileDto
{
    public int Version { get; set; } = 1;
    public List<TenderCatalogPositionDto> Positions { get; set; } = new();
}
