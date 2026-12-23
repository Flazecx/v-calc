namespace Lueftungstool.Core.Acoustics;

/// <summary>
/// Raumakustik: Umrechnung Schall<b>leistung</b> (Lw) am Kanalende in den
/// Schall<b>druck</b> (Lp) im Raum — der Pegel, den der Nutzer hört und gegen den
/// Grenzwerte gelten.
///
/// Enthält ausschliesslich gemeinfreie physikalische Formeln
/// (Sabine-Diffusfeld, Direktfeld mit Richtwirkung, Endreflexion aus dem
/// Strahlungswiderstand einer Öffnung). Es werden KEINE genormten
/// Grenzwert-Tabellen oder lizenzierten Herstellerdaten eingebettet.
/// </summary>
public static class RoomAcoustics
{
    /// <summary>Schallgeschwindigkeit in Luft bei ~20 °C [m/s].</summary>
    public const double SpeedOfSound_mps = 343.0;

    /// <summary>
    /// Endreflexionsdämpfung (Mündungsreflexion) je Oktavband [dB, positiv = Dämpfung].
    /// Erstordnungs-Modell aus dem Strahlungswiderstand einer Öffnung: der
    /// abgestrahlte Leistungsanteil steigt bei tiefen Frequenzen ∝ (k·a)², woraus für die
    /// frei im Raum endende Öffnung
    ///   ΔL_end(f) = 10·log10( 1 + ( c / (π·f·D) )² )
    /// folgt. Tiefe Bänder werden stark gedämpft, hohe kaum.
    ///
    /// Die Öffnung strahlt in den Raumwinkel 4π/Q: frei im Raum (Q = 1) in den vollen Raum,
    /// bündig in Wand oder Decke (Q = 2) in den Halbraum, an einer Kante (Q = 4) in den
    /// Viertelraum, in einer Ecke (Q = 8) in den Achtelraum. Je kleiner der Raumwinkel, desto
    /// besser ist die Öffnung an den Raum angekoppelt und desto weniger wird reflektiert:
    ///   ΔL_end(f) = 10·log10( 1 + ( c / (π·f·D) )² / Q )
    /// Es ist derselbe Richtwirkungsfaktor, mit dem das Direktfeld gerechnet wird.
    /// </summary>
    /// <param name="ductDiameter_m">Hydraulischer Auslass-/Kanaldurchmesser [m].</param>
    /// <param name="directivityQ">Richtwirkungsfaktor der Öffnung (1 frei, 2 Wand/Decke, 4 Kante, 8 Ecke).</param>
    public static double[] EndReflectionLoss(double ductDiameter_m, double directivityQ = 1.0)
    {
        var d = ductDiameter_m <= 0 ? 0.2 : ductDiameter_m;
        var q = directivityQ > 0 ? directivityQ : 1.0;
        var result = new double[SoundMath.OctaveHz.Length];
        for (int i = 0; i < result.Length; i++)
        {
            double f = SoundMath.OctaveHz[i];
            double ratio = SpeedOfSound_mps / (Math.PI * f * d);
            result[i] = 10.0 * Math.Log10(1.0 + ratio * ratio / q);
        }
        return result;
    }

    /// <summary>
    /// Äquivalente Absorptionsfläche A [m²] aus Raumvolumen und mittlerem
    /// Absorptionsgrad. Die Raumoberfläche wird näherungsweise würfelförmig
    /// geschätzt: S ≈ 6·V^(2/3). <paramref name="meanAlpha"/> ist ein Richtwert
    /// (normal möblierter Raum ≈ 0.15) und frei editierbar.
    /// </summary>
    public static double AbsorptionFromVolume(double roomVolume_m3, double meanAlpha)
    {
        if (roomVolume_m3 <= 0) return 1.0;
        var alpha = meanAlpha <= 0 ? 0.05 : Math.Min(meanAlpha, 0.99);
        var surface = 6.0 * Math.Pow(roomVolume_m3, 2.0 / 3.0);
        return Math.Max(0.1, alpha * surface);
    }

    /// <summary>
    /// Schalldruckpegel Lp im Raum aus der Schallleistung Lw am Kanalende, je Oktavband.
    /// Ablauf:
    ///  1. Endreflexion (Auslassdurchmesser, Richtwirkung) wird abgezogen.
    ///  2. Die Leistung wird auf <paramref name="outletCount"/> gleiche Auslässe
    ///     aufgeteilt (−10·log10 n je Auslass).
    ///  3. Direktfeld vom nächstgelegenen Auslass (Q/(4π·r²)) plus Diffusfeld von
    ///     allen n Auslässen (n·4/A):
    ///       Lp = Lw_each + 10·log10( Q/(4π·r²) + n·4/A )
    /// Das Diffusfeld ist dadurch unabhängig von der Aufteilung; das Direktfeld
    /// stammt aus einem Auslass (leicht konservativer Referenzansatz).
    /// </summary>
    /// <param name="lwOctave">Schallleistung am Kanalende je Oktavband [dB]; −∞ = kein Pegel.</param>
    /// <param name="outletCount">Anzahl gleicher Auslässe im Raum (≥ 1).</param>
    /// <param name="outletDiameter_m">Hydraulischer Auslassdurchmesser [m].</param>
    /// <param name="distance_m">Abstand Auslass → Hörer [m].</param>
    /// <param name="directivityQ">Richtwirkungsfaktor (1 frei, 2 Wand/Decke, 4 Kante, 8 Ecke).</param>
    /// <param name="absorptionArea_m2">Äquivalente Absorptionsfläche A [m²].</param>
    public static double[] SoundPressureFromPower(
        double[] lwOctave,
        int outletCount,
        double outletDiameter_m,
        double distance_m,
        double directivityQ,
        double absorptionArea_m2)
    {
        int n = Math.Max(1, outletCount);
        double r = distance_m <= 0 ? 1.0 : distance_m;
        double q = directivityQ <= 0 ? 2.0 : directivityQ;
        double a = absorptionArea_m2 <= 0 ? 1.0 : absorptionArea_m2;

        var endRefl = EndReflectionLoss(outletDiameter_m, q);
        double roomTerm = 10.0 * Math.Log10(q / (4.0 * Math.PI * r * r) + n * 4.0 / a);
        double splitDb = 10.0 * Math.Log10(n);

        var lp = new double[lwOctave.Length];
        for (int i = 0; i < lwOctave.Length; i++)
        {
            if (double.IsNegativeInfinity(lwOctave[i]))
            {
                lp[i] = double.NegativeInfinity;
                continue;
            }
            double lwEach = lwOctave[i] - endRefl[i] - splitDb;
            lp[i] = lwEach + roomTerm;
        }
        return lp;
    }

    /// <summary>
    /// Schalldruckpegel Lp im Raum aus dem Geräusch, das am Auslass selbst entsteht
    /// (Strömungsgeräusch des Auslasses), je Oktavband.
    /// <para>
    /// Anders als der Schall, der durch den Kanal ankommt, strahlt dieses Geräusch direkt in den
    /// Raum: Es wird nicht an der Mündung reflektiert, und es wird nicht auf die Auslässe
    /// aufgeteilt – jeder der <paramref name="outletCount"/> Auslässe erzeugt es für sich.
    /// Direktfeld vom nächstgelegenen Auslass, Diffusfeld von allen:
    ///   Lp = Lw_each + 10·log10( Q/(4π·r²) + n·4/A )
    /// </para>
    /// </summary>
    /// <param name="lwEachOctave">Schallleistung eines Auslasses je Oktavband [dB]; −∞ = kein Pegel.</param>
    /// <param name="outletCount">Anzahl gleicher Auslässe im Raum (≥ 1).</param>
    /// <param name="distance_m">Abstand Auslass → Hörer [m].</param>
    /// <param name="directivityQ">Richtwirkungsfaktor (1 frei, 2 Wand/Decke, 4 Kante, 8 Ecke).</param>
    /// <param name="absorptionArea_m2">Äquivalente Absorptionsfläche A [m²].</param>
    public static double[] SoundPressureFromOutletNoise(
        double[] lwEachOctave,
        int outletCount,
        double distance_m,
        double directivityQ,
        double absorptionArea_m2)
    {
        int n = Math.Max(1, outletCount);
        double r = distance_m <= 0 ? 1.0 : distance_m;
        double q = directivityQ <= 0 ? 2.0 : directivityQ;
        double a = absorptionArea_m2 <= 0 ? 1.0 : absorptionArea_m2;

        double roomTerm = 10.0 * Math.Log10(q / (4.0 * Math.PI * r * r) + n * 4.0 / a);

        var lp = new double[lwEachOctave.Length];
        for (int i = 0; i < lwEachOctave.Length; i++)
            lp[i] = double.IsNegativeInfinity(lwEachOctave[i]) ? double.NegativeInfinity : lwEachOctave[i] + roomTerm;
        return lp;
    }

    /// <summary>
    /// Schalldruck im Referenzraum in einem Zug: Absorptionsfläche aus Volumen und mittlerem
    /// Absorptionsgrad, Schalldruck je Oktavband und A-bewerteter Summenpegel.
    /// Schall-Tab und Bericht rechnen beide hierüber.
    /// <para>
    /// Mit <paramref name="outletLwEachOctave"/> ist der Auslass gekennzeichnet: Dann ist
    /// <paramref name="lwOctave"/> nur der Schall, der durch den Kanal ankommt
    /// (<see cref="SoundPressureFromPower"/>), und das Geräusch des Auslasses kommt als eigener
    /// Anteil dazu (<see cref="SoundPressureFromOutletNoise"/>). Beide werden energetisch addiert.
    /// </para>
    /// </summary>
    public static ReferenceRoomResult ReferenceRoom(
        double[] lwOctave,
        double roomVolume_m3,
        double meanAlpha,
        int outletCount,
        double outletDiameter_m,
        double distance_m,
        double directivityQ,
        double[]? outletLwEachOctave = null)
    {
        var a = AbsorptionFromVolume(roomVolume_m3, meanAlpha);
        var lp = SoundPressureFromPower(lwOctave, outletCount, outletDiameter_m, distance_m, directivityQ, a);
        if (outletLwEachOctave is null)
            return new ReferenceRoomResult(a, lp, SoundMath.AWeightedTotal(lp));

        var auslass = SoundPressureFromOutletNoise(outletLwEachOctave, outletCount, distance_m, directivityQ, a);
        var summe = SoundMath.AddSpectrum(lp, auslass);
        return new ReferenceRoomResult(a, summe, SoundMath.AWeightedTotal(summe))
        {
            LpKanal_A_dBA = SoundMath.AWeightedTotal(lp),
            LpAuslass_A_dBA = SoundMath.AWeightedTotal(auslass),
        };
    }
}

/// <summary>Schalldruck im Referenzraum.</summary>
/// <param name="AbsorptionArea_m2">äquivalente Absorptionsfläche A [m²].</param>
/// <param name="LpOctave">Schalldruckpegel je Oktavband [dB]; −∞ = kein Pegel.</param>
/// <param name="Lp_A_dBA">A-bewerteter Summenpegel [dB(A)]; −∞ = kein Pegel.</param>
public sealed record ReferenceRoomResult(double AbsorptionArea_m2, double[] LpOctave, double Lp_A_dBA)
{
    /// <summary>Anteil des Schalls aus dem Kanal [dB(A)], wenn der Auslass gekennzeichnet ist; sonst NaN.</summary>
    public double LpKanal_A_dBA { get; init; } = double.NaN;

    /// <summary>Anteil des Auslassgeräuschs [dB(A)], wenn der Auslass gekennzeichnet ist; sonst NaN.</summary>
    public double LpAuslass_A_dBA { get; init; } = double.NaN;
}
