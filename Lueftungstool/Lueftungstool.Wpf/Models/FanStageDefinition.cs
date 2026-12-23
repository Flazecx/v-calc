namespace Lueftungstool.Wpf.Models;

/// <summary>
/// Defines a single discrete stage inside a <see cref="FanSequenceDefinition"/>
/// (used when <see cref="FanSequenceDefinition.Mode"/> is <see cref="FanSequenceMode.Stufen"/>).
/// </summary>
public class FanStageDefinition
{
    /// <summary>Running stage number (1..n).</summary>
    public int StageNo { get; set; }

    /// <summary>Optional display label, e.g. "Grundlüftung" or "Stufe 3".</summary>
    public string Label { get; set; } = "";

    /// <summary>Inclusive lower input bound (e.g. CO₂ ppm).</summary>
    public double LowerBound { get; set; }

    /// <summary>Exclusive upper input bound (e.g. CO₂ ppm).</summary>
    public double UpperBound { get; set; }

    /// <summary>Assigned supply airflow for this stage [m³/h].</summary>
    public double SupplyAirflow_m3h { get; set; }

    /// <summary>Assigned extract airflow for this stage [m³/h].</summary>
    public double ExtractAirflow_m3h { get; set; }
}
