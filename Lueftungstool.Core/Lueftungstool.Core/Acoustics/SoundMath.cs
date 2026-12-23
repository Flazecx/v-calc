namespace Lueftungstool.Core.Acoustics;

public static class SoundMath
{
    public static readonly int[] OctaveHz = { 63, 125, 250, 500, 1000, 2000, 4000, 8000 };

    // A-Korrekturen pro Oktavbandmittenfrequenz [dB]
    public static readonly double[] ACorrection =
    {
        -26.2, // 63
        -16.1, // 125
        -8.6,  // 250
        -3.2,  // 500
        0.0,   // 1000
        +1.2,  // 2000
        +1.0,  // 4000
        -1.1   // 8000
    };

    // Energetische Addition: Ltot = 10*log10(10^(L1/10)+10^(L2/10))
    // -INF repräsentiert "kein Pegel"
    public static double AddLevel(double a_dB, double b_dB)
    {
        if (double.IsNegativeInfinity(a_dB)) return b_dB;
        if (double.IsNegativeInfinity(b_dB)) return a_dB;

        var ea = Math.Pow(10.0, a_dB / 10.0);
        var eb = Math.Pow(10.0, b_dB / 10.0);
        var sum = ea + eb;
        return sum <= 0 ? double.NegativeInfinity : 10.0 * Math.Log10(sum);
    }

    public static double[] AddSpectrum(double[] cur, double[] add)
    {
        var outArr = new double[cur.Length];
        for (int i = 0; i < cur.Length; i++)
            outArr[i] = AddLevel(cur[i], add[i]);
        return outArr;
    }

    // Anzahl identischer Quellen: L + 10*log10(n)
    public static double ApplyCount(double L_dB, int n)
    {
        n = Math.Max(1, n);
        if (double.IsNegativeInfinity(L_dB)) return L_dB;
        if (n == 1) return L_dB;
        return L_dB + 10.0 * Math.Log10(n);
    }

    // Einfügungsdämpfung: Lout = Lin - IL
    public static double[] ApplyInsertionLoss(double[] spectrum, double[] il)
    {
        var outArr = new double[spectrum.Length];
        for (int i = 0; i < spectrum.Length; i++)
        {
            if (double.IsNegativeInfinity(spectrum[i]))
            {
                outArr[i] = double.NegativeInfinity;
            }
            else
            {
                var ili = il[i];
                if (double.IsNaN(ili) || double.IsInfinity(ili) || ili < 0) ili = 0; // Fail-safe: keine Verstärkung
                outArr[i] = spectrum[i] - ili;
            }

        }
        return outArr;
    }

    // A-bewerteter Summenpegel aus Oktavspektrum:
    // LA = 10*log10( sum_i 10^((Li + Ai)/10) )
    public static double AWeightedTotal(double[] spectrum)
    {
        double sum = 0.0;
        for (int i = 0; i < spectrum.Length; i++)
        {
            var L = spectrum[i];
            if (double.IsNegativeInfinity(L)) continue;
            var LAi = L + ACorrection[i];
            sum += Math.Pow(10.0, LAi / 10.0);
        }
        return sum <= 0 ? double.NegativeInfinity : 10.0 * Math.Log10(sum);
    }
}
