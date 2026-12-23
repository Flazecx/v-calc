using System.Collections.Generic;

namespace Lueftungstool.Wpf.ViewModels;

/// <summary>
/// Immutable snapshot of fan-sequence configuration used by
/// <c>FanSequenceDiagramControl</c> to render an engineering sequence diagram.
/// The ViewModel computes this object; the control renders it deterministically.
/// </summary>
public sealed class FanSequenceDiagramData
{
    /// <summary>Visual form of the diagram.</summary>
    public FanSequenceDiagramType DiagramType { get; init; }

    // ── Axis bounds (data units) ───────────────────────────────────────────

    /// <summary>X-axis lower bound.</summary>
    public double XMin { get; init; }

    /// <summary>X-axis upper bound.</summary>
    public double XMax { get; init; }

    /// <summary>Y-axis lower bound (typically 0).</summary>
    public double YMin { get; init; }

    /// <summary>Y-axis upper bound.</summary>
    public double YMax { get; init; }

    // ── Axis labels ───────────────────────────────────────────────────────

    /// <summary>X-axis unit label, e.g. "CO₂ [ppm]" or "Druck [Pa]".</summary>
    public string XAxisLabel { get; init; } = "";

    /// <summary>Y-axis unit label, e.g. "V̇ [m³/h]".</summary>
    public string YAxisLabel { get; init; } = "";

    // ── Step diagram data (DiagramType == Steps) ──────────────────────────

    /// <summary>
    /// Ordered list of discrete stages for the step diagram.
    /// Each segment covers the CO₂ range [XFrom, XTo] at the given airflow level.
    /// </summary>
    public IReadOnlyList<FanStepSegment> Steps { get; init; } = System.Array.Empty<FanStepSegment>();

    // ── Linear diagram data (DiagramType == Linear) ───────────────────────

    /// <summary>X value at which the linear ramp starts (end of min plateau).</summary>
    public double LinearStart { get; init; }

    /// <summary>X value at which the linear ramp ends (start of max plateau).</summary>
    public double LinearEnd { get; init; }

    /// <summary>Minimum airflow [m³/h] — Y value on the lower plateau.</summary>
    public double MinAirflow { get; init; }

    /// <summary>Maximum airflow [m³/h] — Y value on the upper plateau.</summary>
    public double MaxAirflow { get; init; }
}

/// <summary>
/// Discriminates between the two visual forms of the fan sequence diagram.
/// </summary>
public enum FanSequenceDiagramType
{
    /// <summary>Discrete step diagram (CO₂ + Stufen).</summary>
    Steps,

    /// <summary>Piecewise-linear min-plateau → ramp → max-plateau diagram.</summary>
    Linear,
}

/// <summary>
/// A single stage segment in a <see cref="FanSequenceDiagramType.Steps"/> diagram.
/// </summary>
public sealed class FanStepSegment
{
    /// <summary>Lower input bound (inclusive) in data units.</summary>
    public double XFrom { get; init; }

    /// <summary>Upper input bound in data units.</summary>
    public double XTo { get; init; }

    /// <summary>Supply airflow for this stage [m³/h].</summary>
    public double Airflow { get; init; }

    /// <summary>Human-readable label (e.g. "Stufe 2" or a custom name).</summary>
    public string Label { get; init; } = "";
}

/// <summary>
/// Shared numeric utilities used by both the ViewModel (axis max computation)
/// and the rendering control (tick generation).
/// </summary>
public static class DiagramMath
{
    /// <summary>
    /// Returns the nearest "nice" number (1, 2, 5 or 10 × power-of-ten)
    /// that is greater than or equal to <paramref name="x"/>.
    /// Used for generating clean axis steps.
    /// </summary>
    public static double NiceNumber(double x)
    {
        if (x <= 0) return 1;
        double exp  = Math.Floor(Math.Log10(x));
        double frac = x / Math.Pow(10, exp);
        double nice;
        if (frac <= 1.5)
            nice = 1;
        else if (frac <= 3.5)
            nice = 2;
        else if (frac <= 7.5)
            nice = 5;
        else
            nice = 10;
        return nice * Math.Pow(10, exp);
    }
}
