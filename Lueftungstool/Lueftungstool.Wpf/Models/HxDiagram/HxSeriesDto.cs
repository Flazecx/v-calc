using System.Collections.Generic;

namespace Lueftungstool.Wpf.Models.HxDiagram;

public sealed class HxSeriesDto
{
    public string           Medium { get; init; } = "";
    public List<HxPointDto> Points { get; init; } = new();
}
