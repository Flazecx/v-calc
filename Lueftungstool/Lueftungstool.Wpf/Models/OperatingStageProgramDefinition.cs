namespace Lueftungstool.Wpf.Models;

/// <summary>
/// Trigger variable used to select a ventilator operating stage program.
/// </summary>
public enum StageTriggerType
{
    None,
    Co2,
    Presence,
    TimeProgram,
    Manual
}

/// <summary>
/// Defines one operating-stage program for a ventilation plant.
/// Intended as the persistence and generation backbone for MSRL stage diagrams
/// (e.g. CO2-based fan stages with assigned airflows and optional pressure setpoints).
/// </summary>
public class OperatingStageProgramDefinition
{
    /// <summary>
    /// Human-readable program name shown in the MSRL module and in report output.
    /// </summary>
    public string Name { get; set; } = "Betriebsstufen";

    /// <summary>
    /// Selection trigger for this program.
    /// </summary>
    public StageTriggerType TriggerType { get; set; } = StageTriggerType.Co2;

    /// <summary>
    /// Engineering unit of the trigger variable, e.g. "ppm".
    /// </summary>
    public string TriggerUnit { get; set; } = "ppm";

    /// <summary>
    /// Ordered stage definitions.
    /// </summary>
    public List<OperatingStageDefinition> Stages { get; set; } = new();
}

/// <summary>
/// One operating stage inside an <see cref="OperatingStageProgramDefinition"/>.
/// </summary>
public class OperatingStageDefinition
{
    /// <summary>
    /// Running stage number (1..n).
    /// </summary>
    public int StageNo { get; set; }

    /// <summary>
    /// Optional display label, e.g. "Grundlüftung" or "Stufe 3".
    /// </summary>
    public string Label { get; set; } = "";

    /// <summary>
    /// Inclusive lower trigger bound, e.g. CO2 lower threshold in ppm.
    /// </summary>
    public double LowerBound { get; set; }

    /// <summary>
    /// Exclusive upper trigger bound, e.g. CO2 upper threshold in ppm.
    /// </summary>
    public double UpperBound { get; set; }

    /// <summary>
    /// Assigned supply airflow for this stage.
    /// </summary>
    public double SupplyAirflow_m3h { get; set; }

    /// <summary>
    /// Assigned extract airflow for this stage.
    /// </summary>
    public double ExtractAirflow_m3h { get; set; }

    /// <summary>
    /// Optional duct/static pressure setpoint for pressure-controlled fans.
    /// </summary>
    public double? PressureSetpointPa { get; set; }

    /// <summary>
    /// Optional fan-speed target in percent.
    /// </summary>
    public double? FanSpeedPercent { get; set; }
}
