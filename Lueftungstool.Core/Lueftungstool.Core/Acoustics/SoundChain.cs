namespace Lueftungstool.Core.Acoustics;

/// <summary>
/// Ein Bauteil der Schallkette als reine Zahlen je Oktavband. Eine Beitragsart, die das
/// Bauteil nicht hat, ist null.
/// </summary>
/// <param name="InsertionLoss">Einfügungsdämpfung je Band [dB] oder null.</param>
/// <param name="SourceLw">Schallleistung der Quelle je Band [dB], für ein Stück, oder null.</param>
/// <param name="EigenLw">Schallleistung des Eigengeräuschs je Band [dB], für ein Stück, oder null.</param>
/// <param name="Count">Anzahl gleicher Bauteile (≥ 1) – wirkt auf Quelle und Eigengeräusch.</param>
public sealed record SoundComponent(double[]? InsertionLoss, double[]? SourceLw, double[]? EigenLw, int Count = 1);

/// <summary>
/// Was ein Bauteil mit dem Spektrum macht, mit allen Zwischenständen. −∞ in einem Band
/// bedeutet «kein Pegel».
/// </summary>
/// <param name="SpecIn">Spektrum vor dem Bauteil.</param>
/// <param name="SpecAfterIl">Spektrum nach der Einfügungsdämpfung.</param>
/// <param name="SpecAfterSource">Spektrum nach der Quelle.</param>
/// <param name="SpecOut">Spektrum nach dem Bauteil (nach dem Eigengeräusch).</param>
/// <param name="IlApplied">angewendete Dämpfung je Band; 0, wenn das Bauteil nicht dämpft.</param>
/// <param name="SrcApplied">addierte Quelle je Band, mit Stückzahl; −∞, wenn keine Quelle.</param>
/// <param name="EigApplied">addiertes Eigengeräusch je Band, mit Stückzahl; −∞, wenn keines.</param>
public sealed record SoundChainStep(
    double[] SpecIn,
    double[] SpecAfterIl,
    double[] SpecAfterSource,
    double[] SpecOut,
    double[] IlApplied,
    double[] SrcApplied,
    double[] EigApplied)
{
    /// <summary>A-bewerteter Summenpegel vor dem Bauteil [dB(A)].</summary>
    public double LA_In_dBA { get; } = SoundMath.AWeightedTotal(SpecIn);

    /// <summary>A-bewerteter Summenpegel nach der Einfügungsdämpfung [dB(A)].</summary>
    public double LA_AfterIl_dBA { get; } = SoundMath.AWeightedTotal(SpecAfterIl);

    /// <summary>A-bewerteter Summenpegel nach der Quelle [dB(A)].</summary>
    public double LA_AfterSource_dBA { get; } = SoundMath.AWeightedTotal(SpecAfterSource);

    /// <summary>A-bewerteter Summenpegel nach dem Bauteil [dB(A)].</summary>
    public double LA_Out_dBA { get; } = SoundMath.AWeightedTotal(SpecOut);
}

/// <summary>Ergebnis einer ganzen Schallkette.</summary>
/// <param name="Steps">ein Schritt je Bauteil, in der Reihenfolge der Kette.</param>
/// <param name="EndSpec">Spektrum am Ende der Kette.</param>
public sealed record SoundChainResult(IReadOnlyList<SoundChainStep> Steps, double[] EndSpec)
{
    /// <summary>A-bewerteter Summenpegel am Ende der Kette [dB(A)]; −∞ ohne Pegel.</summary>
    public double EndLA_dBA { get; } = SoundMath.AWeightedTotal(EndSpec);
}

/// <summary>
/// Die Schallkette: Bauteil für Bauteil wird das laufende Oktav-Schallleistungsspektrum
/// verändert. Die Reihenfolge im Bauteil bestimmt die Physik:
///  1. Einfügungsdämpfung (IL) — dämpft das ankommende Spektrum
///  2. Quelle (Lw, ×n) — energetisch addiert
///  3. Eigengeräusch (Lw,Eig, ×n) — energetisch addiert, <b>nach</b> der Dämpfung
///
/// Weil das Eigengeräusch erst nach der Dämpfung dazukommt, begrenzt es die Wirkung
/// eines Schalldämpfers: unter den eigenen Strömungsgeräuschpegel kommt man nicht.
///
/// Schall-Tab, Strang-Übersicht und Bericht rechnen alle über <see cref="Run"/>.
/// </summary>
public static class SoundChain
{
    /// <summary>Spektrum ohne Pegel (−∞ in jedem Band).</summary>
    public static double[] Silence()
    {
        var s = new double[SoundMath.OctaveHz.Length];
        Array.Fill(s, double.NegativeInfinity);
        return s;
    }

    /// <summary>
    /// Rechnet eine Kette von Anfang bis Ende. Am Anfang gibt es keinen Pegel; jedes Bauteil
    /// übernimmt das Spektrum des vorangehenden.
    /// </summary>
    public static SoundChainResult Run(IEnumerable<SoundComponent> components)
    {
        var spec = Silence();
        var steps = new List<SoundChainStep>();

        foreach (var c in components)
        {
            var step = ApplyComponent(spec, c);
            steps.Add(step);
            spec = step.SpecOut;
        }

        return new SoundChainResult(steps, (double[])spec.Clone());
    }

    /// <summary>Wendet ein Bauteil auf das ankommende Spektrum an und gibt alle Zwischenstände zurück.</summary>
    public static SoundChainStep ApplyComponent(double[] specIn, SoundComponent c)
    {
        var input = (double[])specIn.Clone();

        var il = c.InsertionLoss != null ? (double[])c.InsertionLoss.Clone() : new double[input.Length];
        var afterIl = c.InsertionLoss != null ? SoundMath.ApplyInsertionLoss(input, il) : (double[])input.Clone();

        var src = c.SourceLw != null ? WithCount(c.SourceLw, c.Count) : Silence();
        var afterSrc = c.SourceLw != null ? SoundMath.AddSpectrum(afterIl, src) : (double[])afterIl.Clone();

        var eig = c.EigenLw != null ? WithCount(c.EigenLw, c.Count) : Silence();
        var specOut = c.EigenLw != null ? SoundMath.AddSpectrum(afterSrc, eig) : (double[])afterSrc.Clone();

        return new SoundChainStep(input, afterIl, afterSrc, specOut, il, src, eig);
    }

    /// <summary>
    /// Gibt das Ausgangsspektrum des Apparats zurück. Jede Beitragsart ist optional
    /// (null = nicht aktiv). −∞ in einem Band bedeutet „kein Pegel".
    /// </summary>
    /// <param name="specIn">Eingangsspektrum je Oktavband [dB].</param>
    /// <param name="insertionLoss">Einfügungsdämpfung je Band [dB] oder null.</param>
    /// <param name="sourceLw">Quell-Schallleistung je Band [dB] oder null.</param>
    /// <param name="eigenLw">Eigengeräusch-Schallleistung je Band [dB] oder null.</param>
    /// <param name="count">Anzahl identischer Apparate (≥ 1) — wirkt auf Quelle und Eigengeräusch.</param>
    public static double[] ApplyDevice(
        double[] specIn,
        double[]? insertionLoss,
        double[]? sourceLw,
        double[]? eigenLw,
        int count)
        => ApplyComponent(specIn, new SoundComponent(insertionLoss, sourceLw, eigenLw, count)).SpecOut;

    /// <summary>Wendet die Stückzahl (n identische Apparate) auf ein Lw-Spektrum an.</summary>
    public static double[] WithCount(double[] lw, int count)
    {
        var outArr = new double[lw.Length];
        for (int i = 0; i < lw.Length; i++)
            outArr[i] = SoundMath.ApplyCount(lw[i], count);
        return outArr;
    }
}
