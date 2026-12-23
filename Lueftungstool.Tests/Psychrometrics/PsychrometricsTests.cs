using PsyCalc = Lueftungstool.Core.Psychrometrics.Psychrometrics;

// Bewusst KEIN Namespace-Segment "Psychrometrics": das würde den gleichnamigen
// Core-Typ für alle Tests im Namespace Lueftungstool.Tests verdecken.
namespace Lueftungstool.Tests;

/// <summary>
/// Basis-Plausibilitätstests für die Psychrometrik (Magnus-Näherung, Standardatmosphäre).
/// Referenzwerte aus der HVAC-Literatur; Toleranzen berücksichtigen die Näherungsformeln.
/// Bis Juli 2026 waren diese Grundfunktionen — auf denen alle Luftzustands-Berechnungen
/// aufbauen — ungetestet.
/// </summary>
public class PsychrometricsTests
{
    // ── Umgebungsdruck (Standardatmosphäre) ─────────────────────────────────

    [Fact]
    public void AmbientPressure_SeaLevel_Is1013hPa()
        => Assert.Equal(1013.25, PsyCalc.AmbientPressure_hPa(0), 2);

    [Fact]
    public void AmbientPressure_500m_MatchesStandardAtmosphere()
    {
        // Vergleichswert bei 500 m: ≈ 954.6 hPa; Näherungsformel liefert ≈ 954.4
        var p = PsyCalc.AmbientPressure_hPa(500);
        Assert.InRange(p, 951, 958);
    }

    [Fact]
    public void AmbientPressure_DecreasesMonotonicallyWithAltitude()
    {
        Assert.True(PsyCalc.AmbientPressure_hPa(500) < PsyCalc.AmbientPressure_hPa(0));
        Assert.True(PsyCalc.AmbientPressure_hPa(1500) < PsyCalc.AmbientPressure_hPa(500));
    }

    [Fact]
    public void AmbientPressure_BelowSeaLevel_IsHigherThanAtSeaLevel()
    {
        // Orte unter Meereshöhe gibt es; der Druck liegt dort über 1013 hPa
        Assert.True(PsyCalc.AmbientPressure_hPa(-400) > 1013.25);
    }

    [Theory]
    [InlineData(50000)]                         // Tippfehler: die Formel hätte keinen Zahlenwert mehr
    [InlineData(double.PositiveInfinity)]
    [InlineData(-9999)]
    [InlineData(double.NaN)]
    public void AmbientPressure_OutsideTheRange_StaysAUsableNumber(double hoehe)
    {
        var p = PsyCalc.AmbientPressure_hPa(hoehe);

        Assert.True(double.IsFinite(p));
        Assert.InRange(p,
            PsyCalc.AmbientPressure_hPa(PsyCalc.MaxHeight_m),
            PsyCalc.AmbientPressure_hPa(PsyCalc.MinHeight_m));
    }

    [Theory]
    [InlineData(-400)]
    [InlineData(0)]
    [InlineData(1800)]
    public void StatesFromBothInputs_UseTheSamePressure(double hoehe)
    {
        // Früher rechnete der Weg über (T, x) unter Meereshöhe mit dem Druck auf Meereshöhe,
        // der Weg über (T, rF) mit dem tatsächlichen – derselbe Punkt ergab zwei Zustände.
        var ausRh = PsyCalc.StateFrom_TRh(22, 45, hoehe);
        var ausX = PsyCalc.StateFrom_Tx(22, ausRh.X_gPerKg, hoehe);

        Assert.Equal(ausRh.Rh_Percent, ausX.Rh_Percent, 2);
        Assert.Equal(ausRh.H_kJPerKg, ausX.H_kJPerKg, 2);
    }

    // ── Sättigungsdruck (Magnus) ────────────────────────────────────────────

    [Fact]
    public void SaturationPressure_At0C_Is6_112hPa()
        => Assert.Equal(6.112, PsyCalc.SaturationPressure_hPa(0), 3);

    [Fact]
    public void SaturationPressure_At20C_IsAbout23_3hPa()
    {
        // Literatur: 23.39 hPa; Magnus-Näherung ≈ 23.33
        Assert.InRange(PsyCalc.SaturationPressure_hPa(20), 23.1, 23.6);
    }

    // ── Absolute Feuchte / Enthalpie ────────────────────────────────────────

    [Fact]
    public void AbsoluteHumidity_20C_50Rh_SeaLevel_IsAbout7_25gPerKg()
        => Assert.InRange(PsyCalc.AbsoluteHumidity_gPerKg(20, 50, 0), 7.1, 7.4);

    [Fact]
    public void AbsoluteHumidity_IncreasesWithTemperature()
    {
        var x20 = PsyCalc.AbsoluteHumidity_gPerKg(20, 50, 0);
        var x30 = PsyCalc.AbsoluteHumidity_gPerKg(30, 50, 0);
        Assert.True(x30 > x20);
    }

    [Fact]
    public void AbsoluteHumidity_IncreasesWithAltitude_AtSameTRh()
    {
        // Geringerer Gesamtdruck → gleicher Dampfdruck bindet mehr Wasser pro kg Luft.
        var x0 = PsyCalc.AbsoluteHumidity_gPerKg(20, 50, 0);
        var x1500 = PsyCalc.AbsoluteHumidity_gPerKg(20, 50, 1500);
        Assert.True(x1500 > x0);
    }

    [Fact]
    public void Enthalpy_DryAirAt0C_IsZero()
        => Assert.Equal(0, PsyCalc.Enthalpy_kJPerKg(0, 0), 6);

    [Fact]
    public void Enthalpy_20C_7_25gPerKg_IsAbout38_5()
        => Assert.InRange(PsyCalc.Enthalpy_kJPerKg(20, 7.25), 38.0, 39.0);

    // ── Taupunkt ────────────────────────────────────────────────────────────

    [Fact]
    public void DewPoint_At100Rh_EqualsAirTemperature()
        => Assert.Equal(20.0, PsyCalc.DewPoint_C(20, 100), 2);

    [Fact]
    public void DewPoint_20C_50Rh_IsAbout9_3C()
        => Assert.InRange(PsyCalc.DewPoint_C(20, 50), 9.0, 9.6);

    [Fact]
    public void DewPoint_IsBelowAirTemperature_ForUnsaturatedAir()
        => Assert.True(PsyCalc.DewPoint_C(22, 40) < 22);

    // ── AirState-Konstruktion ───────────────────────────────────────────────

    [Fact]
    public void StateFrom_TRh_FillsAllFieldsConsistently()
    {
        var s = PsyCalc.StateFrom_TRh(22, 45, 400);

        Assert.Equal(22, s.T_C, 6);
        Assert.Equal(45, s.Rh_Percent, 6);
        Assert.Equal(PsyCalc.AmbientPressure_hPa(400), s.P_hPa, 6);
        Assert.Equal(PsyCalc.Enthalpy_kJPerKg(22, s.X_gPerKg), s.H_kJPerKg, 6);
    }

    [Fact]
    public void StateFrom_TRh_ClampsRhTo100()
    {
        var s = PsyCalc.StateFrom_TRh(20, 150, 0);
        Assert.Equal(100, s.Rh_Percent, 6);
    }

    // ── Sättigungsbegrenzung ────────────────────────────────────────────────

    [Fact]
    public void SaturationHumidity_EqualsAbsoluteHumidityAt100Rh()
        => Assert.Equal(PsyCalc.AbsoluteHumidity_gPerKg(10, 100, 400), PsyCalc.SaturationHumidity_gPerKg(10, 400), 9);

    [Fact]
    public void ClampState_Supersaturated_IsLimitedToSaturation()
    {
        // 10 °C mit x = 12 g/kg liegt weit im Nebelgebiet (Sättigung rund 7.6 g/kg).
        // Früher blieb x unverändert, weil die Prüfung «rF > 100» nie ansprach.
        var raw = new Lueftungstool.Core.Psychrometrics.AirState(10.0, 55.0, 12.0, 0.0, 0.0);

        var s = PsyCalc.ClampState(raw, 0);

        var xSat = PsyCalc.SaturationHumidity_gPerKg(10.0, 0);
        Assert.InRange(xSat, 7.4, 7.8);
        Assert.Equal(xSat, s.X_gPerKg, 9);
        Assert.Equal(100.0, s.Rh_Percent, 9);
        Assert.Equal(PsyCalc.Enthalpy_kJPerKg(10.0, xSat), s.H_kJPerKg, 9);
    }

    [Fact]
    public void ClampState_Unsaturated_KeepsXAndRecomputesRh()
    {
        // Mitgegebene rF (hier Unsinn) wird verworfen und aus T/x neu bestimmt.
        var reference = PsyCalc.StateFrom_TRh(22, 45, 400);
        var raw = reference with { Rh_Percent = 3.0, H_kJPerKg = -1.0 };

        var s = PsyCalc.ClampState(raw, 400);

        Assert.Equal(reference.X_gPerKg, s.X_gPerKg, 9);
        Assert.Equal(45.0, s.Rh_Percent, 6);
        Assert.Equal(reference.H_kJPerKg, s.H_kJPerKg, 9);
    }

    [Fact]
    public void ClampState_NegativeOrInvalidX_BecomesDryAir()
    {
        var s1 = PsyCalc.ClampState(new Lueftungstool.Core.Psychrometrics.AirState(20, 50, -3, 0, 0), 0);
        var s2 = PsyCalc.ClampState(new Lueftungstool.Core.Psychrometrics.AirState(20, 50, double.NaN, 0, 0), 0);

        Assert.Equal(0.0, s1.X_gPerKg, 9);
        Assert.Equal(0.0, s2.X_gPerKg, 9);
        Assert.Equal(0.0, s1.Rh_Percent, 9);
    }

    [Fact]
    public void StateFrom_Tx_RoundTripsWithStateFrom_TRh()
    {
        // T,rF → x, dann T,x → rF muss (näherungsweise) wieder die Ausgangs-rF liefern.
        var s1 = PsyCalc.StateFrom_TRh(24, 55, 0);
        var s2 = PsyCalc.StateFrom_Tx(24, s1.X_gPerKg, 0);
        Assert.Equal(55, s2.Rh_Percent, 0);
        Assert.Equal(s1.H_kJPerKg, s2.H_kJPerKg, 1);
    }
}
