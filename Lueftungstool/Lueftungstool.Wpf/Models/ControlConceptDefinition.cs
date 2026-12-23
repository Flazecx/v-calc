namespace Lueftungstool.Wpf.Models;

/// <summary>
/// Per-Anlage control-concept definition for the "Funktion &amp; Regelung" module.
/// <para>
/// This is the single source of truth for all control-relevant settings of one
/// ventilation system. Each <c>AnlageContentVm</c> owns exactly one instance of
/// this class; no global shared instance is used.
/// </para>
/// <para>
/// It aggregates four strongly-typed sub-configurations:
/// <list type="bullet">
///   <item><see cref="OperatingMode"/> – available operating modes and startup logic</item>
///   <item><see cref="Functions"/>    – equipment and control-strategy flags</item>
///   <item><see cref="Safety"/>       – safety and interlock configuration</item>
///   <item><see cref="Setpoints"/>    – numeric setpoint values</item>
/// </list>
/// </para>
/// </summary>
public class ControlConceptDefinition
{
    /// <summary>Operating-mode configuration (Betriebsarten).</summary>
    public OperatingModeConfig OperatingMode { get; set; } = new();

    /// <summary>Equipment and control-function configuration (Funktionen).</summary>
    public FunctionConfig Functions { get; set; } = new();

    /// <summary>Safety and interlock configuration (Sicherheitslogik).</summary>
    public SafetyConfig Safety { get; set; } = new();

    /// <summary>Numeric setpoint configuration (Sollwerte).</summary>
    public SetpointConfig Setpoints { get; set; } = new();
    /// <summary>Configured MSRL operating-stage programs, e.g. CO2-based fan stages.</summary>
    /// <remarks>
    /// Retained for backward-compatibility and migration.
    /// New code should use <see cref="FanSequence"/> instead.
    /// </remarks>
    public System.Collections.Generic.List<OperatingStageProgramDefinition> OperatingStagePrograms { get; set; } = new();

    /// <summary>
    /// Generalized fan sequence definition.
    /// <para>
    /// This is the canonical model introduced to replace the flat
    /// <see cref="OperatingStagePrograms"/> list.  When loading older project files
    /// where this property is <c>null</c>, the loader migrates the legacy
    /// <see cref="OperatingStagePrograms"/> data automatically.
    /// </para>
    /// </summary>
    public FanSequenceDefinition? FanSequence { get; set; }

    public WrgSequenceDefinition? WrgSequence { get; set; }
    public HeaterSequenceDefinition? HeaterSequence { get; set; }
    public CoolerSequenceDefinition? CoolerSequence { get; set; }
    public HumidifierSequenceDefinition? HumidifierSequence { get; set; }
    public SafetySequenceDefinition? SafetySequence { get; set; }

    /// <summary>
    /// Betriebsartabhängige Sollwerte je Regelkreis (Schlüssel = <see cref="Regelkreis.Key"/>).
    /// Additiv/leer per Default → ältere Projekte laden unverändert. Fehlt ein Eintrag, gilt der
    /// aus der Sequenz abgeleitete Default-Sollwert.
    /// </summary>
    public System.Collections.Generic.List<RegelkreisSollwertOverride> RegelkreisSollwerte { get; set; } = new();
}
