using System.Collections.Generic;
using System.Linq;

namespace Lueftungstool.Wpf.Models;

/// <summary>
/// Generalized fan sequence definition that supports multiple input types and
/// control modes.  This is the preferred model going forward; it replaces the
/// earlier <see cref="OperatingStageProgramDefinition"/> for new data.
/// The legacy class is retained alongside this one for backward-compatibility
/// and migration of older project files.
/// </summary>
/// <remarks>
/// When <see cref="Mode"/> is <see cref="FanSequenceMode.Stufen"/> the
/// <see cref="Stages"/> list is used.  For continuous / pressure modes the
/// envelope properties (<see cref="MinAirflowSupply_m3h"/> etc.) and / or
/// <see cref="LinearStart"/> / <see cref="LinearEnd"/> / pressure properties are used.
/// </remarks>
public class FanSequenceDefinition
{
    /// <summary>The demand signal that drives the sequence.</summary>
    public FanSequenceInputType InputType { get; set; } = FanSequenceInputType.CO2;

    /// <summary>How the fan output is shaped.</summary>
    public FanSequenceMode Mode { get; set; } = FanSequenceMode.Stufen;

    /// <summary>Human-readable name shown in the MSRL module and reports.</summary>
    public string DisplayName { get; set; } = "Betriebsstufen";

    /// <summary>Engineering unit of the input variable, e.g. "ppm" or "Pa".</summary>
    public string InputUnit { get; set; } = "ppm";

    // ── Airflow envelope (all modes) ─────────────────────────────────────────

    /// <summary>Minimum supply airflow [m³/h] (relevant for Stufenlos / KVR).</summary>
    public double MinAirflowSupply_m3h { get; set; }

    /// <summary>Maximum (nominal) supply airflow [m³/h].</summary>
    public double MaxAirflowSupply_m3h { get; set; }

    /// <summary>Minimum extract airflow [m³/h] (relevant for Stufenlos / KVR).</summary>
    public double MinAirflowExtract_m3h { get; set; }

    /// <summary>Maximum (nominal) extract airflow [m³/h].</summary>
    public double MaxAirflowExtract_m3h { get; set; }

    // ── Linear / continuous mode ─────────────────────────────────────────────

    /// <summary>Input value at which linear modulation starts.</summary>
    public double LinearStart { get; set; }

    /// <summary>Input value at which linear modulation reaches maximum.</summary>
    public double LinearEnd { get; set; }

    // ── Pressure mode ────────────────────────────────────────────────────────

    /// <summary>Minimum static pressure setpoint [Pa] (Konstantdruck / KVR).</summary>
    public double PressureMinPa { get; set; }

    /// <summary>Maximum static pressure setpoint [Pa] (Konstantdruck / KVR).</summary>
    public double PressureMaxPa { get; set; }

    // ── Stage mode ───────────────────────────────────────────────────────────

    /// <summary>
    /// Ordered stage definitions.
    /// Used when <see cref="Mode"/> is <see cref="FanSequenceMode.Stufen"/>.
    /// </summary>
    public List<FanStageDefinition> Stages { get; set; } = new();

    /// <summary>
    /// Die Luftmengen der Stufen sind noch die Startwerte – ein fester Anteil der
    /// Auslegungsluftmenge – und folgen ihr, wenn sie sich ändert. Sobald der Anwender eine
    /// Luftmenge oder die Zahl der Stufen ändert, gelten seine Werte.
    /// </summary>
    public bool LuftmengenFolgenAuslegung { get; set; }

    // ── Migration helpers ────────────────────────────────────────────────────

    /// <summary>
    /// Creates a <see cref="FanSequenceDefinition"/> by migrating a legacy
    /// <see cref="OperatingStageProgramDefinition"/>.
    /// </summary>
    public static FanSequenceDefinition FromLegacyProgram(OperatingStageProgramDefinition program)
    {
        var inputType = program.TriggerType switch
        {
            StageTriggerType.Presence    => FanSequenceInputType.Praesenz,
            StageTriggerType.TimeProgram => FanSequenceInputType.Zeitprogramm,
            StageTriggerType.Manual      => FanSequenceInputType.Hand,
            _                            => FanSequenceInputType.CO2,
        };

        var stages = program.Stages
            .Select(s => new FanStageDefinition
            {
                StageNo            = s.StageNo,
                Label              = s.Label,
                LowerBound         = s.LowerBound,
                UpperBound         = s.UpperBound,
                SupplyAirflow_m3h  = s.SupplyAirflow_m3h,
                ExtractAirflow_m3h = s.ExtractAirflow_m3h,
            })
            .ToList();

        double maxSupply  = stages.Count > 0 ? stages.Max(s => s.SupplyAirflow_m3h)  : 0;
        double maxExtract = stages.Count > 0 ? stages.Max(s => s.ExtractAirflow_m3h) : 0;

        return new FanSequenceDefinition
        {
            InputType             = inputType,
            Mode                  = FanSequenceMode.Stufen,
            DisplayName           = program.Name,
            InputUnit             = program.TriggerUnit,
            MaxAirflowSupply_m3h  = maxSupply,
            MaxAirflowExtract_m3h = maxExtract,
            Stages                = stages,
        };
    }
}
