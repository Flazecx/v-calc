using Lueftungstool.Wpf.Models;

namespace Lueftungstool.Wpf.Services;

/// <summary>
/// Creates conservative default operating-stage programs for the MSRL module.
/// The first implementation focuses on CO2-based fan stages and provides a
/// directly editable seed that can later be refined in the UI.
/// </summary>
public static class MsrlOperatingStageDefaults
{
    /// <summary>
    /// Builds a four-stage CO2 operating program.
    /// </summary>
    /// <param name="nominalSupplyAirflow_m3h">Nominal supply airflow of the plant.</param>
    /// <param name="nominalExtractAirflow_m3h">Nominal extract airflow of the plant.</param>
    /// <remarks>
    /// Einen Drucksollwert je Stufe setzt das Programm nicht: Er hängt vom Netz ab und wird bei der
    /// Inbetriebnahme festgelegt.
    /// </remarks>
    public static OperatingStageProgramDefinition CreateCo2FanStageProgram(
        double nominalSupplyAirflow_m3h,
        double nominalExtractAirflow_m3h)
    {
        var supply = Math.Max(0, nominalSupplyAirflow_m3h);
        var extract = Math.Max(0, nominalExtractAirflow_m3h);

        if (supply <= 0) supply = 1000;
        if (extract <= 0) extract = supply;

        return new OperatingStageProgramDefinition
        {
            Name = "CO2-Betriebsstufen",
            TriggerType = StageTriggerType.Co2,
            TriggerUnit = "ppm",
            Stages = new List<OperatingStageDefinition>
            {
                CreateStage(1, "Grundlüftung", 0,    800, 0.25 * supply, 0.25 * extract),
                CreateStage(2, "Stufe 2",      800,  1000, 0.50 * supply, 0.50 * extract),
                CreateStage(3, "Stufe 3",      1000, 1200, 0.75 * supply, 0.75 * extract),
                CreateStage(4, "Volllast",     1200, 1500, 1.00 * supply, 1.00 * extract),
            }
        };
    }

    /// <summary>
    /// Builds a default <see cref="FanSequenceDefinition"/> with four CO₂-based
    /// stages using the same conservative percentages as
    /// <see cref="CreateCo2FanStageProgram"/>.
    /// </summary>
    public static FanSequenceDefinition CreateDefaultCo2FanSequence(
        double nominalSupplyAirflow_m3h,
        double nominalExtractAirflow_m3h)
    {
        var supply  = Math.Max(0, nominalSupplyAirflow_m3h);
        var extract = Math.Max(0, nominalExtractAirflow_m3h);

        if (supply  <= 0) supply  = 1000;
        if (extract <= 0) extract = supply;

        return new FanSequenceDefinition
        {
            InputType             = FanSequenceInputType.CO2,
            Mode                  = FanSequenceMode.Stufen,
            DisplayName           = "CO2-Betriebsstufen",
            InputUnit             = "ppm",
            MaxAirflowSupply_m3h  = supply,
            MaxAirflowExtract_m3h = extract,
            Stages = new List<FanStageDefinition>
            {
                CreateFanStage(1, "Grundlüftung", 0,    800,  Math.Round(0.25 * supply, 0), Math.Round(0.25 * extract, 0)),
                CreateFanStage(2, "Stufe 2",      800,  1000, Math.Round(0.50 * supply, 0), Math.Round(0.50 * extract, 0)),
                CreateFanStage(3, "Stufe 3",      1000, 1200, Math.Round(0.75 * supply, 0), Math.Round(0.75 * extract, 0)),
                CreateFanStage(4, "Volllast",     1200, 1500, Math.Round(1.00 * supply, 0), Math.Round(1.00 * extract, 0)),
            },
        };
    }

    private static FanStageDefinition CreateFanStage(
        int stageNo,
        string label,
        double lowerBound,
        double upperBound,
        double supplyAirflow_m3h,
        double extractAirflow_m3h)
        => new()
        {
            StageNo            = stageNo,
            Label              = label,
            LowerBound         = lowerBound,
            UpperBound         = upperBound,
            SupplyAirflow_m3h  = supplyAirflow_m3h,
            ExtractAirflow_m3h = extractAirflow_m3h,
        };

    private static OperatingStageDefinition CreateStage(
        int stageNo,
        string label,
        double lowerPpm,
        double upperPpm,
        double supplyAirflow_m3h,
        double extractAirflow_m3h)
        => new()
        {
            StageNo = stageNo,
            Label = label,
            LowerBound = lowerPpm,
            UpperBound = upperPpm,
            SupplyAirflow_m3h = Math.Round(supplyAirflow_m3h, 0),
            ExtractAirflow_m3h = Math.Round(extractAirflow_m3h, 0),
            PressureSetpointPa = null,
            FanSpeedPercent = null,
        };
}
