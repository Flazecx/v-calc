using CommunityToolkit.Mvvm.ComponentModel;

namespace Lueftungstool.Wpf.Models;

/// <summary>
/// Status of a single commissioning measurement point.
/// </summary>
public enum MesspunktStatus
{
    Offen,
    InOrdnung,
    Abweichung,
    Mangel
}

/// <summary>
/// Represents a single measurement point (Messpunkt) in the commissioning protocol.
/// Contains Soll (design), Ist (measured) and Einreguliert (balanced) values.
/// </summary>
public partial class InbetriebnahmeMesspunkt : ObservableObject
{
    [ObservableProperty]
    private int nr;

    [ObservableProperty]
    private string bezeichnung = string.Empty;

    [ObservableProperty]
    private string messpunktOrt = string.Empty;

    [ObservableProperty]
    private string einheit = "m³/h";

    [ObservableProperty]
    private string sollWert = string.Empty;

    [ObservableProperty]
    private string istWert = string.Empty;

    [ObservableProperty]
    private string einreguliertWert = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AbweichungText))]
    [NotifyPropertyChangedFor(nameof(StatusColor))]
    private MesspunktStatus status = MesspunktStatus.Offen;

    [ObservableProperty]
    private string bemerkung = string.Empty;

    /// <summary>Human-readable deviation indicator.</summary>
    public string AbweichungText => Status switch
    {
        MesspunktStatus.InOrdnung  => "✓ OK",
        MesspunktStatus.Abweichung => "⚠ Abweichung",
        MesspunktStatus.Mangel     => "✗ Mangel",
        _                          => "–"
    };

    /// <summary>Color for the status indicator (used via binding).</summary>
    public string StatusColor => Status switch
    {
        MesspunktStatus.InOrdnung  => "#27AE60",
        MesspunktStatus.Abweichung => "#E67E22",
        MesspunktStatus.Mangel     => "#E74C3C",
        _                          => "#888888"
    };

    /// <summary>
    /// Tries to parse Soll and Ist values and compute the absolute deviation.
    /// Returns null when parsing fails.
    /// </summary>
    public double? BerechneAbweichung()
    {
        if (TryParseDecimalValue(SollWert, out var soll) &&
            TryParseDecimalValue(IstWert, out var ist))
        {
            return ist - soll;
        }
        return null;
    }

    /// <summary>
    /// Abweichung Ist − Soll in Prozent des Sollwerts (Betrag), oder null, wenn die Werte nicht
    /// lesbar sind oder der Sollwert 0 ist. Ein negativer Sollwert (z. B. Unterdruck) kehrt das
    /// Vorzeichen der Abweichung nicht um.
    /// </summary>
    public double? BerechneAbweichungProzent() => Prozent(IstWert);

    /// <summary>Abweichung Einreguliert − Soll; null, wenn die Werte nicht lesbar sind.</summary>
    public double? BerechneAbweichungEinreguliert()
        => TryParseDecimalValue(SollWert, out var soll) && TryParseDecimalValue(EinreguliertWert, out var wert)
            ? wert - soll
            : null;

    /// <summary>
    /// Bei diesen Einheiten sagt ein Prozentwert nichts aus, weil ihr Nullpunkt willkürlich ist
    /// (Temperatur in °C, relative Feuchte, Pegel): 21 °C statt 20 °C sind 1 K, nicht «5 %».
    /// </summary>
    public bool EinheitOhneVerhaeltnis
    {
        get
        {
            var e = (Einheit ?? string.Empty).Trim();
            return e.Contains("°") || e.Contains('%') || e.Contains("dB", StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>
    /// Abweichung eines Messwerts (Ist oder Einreguliert) vom Sollwert als Text für das Protokoll:
    /// in Prozent, wo ein Verhältnis Sinn hat, sonst als Differenz in der Einheit. Leer, wenn
    /// die Werte nicht lesbar sind.
    /// </summary>
    public string AbweichungAlsText(string? messwert)
    {
        if (!TryParseDecimalValue(SollWert, out var soll) || !TryParseDecimalValue(messwert, out var wert))
            return string.Empty;

        var diff = wert - soll;
        if (EinheitOhneVerhaeltnis)
        {
            var e = (Einheit ?? string.Empty).Trim();
            var einheit = e.Contains("°") ? "K" : e.Contains('%') ? "%-Punkte" : e;
            return $"{diff:+0.#;-0.#;0} {einheit}";
        }

        return soll != 0 ? $"{diff / Math.Abs(soll) * 100.0:+0.#;-0.#;0} %" : $"{diff:+0.#;-0.#;0} {Einheit}".TrimEnd();
    }

    private double? Prozent(string? messwert)
        => TryParseDecimalValue(SollWert, out var soll) && soll != 0 && TryParseDecimalValue(messwert, out var wert)
            ? (wert - soll) / Math.Abs(soll) * 100.0
            : null;

    // Dieselbe Zahlenlesung wie überall im Programm (Dezimalkomma, Tausendertrennzeichen)
    private static bool TryParseDecimalValue(string? text, out double result)
    {
        var wert = Lueftungstool.Core.Parsing.Parse.DoubleOrNull(text);
        result = wert ?? 0.0;
        return wert.HasValue;
    }
}
