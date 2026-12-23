namespace Lueftungstool.Core.Acoustics;

/// <summary>
/// Strömungs-/Eigengeräusch (Richtwert-Schätzung) von Auslässen, Klappen und
/// Schalldämpfern. Der Pegel entsteht <b>nach</b> einem Schalldämpfer und begrenzt
/// daher dessen Wirkung — physikalisch oft der maßgebende Beitrag im Raum.
///
/// Die genaue Höhe ist stark bauteilabhängig; für belastbare Werte gehört das
/// Lw,Eig-Oktavspektrum aus dem Herstellerdatenblatt eingegeben. Diese Klasse
/// liefert nur eine gemeinfreie Skalierungsformel als Startwert, KEINE
/// Herstellerdaten.
/// </summary>
public static class RegeneratedNoise
{
    /// <summary>
    /// Überschlägiger A-Schallleistungspegel des Strömungsgeräusches eines
    /// Auslasses/einer Klappe. Dipolcharakter (Lw ∝ 60·log10 v):
    ///   Lw ≈ refLevel + 60·log10(v/vRef) + 10·log10(S/SRef)
    /// Die Referenzwerte sind Richtwerte und frei editierbar. Rückgabe −∞ bei v ≤ 0.
    /// </summary>
    /// <param name="velocity_mps">Strömungsgeschwindigkeit am Auslass [m/s].</param>
    /// <param name="faceArea_m2">Anströmfläche [m²].</param>
    /// <param name="refLevel_dBA">Referenz-Schallleistungspegel bei vRef, SRef [dB(A)].</param>
    /// <param name="vRef_mps">Referenzgeschwindigkeit [m/s].</param>
    /// <param name="sRef_m2">Referenzfläche [m²].</param>
    public static double EstimateOverallLwA(
        double velocity_mps,
        double faceArea_m2,
        double refLevel_dBA = 10.0,
        double vRef_mps = 1.0,
        double sRef_m2 = 1.0)
    {
        if (velocity_mps <= 0 || faceArea_m2 <= 0) return double.NegativeInfinity;
        if (vRef_mps <= 0) vRef_mps = 1.0;
        if (sRef_m2 <= 0) sRef_m2 = 1.0;

        return refLevel_dBA
             + 60.0 * Math.Log10(velocity_mps / vRef_mps)
             + 10.0 * Math.Log10(faceArea_m2 / sRef_m2);
    }
}
