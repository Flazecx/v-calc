using Lueftungstool.Wpf.Models;

namespace Lueftungstool.Wpf.Services.Regeltechnik;

/// <summary>
/// Schnappschuss der zehn Regl*-Flags des Regeltechnik-Tabs — Eingabe für
/// <see cref="RegeltechnikSequenceBuilder"/>.
/// </summary>
public readonly record struct RegeltechnikFlags(
    bool NachtAuskuehlung,
    bool Co2Steuerung,
    bool Vav,
    bool Kvr,
    bool WrgSteuerung,
    bool FrostschutzSteuerung,
    bool Bedarfsgefuehrt,
    bool Anwesenheit,
    bool Brandfall,
    bool FreigabeNachlauf);

/// <summary>Projektion einer Regeltechnik-Zeile für die Textgenerierung (WPF-frei).</summary>
public readonly record struct RegeltechnikRowData(ApparatTyp Typ, string DisplayName, string RegelTyp);

/// <summary>
/// Anzeige-Konverter für Ventilatorsequenz-Enums (geteilt zwischen den
/// Text-Buildern und dem Sequenz-Editor im ViewModel).
/// </summary>
public static class FanSequenceDisplay
{
    public static string InputTypeToDisplay(FanSequenceInputType t) => t switch
    {
        FanSequenceInputType.CO2         => "CO₂",
        FanSequenceInputType.Druck       => "Druck",
        FanSequenceInputType.Praesenz    => "Präsenz",
        FanSequenceInputType.Zeitprogramm => "Zeitprogramm",
        FanSequenceInputType.Hand        => "Hand",
        _                               => "CO₂",
    };

    public static string ModeToDisplay(FanSequenceMode m) => m switch
    {
        FanSequenceMode.Stufenlos    => "Stufenlos",
        FanSequenceMode.Konstantdruck => "Konstantdruck",
        FanSequenceMode.KVR          => "KVR",
        _                            => "Stufen",
    };
}
