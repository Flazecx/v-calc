namespace Lueftungstool.Core.Psychrometrics;

/// <summary>
/// Eingabedaten für ein einzelnes WRG-Szenario.
/// Enthält die Luftzustände (Aussenluft, Abluft) und die WRG-Parameter für die Berechnung.
/// </summary>
public sealed record WrgScenarioInput(
    /// <summary>Name oder Bezeichnung des Szenarios (z.B. "Sensibel 70%", "Enthalpie 80%/60%").</summary>
    string ScenarioName,

    /// <summary>Aussenluft-Eintrittszustand (wird zur Zuluft).</summary>
    AirState OutdoorAir,

    /// <summary>Abluft-Eintrittszustand (wird zur Fortluft).</summary>
    AirState ExhaustAir,

    /// <summary>Rückwärmzahl εT (Temperaturübertragung) in Prozent (0..100).</summary>
    double SensibleEfficiency_Percent,

    /// <summary>Rückfeuchtzahl εx (Feuchteübertragung) in Prozent (0..100). 0 = keine Feuchteübertragung.</summary>
    double LatentEfficiency_Percent,

    /// <summary>Anlagenhöhe über Meer in Metern (für Druckkorrektur).</summary>
    double Height_m,

    /// <summary>Optionaler Hinweis auf den WRG-Typ (z.B. "Platte", "Rotor", "KVS").</summary>
    string? WrgType = null
);
