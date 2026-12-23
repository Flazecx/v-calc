namespace Lueftungstool.Wpf.Models;

/// <summary>
/// Strategy used to protect the heating coil against frost.
/// </summary>
public enum FrostrategieTyp
{
    /// <summary>Stop the supply-air fan (Ventilator Aus).</summary>
    VentilatorAus,

    /// <summary>Activate a pre-heating coil (Vorheizregister).</summary>
    Vorheizregister,

    /// <summary>Switch to recirculation mode (Umluft).</summary>
    Umluft
}

/// <summary>
/// Describes the safety and interlock functions configured for a ventilation system.
/// </summary>
public class SafetyConfig
{
    // ── Safety functions ──

    /// <summary>Frost-protection function is active.</summary>
    public bool FrostschutzEnabled { get; set; } = true;

    /// <summary>Fire/smoke evacuation function is active.</summary>
    public bool BrandfallEnabled { get; set; }

    /// <summary>Maintenance / service switch (Revisionsschalter) is wired.</summary>
    public bool RevisionsschalterEnabled { get; set; } = true;

    /// <summary>Fan fault monitoring (Ventilatorstörung) is active.</summary>
    public bool VentilatorstoerungEnabled { get; set; } = true;

    /// <summary>Filter differential-pressure alarm (Filteralarm) is active.</summary>
    public bool FilteralarmEnabled { get; set; } = true;

    // ── Frost strategy ──

    /// <summary>
    /// Defines the action taken when the frost-protection threshold is reached.
    /// Only relevant when <see cref="FrostschutzEnabled"/> is <c>true</c>.
    /// </summary>
    public FrostrategieTyp Froststrategie { get; set; } = FrostrategieTyp.VentilatorAus;

    /// <summary>
    /// Frostgrenze der Wärmerückgewinnung: tiefste zulässige Fortlufttemperatur nach dem
    /// Übertrager [°C] – der Wert «FOL min» der Auslegung. Nur gesetzt, wenn die Auslegung ihn
    /// anwendet; sonst <c>null</c>. Wird bei jedem Aufbau aus dem Schema abgeleitet.
    /// </summary>
    public double? WrgFolMin_C { get; set; }
}
