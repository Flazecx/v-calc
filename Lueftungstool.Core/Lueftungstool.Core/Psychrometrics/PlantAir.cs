namespace Lueftungstool.Core.Psychrometrics;

/// <summary>
/// Bezugszustand der Luft einer Anlage: Druck aus der Höhe über Meer, Bezugstemperatur 20 °C.
///
/// Alle Volumenströme der Anlage (Raumbuch, Anlagenvolumenstrom, Leitungsnetz) gelten bei
/// diesem Zustand. Wo aus einem Volumenstrom ein Massenstrom, eine Leistung oder eine
/// Energie wird, kommt die Dichte von hier – damit Raumbuch, Apparate, Energie und Bericht
/// mit derselben Luft rechnen und der Massenstrom entlang der Anlage erhalten bleibt.
/// </summary>
/// <param name="AltitudeM">Höhe der Anlage über Meer [m].</param>
/// <param name="ReferenceTempC">Bezugstemperatur [°C], üblich 20 °C.</param>
public readonly record struct PlantAir(double AltitudeM, double ReferenceTempC = PlantAir.StandardTempC)
{
    /// <summary>Bezugstemperatur der Volumenströme [°C].</summary>
    public const double StandardTempC = 20.0;

    /// <summary>Normdichte [kg/m³], auf die sich die üblichen Faustwerte beziehen.</summary>
    public const double StandardDensityKgM3 = 1.2;

    /// <summary>
    /// Üblicher Faustwert für den sensiblen Wärmestrom je Volumenstrom und Kelvin bei
    /// Normdichte [Wh/(m³·K)]; enthält die Wärmekapazität feuchter Luft.
    /// </summary>
    public const double StandardSensibleFactorWhPerM3K = 0.34;

    /// <summary>Gaskonstante trockener Luft [J/(kg·K)].</summary>
    public const double GasConstantDryAir = 287.058;

    /// <summary>Luftzustand auf Meereshöhe bei 20 °C.</summary>
    public static PlantAir SeaLevel => new(0.0);

    /// <summary>Umgebungsdruck in der Anlagenhöhe [Pa].</summary>
    public double PressurePa => Psychrometrics.AmbientPressure_hPa(AltitudeM) * 100.0;

    /// <summary>Luftdichte im Bezugszustand [kg/m³].</summary>
    public double DensityKgM3 => PressurePa / (GasConstantDryAir * (ReferenceTempC + 273.15));

    /// <summary>
    /// Sensibler Wärmestrom je Volumenstrom und Kelvin [Wh/(m³·K)]: der Faustwert 0.34,
    /// mit der Dichte auf die Anlagenhöhe umgerechnet.
    /// </summary>
    public double SensibleFactorWhPerM3K
        => StandardSensibleFactorWhPerM3K * DensityKgM3 / StandardDensityKgM3;

    /// <summary>Massenstrom zu einem Volumenstrom der Anlage [kg/s].</summary>
    public double MassFlowKgS(double volumeFlowM3h) => volumeFlowM3h / 3600.0 * DensityKgM3;
}
