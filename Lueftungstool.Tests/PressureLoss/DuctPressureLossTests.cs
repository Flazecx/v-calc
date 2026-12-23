using Lueftungstool.Core.PressureLoss;

// Bewusst KEIN Namespace-Segment "PressureLoss" (Schatten-Gefahr für Core-Typen).
namespace Lueftungstool.Tests;

/// <summary>
/// Physik-Plausibilitätstests für den Druckverlust-Kern (Dichte, Viskosität,
/// Geometrie, Rohrreibungszahl λ). Bis Juli 2026 war dieses Modul — das Herz
/// des Druckverlust-Tabs — komplett ungetestet. Referenzwerte aus der Literatur:
/// Standardatmosphäre, Sutherland, Blasius, Kármán/Nikuradse.
/// </summary>
public class DuctPressureLossTests
{
    // ── Dichte / Viskosität ─────────────────────────────────────────────────

    [Fact]
    public void AirDensity_SeaLevel20C_IsAbout1_204()
    {
        // ρ = p/(R·T) = 101325/(287.058·293.15) = 1.2041 kg/m³
        Assert.Equal(1.204, DuctPressureLoss.AirDensityKgPerM3(0, 20), 2);
    }

    [Fact]
    public void AirDensity_DecreasesWithAltitudeAndTemperature()
    {
        var seaLevel = DuctPressureLoss.AirDensityKgPerM3(0, 20);
        Assert.True(DuctPressureLoss.AirDensityKgPerM3(500, 20) < seaLevel);
        Assert.True(DuctPressureLoss.AirDensityKgPerM3(0, 40) < seaLevel);
    }

    [Fact]
    public void DynamicViscosity_20C_MatchesSutherland()
    {
        // Sutherland für Luft bei 20 °C: μ ≈ 1.81e-5 Pa·s
        Assert.Equal(1.81e-5, DuctPressureLoss.DynamicViscosity_PaS(20), 7);
    }

    [Fact]
    public void KinematicViscosity_SeaLevel20C_IsAbout15_1mm2s()
    {
        // ν = μ/ρ ≈ 1.81e-5 / 1.204 = 1.506e-5 m²/s = 15.06 mm²/s
        Assert.Equal(15.06, DuctPressureLoss.KinematicViscosityMm2s(0, 20), 1);
    }

    // ── Geometrie ───────────────────────────────────────────────────────────

    [Fact]
    public void Area_Kanal_IsWidthTimesHeight()
        => Assert.Equal(0.15, DuctPressureLoss.AreaM2(DuctItemType.Kanal, 0.5, 0.3, 0), 6);

    [Fact]
    public void Area_Rohr_IsCircleArea()
        => Assert.Equal(Math.PI * 0.01, DuctPressureLoss.AreaM2(DuctItemType.Rohr, 0, 0, 0.2), 6);

    [Fact]
    public void Area_Geraet_IsZero()
        => Assert.Equal(0, DuctPressureLoss.AreaM2(DuctItemType.Geraet, 0.5, 0.3, 0.2), 6);

    [Fact]
    public void HydraulicDiameter_Kanal_Is4AOverU()
    {
        // 500×300: Dh = 4·0.15/(2·0.5+2·0.3) = 0.375 m
        var a = DuctPressureLoss.AreaM2(DuctItemType.Kanal, 0.5, 0.3, 0);
        Assert.Equal(0.375, DuctPressureLoss.HydraulicDiameterM(DuctItemType.Kanal, a, 0.5, 0.3, 0), 6);
    }

    [Fact]
    public void HydraulicDiameter_Rohr_IsDiameter()
        => Assert.Equal(0.2, DuctPressureLoss.HydraulicDiameterM(DuctItemType.Rohr, 0.0314, 0, 0, 0.2), 6);

    // ── Rohrreibungszahl λ ──────────────────────────────────────────────────

    [Fact]
    public void DarcyLambda_Laminar_Is64OverRe()
        => Assert.Equal(0.064, DuctPressureLoss.DarcyLambda(1000, 0.15, 0.375), 6);

    [Fact]
    public void DarcyLambda_SmoothTurbulent_MatchesPrandtlAndBlasius()
    {
        // Glattes Rohr, Re = 1e4: Prandtl/Kármán λ = 0.0309; Blasius (0.316/Re^0.25 = 0.0316)
        // liegt als Näherung derselben Kurve innerhalb von 3 %.
        var lambda = DuctPressureLoss.DarcyLambda(1e4, 0, 0.375);
        Assert.Equal(0.0309, lambda, 4);
        Assert.InRange(lambda, 0.0316 * 0.97, 0.0316 * 1.03);
    }

    [Fact]
    public void DarcyLambda_SmoothHighRe_MatchesReference()
    {
        // Glattes Rohr, Re = 1e6: Referenz (Kármán/Prandtl) λ ≈ 0.0116
        Assert.Equal(0.0116, DuctPressureLoss.DarcyLambda(1e6, 0, 0.375), 3);
    }

    [Fact]
    public void DarcyLambda_FullyRough_ApproachesKarmanNikuradse()
    {
        // k = ε/D = 1.5mm/0.375m = 0.004. Kármán/Nikuradse (Grenzfall Re → ∞):
        // λ = (2·log10(3.71/k))^-2 = 0.02838.
        const double nikuradse = 0.02838;

        // Re = 1e6: der Reynolds-Einfluss ist noch knapp sichtbar (< 1 % über dem Grenzwert).
        var lambda = DuctPressureLoss.DarcyLambda(1e6, 1.5, 0.375);
        Assert.InRange(lambda, nikuradse, nikuradse * 1.01);

        // Re = 1e9: Grenzwert erreicht.
        Assert.Equal(nikuradse, DuctPressureLoss.DarcyLambda(1e9, 1.5, 0.375), 4);
    }

    [Theory]
    // Ablesewerte der Colebrook-Kurven (Re, ε/D → λ)
    [InlineData(1e5, 0.0001, 0.0185)]
    [InlineData(1e5, 0.001, 0.0222)]
    [InlineData(1e5, 0.01, 0.0385)]
    [InlineData(1e6, 0.001, 0.0199)]
    public void DarcyLambda_TransitionRegime_MatchesColebrookChart(double re, double k, double expected)
    {
        // dh = 1 m, damit ε[mm]/1000 direkt die relative Rauheit ist.
        var lambda = DuctPressureLoss.DarcyLambda(re, k * 1000.0, 1.0);
        Assert.InRange(lambda, expected * 0.99, expected * 1.01);
    }

    [Theory]
    [InlineData(3e3, 0.15, 0.10)]
    [InlineData(2e4, 0.15, 0.40)]
    [InlineData(1.7e5, 0.15, 0.40)]   // Blechkanal bei 6.4–6.6 m/s: früher Sprung auf das 2.6-fache
    [InlineData(1.7e5, 0.10, 0.25)]
    [InlineData(2.7e4, 0.60, 0.20)]   // Flexrohr: früher bis zum 7.7-fachen
    [InlineData(5e4, 1.50, 0.80)]
    [InlineData(4e6, 0.05, 1.25)]
    public void DarcyLambda_Turbulent_SolvesColebrookEquation(double re, double roughnessMm, double dhM)
    {
        // Unabhängig vom Lösungsweg: das Ergebnis muss die Gleichung
        // 1/√λ = −2·log10( 2.51/(Re·√λ) + k/3.71 ) erfüllen.
        var lambda = DuctPressureLoss.DarcyLambda(re, roughnessMm, dhM);
        var k = roughnessMm / 1000.0 / dhM;
        var lhs = 1.0 / Math.Sqrt(lambda);
        var rhs = -2.0 * Math.Log10(2.51 / (re * Math.Sqrt(lambda)) + k / 3.71);
        Assert.Equal(rhs, lhs, 8);
    }

    [Theory]
    [InlineData(0.05, 0.40)]
    [InlineData(0.15, 0.40)]
    [InlineData(0.10, 0.25)]
    [InlineData(0.60, 0.20)]
    [InlineData(1.50, 0.80)]
    [InlineData(1.00, 0.50)]
    public void DarcyLambda_Turbulent_IsContinuousAndFallsWithRe(double roughnessMm, double dhM)
    {
        // Luft 20 °C: ν ≈ 15.06 mm²/s. Geschwindigkeit von 0.5 bis 20 m/s in 1-%-Schritten:
        // λ darf mit steigender Re nie steigen und zwischen zwei Schritten nie springen.
        const double nu = 15.06e-6;
        double? previous = null;
        for (var v = 0.5; v <= 20.0; v *= 1.01)
        {
            var re = v * dhM / nu;
            if (re < 2320) continue;

            var lambda = DuctPressureLoss.DarcyLambda(re, roughnessMm, dhM);
            if (previous is double p)
            {
                Assert.True(lambda <= p + 1e-12,
                    $"λ steigt mit Re (ε={roughnessMm} mm, D={dhM} m, v={v:F2} m/s: {p:F5} → {lambda:F5}).");
                Assert.True(lambda > p * 0.99,
                    $"Sprung in λ (ε={roughnessMm} mm, D={dhM} m, v={v:F2} m/s: {p:F5} → {lambda:F5}).");
            }
            previous = lambda;
        }
    }

    [Fact]
    public void DarcyLambda_IncreasesWithRoughness_InTransitionRegime()
    {
        // Re = 1e5, D = 0.4 m: jede Rauheitsstufe muss λ erhöhen — auch knapp über "glatt".
        var roughness = new[] { 0.0, 0.01, 0.05, 0.10, 0.15, 0.60, 1.50 };
        var previous = 0.0;
        foreach (var eps in roughness)
        {
            var lambda = DuctPressureLoss.DarcyLambda(1e5, eps, 0.4);
            Assert.True(lambda > previous, $"λ muss mit ε steigen (ε={eps} mm: {lambda:F5} ≤ {previous:F5}).");
            previous = lambda;
        }
    }

    [Fact]
    public void DarcyLambda_AbsurdRoughness_StaysFinite()
    {
        // Rauheit grösser als der Durchmesser: Formel wird bei ε/D = 5 % begrenzt.
        var lambda = DuctPressureLoss.DarcyLambda(1e5, 500, 0.1);
        Assert.True(double.IsFinite(lambda) && lambda > 0);
        Assert.Equal(DuctPressureLoss.DarcyLambda(1e5, 5, 0.1), lambda, 10);
    }

    [Fact]
    public void DarcyLambda_IncreasesWithRoughness_AtHighRe()
    {
        var smooth = DuctPressureLoss.DarcyLambda(1e6, 0.05, 0.375);
        var rough = DuctPressureLoss.DarcyLambda(1e6, 1.5, 0.375);
        Assert.True(rough > smooth,
            $"λ muss mit der Rauheit steigen (glatt={smooth:F4}, rau={rough:F4}).");
    }

    [Fact]
    public void DarcyLambda_InvalidInputs_ReturnZero()
    {
        Assert.Equal(0, DuctPressureLoss.DarcyLambda(0, 0.15, 0.375), 6);
        Assert.Equal(0, DuctPressureLoss.DarcyLambda(-5, 0.15, 0.375), 6);
        Assert.Equal(0, DuctPressureLoss.DarcyLambda(1e5, 0.15, 0), 6);
    }

    // ── Material-Rauheiten ──────────────────────────────────────────────────

    [Fact]
    public void RoughnessFromMaterial_IsCaseInsensitive()
        => Assert.Equal(0.10, DuctPressureLoss.RoughnessFromMaterial("wickelfalzrohr"), 6);

    [Fact]
    public void FruehereMaterialbezeichnung_WirdAufDieHeutigeUmgestellt()
    {
        // Ältere Projektdateien tragen noch die frühere Bezeichnung; die Rauigkeit bleibt dieselbe.
        Assert.Equal("Wickelfalzrohr", DuctPressureLoss.NormalizeMaterialName("Spirorohr"));
        Assert.Equal("Wickelfalzrohr", DuctPressureLoss.NormalizeMaterialName(" spirorohr "));
        Assert.Equal(0.10, DuctPressureLoss.RoughnessFromMaterial("Spirorohr"), 6);
        Assert.Equal("Beton", DuctPressureLoss.NormalizeMaterialName("Beton"));
        Assert.Null(DuctPressureLoss.NormalizeMaterialName(null));
        Assert.Contains(DuctPressureLoss.Materials, m => m.Name == "Wickelfalzrohr");
        Assert.DoesNotContain(DuctPressureLoss.Materials, m => m.Name == "Spirorohr");
    }

    [Fact]
    public void RoughnessFromMaterial_Unknown_UsesFallback()
    {
        Assert.Equal(0.15, DuctPressureLoss.RoughnessFromMaterial("Unbekannt"), 6);
        Assert.Equal(0.42, DuctPressureLoss.RoughnessFromMaterial(null, fallbackMm: 0.42), 6);
    }

    // ── Richtgeschwindigkeit: Startwerte, solange keine eigenen Vorgaben hinterlegt sind ──

    [Theory]
    [InlineData(300, 2.5)]
    [InlineData(500, 2.5)]      // Stufengrenze gehört zur unteren Stufe
    [InlineData(501, 3.5)]
    [InlineData(5000, 4.5)]
    [InlineData(12000, 6.0)]    // über der letzten Grenze gilt die letzte Stufe
    public void VelocityMax_StartValues(double vdot, double expected)
        => Assert.Equal(expected, DuctPressureLoss.VelocityMaxMps(vdot), 3);
}
