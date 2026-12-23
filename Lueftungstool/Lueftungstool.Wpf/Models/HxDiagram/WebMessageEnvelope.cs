using System.Text.Json.Serialization;

namespace Lueftungstool.Wpf.Models.HxDiagram;

public sealed class WebMessageEnvelope<T>
{
    public string Type    { get; init; } = "";
    public int    Version { get; init; } = 1;
    public T?     Payload { get; init; }
}
