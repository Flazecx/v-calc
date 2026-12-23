using System;

namespace Lueftungstool.Wpf.ViewModels.QuickSearch;

/// <summary>
/// Ein Treffer der Schnellsuche (Ctrl+K). <see cref="Activate"/> springt zum Ziel.
/// </summary>
public sealed class QuickSearchResult
{
    public required string Title { get; init; }
    public required string Category { get; init; }
    public required Action Activate { get; init; }
}
