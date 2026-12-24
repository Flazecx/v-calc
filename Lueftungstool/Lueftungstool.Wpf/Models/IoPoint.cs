namespace Lueftungstool.Wpf.Models;

/// <summary>
/// Defines where an IO point is positioned relative to its attached device or duct section.
/// </summary>
public enum IoPlacement
{
    /// <summary>Positioned upstream (before) the device in the air flow direction.</summary>
    BeforeDevice,
    /// <summary>Positioned downstream (after) the device in the air flow direction.</summary>
    AfterDevice,
    /// <summary>Overlaid on the device block itself.</summary>
    OnDevice,
    /// <summary>Positioned above the device.</summary>
    Above,
    /// <summary>Positioned below the device.</summary>
    Below
}

/// <summary>
/// Controls which layers are visible in the schema canvas.
/// </summary>
public enum SchemaDisplayMode
{
    /// <summary>Show only the apparatus/device layer (no IO points).</summary>
    SchemaOnly,
    /// <summary>Show only the IO-points layer (devices/tracks hidden).</summary>
    IoOnly,
    /// <summary>Show both the apparatus layer and the IO-points layer.</summary>
    SchemaAndIo
}

/// <summary>
/// Describes the functional type of an IO point in the schema.
/// </summary>
public enum IoPointType
{
    TemperatureSensor,
    HumiditySensor,
    PressureSensor,
    DifferentialPressureSensor,
    FrostProtectionThermostat,
    AirflowSensor,

    DamperActuator,
    ValveActuator,

    FanEnable,
    FanFault,
    OperatingIndicator,
    EndSwitch,

    FireDamperFeedback,

    // Erweiterte MSRL-Typen (mit eigenem Symbol)
    OutdoorTemperatureSensor,   // AT
    RoomTemperatureSensor,      // RT
    AirQualitySensor,           // Q (CO₂/VOC)
    RotationSpeedSensor,        // n
    Thermostat,                 // T (Schaltkontakt)
    RoomThermostat,             // RT (Schaltkontakt)
    Hygrostat,                  // r.F. (Schaltkontakt)
    DifferentialPressureSwitch, // Δp-Wächter
    RotationSpeedSwitch,        // n-Wächter
    FlowSwitch,                 // Strömungswächter Sw
    SetpointAdjuster,           // Sollwertgeber
    FrequencyConverter,         // Frequenzumformer Fu
    TimeSwitch,                 // Schaltuhr
    RepairSwitch,               // Revisions-/Reparaturschalter (am Ende anhängen → Persistenz-Werte stabil)
    EcDriveSetpoint,            // Drehzahlsollwert EC-Motor (Antrieb im Ventilator, kein Schrank-FU)
    SmokeDetector,              // Rauchmelder (z. B. direkt an einer Brandschutzklappe)
    PresenceDetector            // Präsenzmelder im Raum (Schaltkontakt)
}

/// <summary>
/// Represents a graphical IO point in the schema, linked to a schema component
/// and optionally to a logical <see cref="IoEntry"/> for I/O lists and reports.
/// </summary>
public class IoPoint
{
    /// <summary>Unique identifier of this IO point.</summary>
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Display name of the IO point.</summary>
    public string Name { get; set; } = "";

    /// <summary>Functional type of the IO point (sensor, actuator, etc.).</summary>
    public IoPointType Type { get; set; }

    /// <summary>
    /// Reference to the schema component (device) this IO point is attached to.
    /// Corresponds to <see cref="Lueftungstool.Wpf.ViewModels.DeviceViewModel.Id"/>.
    /// </summary>
    public Guid? AttachedComponentId { get; set; }

    /// <summary>
    /// Integer ID of the schema device this IO point is visually attached to.
    /// Corresponds to <see cref="Lueftungstool.Wpf.ViewModels.DeviceViewModel.Id"/>.
    /// </summary>
    public int? AttachedSchemaDeviceId { get; set; }

    /// <summary>Placement of this IO point relative to its attached device.</summary>
    public IoPlacement Placement { get; set; } = IoPlacement.Above;

    /// <summary>Signal type: AI, AO, DI, or DO.</summary>
    public string SignalType { get; set; } = "";

    /// <summary>Engineering unit (e.g. "°C", "Pa", "%").</summary>
    public string Unit { get; set; } = "";

    /// <summary>Indicates whether this IO point is required for the functional description.</summary>
    public bool IsRequiredForFunction { get; set; }

    /// <summary>
    /// Optional reference to a logical <see cref="IoEntry"/> for I/O lists and MSRL reports.
    /// </summary>
    public Guid? IoEntryReferenceId { get; set; }

    /// <summary>Function description of the IO point (e.g., "Regelgrösse Zulufttemperatur").</summary>
    public string Funktion { get; set; } = "";
}
