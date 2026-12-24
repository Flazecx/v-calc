using CommunityToolkit.Mvvm.ComponentModel;
using Lueftungstool.Wpf.Models;

namespace Lueftungstool.Wpf.ViewModels;

/// <summary>
/// ViewModel for the IO point add/edit dialog.
/// </summary>
public partial class IoPointEditViewModel : ObservableObject
{
    /// <summary>Display name of the IO point.</summary>
    [ObservableProperty] private string name = "";

    /// <summary>Selected functional type of the IO point.</summary>
    [ObservableProperty] private IoPointType selectedType;

    /// <summary>Selected placement relative to the attached device.</summary>
    [ObservableProperty] private IoPlacement selectedPlacement = IoPlacement.Above;

    /// <summary>Selected signal type (AI, AO, DI, DO).</summary>
    [ObservableProperty] private string signalType = "";

    /// <summary>Engineering unit (e.g. "°C", "Pa", "%").</summary>
    [ObservableProperty] private string unit = "";

    /// <summary>Display name of the attached device (read-only reference).</summary>
    public string DeviceName { get; init; } = "";

    /// <summary>Selectable IO type entries for the ComboBox.</summary>
    public IReadOnlyList<IoTypeChoice> TypeChoices { get; } = BuildTypeChoices();

    /// <summary>Selectable placement entries for the ComboBox.</summary>
    public IReadOnlyList<IoPlacementChoice> PlacementChoices { get; } = BuildPlacementChoices();

    /// <summary>Available signal types.</summary>
    public IReadOnlyList<string> SignalTypes { get; } = new[] { "AI", "AO", "DI", "DO" };

    partial void OnSelectedTypeChanged(IoPointType value)
    {
        // Auto-fill default signal type and unit when user picks a new type
        SignalType = GetDefaultSignalType(value);
        Unit = GetDefaultUnit(value);
    }

    /// <summary>Returns the default signal type for a given IO point type.</summary>
    public static string GetDefaultSignalType(IoPointType type) => type switch
    {
        IoPointType.TemperatureSensor          => "AI",
        IoPointType.HumiditySensor             => "AI",
        IoPointType.PressureSensor             => "AI",
        IoPointType.DifferentialPressureSensor => "AI",
        IoPointType.AirflowSensor              => "AI",
        IoPointType.DamperActuator             => "AO",
        IoPointType.ValveActuator              => "AO",
        IoPointType.FanEnable                  => "DO",
        IoPointType.FanFault                   => "DI",
        IoPointType.FrostProtectionThermostat  => "DI",
        IoPointType.OperatingIndicator         => "DI",
        IoPointType.EndSwitch                  => "DI",
        IoPointType.FireDamperFeedback         => "DI",
        IoPointType.OutdoorTemperatureSensor   => "AI",
        IoPointType.RoomTemperatureSensor      => "AI",
        IoPointType.AirQualitySensor           => "AI",
        IoPointType.RotationSpeedSensor        => "AI",
        IoPointType.Thermostat                 => "DI",
        IoPointType.RoomThermostat             => "DI",
        IoPointType.Hygrostat                  => "DI",
        IoPointType.DifferentialPressureSwitch => "DI",
        IoPointType.RotationSpeedSwitch        => "DI",
        IoPointType.FlowSwitch                 => "DI",
        IoPointType.SetpointAdjuster           => "AI",
        IoPointType.FrequencyConverter         => "AO",
        IoPointType.EcDriveSetpoint            => "AO",
        IoPointType.SmokeDetector              => "DI",
        IoPointType.PresenceDetector           => "DI",
        IoPointType.TimeSwitch                 => "DI",
        _                                      => "DI",
    };

    /// <summary>Returns the default engineering unit for a given IO point type.</summary>
    public static string GetDefaultUnit(IoPointType type) => type switch
    {
        IoPointType.TemperatureSensor          => "°C",
        IoPointType.HumiditySensor             => "%",
        IoPointType.PressureSensor             => "Pa",
        IoPointType.DifferentialPressureSensor => "Pa",
        IoPointType.AirflowSensor              => "m³/h",
        IoPointType.DamperActuator             => "V",
        IoPointType.ValveActuator              => "V",
        IoPointType.OutdoorTemperatureSensor   => "°C",
        IoPointType.RoomTemperatureSensor      => "°C",
        IoPointType.AirQualitySensor           => "ppm",
        IoPointType.RotationSpeedSensor        => "1/min",
        IoPointType.FrequencyConverter         => "V",
        IoPointType.EcDriveSetpoint            => "V",
        IoPointType.SetpointAdjuster           => "%",
        _                                      => "",
    };

    private static IoTypeChoice[] BuildTypeChoices() =>
    [
        new(IoPointType.TemperatureSensor,          "Temperaturfühler"),
        new(IoPointType.HumiditySensor,             "Feuchtefühler"),
        new(IoPointType.PressureSensor,             "Druckfühler"),
        new(IoPointType.DifferentialPressureSensor, "Differenzdruckfühler"),
        new(IoPointType.FrostProtectionThermostat,  "Frostschutz-Thermostat"),
        new(IoPointType.AirflowSensor,              "Volumenstromsensor"),
        new(IoPointType.DamperActuator,             "Klappenantrieb"),
        new(IoPointType.ValveActuator,              "Ventilantrieb"),
        new(IoPointType.FanEnable,                  "Lüfter Freigabe"),
        new(IoPointType.FanFault,                   "Lüfter Störung"),
        new(IoPointType.OperatingIndicator,         "Betriebsmeldung"),
        new(IoPointType.EndSwitch,                  "Endschalter"),
        new(IoPointType.FireDamperFeedback,         "Brandschutzklappen-Rückmeldung"),
        new(IoPointType.OutdoorTemperatureSensor,   "Außentemperaturfühler"),
        new(IoPointType.RoomTemperatureSensor,      "Raumtemperaturfühler"),
        new(IoPointType.AirQualitySensor,           "Luftqualitätsfühler"),
        new(IoPointType.RotationSpeedSensor,        "Drehzahlmesser"),
        new(IoPointType.Thermostat,                 "Thermostat"),
        new(IoPointType.RoomThermostat,             "Raumthermostat"),
        new(IoPointType.Hygrostat,                  "Hygrostat"),
        new(IoPointType.DifferentialPressureSwitch, "Differenzdruckwächter"),
        new(IoPointType.RotationSpeedSwitch,        "Drehzahlwächter"),
        new(IoPointType.FlowSwitch,                 "Strömungswächter"),
        new(IoPointType.SetpointAdjuster,           "Sollwertgeber"),
        new(IoPointType.FrequencyConverter,         "Frequenzumformer"),
        new(IoPointType.EcDriveSetpoint,            "Drehzahlsollwert EC-Motor"),
        new(IoPointType.SmokeDetector,              "Rauchmelder"),
        new(IoPointType.PresenceDetector,           "Präsenzmelder"),
        new(IoPointType.TimeSwitch,                 "Schaltuhr"),
    ];

    private static IoPlacementChoice[] BuildPlacementChoices() =>
    [
        new(IoPlacement.Above,        "Oben"),
        new(IoPlacement.Below,        "Unten"),
        new(IoPlacement.BeforeDevice, "Vor dem Gerät"),
        new(IoPlacement.AfterDevice,  "Hinter dem Gerät"),
        new(IoPlacement.OnDevice,     "Am Gerät"),
    ];

    /// <summary>Populates this ViewModel from an existing <see cref="IoPointViewModel"/>.</summary>
    public void LoadFrom(IoPointViewModel point)
    {
        Name           = point.Name;
        SelectedType   = point.Type;
        SelectedPlacement = point.Placement;
        SignalType     = point.SignalType;
        Unit           = point.Unit;
    }

    /// <summary>Applies the edited values back to an <see cref="IoPointViewModel"/>.</summary>
    public void ApplyTo(IoPointViewModel point)
    {
        point.Name       = Name;
        point.Type       = SelectedType;
        point.Placement  = SelectedPlacement;
        point.SignalType = SignalType;
        point.Unit       = Unit;
    }
}

/// <summary>Entry for the IO type ComboBox.</summary>
public sealed record IoTypeChoice(IoPointType Type, string Label);

/// <summary>Entry for the IO placement ComboBox.</summary>
public sealed record IoPlacementChoice(IoPlacement Placement, string Label);
