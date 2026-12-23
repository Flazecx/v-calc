using Lueftungstool.Core.Psychrometrics;

namespace Lueftungstool.Core.Loads;

/// <summary>
/// Calculates room air state from supply air conditions and occupant heat loads.
/// </summary>
public static class RoomStateCalculator
{
    /// <summary>
    /// Derives the room air state from supply air conditions and occupant loads.
    ///
    /// Physical model:
    /// - Supply air enters at given state and flow rate
    /// - Occupants add sensible heat (increases temperature) and latent heat (adds moisture)
    /// - Room state is calculated from energy and mass balance
    /// </summary>
    /// <param name="supplyState">Supply air state entering the room.</param>
    /// <param name="airflow_m3h">Supply airflow rate [m³/h].</param>
    /// <param name="sensibleLoad_W">Sensible heat load in room [W].</param>
    /// <param name="latentLoad_W">Latent heat load in room [W].</param>
    /// <param name="height_m">Installation height above sea level [m] (default: 0).</param>
    /// <returns>Resulting room air state after occupant loads.</returns>
    public static AirState DeriveRoomState(
        AirState supplyState,
        double airflow_m3h,
        double sensibleLoad_W,
        double latentLoad_W,
        double height_m = 0.0)
    {
        // If no airflow, return supply state unchanged
        if (airflow_m3h <= 0.0)
            return supplyState;

        // Luftdichte [kg/m³] im Bezugszustand der Anlage (Anlagenhöhe, 20 °C)
        var rho_kgPerM3 = new PlantAir(height_m).DensityKgM3;

        // Mass flow rate [kg/s]
        var massFlow_kgPerS = (airflow_m3h / 3600.0) * rho_kgPerM3;

        // If no mass flow, return supply state
        if (massFlow_kgPerS <= 0.0)
            return supplyState;

        // Specific heat capacity of dry air [kJ/(kg·K)]
        const double cp_kJPerKgK = 1.006;

        // Temperature rise from sensible heat [K]
        // Q_sensible = m_dot * cp * ΔT
        // ΔT = Q_sensible / (m_dot * cp)
        var deltaT_K = (sensibleLoad_W / 1000.0) / (massFlow_kgPerS * cp_kJPerKgK);

        // Room temperature [°C]
        var roomT_C = supplyState.T_C + deltaT_K;

        // Feuchteabgabe als latente Leistung: Verdampfungswärme bei 0 °C
        var moistureAddition_kgPerS = (latentLoad_W / 1000.0) / EvaporationEnthalpy_kJPerKg;

        // Moisture increase per kg of dry air [kg/kg]
        var deltaX_kgPerKg = moistureAddition_kgPerS / massFlow_kgPerS;

        // Room absolute humidity [g/kg]
        var roomX_gPerKg = supplyState.X_gPerKg + (deltaX_kgPerKg * 1000.0);

        // Clamp to prevent negative humidity
        roomX_gPerKg = Math.Max(0.0, roomX_gPerKg);

        // Build room state from T and x
        var roomState = Psychrometrics.Psychrometrics.StateFrom_Tx(roomT_C, roomX_gPerKg, height_m);

        // Apply clamping to ensure physical validity (saturation guard)
        roomState = Psychrometrics.Psychrometrics.ClampState(roomState, height_m);

        return roomState;
    }

    /// <summary>
    /// Raumzustand aus der Zuluft, der sensiblen Wärmelast und der Feuchteabgabe im Raum –
    /// dieselben Grössen, die das Raumbuch führt (Φ in W, g in g/h).
    /// </summary>
    /// <param name="supplyState">Zuluftzustand am Raumeintritt.</param>
    /// <param name="airflow_m3h">Zuluftvolumenstrom [m³/h].</param>
    /// <param name="sensibleLoad_W">Sensible Wärmelast im Raum [W].</param>
    /// <param name="moisture_gPerH">Feuchteabgabe im Raum [g/h].</param>
    /// <param name="height_m">Anlagenhöhe über Meer [m].</param>
    public static AirState DeriveRoomStateFromMoisture(
        AirState supplyState,
        double airflow_m3h,
        double sensibleLoad_W,
        double moisture_gPerH,
        double height_m = 0.0)
        => DeriveRoomState(
            supplyState,
            airflow_m3h,
            sensibleLoad_W,
            latentLoad_W: Math.Max(0.0, moisture_gPerH) / 3600.0 * EvaporationEnthalpy_kJPerKg,
            height_m);

    /// <summary>Verdampfungswärme von Wasser bei 0 °C [kJ/kg]: 1 W latent ≙ 1.44 g/h Feuchte.</summary>
    public const double EvaporationEnthalpy_kJPerKg = 2501.0;
}
