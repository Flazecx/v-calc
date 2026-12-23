using System.Collections.Generic;

namespace Lueftungstool.Wpf.Models.HxDiagram;

public sealed class HxDiagramPayload
{
    public double XMin { get; init; }
    public double XMax { get; init; }
    public double TMin { get; init; }
    public double TMax { get; init; }

    /// <summary>
    /// Ambient pressure derived from the project installation altitude [hPa].
    /// Used by the JS psychrometric helpers so that chart geometry (saturation
    /// line, r.F. curves, drag constraints) is consistent with the backend.
    /// Falls back to standard sea-level pressure (1013.25 hPa) when not set.
    /// </summary>
    public double AmbientPressure_hPa { get; init; } = 1013.25;

    /// <summary>
    /// Unique identifier for this render request.  The web diagram will echo
    /// this token back in the renderComplete notification so the WPF host can
    /// match the completion signal to the corresponding render request.
    /// </summary>
    public string? RenderToken { get; init; }

    /// <summary>
    /// True when the diagram should display winter (heating-season) data.
    /// Sent explicitly to the web diagram so it knows what state to render.
    /// </summary>
    public bool UseWinter { get; init; }

    public List<HxSeriesDto> Series { get; init; } = new();
    public List<HxLinkDto>   Links  { get; init; } = new();
}
