// Datei: Lueftungstool.Core/Psychrometrics/WrgEngine.cs
using System;

namespace Lueftungstool.Core.Psychrometrics;

/// <summary>
/// Wärme-/Enthalpieübertrager-Werkzeuge (WRG).
///
/// Beinhaltet vereinfachte Modelle für sensible und enthalpische Wärmerückgewinnung:
/// - Platte (ApplyEnthalpyPlate / ApplySensible)
/// - Rotor (ApplyEnthalpyRotor)
/// - einfache Misch-/Massenbilanz-Hilfen (MixByMass)
///
/// Die Funktionen arbeiten auf <see cref="AirState"/>-Records und geben neue Zustände zurück.
/// Einheiten: T in °C, x in g/kg, h in kJ/kg, eps in Prozent (0..100), Höhe in Metern.
///
/// Bezug der Rückwärmzahl: Sie gilt für die Zuluftseite bei den tatsächlichen Luftmengen,
///   εT = (t_ZUL − t_AUL) / (t_ABL − t_AUL).
/// Die Fortluftseite folgt aus der Wärmebilanz – was die Zuluft aufnimmt, gibt die Abluft ab:
///   ṁ_AUL · (t_ZUL − t_AUL) = ṁ_FOL · (t_ABL − t_FOL)
///   ⇒ t_FOL = t_ABL − εT · (ṁ_AUL / ṁ_FOL) · (t_ABL − t_AUL).
/// Bei gleichen Luftmengen sind beide Seiten gleich. Dieselbe Bilanz gilt für die Feuchte.
///
/// Die Rechnung ist trocken: Kondensationswärme auf der Abluftseite hebt die wirkliche
/// Fortlufttemperatur an und bleibt hier unberücksichtigt. Die gerechnete Fortluft liegt
/// damit auf der kalten Seite.
/// </summary>
public static class WrgEngine
{
    /// <summary>
    /// Verhältnis der Massenströme durch den Übertrager: Aussenluftseite / Fortluftseite.
    ///
    /// Umluft strömt am Übertrager vorbei: Sie wird vor ihm aus der Abluft genommen und
    /// nach ihm der Zuluft beigemischt. Durch den Übertrager strömen deshalb
    ///   Aussenluft = Zuluft · (1 − Umluftanteil)
    ///   Fortluft   = Abluft − Zuluft · Umluftanteil.
    /// Beide Volumenströme beziehen sich auf denselben Luftzustand; ihr Verhältnis ist
    /// deshalb auch das Verhältnis der Massenströme.
    /// </summary>
    /// <param name="supplyVdot_m3h">Volumenstrom der Zuluftseite der Anlage [m³/h].</param>
    /// <param name="exhaustVdot_m3h">Volumenstrom der Abluftseite der Anlage [m³/h].</param>
    /// <param name="recirculatedShare">Umluftanteil an der Zuluft (0..1).</param>
    /// <returns>
    /// Verhältnis ṁ_AUL / ṁ_FOL. 1 bei unbekannten Luftmengen (keine Aussage möglich),
    /// unendlich, wenn keine Fortluft durch den Übertrager strömt.
    /// </returns>
    public static double MassFlowRatio(double supplyVdot_m3h, double exhaustVdot_m3h, double recirculatedShare = 0.0)
    {
        if (!(supplyVdot_m3h > 0.0) || !(exhaustVdot_m3h > 0.0))
            return 1.0;

        var u = double.IsFinite(recirculatedShare) ? Math.Clamp(recirculatedShare, 0.0, 1.0) : 0.0;

        var outdoor = supplyVdot_m3h * (1.0 - u);
        var exhaust = exhaustVdot_m3h - supplyVdot_m3h * u;

        if (exhaust <= 1e-9)
            return double.PositiveInfinity;

        return outdoor / exhaust;
    }

    /// <summary>
    /// Auf der Zuluftseite erreichbare Übertragung in Prozent. Die Abluft kann höchstens
    /// bis auf die Aussenlufttemperatur abkühlen; strömt mehr Aussenluft als Fortluft durch
    /// den Übertrager, ist die Zuluftseite deshalb auf ṁ_FOL / ṁ_AUL begrenzt.
    /// </summary>
    /// <param name="eps_percent">Eingegebene Übertragung der Zuluftseite in Prozent (0..100).</param>
    /// <param name="massFlowRatio">Verhältnis ṁ_AUL / ṁ_FOL, siehe <see cref="MassFlowRatio"/>.</param>
    public static double EffectiveEps_Percent(double eps_percent, double massFlowRatio)
    {
        var eps = Math.Clamp(eps_percent, 0.0, 100.0);
        var r = NormalizeRatio(massFlowRatio);

        if (double.IsPositiveInfinity(r))
            return 0.0;

        return r > 1.0 ? Math.Min(eps, 100.0 / r) : eps;
    }

    /// <summary>
    /// Änderung auf der Fortluftseite in Prozent der Eintrittsdifferenz: die Übertragung
    /// der Zuluftseite, umgerechnet mit dem Verhältnis der Massenströme (Bilanz).
    /// </summary>
    /// <param name="eps_percent">Eingegebene Übertragung der Zuluftseite in Prozent (0..100).</param>
    /// <param name="massFlowRatio">Verhältnis ṁ_AUL / ṁ_FOL, siehe <see cref="MassFlowRatio"/>.</param>
    public static double ExhaustSideEps_Percent(double eps_percent, double massFlowRatio)
    {
        var r = NormalizeRatio(massFlowRatio);

        if (double.IsPositiveInfinity(r))
            return 0.0;

        return Math.Min(100.0, EffectiveEps_Percent(eps_percent, r) * r);
    }

    /// <summary>Ungültige Verhältnisse (NaN, negativ) gelten als ausgeglichen.</summary>
    private static double NormalizeRatio(double massFlowRatio)
        => double.IsNaN(massFlowRatio) || massFlowRatio < 0.0 ? 1.0 : massFlowRatio;

    /// <summary>
    /// Sensible WRG (Platte/KVS): nur Temperaturübertragung.
    /// Feuchteübertragung = 0 → x bleibt auf jeder Seite konstant.
    /// </summary>
    /// <param name="aul_in">Aussenluft-Eintrittszustand (IN für ZUL-Seite).</param>
    /// <param name="abl_in">Abluft-Eintrittszustand (IN für FOL-Seite).</param>
    /// <param name="epsT_percent">Rückwärmzahl der Zuluftseite in Prozent (0..100).</param>
    /// <param name="height_m">Anlagenhöhe (für Druck-/Rh-Berechnung).</param>
    /// <param name="massFlowRatio">
    /// Verhältnis ṁ_AUL / ṁ_FOL durch den Übertrager, siehe <see cref="MassFlowRatio"/>.
    /// 1 = gleiche Luftmengen.
    /// </param>
    /// <returns>Tuple (zul, fol) mit den neuen Zuständen nach dem Austausch.</returns>
    public static (AirState zul, AirState fol) ApplySensible(
        AirState aul_in,
        AirState abl_in,
        double epsT_percent,
        double height_m,
        double massFlowRatio = 1.0)
    {
        var epsT = EffectiveEps_Percent(epsT_percent, massFlowRatio) / 100.0;
        var epsT_fol = ExhaustSideEps_Percent(epsT_percent, massFlowRatio) / 100.0;

        // Temperaturübertragung: Zuluftseite mit der Rückwärmzahl, Fortluftseite aus der Bilanz
        var t_zul = aul_in.T_C + epsT * (abl_in.T_C - aul_in.T_C);
        var t_fol = abl_in.T_C - epsT_fol * (abl_in.T_C - aul_in.T_C);

        // Feuchte bleibt konstant (Platte/KVS)
        var x_zul = Math.Max(0.0, aul_in.X_gPerKg);
        var x_fol = Math.Max(0.0, abl_in.X_gPerKg);

        // rF/h neu aus T,x
        var rh_zul = DeviceEngine.RhFrom_Tx(t_zul, x_zul, height_m);
        var rh_fol = DeviceEngine.RhFrom_Tx(t_fol, x_fol, height_m);

        var h_zul = Psychrometrics.Enthalpy_kJPerKg(t_zul, x_zul);
        var h_fol = Psychrometrics.Enthalpy_kJPerKg(t_fol, x_fol);

        var p = Psychrometrics.AmbientPressure_hPa(height_m);

        // Kondensations-Guard: falls rF > 100% → auf Sättigung begrenzen
        (rh_zul, x_zul, h_zul) = SaturationGuard(t_zul, rh_zul, x_zul, h_zul, height_m);
        (rh_fol, x_fol, h_fol) = SaturationGuard(t_fol, rh_fol, x_fol, h_fol, height_m);

        return (
            new AirState(t_zul, rh_zul, x_zul, h_zul, p),
            new AirState(t_fol, rh_fol, x_fol, h_fol, p)
        );
    }

    /// <summary>
    /// Mischen zweier Luftzustände nach Massenanteil (trockene Luft).
    /// fracA = Anteil von Zustand A (0..1). h und x werden linear gemischt.
    /// T wird aus h,x rückgerechnet; rF via StateFrom_Tx inkl. Sättigungs-Guard.
    /// </summary>
    /// <returns>Gemischter AirState.</returns>
    public static AirState MixByMass(AirState a, AirState b, double fracA, double height_m)
    {
        var f = Math.Clamp(fracA, 0.0, 1.0);

        var x = f * a.X_gPerKg + (1.0 - f) * b.X_gPerKg;     // g/kg
        var h = f * a.H_kJPerKg + (1.0 - f) * b.H_kJPerKg;   // kJ/kg

        // Rückrechnung T aus h,x (gleiche Formel wie Psychrometrics.Enthalpy_kJPerKg)
        var W = Math.Max(0.0, x / 1000.0); // kg/kg
        var denom = 1.006 + 1.86 * W;
        var t = denom <= 1e-9 ? 0.0 : (h - 2501.0 * W) / denom;

        // StateFrom_Tx berechnet rF + Guard (rF<=100%) + p
        return Psychrometrics.StateFrom_Tx(t, x, height_m);
    }



    private static (AirState zul, AirState fol) ApplyEnthalpyByEpsX(
    AirState aul_in,
    AirState abl_in,
    double epsT_percent,
    double epsX_percent,
    double height_m,
    double massFlowRatio)
    {
        // 1) Temperaturübertragung (sensibel)
        var (zul_sens, fol_sens) = ApplySensible(aul_in, abl_in, epsT_percent, height_m, massFlowRatio);

        // 2) Feuchteübertragung: Zuluftseite mit εx, Fortluftseite aus der Feuchtebilanz
        var epsX = EffectiveEps_Percent(epsX_percent, massFlowRatio) / 100.0;
        var epsX_fol = ExhaustSideEps_Percent(epsX_percent, massFlowRatio) / 100.0;

        var x_zul = aul_in.X_gPerKg + epsX * (abl_in.X_gPerKg - aul_in.X_gPerKg);
        var x_fol = abl_in.X_gPerKg - epsX_fol * (abl_in.X_gPerKg - aul_in.X_gPerKg);

        x_zul = Math.Max(0.0, x_zul);
        x_fol = Math.Max(0.0, x_fol);

        var t_zul = zul_sens.T_C;
        var t_fol = fol_sens.T_C;

        var rh_zul = DeviceEngine.RhFrom_Tx(t_zul, x_zul, height_m);
        var rh_fol = DeviceEngine.RhFrom_Tx(t_fol, x_fol, height_m);

        var h_zul = Psychrometrics.Enthalpy_kJPerKg(t_zul, x_zul);
        var h_fol = Psychrometrics.Enthalpy_kJPerKg(t_fol, x_fol);

        var p = Psychrometrics.AmbientPressure_hPa(height_m);

        // Einheitliche Sättigungsbegrenzung
        (rh_zul, x_zul, h_zul) = SaturationGuard(t_zul, rh_zul, x_zul, h_zul, height_m);
        (rh_fol, x_fol, h_fol) = SaturationGuard(t_fol, rh_fol, x_fol, h_fol, height_m);

        return (
            new AirState(t_zul, rh_zul, x_zul, h_zul, p),
            new AirState(t_fol, rh_fol, x_fol, h_fol, p)
        );
    }


    /// <summary>
    /// Enthalpische WRG (Plattentauscher als Enthalpieplatte):
    /// Temperaturübertragung (εT) + optionale Feuchteübertragung (εx).
    /// εx = 0 → identisch zu ApplySensible.
    /// </summary>
    public static (AirState zul, AirState fol) ApplyEnthalpyPlate(
    AirState aul_in,
    AirState abl_in,
    double epsT_percent,
    double epsX_percent,
    double height_m,
    double massFlowRatio = 1.0)
    {
        return ApplyEnthalpyByEpsX(aul_in, abl_in, epsT_percent, epsX_percent, height_m, massFlowRatio);
    }



    /// <summary>
    /// Enthalpische WRG (Rotor): Temperaturübertragung + Feuchteübertragung (εx).
    /// </summary>
    public static (AirState zul, AirState fol) ApplyEnthalpyRotor(
        AirState aul_in,
        AirState abl_in,
        double epsT_percent,
        double epsX_percent,
        double height_m,
        double massFlowRatio = 1.0)
    {
        return ApplyEnthalpyByEpsX(aul_in, abl_in, epsT_percent, epsX_percent, height_m, massFlowRatio);
    }


    /// <summary>
    /// Calculates the bypass percentage required for a plate heat exchanger to keep the
    /// exhaust-side outlet temperature (Fortluft after WRG) at or above a frost-protection
    /// target temperature.
    ///
    /// A fraction of the exhaust air is diverted around the heat exchanger (bypass) so that
    /// the mixed outlet stays at <paramref name="tFolTarget_C"/>.  The method returns 0 when
    /// no bypass is needed (i.e. the unconstrained outlet is already warm enough).
    /// </summary>
    /// <param name="aul_in">Outdoor-air state at WRG inlet (supply side).</param>
    /// <param name="abl_in">Exhaust-air state at WRG inlet (exhaust side).</param>
    /// <param name="epsT_user">User-configured temperature effectiveness in percent (0–100).</param>
    /// <param name="tFolTarget_C">
    ///   Minimum allowed exhaust-outlet temperature in °C (frost-protection limit).
    /// </param>
    /// <param name="massFlowRatio">
    ///   Ratio ṁ_AUL / ṁ_FOL through the exchanger, see <see cref="MassFlowRatio"/>.
    ///   The exhaust side cools down by εT · ratio, so with more outdoor air than exhaust
    ///   air the bypass has to open further.
    /// </param>
    /// <returns>Required bypass percentage (0–100).  Always in [0, 100].</returns>
    public static double CalcFrostBypassPct(
        AirState aul_in,
        AirState abl_in,
        double epsT_user,
        double tFolTarget_C,
        double massFlowRatio = 1.0)
    {
        var dT = abl_in.T_C - aul_in.T_C;
        if (dT <= 0.01 || epsT_user <= 0.01)
            return 0.0;

        // Abkühlung der Fortluftseite ohne Bypass, in Prozent der Eintrittsdifferenz
        var epsFol_user = massFlowRatio == 1.0
            ? epsT_user
            : ExhaustSideEps_Percent(epsT_user, massFlowRatio);
        if (epsFol_user <= 0.01)
            return 0.0;

        // fol_hx = abl_in - epsFol_eff*(abl_in - aul_in)  ≥ target
        // ⇒  epsFol_eff = (abl_in - target) / (abl_in - aul_in)
        var epsFol_req_frac = (abl_in.T_C - tFolTarget_C) / dT;

        // Clamp effective exhaust-side transfer to [0, epsFol_user]
        var epsFol_eff = Math.Clamp(epsFol_req_frac * 100.0, 0.0, epsFol_user);

        // bypass = fraction not going through HX = 1 - (eff_actual / eff_user)
        var k = epsFol_eff / epsFol_user;
        return Math.Clamp((1.0 - k) * 100.0, 0.0, 100.0);
    }

    /// <summary>
    /// Begrenzt Zustände auf Sättigung, falls x über der Sättigungsfeuchte liegt
    /// (Kondensation im Übertrager). Rechnet x und h bei Sättigung neu.
    /// </summary>
    private static (double rh, double x, double h) SaturationGuard(
        double tC, double rh, double x_gPerKg, double h_kJPerKg, double height_m)
    {
        // Für UI/Parser-Rauschen auch negative/NaN abfangen
        if (double.IsNaN(rh) || double.IsInfinity(rh))
            rh = 0.0;

        // Kriterium ist x, nicht rh: der Aufrufer liefert rh aus RhFrom_Tx, das bereits
        // auf 100 % begrenzt ist.
        var xSat = Psychrometrics.SaturationHumidity_gPerKg(tC, height_m);
        if (x_gPerKg > xSat)
        {
            rh = 100.0;
            x_gPerKg = xSat;
            h_kJPerKg = Psychrometrics.Enthalpy_kJPerKg(tC, x_gPerKg);
        }

        rh = Math.Clamp(rh, 0.0, 100.0);
        x_gPerKg = Math.Max(0.0, x_gPerKg);

        return (rh, x_gPerKg, h_kJPerKg);
    }
}
