namespace Lueftungstool.Wpf.Models;

/// <summary>
/// Contains all typed setpoint values for a ventilation system,
/// covering temperature, pressure, CO₂ and humidity targets.
/// </summary>
public class SetpointConfig
{
    // ── Temperature setpoints [°C] ──

    /// <summary>Target supply-air temperature in heating mode [°C].</summary>
    public double SollZulufttemperaturHeizen { get; set; } = 20.0;

    /// <summary>Target supply-air temperature in cooling mode [°C].</summary>
    public double SollZulufttemperaturKuehlen { get; set; } = 18.0;

    /// <summary>Room temperature setpoint for comfort mode [°C].</summary>
    public double RaumtemperaturKomfort { get; set; } = 22.0;

    /// <summary>Room temperature setpoint for reduced mode [°C].</summary>
    public double RaumtemperaturReduziert { get; set; } = 18.0;

    // ── Pressure setpoint [Pa] ──

    /// <summary>Duct / room pressure setpoint [Pa].</summary>
    public double Drucksollwert { get; set; } = 100.0;

    // ── CO₂ limits [ppm] ──

    /// <summary>CO₂ concentration at which a warning is triggered [ppm].</summary>
    public double Co2GrenzwertWarnung { get; set; } = 1000.0;

    /// <summary>CO₂ concentration at which an alarm is triggered [ppm].</summary>
    public double Co2GrenzwertAlarm { get; set; } = 1500.0;

    // ── Humidity setpoints [% r.H.] ──

    /// <summary>Minimum relative humidity setpoint [% r.H.].</summary>
    public double FeuchteSollwertMin { get; set; } = 30.0;

    /// <summary>Maximum relative humidity setpoint [% r.H.].</summary>
    public double FeuchteSollwertMax { get; set; } = 60.0;
}
