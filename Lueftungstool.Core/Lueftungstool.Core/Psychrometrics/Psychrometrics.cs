namespace Lueftungstool.Core.Psychrometrics;

/// <summary>
/// Sammlung von psychrometrischen Hilfsfunktionen.
///
/// Diese Klasse stellt Funktionen zur Verfügung, die wiederverwendbare thermodynamische
/// Berechnungen für Luftzustände durchführen: Sättigungsdruck, Taupunkt, absolute
/// Feuchte, Enthalpie und Erzeugung von AirState-Records aus verschiedenen Eingaben.
///
/// Alle Temperaturen in °C, Drücke in hPa (außer intern als Pa) und Feuchte in g/kg oder %
/// wie in den Methodennamen angegeben.
/// </summary>
public static class Psychrometrics
{
    /// <summary>
    /// Verhältnis der Molmassen von Wasserdampf und trockener Luft (18.015 / 28.965). Die eine Zahl,
    /// mit der im ganzen Programm zwischen Dampfteildruck und Feuchtegehalt umgerechnet wird:
    /// x = 0.62198 · p_D / (p − p_D).
    /// </summary>
    public const double MolRatioWaterAir = 0.62198;

    /// <summary>
    /// Sättigungsdampfdruck (hPa) bei gegebener Temperatur (°C).
    /// </summary>
    /// <param name="tC">Temperatur in °C.</param>
    /// <returns>Sättigungsdruck in hPa.</returns>
    // Sättigungsdruck in hPa (wie dein Prototype)
    public static double SaturationPressure_hPa(double tC)
    {
        // Gleiche Grundlage wie StateFrom_Tx: Magnus-Formel (Pws_Pa) -> zurück in hPa
        return Pws_Pa(tC) / 100.0;
    }

    /// <summary>
    /// Dampfteildruck p_w (hPa) aus relativer Feuchte und Temperatur.
    /// </summary>
    /// <param name="rhPercent">relative Feuchte in Prozent (0..100).</param>
    /// <param name="tC">Temperatur in °C.</param>
    /// <returns>Partialdruck des Wasserdampfes in hPa.</returns>
    public static double VapourPartialPressure_hPa(double rhPercent, double tC)
        => SaturationPressure_hPa(tC) * (rhPercent / 100.0);

    /// <summary>
    /// Näherung für den Umgebungsdruck in hPa aus der Höhe in Metern.
    /// </summary>
    /// <param name="height_m">Höhe über NN in Metern.</param>
    /// <returns>Atmosphärendruck in hPa.</returns>
    // Umgebungsdruck pG in hPa aus Höhe
    public static double AmbientPressure_hPa(double height_m)
    {
        var h = HeightInRange_m(height_m);
        return 101325.0 * Math.Pow((287.0 - 0.0065 * h) / 287.0, 5.256) / 100.0;
    }

    /// <summary>Tiefste Höhe, für die der Luftdruck gerechnet wird [m].</summary>
    public const double MinHeight_m = -500.0;

    /// <summary>Grösste Höhe, für die der Luftdruck gerechnet wird [m].</summary>
    public const double MaxHeight_m = 9000.0;

    /// <summary>
    /// Höhe im Bereich, in dem die Druckformel gilt. Ausserhalb davon wird mit der Bereichsgrenze
    /// gerechnet (ein Tippfehler wie 50000 m ergäbe sonst keinen Zahlenwert mehr); eine
    /// Eingabe, die keine Zahl ist, zählt als Meereshöhe.
    /// </summary>
    public static double HeightInRange_m(double height_m)
        => double.IsNaN(height_m) ? 0.0 : Math.Clamp(height_m, MinHeight_m, MaxHeight_m);

    /// <summary>
    /// Absolute Feuchte x in g/kg trockene Luft aus Temperatur und relativer Feuchte.
    /// </summary>
    /// <param name="tC">Temperatur in °C.</param>
    /// <param name="rhPercent">relative Feuchte in Prozent.</param>
    /// <param name="height_m">Höhe in Metern (für Druckkorrektur).</param>
    /// <returns>Absolute Feuchte in g/kg.</returns>
    // Absolute Feuchte x in g/kg trockene Luft
    public static double AbsoluteHumidity_gPerKg(double tC, double rhPercent, double height_m)
    {
        var pG = AmbientPressure_hPa(height_m);
        var pD = VapourPartialPressure_hPa(rhPercent, tC);

        // Guard: pD < pG
        pD = Math.Min(pD, 0.999 * pG);

        return 1000.0 * MolRatioWaterAir * (pD / (pG - pD));
    }

    /// <summary>
    /// Berechnet den Taupunkt (°C) aus Temperatur und relativer Feuchte.
    ///
    /// Implementiert eine Magnus-ähnliche Näherung, ausreichend genau für typische HVAC-Anwendungen.
    /// </summary>
    /// <param name="tC">Temperatur in °C.</param>
    /// <param name="rhPercent">relative Feuchte in Prozent (0..100).</param>
    /// <returns>Taupunkt in °C.</returns>
    // Taupunkt in °C (Magnus-ähnlich)
    public static double DewPoint_C(double tC, double rhPercent)
    {
        var rh = Math.Max(1e-6, Math.Min(100.0, rhPercent));
        var gamma = ((7.5 * tC) / (237.3 + tC)) + Math.Log10(rh / 100.0);
        return (237.3 * gamma) / (7.5 - gamma);
    }

    /// <summary>
    /// Enthalpie (kJ/kg trockene Luft) aus Temperatur (°C) und absoluter Feuchte (g/kg).
    /// </summary>
    /// <param name="tC">Temperatur in °C.</param>
    /// <param name="x_gPerKg">Absolute Feuchte in g/kg.</param>
    /// <returns>Enthalpie in kJ/kg trocken Luft.</returns>
    // Enthalpie h in kJ/kg trockene Luft
    public static double Enthalpy_kJPerKg(double tC, double x_gPerKg)
    {
        var x = x_gPerKg / 1000.0;
        return 1.006 * tC + x * (2501.0 + 1.86 * tC);
    }

    /// <summary>
    /// Konstruiert einen AirState aus Temperatur (°C), relativer Feuchte (%) und Höhe (m).
    /// </summary>
    public static AirState StateFrom_TRh(double tC, double rhPercent, double height_m)
    {
        var p = AmbientPressure_hPa(height_m);
        var rh = Math.Max(0.0, Math.Min(100.0, rhPercent));

        var x = AbsoluteHumidity_gPerKg(tC, rh, height_m);
        var h = Enthalpy_kJPerKg(tC, x);

        return new AirState(tC, rh, x, h, p);
    }

    /// <summary>
    /// Alias für StateFrom_TRh (historisch unterschiedliche Namen im Projekt).
    /// </summary>
    public static AirState StateFromTRh(double tC, double rhPercent, double height_m)
    => StateFrom_TRh(tC, rhPercent, height_m);

    /// <summary>
    /// Sättigungsfeuchte x_s in g/kg trockene Luft bei Temperatur und Anlagenhöhe.
    /// </summary>
    public static double SaturationHumidity_gPerKg(double tC, double height_m)
        => AbsoluteHumidity_gPerKg(tC, 100.0, height_m);

    /// <summary>
    /// Normalisiert einen AirState: x >= 0, Rh neu aus T/x berechnet (der mitgegebene
    /// Rh-Wert wird nicht verwendet). Liegt x über der Sättigungsfeuchte, wird der Zustand
    /// auf Sättigung gesetzt (x = x_s, Rh = 100 %); die überschüssige Feuchte fällt aus.
    /// </summary>
    public static AirState ClampState(AirState s, double height_m)
    {
        var t = s.T_C;

        var x = double.IsFinite(s.X_gPerKg) ? s.X_gPerKg : 0.0;
        x = Math.Max(0.0, x);

        // Übersättigung an x erkennen: RhFrom_Tx begrenzt selbst auf 100 % und taugt
        // deshalb nicht als Kriterium.
        var xSat = SaturationHumidity_gPerKg(t, height_m);
        double rh;
        if (x > xSat)
        {
            x = xSat;
            rh = 100.0;
        }
        else
        {
            rh = DeviceEngine.RhFrom_Tx(t, x, height_m);
        }

        var h = Psychrometrics.Enthalpy_kJPerKg(t, x);
        var p = Psychrometrics.AmbientPressure_hPa(height_m);

        return new AirState(t, rh, x, h, p);
    }

    /// <summary>
    /// Baut einen AirState aus Temperatur (°C) und absoluter Feuchte (g/kg).
    /// Diese Variante ist nützlich, wenn der Benutzer am Mollier-Diagramm arbeitet.
    /// </summary>
    /// <param name="tC">Temperatur in °C.</param>
    /// <param name="x_gPerKg">Absolute Feuchte in g/kg.</param>
    /// <param name="hoehe_m">Anlagenhöhe in Metern.</param>
    /// <returns>AirState mit berechneter Rh und Enthalpie.</returns>
    public static AirState StateFrom_Tx(double tC, double x_gPerKg, double hoehe_m)
    {
        var pPa = Pressure_Pa_FromHeight(hoehe_m);

        // x [g/kg] -> W [kg/kg]
        var W = Math.Max(0.0, x_gPerKg / 1000.0);

        // rF aus W,T,p
        var phi = Phi_From_W_T(W, tC, pPa);   // 0..1
        var rh = 100.0 * phi;

        // Sättigungs-Guard: rF darf nicht >100%
        if (rh > 100.0)
        {
            rh = 100.0;
            W = W_Sat(tC, pPa);
            x_gPerKg = 1000.0 * W;
        }
        rh = Math.Clamp(rh, 0.0, 100.0);

        // Enthalpie (kJ/kg_trockene Luft)
        var h = 1.006 * tC + W * (2501.0 + 1.86 * tC);

        // Wichtig: hier NAMED arguments (passt zu record/ctor-Parametern)
        var p_hPa = pPa / 100.0; // Pa -> hPa

        return new AirState(
            T_C: tC,
            Rh_Percent: rh,
            X_gPerKg: x_gPerKg,
            H_kJPerKg: h,
            P_hPa: p_hPa
        );
    }

    // ----------------- Private Hilfsfunktionen -----------------

    /// <summary>
    /// Sättigungsdampfdruck Pws in Pa (interne Verwendung).
    /// </summary>
    private static double Pws_Pa(double Tc)
        => 611.2 * Math.Exp(17.62 * Tc / (243.12 + Tc));

    /// <summary>
    /// Rechnet Phi (relative Feuchte als 0..1) aus W (kg/kg trocken), T und p (Pa).
    /// Diese Hilfsfunktion ist numerisch stabilisiert.
    /// </summary>
    private static double Phi_From_W_T(double W, double Tc, double pPa)
    {
        W = Math.Max(0.0, W);
        var e = (W * pPa) / (MolRatioWaterAir + W);
        var phi = e / Pws_Pa(Tc);
        return Math.Clamp(phi, 0.0, 1.2); // bewusst leicht >1 zulassen -> Guard oben
    }

    /// <summary>
    /// Sättigungs-W (kg/kg trockene Luft) bei Temperatur Tc und Druck pPa.
    /// </summary>
    private static double W_Sat(double Tc, double pPa)
    {
        var e = Math.Min(Pws_Pa(Tc), 0.999 * pPa);
        return MolRatioWaterAir * e / (pPa - e);
    }

    /// <summary>
    /// Umrechnung von Höhe in Pa (Standardatmosphäre, vereinfachte Formel).
    /// </summary>
    private static double Pressure_Pa_FromHeight(double h_m)
    {
        // derselbe Luftdruck wie überall im Rechenkern (auch unter Meereshöhe)
        return AmbientPressure_hPa(h_m) * 100.0;
    }
}