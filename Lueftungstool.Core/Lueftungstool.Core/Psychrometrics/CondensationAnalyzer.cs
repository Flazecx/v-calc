namespace Lueftungstool.Core.Psychrometrics;

/// <summary>
/// Berechnet und klassifiziert das Kondensationsrisiko an einer Oberfläche
/// im Luftleitungspfad auf Basis des Taupunkts des Luftzustands.
///
/// Klassifizierungslogik (margin = T_surface − T_dewpoint, tol = Toleranz):
///   margin &lt; −tol   → Kondensation erwartet (Expected)  — Oberfläche liegt mehr als tol unter dem Taupunkt
///   −tol ≤ margin ≤ tol → Kondensation möglich (Possible) — Oberfläche liegt im symmetrischen Toleranzband
///   margin &gt; tol    → Kein Risiko (None)                — Oberfläche liegt mehr als tol über dem Taupunkt
/// </summary>
public static class CondensationAnalyzer
{
    /// <summary>
    /// Standard-Toleranzband in Kelvin für die Grenzzone (symmetrisch um den Taupunkt).
    /// </summary>
    public const double DefaultTolerance_K = 1.0;

    /// <summary>
    /// Analysiert das Kondensationsrisiko für die übergebenen Eingabedaten.
    /// </summary>
    /// <param name="input">Eingabedaten mit Luftzustand, Oberflächentemperatur und optionalem Kontext.</param>
    /// <param name="tolerance_K">
    /// Halbe Breite des symmetrischen Toleranzbands in Kelvin (Standard: <see cref="DefaultTolerance_K"/>).
    /// Liegt margin im Bereich [−tol, +tol], gilt das Risiko als "Possible".
    /// </param>
    /// <returns>Ergebnis mit Taupunkt, Temperaturmarge und Risikostufe.</returns>
    /// <exception cref="System.ArgumentNullException">Wenn <paramref name="input"/> null ist.</exception>
    public static CondensationCheckResult Analyze(
        CondensationCheckInput input,
        double tolerance_K = DefaultTolerance_K)
    {
        if (input is null)
            throw new System.ArgumentNullException(nameof(input));

        var tol = System.Math.Max(0.0, tolerance_K);

        var dewPoint = Psychrometrics.DewPoint_C(input.AirState.T_C, input.AirState.Rh_Percent);
        var margin = input.SurfaceTemperature_C - dewPoint;

        CondensationRiskLevel risk;
        string? note;

        if (margin < -tol)
        {
            risk = CondensationRiskLevel.Expected;
            note = BuildNote("Kondensation erwartet", "<", input.SurfaceTemperature_C, dewPoint, input.Context);
        }
        else if (margin <= tol)
        {
            risk = CondensationRiskLevel.Possible;
            note = BuildNote("Kondensation möglich", "≈", input.SurfaceTemperature_C, dewPoint, input.Context);
        }
        else
        {
            risk = CondensationRiskLevel.None;
            note = null;
        }

        return new CondensationCheckResult(
            DewPoint_C: dewPoint,
            SurfaceTemperature_C: input.SurfaceTemperature_C,
            Margin_C: margin,
            RiskLevel: risk,
            Note: note
        );
    }

    private static string BuildNote(string label, string relation, double tSurface, double dewPoint, string? context)
    {
        var ctx = context is not null ? $" ({context})" : "";
        return $"{label}: T_Oberfläche {tSurface:0.0}°C {relation} Taupunkt {dewPoint:0.0}°C{ctx}";
    }
}
