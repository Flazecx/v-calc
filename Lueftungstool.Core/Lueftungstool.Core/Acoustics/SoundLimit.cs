namespace Lueftungstool.Core.Acoustics;

/// <summary>Ergebnis des Vergleichs eines Pegels mit dem Grenzwert des Anwenders.</summary>
public enum SoundLimitStatus
{
    /// <summary>Kein Grenzwert eingetragen oder kein Pegel vorhanden – es wird nicht bewertet.</summary>
    None,

    /// <summary>Der Pegel liegt mindestens um die Reserve unter dem Grenzwert.</summary>
    Ok,

    /// <summary>Der Grenzwert ist eingehalten, die Reserve aber nicht.</summary>
    Tight,

    /// <summary>Der Pegel liegt über dem Grenzwert.</summary>
    Exceeded,
}

/// <summary>
/// Vergleich eines A-bewerteten Pegels mit dem Grenzwert, den der Anwender einträgt.
/// Das Programm bringt keinen Grenzwert mit; ohne Eintrag wird nicht bewertet.
/// </summary>
public static class SoundLimit
{
    /// <summary>
    /// Reserve [dB], ab der ein Pegel als sicher eingehalten gilt. Frei gewählter Wert des
    /// Programms: 3 dB entsprechen einer Verdoppelung der Schallleistung, also etwa der
    /// Unsicherheit, mit der Schallleistungen von Bauteilen bekannt sind.
    /// </summary>
    public const double ReserveDb = 3.0;

    /// <summary>Bewertet <paramref name="level_dBA"/> gegen <paramref name="limit_dBA"/> (≤ 0 = kein Grenzwert).</summary>
    public static SoundLimitStatus Evaluate(double level_dBA, double limit_dBA)
    {
        if (limit_dBA <= 0 || double.IsNegativeInfinity(level_dBA)) return SoundLimitStatus.None;

        var diff = level_dBA - limit_dBA;
        if (diff <= -ReserveDb) return SoundLimitStatus.Ok;
        if (diff <= 0) return SoundLimitStatus.Tight;
        return SoundLimitStatus.Exceeded;
    }
}
