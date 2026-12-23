namespace Lueftungstool.Wpf.Models;

/// <summary>
/// Type of heat-recovery unit installed in the ventilation system.
/// </summary>
public enum WrgTypConfig
{
    /// <summary>Rotary heat exchanger (Rotationswärmetauscher).</summary>
    Rotationswaermetauscher,

    /// <summary>Plate heat exchanger (Plattenwärmetauscher).</summary>
    Plattenwaermetauscher,

    /// <summary>Run-around coil system (Kreislaufverbund).</summary>
    Kreislaufverbund
}

/// <summary>
/// Describes which equipment, functions, and control strategies are active
/// for a ventilation system.
/// </summary>
public class FunctionConfig
{
    // ── Fans ──

    /// <summary>Supply-air fan is present.</summary>
    public bool ZuluftventilatorEnabled { get; set; } = true;

    /// <summary>Extract-air fan is present.</summary>
    public bool AbluftventilatorEnabled { get; set; } = true;

    // ── Heat recovery ──

    /// <summary>Heat-recovery unit (WRG) is present.</summary>
    public bool WrgEnabled { get; set; }

    /// <summary>Type of heat-recovery unit, when <see cref="WrgEnabled"/> is <c>true</c>.</summary>
    public WrgTypConfig WrgTyp { get; set; } = WrgTypConfig.Rotationswaermetauscher;

    // ── Heating / cooling / humidity ──

    /// <summary>Heating coil (Heizregister) is present.</summary>
    public bool HeizregisterEnabled { get; set; }

    /// <summary>Cooling coil (Kühlregister) is present.</summary>
    public bool KuehlregisterEnabled { get; set; }

    /// <summary>Humidifier (Befeuchter) is present.</summary>
    public bool BefeuchterEnabled { get; set; }

    /// <summary>Dehumidification (Entfeuchtung) is active.</summary>
    public bool EntfeuchtungEnabled { get; set; }

    // ── Air circulation / bypass ──

    /// <summary>Recirculation (Umluft) is supported.</summary>
    public bool UmluftEnabled { get; set; }

    /// <summary>Bypass damper is present.</summary>
    public bool BypassEnabled { get; set; }

    // ── Volume control ──

    /// <summary>Variable Air Volume (VAV) control is active.</summary>
    public bool VavEnabled { get; set; }

    /// <summary>Constant volume regulator (KVR) is used instead of VAV.</summary>
    public bool KvrEnabled { get; set; }

    // ── Demand-based control ──

    /// <summary>CO₂-based demand control is active.</summary>
    public bool Co2RegelungEnabled { get; set; }

    /// <summary>Duct-pressure control is active.</summary>
    public bool DruckregelungEnabled { get; set; }

    /// <summary>Cascade temperature control is active.</summary>
    public bool KaskadenregelungEnabled { get; set; }

    /// <summary>Demand-based (Bedarfsführung) control strategy is active.</summary>
    public bool BedarfsfuehrungEnabled { get; set; }

    /// <summary>Occupancy-based (Anwesenheit) control is active.</summary>
    public bool AnwesenheitEnabled { get; set; }
}
