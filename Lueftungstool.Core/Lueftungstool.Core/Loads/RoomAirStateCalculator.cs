using Lueftungstool.Core.Psychrometrics;

namespace Lueftungstool.Core.Loads;

/// <summary>
/// Calculates the room air state resulting from supply air conditions
/// modified by occupant sensible and latent heat loads.
/// </summary>
public static class RoomAirStateCalculator
{
    /// <summary>
    /// Calculates the room air state from supply air and occupant loads.
    /// </summary>
    /// <param name="supplyState">Supply air state entering the room.</param>
    /// <param name="airflow_m3h">Airflow to the room [m³/h].</param>
    /// <param name="sensibleLoad_W">Total sensible heat load from occupants [W].</param>
    /// <param name="latentLoad_W">Total latent heat load from occupants [W].</param>
    /// <param name="height_m">Height above sea level [m] for pressure correction.</param>
    /// <returns>Resulting room air state after occupant loads are applied.</returns>
    /// <remarks>
    /// This calculation assumes:
    /// - Steady-state conditions
    /// - Perfect mixing of supply air in the room
    /// - No heat gains from building envelope, lighting, or equipment
    /// - Air density of the plant reference state (altitude, 20 °C)
    /// - Specific heat capacity of dry air: 1.006 kJ/(kg·K)
    /// - Latent heat of vaporization: ~2501 kJ/kg
    /// </remarks>
    public static AirState DeriveRoomState(
        AirState supplyState,
        double airflow_m3h,
        double sensibleLoad_W,
        double latentLoad_W,
        double height_m = 0.0)
    {
        // Guard: if no airflow, room state equals supply state
        if (airflow_m3h <= 0.0001)
            return supplyState;

        // Convert airflow from m³/h to kg/s
        // Dichte aus der Anlagenhöhe (20 °C), wie überall sonst in der Anlage
        var rho_air = new PlantAir(height_m).DensityKgM3; // kg/m³ im Bezugszustand der Anlage
        double m_dot_air_kgs = (airflow_m3h * rho_air) / 3600.0; // kg/s

        // Calculate temperature rise from sensible heat load
        // Q_sensible = m_dot * c_p * ΔT
        // ΔT = Q_sensible / (m_dot * c_p)
        const double c_p = 1.006; // kJ/(kg·K) - specific heat of dry air
        double sensibleLoad_kW = sensibleLoad_W / 1000.0; // Convert W to kW
        double deltaT_K = sensibleLoad_kW / (m_dot_air_kgs * c_p);

        // Calculate moisture increase from latent heat load
        // Q_latent = m_dot_water * h_vap
        // m_dot_water = Q_latent / h_vap
        // Δx = m_dot_water / m_dot_air
        const double h_vap = 2501.0; // kJ/kg - latent heat of vaporization at ~25°C
        double latentLoad_kW = latentLoad_W / 1000.0; // Convert W to kW
        double m_dot_water_kgs = latentLoad_kW / h_vap; // kg/s
        double deltaX_gPerKg = (m_dot_water_kgs / m_dot_air_kgs) * 1000.0; // Convert to g/kg

        // Calculate new room temperature and absolute humidity
        double roomT_C = supplyState.T_C + deltaT_K;
        double roomX_gPerKg = supplyState.X_gPerKg + deltaX_gPerKg;

        // Clamp to physically reasonable values
        roomT_C = Math.Max(-50.0, Math.Min(60.0, roomT_C));
        roomX_gPerKg = Math.Max(0.0, Math.Min(30.0, roomX_gPerKg));

        // Calculate new enthalpy
        double roomH_kJPerKg = Psychrometrics.Psychrometrics.Enthalpy_kJPerKg(roomT_C, roomX_gPerKg);

        // Calculate relative humidity from temperature and absolute humidity
        // Use iterative approach to find RH that gives us the target X
        double roomRh_Percent = CalculateRelativeHumidity(roomT_C, roomX_gPerKg, supplyState.P_hPa);

        // Return new room state
        return new AirState(
            T_C: roomT_C,
            Rh_Percent: roomRh_Percent,
            X_gPerKg: roomX_gPerKg,
            H_kJPerKg: roomH_kJPerKg,
            P_hPa: supplyState.P_hPa
        );
    }

    /// <summary>
    /// Calculates relative humidity from temperature and absolute humidity.
    /// </summary>
    private static double CalculateRelativeHumidity(double tC, double x_gPerKg, double p_hPa)
    {
        // From psychrometric equations:
        // x = k · (pD / (pG − pD)),  k = Verhältnis der Molmassen (x in kg/kg)
        // pD = pWS * (RH / 100)
        // Solving for RH:
        // RH = 100 * (pD / pWS)
        // where pD = (x · pG) / (k + x)

        double x = x_gPerKg / 1000.0; // Convert to kg/kg
        double pD_hPa = (x * p_hPa) / (Psychrometrics.Psychrometrics.MolRatioWaterAir + x);
        double pWS_hPa = Psychrometrics.Psychrometrics.SaturationPressure_hPa(tC);

        // Guard against division by zero
        if (pWS_hPa < 0.001)
            return 0.0;

        double rh_Percent = 100.0 * (pD_hPa / pWS_hPa);

        // Clamp to valid range
        return Math.Max(0.0, Math.Min(100.0, rh_Percent));
    }
}
