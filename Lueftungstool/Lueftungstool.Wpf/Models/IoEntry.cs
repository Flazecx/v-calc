namespace Lueftungstool.Wpf.Models;

public enum IoRichtung { Eingang, Ausgang }
public enum IoSignalTyp { Digital, Analog }
public enum IoKategorie { Sensor, Aktor, Freigabe, Stoerung, Verriegelung, Betriebsart }

/// <summary>
/// Discriminates sensor entries so the schema canvas can render the correct symbol
/// without guessing from the generic <see cref="IoKategorie.Sensor"/> category.
/// </summary>
public enum SensorSubtype
{
    Temperature,
    Humidity,
    Pressure,
    DifferentialPressure,
    CO2,
    Airflow,
    Frost,
}

/// <summary>
/// Describes whether an <see cref="IoEntry"/> was produced by the generator,
/// created manually, or is a generator entry with manual overrides applied.
/// </summary>
public enum IoEntryOrigin
{
    /// <summary>Produced entirely by the automatic generator.</summary>
    Generated,

    /// <summary>Added manually by the user (not derived from the generator).</summary>
    ManuallyAdded,

    /// <summary>Produced by the generator but one or more fields have been manually overridden.</summary>
    Overridden,
}

/// <summary>
/// Repräsentiert einen einzelnen I/O-Punkt in der MSRL-Dokumentation.
/// </summary>
public class IoEntry
{
    /// <summary>Stable unique identifier used to link this entry to a graphical <see cref="IoPoint"/> in the schema.</summary>
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>
    /// The original tag as produced by the generator before any override is applied.
    /// Used as the stable matching key across re-generation cycles so that
    /// <see cref="IoPointOverride"/> records keyed by <see cref="Id"/> remain valid
    /// even when the displayed <see cref="Tag"/> has been overridden.
    /// Set automatically in <c>UpdateIoList</c>; never modified by override application.
    /// </summary>
    public string? SourceKey { get; set; }

    /// <summary>
    /// Indicates whether this entry was produced by the generator, added manually,
    /// or is a generated entry with manual field overrides.
    /// </summary>
    public IoEntryOrigin Origin { get; set; } = IoEntryOrigin.Generated;

    /// <summary>
    /// Indicates that the corresponding graphical IO point was removed from the schema.
    /// The entry remains in the list for documentation purposes but is marked inactive.
    /// </summary>
    public bool IsDeactivated { get; set; }

    /// <summary>
    /// Stable integer ID of the <see cref="Lueftungstool.Wpf.ViewModels.DeviceViewModel"/>
    /// that this IO entry belongs to.  Used for rename-safe device linking in
    /// <c>SyncIoListToIoPoints</c>.  <c>null</c> for system-level entries (Frostschutz,
    /// Brandfall, Freigabe, CO₂, Präsenz) that are not tied to a specific device.
    /// </summary>
    public int? SourceDeviceId { get; set; }

    /// <summary>
    /// Sensor sub-classification so the schema canvas can render the correct symbol.
    /// <c>null</c> for non-sensor entries (actuators, enables, faults, etc.).
    /// </summary>
    public SensorSubtype? Subtype { get; set; }

    /// <summary>
    /// Optional explicit IO-point type. When set it overrides the category/subtype heuristic in
    /// <c>IoEntryToIoPointType</c> — needed for switch types the subtype mapping cannot express
    /// (Δp-Wächter → <see cref="IoPointType.DifferentialPressureSwitch"/>, Revisionsschalter →
    /// <see cref="IoPointType.RepairSwitch"/>).
    /// </summary>
    public IoPointType? IoPointTypeHint { get; set; }

    public int Nr { get; set; }
    public string Tag { get; set; } = "";
    public string Bezeichnung { get; set; } = "";
    public IoRichtung Richtung { get; set; }
    public IoSignalTyp Signal { get; set; }
    public IoKategorie Kategorie { get; set; }
    public string Apparat { get; set; } = "";
    public string Einheit { get; set; } = "";
    public string Bemerkung { get; set; } = "";

    public string RichtungLabel => Richtung == IoRichtung.Eingang ? "E" : "A";

    public string IoTyp => (Richtung, Signal) switch
    {
        (IoRichtung.Eingang, IoSignalTyp.Digital) => "DI",
        (IoRichtung.Ausgang, IoSignalTyp.Digital) => "DO",
        (IoRichtung.Eingang, IoSignalTyp.Analog) => "AI",
        (IoRichtung.Ausgang, IoSignalTyp.Analog) => "AO",
        _ => "?"
    };

    public string KategorieLabel => Kategorie switch
    {
        IoKategorie.Sensor => "Sensor",
        IoKategorie.Aktor => "Aktor",
        IoKategorie.Freigabe => "Freigabe",
        IoKategorie.Stoerung => "Störung",
        IoKategorie.Verriegelung => "Verriegelung",
        IoKategorie.Betriebsart => "Betriebsart",
        _ => Kategorie.ToString()
    };

    public string OriginLabel => Origin switch
    {
        IoEntryOrigin.Generated => "Auto",
        IoEntryOrigin.Overridden => "Editiert",
        IoEntryOrigin.ManuallyAdded => "Manuell",
        _ => "?"
    };

    /// <summary>
    /// Human-readable provenance set during generation (not persisted).
    /// Shows which device/rule produced this entry.
    /// </summary>
    public string? SourceDescription { get; set; }
}
