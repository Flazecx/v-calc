using System;

namespace Lueftungstool.Core.Psychrometrics;

/// <summary>
/// Provides air-side mass-flow and thermal-power calculations
/// based on the ideal-gas approximation for moist air.
/// </summary>
public static class AirFlowCalc
{
    /// <summary>Gas constant for dry air [J/(kg·K)].</summary>
    private const double Rd = 287.058;

    /// <summary>
    /// Calculates the dry-air mass flow rate from a volume flow rate and a reference air state.
    /// </summary>
    /// <param name="volumeFlow_m3h">Volume flow rate [m³/h].</param>
    /// <param name="refState">Reference air state (temperature and humidity used for density).</param>
    /// <param name="height_m">Installation altitude for ambient-pressure correction.</param>
    /// <returns>Dry-air mass flow [kg/s], or <see cref="double.NaN"/> if inputs are invalid.</returns>
    public static double DryAirMassFlow_kgs(double volumeFlow_m3h, AirState refState, double height_m)
    {
        var vDot_m3s = volumeFlow_m3h / 3600.0;
        if (vDot_m3s <= 0.0) return double.NaN;

        var pPa = Psychrometrics.AmbientPressure_hPa(height_m) * 100.0;
        var tK = refState.T_C + 273.15;
        if (tK <= 0.0) return double.NaN;

        var rho = pPa / (Rd * tK);
        if (!double.IsFinite(rho) || rho <= 0.0) return double.NaN;

        var W = Math.Max(0.0, refState.X_gPerKg / 1000.0);

        return (rho * vDot_m3s) / (1.0 + W);
    }

    /// <summary>
    /// Calculates the air-side thermal power between an inlet and outlet state.
    /// Positive values indicate heating; negative values indicate cooling.
    /// </summary>
    /// <param name="inlet">Inlet air state.</param>
    /// <param name="outlet">Outlet air state.</param>
    /// <param name="volumeFlow_m3h">Volume flow rate [m³/h].</param>
    /// <param name="height_m">Installation altitude for ambient-pressure correction.</param>
    /// <returns>Thermal power [kW], or <see cref="double.NaN"/> if inputs are invalid.</returns>
    public static double ThermalPower_kW(AirState inlet, AirState outlet, double volumeFlow_m3h, double height_m)
    {
        var dH = outlet.H_kJPerKg - inlet.H_kJPerKg;
        var mDot = DryAirMassFlow_kgs(volumeFlow_m3h, inlet, height_m);
        if (!double.IsFinite(mDot)) return double.NaN;

        return mDot * dH;
    }

    /// <summary>
    /// Massenstrom einer Anlage aus ihrem Volumenstrom und ihrem Bezugszustand [kg/s].
    /// Er gilt für alle Apparate eines Luftwegs gleich – der Massenstrom bleibt erhalten,
    /// auch wenn sich die Lufttemperatur von Apparat zu Apparat ändert.
    /// </summary>
    /// <returns>Massenstrom [kg/s] oder <see cref="double.NaN"/> ohne Volumenstrom.</returns>
    public static double DryAirMassFlow_kgs(double volumeFlow_m3h, PlantAir air)
    {
        if (volumeFlow_m3h <= 0.0) return double.NaN;

        var mDot = air.MassFlowKgS(volumeFlow_m3h);
        return double.IsFinite(mDot) && mDot > 0.0 ? mDot : double.NaN;
    }

    /// <summary>
    /// Luftseitige Leistung zwischen Ein- und Austritt eines Apparats mit dem Massenstrom
    /// der Anlage. Positiv = Heizen, negativ = Kühlen.
    /// </summary>
    /// <returns>Leistung [kW] oder <see cref="double.NaN"/> ohne Volumenstrom.</returns>
    public static double ThermalPower_kW(AirState inlet, AirState outlet, double volumeFlow_m3h, PlantAir air)
    {
        var mDot = DryAirMassFlow_kgs(volumeFlow_m3h, air);
        if (!double.IsFinite(mDot)) return double.NaN;

        return mDot * (outlet.H_kJPerKg - inlet.H_kJPerKg);
    }
}
