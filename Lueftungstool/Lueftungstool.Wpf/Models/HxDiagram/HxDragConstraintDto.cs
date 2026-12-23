namespace Lueftungstool.Wpf.Models.HxDiagram;

public sealed class HxDragConstraintDto
{
    public string  Type   { get; init; } = "";
    public double  InletT { get; init; }
    public double  InletX { get; init; }

    // Cooler-only fields
    public double? AdpT { get; init; }
    public double? AdpX { get; init; }
    public double? Tdp  { get; init; }
}
