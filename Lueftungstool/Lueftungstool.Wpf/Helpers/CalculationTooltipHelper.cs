namespace Lueftungstool.Wpf.Helpers;

/// <summary>
/// Generiert erklärende Tooltip-Texte für berechnete Werte im Raumbuch und Schema.
/// Zeigt die verwendete Formel und die Eingangswerte.
/// </summary>
public static class CalculationTooltipHelper
{
    /// <summary>
    /// Tooltip für den aus der Fläche berechneten Volumenstrom.
    /// V̇_Fläche = qV,e × ANR
    /// </summary>
    public static string VdotAreaTooltip(double vdotPerArea, double area, double result)
    {
        return $"Volumenstrom aus Fläche:\n" +
               $"V̇ = qV,e × ANR\n" +
               $"  = {vdotPerArea:0.##} m³/(m²·h) × {area:0.#} m²\n" +
               $"  = {result:0.#} m³/h";
    }

    /// <summary>
    /// Tooltip für den aus der Personenzahl berechneten Volumenstrom.
    /// V̇_Person = qV,e,P × P
    /// </summary>
    public static string VdotPersonTooltip(double vdotPerPerson, int persons, double result)
    {
        return $"Volumenstrom aus Personen:\n" +
               $"V̇ = qV,e,P × P\n" +
               $"  = {vdotPerPerson:0.#} m³/h × {persons} Pers.\n" +
               $"  = {result:0.#} m³/h";
    }

    /// <summary>
    /// Tooltip für den provisorischen Volumenstrom (Maximum aller Ansätze).
    /// qV,prov = max(V̇_Hygiene, V̇_Thermik, V̇_Feuchte)
    /// </summary>
    public static string VdotProvTooltip(double vHyg, double vTherm, double vFeucht, double result, string methodLabel,
        double vLuftwechsel = 0.0)
    {
        return $"Provisorischer Volumenstrom ({methodLabel}):\n" +
               $"V̇,prov = max(V̇,Hygiene; V̇,Thermik; V̇,Feuchte; V̇,Luftwechsel)\n" +
               $"  V̇,Hygiene     = {vHyg:0.#} m³/h\n" +
               $"  V̇,Thermik     = {vTherm:0.#} m³/h\n" +
               $"  V̇,Feuchte     = {vFeucht:0.#} m³/h\n" +
               $"  V̇,Luftwechsel = {vLuftwechsel:0.#} m³/h  (Vorgabe × Raumvolumen)\n" +
               $"  → max = {result:0.#} m³/h";
    }

    /// <summary>Legacy overload for backwards compatibility.</summary>
    public static string VdotProvTooltip(double vArea, double vPerson, double vThermik, double result)
    {
        return $"Provisorischer Volumenstrom:\n" +
               $"V̇,prov = max(V̇,Fläche; V̇,Person; V̇,Thermik)\n" +
               $"  V̇,Fläche  = {vArea:0.#} m³/h\n" +
               $"  V̇,Person  = {vPerson:0.#} m³/h\n" +
               $"  V̇,Thermik = {vThermik:0.#} m³/h\n" +
               $"  → max = {result:0.#} m³/h";
    }

    /// <summary>
    /// Tooltip für den gewählten (gerundeten) Volumenstrom.
    /// qV = roundup(qV,prov; 10 m³/h)
    /// </summary>
    public static string VdotFinalTooltip(double vProv, double result)
    {
        return $"Gewählter Volumenstrom:\n" +
               $"V̇ = roundup(V̇,prov; 10 m³/h)\n" +
               $"  = roundup({vProv:0.#}; 10)\n" +
               $"  = {result:0.#} m³/h";
    }

    /// <summary>
    /// Tooltip für das Raumvolumen.
    /// </summary>
    public static string RoomVolumeTooltip(double area, double height, double volume)
    {
        return $"Raumvolumen:\n" +
               $"V = A × h = {area:0.#} m² × {height:0.##} m = {volume:0.#} m³";
    }

    /// <summary>
    /// Tooltip für den Luftwechsel.
    /// </summary>
    public static string AchTooltip(double vdot, double volume, double ach)
    {
        if (volume <= 0) return "Luftwechsel: Raumvolumen fehlt";
        return $"Luftwechsel:\n" +
               $"n = V̇ / V = {vdot:0.#} m³/h / {volume:0.#} m³ = {ach:0.#} 1/h";
    }

    /// <summary>
    /// Tooltip für psychrometrische Zustandswerte.
    /// </summary>
    public static string AirStateTooltip(string label, double t_C, double rh_pct, double x_gkg, double h_kJkg)
    {
        return $"{label}:\n" +
               $"T = {t_C:0.0} °C\n" +
               $"φ = {rh_pct:0.0} %\n" +
               $"x = {x_gkg:0.00} g/kg\n" +
               $"h = {h_kJkg:0.0} kJ/kg";
    }

    /// <summary>
    /// Tooltip für Druckverlust eines Geräts.
    /// </summary>
    public static string PressureDropTooltip(string deviceName, double dpPa, bool isFan)
    {
        if (isFan)
            return $"Ventilator: {deviceName}\n" +
                   $"Druckerhöhung: +{dpPa:0.0} Pa";
        return $"Gerät: {deviceName}\n" +
               $"Druckverlust: -{dpPa:0.0} Pa";
    }

    /// <summary>
    /// Tooltip für WRG-Rückwärmezahl.
    /// </summary>
    public static string WrgTooltip(double epsT_pct, double epsX_pct, double tIn, double tOut, bool hasFreeze)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("Wärmerückgewinnung:");
        sb.AppendLine($"εT = {epsT_pct:0.0} % (temperatur)");
        if (epsX_pct > 0)
            sb.AppendLine($"εx = {epsX_pct:0.0} % (feuchte)");
        sb.AppendLine($"T_ein = {tIn:0.0} °C → T_aus = {tOut:0.0} °C");
        if (hasFreeze)
            sb.AppendLine("⚠ Frostschutz aktiv");
        return sb.ToString().TrimEnd();
    }
}
