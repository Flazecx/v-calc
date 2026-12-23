namespace Lueftungstool.Core.Loads;

/// <summary>
/// Aussenluft-Raten je Raumluft-Stufe: Luftmenge je Person und je Quadratmeter Raumfläche.
/// Die Raten sind Vorgaben des Anwenders. Das Programm bringt keine Zahlen mit; ohne
/// hinterlegte Raten ergibt die Bemessung nach Stufe keinen Volumenstrom.
/// </summary>
public static class HygienicAirflowParameters
{
    /// <summary>Luftraten einer Stufe.</summary>
    /// <param name="q_p">Aussenluft je Person [m³/(h·Person)]</param>
    /// <param name="q_B">Aussenluft je Raumfläche [m³/(h·m²)]</param>
    public record Parameters(double q_p, double q_B);

    private static readonly Parameters Leer = new(0.0, 0.0);

    private static volatile IReadOnlyDictionary<RoomAirQualityCategory, Parameters> _current =
        new Dictionary<RoomAirQualityCategory, Parameters>();

    /// <summary>
    /// Setzt die Raten des Anwenders. Negative Werte gelten als 0; null oder eine leere
    /// Angabe entfernt alle Raten.
    /// </summary>
    public static void Set(IReadOnlyDictionary<RoomAirQualityCategory, Parameters>? rates)
    {
        var next = new Dictionary<RoomAirQualityCategory, Parameters>();
        if (rates is not null)
        {
            foreach (var (category, p) in rates)
                next[category] = new Parameters(Math.Max(0.0, p.q_p), Math.Max(0.0, p.q_B));
        }

        _current = next;
    }

    /// <summary>Entfernt alle Raten (Zustand ohne eigene Vorgaben).</summary>
    public static void Reset() => Set(null);

    /// <summary>Für die Stufe ist mindestens eine Rate grösser als null hinterlegt.</summary>
    public static bool IsDefined(RoomAirQualityCategory category)
    {
        var p = GetParameters(category);
        return p.q_p > 0 || p.q_B > 0;
    }

    /// <summary>Raten der Stufe; ohne Vorgabe beide 0.</summary>
    public static Parameters GetParameters(RoomAirQualityCategory category)
        => _current.TryGetValue(category, out var parameters) ? parameters : Leer;

    /// <summary>Aussenluft je Person [m³/(h·Person)] der Stufe.</summary>
    public static double GetPersonRate(RoomAirQualityCategory category) => GetParameters(category).q_p;

    /// <summary>Aussenluft je Raumfläche [m³/(h·m²)] der Stufe.</summary>
    public static double GetAreaRate(RoomAirQualityCategory category) => GetParameters(category).q_B;

    /// <summary>
    /// Aussenluft-Volumenstrom eines Raums aus Personenzahl und Fläche:
    /// V̇ = Personen · q_p + Fläche · q_B [m³/h].
    /// </summary>
    public static double CalculateBaseOutdoorAirflow(
        RoomAirQualityCategory category,
        int personCount,
        double area_m2)
    {
        if (personCount < 0) personCount = 0;
        if (area_m2 < 0) area_m2 = 0;

        var param = GetParameters(category);
        return (personCount * param.q_p) + (area_m2 * param.q_B);
    }
}
