using Lueftungstool.Wpf.Models;
using System.Windows.Media;

namespace Lueftungstool.Wpf.Config;

/// <summary>
/// Farbzuordnung der Signalarten AI/AO/DI/DO — eine kategoriale Palette
/// (Identität, nicht Grösse), deshalb feste Zuordnung und niemals durchrotiert.
/// </summary>
/// <remarks>
/// <para>
/// Gegen Papier-Weiss und gegen den Dunkelmodus-Grund geprüft: Helligkeitsband,
/// Chroma-Untergrenze, Farbfehlsichtigkeits-Trennung (schlechtestes Nachbarpaar
/// ΔE 11.5 deutan), Normalsicht-Trennung ΔE 17.1 und Kontrast ≥ 3:1 — alle bestanden.
/// Wer hier Farben ändert, prüft erneut, statt zu schätzen.
/// </para>
/// <para>
/// Farbe ist nie der einzige Träger: die Filterschalter tragen zusätzlich die
/// Beschriftung AI/AO/DI/DO, die Richtung steckt in der Pfeilspitze und
/// Störmeldungen sind gestrichelt.
/// </para>
/// </remarks>
public static class SignalPalette
{
    /// <summary>Analoger Eingang — Messwert vom Feld.</summary>
    public static readonly SolidColorBrush Ai = Frozen("#2F6FB5");

    /// <summary>Analoger Ausgang — stetiges Stellsignal.</summary>
    public static readonly SolidColorBrush Ao = Frozen("#1E9E8A");

    /// <summary>Digitaler Eingang — Rückmeldung, Wächter.</summary>
    public static readonly SolidColorBrush Di = Frozen("#B5762F");

    /// <summary>Digitaler Ausgang — Freigabe, Schaltbefehl.</summary>
    public static readonly SolidColorBrush Do = Frozen("#9B4DA0");

    /// <summary>Gebündelte Leitung — neutral, weil sie mehrere Signalarten führt.</summary>
    public static readonly SolidColorBrush Buendel = Frozen("#6B7785");

    public static SolidColorBrush For(IoSignalArt art) => art switch
    {
        IoSignalArt.AI => Ai,
        IoSignalArt.AO => Ao,
        IoSignalArt.DI => Di,
        _ => Do,
    };

    private static SolidColorBrush Frozen(string hex)
    {
        var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        b.Freeze();
        return b;
    }
}
