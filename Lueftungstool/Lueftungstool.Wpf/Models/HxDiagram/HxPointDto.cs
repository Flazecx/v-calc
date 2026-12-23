namespace Lueftungstool.Wpf.Models.HxDiagram;

public sealed class HxPointDto
{
    public double T       { get; init; }
    public double X       { get; init; }
    public double Rh      { get; init; }
    public string Label   { get; init; } = "";
    public string Details { get; init; } = "";

    public int?    DeviceId       { get; init; }
    public bool    Draggable      { get; init; }
    /// <summary>
    /// Constraint parameters produced by SchemaViewModel.GetHxDragConstraint().
    /// The shape varies by device type; serialised as-is via System.Text.Json.
    /// </summary>
    public object? DragConstraint { get; init; }
}
