using System;
namespace Lueftungstool.Core.Psychrometrics;

/// <summary>
/// Simple device physics helpers used by the WPF VM.
///
/// Enthält vereinfachte physikalische Modelle für Ventilator, Kühler, Heizregister und Befeuchter.
/// Diese Implementierungen sind bewusst pragmatisch und auf Nutzer-Interaktion ausgelegt,
/// nicht auf hochpräzise CFD/ thermische Simulationen.
/// </summary>
public static class DeviceEngine
{
    /// <summary>
    /// Standardwert der Dampfenthalpie in kJ/kg: Sattdampf bei rund 100 °C, bezogen auf
    /// flüssiges Wasser von 0 °C – dieselbe Bezugsbasis wie die Luftenthalpie (2501 + 1.86·t).
    /// </summary>
    public const double DefaultSteamEnthalpy_kJPerKg = 2676.0;

    /// <summary>
    /// Früherer Standardwert (Verdampfungswärme bei 100 °C). Als Dampfenthalpie eingesetzt
    /// lag er unter der Enthalpie des Wasserdampfs in der Luft und liess die Luft bei der
    /// Dampfbefeuchtung abkühlen. Gespeicherte Werte werden beim Laden ersetzt.
    /// </summary>
    public const double LegacySteamEnthalpyDefault_kJPerKg = 2257.0;

    /// <summary>Spezifische Wärmekapazität trockener Luft in J/(kg·K).</summary>
    public const double CpDryAir_JPerKgK = 1006.0;

    /// <summary>
    /// Startwert für den Gesamtwirkungsgrad eines Ventilators in %, solange keiner eingetragen
    /// ist. Ein runder, frei gewählter Anhaltswert, kein Kennwert eines Geräts.
    /// </summary>
    public const double DefaultFanEta_Percent = 60.0;

    /// <summary>
    /// Erwärmung der Luft durch den Ventilator in K: ΔT = Δp / (ρ · cp · η).
    /// <para>
    /// Die Antriebsleistung P = V̇ · Δp / η geht vollständig als Wärme in den Luftstrom.
    /// V̇ und Δp gelten im Bezugszustand der Anlage (<see cref="PlantAir"/>), deshalb steht
    /// hier dieselbe Dichte wie in der Druckverlustrechnung – nicht die Dichte am Eintritt.
    /// </para>
    /// <para>
    /// η ist der Gesamtwirkungsgrad des Ventilators (Ventilator × Motor × Antrieb) – derselbe
    /// Wert, mit dem die energetische Bewertung die elektrische Leistung rechnet. Das gilt
    /// für den Motor im Luftstrom: Dann gehen alle Verluste in die Luft. Liegt der Motor
    /// ausserhalb, bleiben seine Verluste draussen und die Erwärmung wird leicht überschätzt
    /// (sichere Seite für die Kühlung).
    /// </para>
    /// </summary>
    /// <param name="dp_Pa">Druckerhöhung des Ventilators in Pa.</param>
    /// <param name="eta_percent">Wirkungsgrad in Prozent (0..100).</param>
    /// <param name="height_m">Anlagenhöhe in m ü. M.</param>
    /// <returns>Erwärmung in K; 0 ohne Druck oder ohne gültigen Wirkungsgrad.</returns>
    public static double FanTemperatureRise_K(double dp_Pa, double eta_percent, double height_m)
    {
        var dp = Math.Max(0.0, dp_Pa);
        var eta = Math.Clamp(eta_percent, 0.0, 100.0) / 100.0;
        if (!(dp > 0.0) || eta <= 1e-6) return 0.0;

        var rho = new PlantAir(height_m).DensityKgM3;
        if (!double.IsFinite(rho) || rho <= 0.0) return 0.0;

        var dT = dp / (rho * CpDryAir_JPerKgK * eta);
        return double.IsFinite(dT) ? dT : 0.0;
    }

    /// <summary>
    /// Anwenden eines Ventilators: Erhöht Enthalpie durch aerodynamische Arbeit, basierend auf Δp und Wirkungsgrad.
    /// </summary>
    /// <param name="inlet">Eingangs-Luftzustand.</param>
    /// <param name="dp_Pa">Druckerhöhung in Pa am Ventilator.</param>
    /// <param name="eta_percent">Wirkungsgrad in Prozent (0..100).</param>
    /// <param name="height_m">Anlagenhöhe für Dichteberechnung.</param>
    /// <returns>Neuer AirState nach Ventilator.</returns>
    public static AirState ApplyFan(AirState inlet, double? dp_Pa, double? eta_percent, double height_m)
    {
        if (dp_Pa is null || eta_percent is null) return inlet;

        var dT = FanTemperatureRise_K(dp_Pa.Value, eta_percent.Value, height_m);
        if (dT <= 0.0) return inlet;

        var tOut = inlet.T_C + dT;
        var x = inlet.X_gPerKg;
        var rh = RhFrom_Tx(tOut, x, height_m);
        var h = Psychrometrics.Enthalpy_kJPerKg(tOut, x);
        var p = Psychrometrics.AmbientPressure_hPa(height_m);

        return Psychrometrics.ClampState(new AirState(tOut, rh, x, h, p), height_m);
    }

    /// <summary>
    /// Berechnet relative Feuchte aus T und x (Hilfsfunktion für Psychrometrics.ClampState und Device-Modelle).
    /// </summary>
    /// <param name="tC">Temperatur in °C.</param>
    /// <param name="x_gPerKg">Absolute Feuchte in g/kg.</param>
    /// <param name="height_m">Höhe in Metern.</param>
    /// <returns>Relative Feuchte in Prozent.</returns>
    // rF aus T und x
    public static double RhFrom_Tx(double tC, double x_gPerKg, double height_m)
    {
        var pG = Psychrometrics.AmbientPressure_hPa(height_m);
        var x = x_gPerKg / 1000.0;

        // x = k · pD/(pG−pD)  => pD = (x·pG) / (k + x),  k = Verhältnis der Molmassen
        var pD = (x * pG) / (Psychrometrics.MolRatioWaterAir + x);
        var pSat = Psychrometrics.SaturationPressure_hPa(tC);

        var rh = 100.0 * (pD / pSat);
        return Math.Max(0.0, Math.Min(100.0, rh));
    }

    /// <summary>
    /// Entscheidet, ob ein Luftkühler entfeuchtet, und liefert die Sättigungsfeuchte am
    /// Apparatetaupunkt (ADP).
    ///
    /// Massgebend ist die Oberfläche, nicht der mittlere Austrittszustand: liegt die
    /// Oberflächentemperatur unter dem Taupunkt der Eintrittsluft (x_ADP &lt; x_Eintritt),
    /// kondensiert Wasser an der Oberfläche – auch wenn die gemischte Austrittsluft noch
    /// wärmer ist als der Eintrittstaupunkt.
    /// </summary>
    /// <param name="inlet">Eintrittszustand</param>
    /// <param name="t_surface_C">Oberflächentemperatur (ADP) in °C</param>
    /// <param name="height_m">Anlagenhöhe in m</param>
    /// <param name="xAdp_gPerKg">Sättigungsfeuchte bei Oberflächentemperatur in g/kg</param>
    /// <returns><c>true</c>, wenn der Kühler kühlt und dabei entfeuchtet.</returns>
    public static bool CoolerDehumidifies(AirState inlet, double t_surface_C, double height_m, out double xAdp_gPerKg)
    {
        xAdp_gPerKg = Psychrometrics.SaturationHumidity_gPerKg(t_surface_C, height_m);
        return t_surface_C < inlet.T_C && xAdp_gPerKg < inlet.X_gPerKg;
    }

    /// <summary>
    /// Luftkühler nach dem Verfahren mit Apparatetaupunkt (ADP) und Bypassfaktor.
    ///
    /// Modell: der Anteil ε der Luft erreicht die Oberfläche und verlässt sie gesättigt bei
    /// ADP, der Rest (BF = 1 − ε) strömt unverändert vorbei. Der Austritt ist die Mischung
    /// und liegt damit auf der Geraden Eintritt → ADP:
    /// - T_aus = T_ADP + BF · (T_ein − T_ADP)
    /// - Oberfläche unter dem Eintrittstaupunkt (x_ADP &lt; x_ein): x_aus = x_ADP + BF · (x_ein − x_ADP)
    /// - sonst trockene Kühlung: x bleibt konstant
    ///
    /// Die Entfeuchtung setzt mit ε stetig ein; es gibt keinen Sprung zwischen trockener und
    /// nasser Kühlung.
    /// </summary>
    /// <param name="inlet">Inlet air state</param>
    /// <param name="t_surface_C">Surface temperature (ADP approximation) in °C</param>
    /// <param name="eps_percent">Effectiveness (epsilon) in percent (0..100). BF = 1 - eps/100</param>
    /// <param name="height_m">Installation height for pressure correction</param>
    /// <returns>Outlet air state after cooling</returns>
    public static AirState ApplyCooler(AirState inlet, double t_surface_C, double eps_percent, double height_m)
    {
        // Convert eps from percent to fraction and calculate bypass factor
        var eps = Math.Clamp(eps_percent / 100.0, 0.0, 1.0);
        var bf = 1.0 - eps;

        var t1 = inlet.T_C;
        var x1 = inlet.X_gPerKg;
        var tAdp = t_surface_C;

        // Guard: Surface must be colder than inlet for cooling to occur
        if (tAdp >= t1)
        {
            return inlet;
        }

        // Outlet temperature using bypass factor
        var t2 = tAdp + bf * (t1 - tAdp);
        t2 = Math.Clamp(t2, tAdp, t1);

        double x2;

        if (CoolerDehumidifies(inlet, tAdp, height_m, out var xAdp))
        {
            // NASS: Mischung aus gesättigter Luft bei ADP (Anteil ε) und Bypassluft (Anteil BF)
            x2 = xAdp + bf * (x1 - xAdp);
            x2 = Math.Clamp(x2, xAdp, x1);
        }
        else
        {
            // TROCKEN: Oberfläche nicht unter dem Eintrittstaupunkt, x bleibt konstant
            x2 = x1;
        }

        // Reconstruct outlet state from T and x (begrenzt bei Bedarf auf Sättigung)
        var outlet = Psychrometrics.StateFrom_Tx(t2, x2, height_m);
        return outlet;
    }
    public static AirState ApplyHeater_ToTOut(AirState inlet, double tOut_C, double height_m)
    {
        if (!double.IsFinite(tOut_C) || tOut_C <= inlet.T_C)
            return inlet;
        var t = tOut_C;
        var x = Math.Max(0.0, inlet.X_gPerKg);

        var rh = RhFrom_Tx(t, x, height_m);
        var h = Psychrometrics.Enthalpy_kJPerKg(t, x);
        var p = Psychrometrics.AmbientPressure_hPa(height_m);

        return Psychrometrics.ClampState(new AirState(t, rh, x, h, p), height_m);
    }

    /// <summary>
    /// Bestimmt aus Bauart (Vorrang) bzw. Legacy-<c>hum_mode</c>, ob isotherme Dampf-
    /// befeuchtung vorliegt. Bauart enthält "Dampf" → Dampf; sonst (Luftwäscher/Matten) adiabat.
    /// </summary>
    public static bool IsDampfBefeuchtung(string? bauart, string? humMode)
    {
        if (!string.IsNullOrWhiteSpace(bauart))
            return bauart.Contains("Dampf", StringComparison.OrdinalIgnoreCase);

        return string.Equals(humMode?.Trim(), "Dampf", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Einfacher Befeuchter: addiert Δx zur absoluten Feuchte (kein Wärmeübergang im Modell).
    /// </summary>
    public static AirState ApplyHumidifier_AddX(AirState inlet, double dx_gPerKg, double height_m)
    {
        var t = inlet.T_C;
        var x = Math.Max(0.0, inlet.X_gPerKg + Math.Max(0.0, dx_gPerKg));

        var rh = RhFrom_Tx(t, x, height_m);
        var h = Psychrometrics.Enthalpy_kJPerKg(t, x);
        var p = Psychrometrics.AmbientPressure_hPa(height_m);

        return Psychrometrics.ClampState(new AirState(t, rh, x, h, p), height_m);
    }
    /// <summary>
    /// Adiabate / Zerstäubungs-Befeuchtung: isenthalp (h = konstant) bis Ziel-r.F.
    /// </summary>
    /// <param name="inlet">Eingangs-Luftzustand</param>
    /// <param name="rhTarget_percent">Ziel relative Feuchte [%] (0..100)</param>
    /// <param name="height_m">Anlagenhöhe [m]</param>
    public static AirState ApplyHumidifier_Adiabatic_ToRh(AirState inlet, double rhTarget_percent, double height_m)
    {
        var rhTarget = Math.Clamp(rhTarget_percent, 0.0, 100.0);

        // Befeuchter darf nicht "entfeuchten" -> wenn Ziel <= aktuelle rF, keine Änderung
        if (rhTarget <= inlet.Rh_Percent + 1e-9)
            return inlet;

        var t1 = inlet.T_C;
        var x1 = Math.Max(0.0, inlet.X_gPerKg);
        var h1 = Psychrometrics.Enthalpy_kJPerKg(t1, x1);

        // Suchbereich: adiabate Befeuchtung führt typischerweise zu tieferer T
        var tHi = t1;
        var tLo = Math.Max(-40.0, t1 - 60.0);

        double F(double t)
        {
            var x = Psychrometrics.AbsoluteHumidity_gPerKg(t, rhTarget, height_m);
            var h = Psychrometrics.Enthalpy_kJPerKg(t, x);
            return h - h1;
        }

        // 1) Grobscan: finde Vorzeichenwechsel oder bestes |F|
        const int steps = 140;
        var bestT = tHi;
        var bestAbs = double.PositiveInfinity;

        var prevT = tHi;
        var prevF = F(prevT);
        bestAbs = Math.Abs(prevF);

        double? a0 = null, b0 = null;

        for (int i = 1; i <= steps; i++)
        {
            var t = tHi - (tHi - tLo) * i / steps;
            var ft = F(t);

            var abs = Math.Abs(ft);
            if (abs < bestAbs)
            {
                bestAbs = abs;
                bestT = t;
            }

            // Vorzeichenwechsel?
            if (prevF == 0.0 || ft == 0.0 || (prevF * ft) < 0.0)
            {
                a0 = prevT;
                b0 = t;
                break;
            }

            prevT = t;
            prevF = ft;
        }

        // 2) Bisection, wenn wir eine Klammer gefunden haben
        double tSol;
        if (a0 is not null && b0 is not null && Math.Abs(a0.Value - b0.Value) > 1e-9)
        {
            var a = a0.Value;
            var b = b0.Value;

            var fa = F(a);
            var fb = F(b);

            for (int it = 0; it < 50; it++)
            {
                var m = 0.5 * (a + b);
                var fm = F(m);

                if (Math.Abs(fm) < 1e-6)
                {
                    a = b = m;
                    break;
                }

                // Intervall wählen
                if ((fa * fm) <= 0.0)
                {
                    b = m;
                    fb = fm;
                }
                else
                {
                    a = m;
                    fa = fm;
                }
            }

            tSol = 0.5 * (a + b);
        }
        else
        {
            // Fallback: kein Vorzeichenwechsel -> bestes |F|
            tSol = bestT;
        }

        var xSol = Psychrometrics.AbsoluteHumidity_gPerKg(tSol, rhTarget, height_m);
        var rhSol = RhFrom_Tx(tSol, xSol, height_m);
        var hSol = Psychrometrics.Enthalpy_kJPerKg(tSol, xSol);
        var p = Psychrometrics.AmbientPressure_hPa(height_m);

        return Psychrometrics.ClampState(new AirState(tSol, rhSol, xSol, hSol, p), height_m);
    }

    /// <summary>
    /// Dampf-Befeuchtung: Δx + Enthalpiezunahme über die Enthalpie des eingebrachten Dampfs.
    ///
    /// Energiebilanz je kg trockene Luft: h2 = h1 + Δx · h_D. Massgebend ist die gesamte
    /// Dampfenthalpie h_D (Bezug: flüssiges Wasser 0 °C), nicht die Verdampfungswärme allein.
    /// Mit Sattdampf (h_D ≈ 2676 kJ/kg) verläuft der Prozess nahezu isotherm, mit leichter
    /// Erwärmung der Luft.
    /// </summary>
    /// <param name="inlet">Eingangs-Luftzustand</param>
    /// <param name="dx_gPerKg">Δx [g/kg]</param>
    /// <param name="hDampf_kJkg">Dampfenthalpie h_D [kJ/kg Dampf]; ≤ 0 oder ungültig → Standardwert</param>
    /// <param name="height_m">Anlagenhöhe [m]</param>
    public static AirState ApplyHumidifier_Steam(AirState inlet, double dx_gPerKg, double hDampf_kJkg, double height_m)
    {
        var dx = Math.Max(0.0, dx_gPerKg);
        if (dx <= 1e-9) return inlet;

        var hvap = double.IsFinite(hDampf_kJkg) ? Math.Max(0.0, hDampf_kJkg) : 0.0;
        if (hvap <= 1e-9) hvap = DefaultSteamEnthalpy_kJPerKg;

        var t1 = inlet.T_C;
        var x1 = Math.Max(0.0, inlet.X_gPerKg);
        var h1 = Psychrometrics.Enthalpy_kJPerKg(t1, x1);

        var x2 = x1 + dx;
        var W2 = x2 / 1000.0;

        // Enthalpiezunahme (pro kg trockene Luft): Δh = ΔW * h_D
        var h2 = h1 + (dx / 1000.0) * hvap;

        // Invertiere h(T,W): h = (1.006 + 1.86W)T + 2501W
        var denom = 1.006 + 1.86 * W2;
        if (denom <= 1e-9 || !double.IsFinite(denom)) return inlet;

        var t2 = (h2 - 2501.0 * W2) / denom;
        if (!double.IsFinite(t2)) return inlet;

        var rh2 = RhFrom_Tx(t2, x2, height_m);
        var h2calc = Psychrometrics.Enthalpy_kJPerKg(t2, x2);
        var p = Psychrometrics.AmbientPressure_hPa(height_m);

        return Psychrometrics.ClampState(new AirState(t2, rh2, x2, h2calc, p), height_m);
    }

    /// <summary>
    /// Dispatches apparatus application based on device type and parameters.
    /// This is the central method that ChainCalculator uses to apply device physics.
    /// </summary>
    /// <param name="apparatTyp">Type of apparatus</param>
    /// <param name="params">Device parameters dictionary</param>
    /// <param name="inlet">Inlet air state</param>
    /// <param name="height_m">Installation height</param>
    /// <returns>Outlet air state after device physics applied</returns>
    public static AirState ApplyDevice(
        Domain.ApparatTyp apparatTyp,
        IReadOnlyDictionary<string, string> @params,
        AirState inlet,
        double height_m)
    {
        // Helper to get parameter value
        string? P(string key) => @params.TryGetValue(key, out var v) ? v : null;

        switch (apparatTyp)
        {
            case Domain.ApparatTyp.Ventilator:
                {
                    var dp = Parsing.Parse.NonNegativeOrDefault(P("dp_Pa"), 0.0);
                    var eta = Parsing.Parse.PercentOrDefault(P("eta"), DefaultFanEta_Percent);
                    return ApplyFan(inlet, dp, eta, height_m);
                }

            case Domain.ApparatTyp.Lufterhitzer:
                {
                    var tOut = Parsing.Parse.DoubleOrDefault(P("t_out"), inlet.T_C);

                    // Guard: Heater cannot cool
                    if (tOut <= inlet.T_C)
                        return inlet;

                    return ApplyHeater_ToTOut(inlet, tOut, height_m);
                }

            case Domain.ApparatTyp.Luftkuehler:
                {
                    var tAdp = Parsing.Parse.DoubleOrDefault(P("t_surface"), 10.0);
                    var epsPct = Parsing.Parse.NonNegativeOrDefault(P("eps"), 50.0);

                    // Guard: Surface must be colder than inlet
                    if (tAdp >= inlet.T_C)
                        return inlet;

                    return ApplyCooler(inlet, tAdp, epsPct, height_m);
                }

            case Domain.ApparatTyp.Befeuchter:
                {
                    // Modus aus der Bauart ableiten (Dampfbefeuchter → isotherm/Dampf,
                    // alle Luftwäscher/Matten → adiabat). Legacy-Projekte: hum_mode-Fallback.
                    if (IsDampfBefeuchtung(P("bauart"), P("hum_mode")))
                    {
                        var dx = Parsing.Parse.NonNegativeOrDefault(P("dx_gPerKg"), 0.0);
                        var hvap = Parsing.Parse.NonNegativeOrDefault(P("hvap_kJkg"), DefaultSteamEnthalpy_kJPerKg);
                        return ApplyHumidifier_Steam(inlet, dx, hvap, height_m);
                    }
                    else // adiabate Befeuchtung (h = const)
                    {
                        var rhTarget = Parsing.Parse.PercentOrDefault(P("rh_target_pct"), 90.0);
                        return ApplyHumidifier_Adiabatic_ToRh(inlet, rhTarget, height_m);
                    }
                }

            // Pass-through devices (no thermodynamic transformation)
            case Domain.ApparatTyp.Filter:
            case Domain.ApparatTyp.Geraet:
            case Domain.ApparatTyp.Schalldaempfer:
            case Domain.ApparatTyp.Tropfenabscheider:
            case Domain.ApparatTyp.Leerteil:
            case Domain.ApparatTyp.Mischbox:
            case Domain.ApparatTyp.UmluftAbgriff:
            case Domain.ApparatTyp.Wetterschutzgitter:
            default:
                return inlet;
        }
    }

}
