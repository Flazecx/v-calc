namespace Lueftungstool.Wpf.Models;

/// <summary>
/// Severity level of a resolved interlock, message, or warning.
/// </summary>
public enum InterlockSeverity
{
    /// <summary>Informational warning – no immediate action required.</summary>
    Warning,

    /// <summary>Operational alarm – requires operator acknowledgement.</summary>
    Alarm,

    /// <summary>Safety-critical interlock – system stops or locks out.</summary>
    Safety
}

/// <summary>
/// A resolved interlock, safety action, or operational message derived from
/// the <see cref="ControlConceptDefinition"/>.
/// </summary>
public class ResolvedInterlock
{
    /// <summary>Short description of the interlock or event.</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>Human-readable trigger condition (e.g. "Frostschutzthermostat &lt; Grenzwert").</summary>
    public string Condition { get; set; } = string.Empty;

    /// <summary>Resulting action taken when the condition is true (e.g. "Ventilatoren sperren").</summary>
    public string Action { get; set; } = string.Empty;

    /// <summary>Severity of this interlock.</summary>
    public InterlockSeverity Severity { get; set; }

    /// <summary>
    /// Identifies the rule that produced this interlock
    /// (e.g. "FrostProtectionRule", "BrandfallRule").
    /// </summary>
    public string SourceKey { get; set; } = string.Empty;
}
