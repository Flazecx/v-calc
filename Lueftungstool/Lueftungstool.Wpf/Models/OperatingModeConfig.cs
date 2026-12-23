namespace Lueftungstool.Wpf.Models;

/// <summary>
/// Startup / release logic for the ventilation system.
/// </summary>
public enum StartlogikTyp
{
    /// <summary>Time schedule controls the release.</summary>
    Zeitprogramm,

    /// <summary>External digital signal releases the system.</summary>
    ExterneFreigabe,

    /// <summary>Both time schedule and external signal are required.</summary>
    Kombiniert,

    /// <summary>Manual operator action releases the system.</summary>
    Manuell
}

/// <summary>
/// Describes which operating modes are available for a ventilation system
/// and how the startup / release logic is configured.
/// </summary>
public class OperatingModeConfig
{
    // ── Active modes ──

    /// <summary>Off mode is supported (system can be switched off entirely).</summary>
    public bool Aus { get; set; } = true;

    /// <summary>Comfort mode (full ventilation) is supported.</summary>
    public bool Komfort { get; set; } = true;

    /// <summary>Reduced mode (partial ventilation) is supported.</summary>
    public bool Reduziert { get; set; } = true;

    /// <summary>Night mode (reduced ventilation at night) is supported.</summary>
    public bool Nacht { get; set; }

    /// <summary>Summer mode is supported.</summary>
    public bool Sommer { get; set; }

    /// <summary>Winter mode is supported.</summary>
    public bool Winter { get; set; }

    /// <summary>Manual (hand) override mode is supported.</summary>
    public bool Hand { get; set; } = true;

    /// <summary>Frost-protection mode is supported.</summary>
    public bool Frostschutz { get; set; } = true;

    /// <summary>Fire/smoke evacuation mode is supported.</summary>
    public bool Brandfall { get; set; }

    // ── Startup / release logic ──

    /// <summary>Defines how the system is released to run.</summary>
    public StartlogikTyp Startlogik { get; set; } = StartlogikTyp.Zeitprogramm;
}
