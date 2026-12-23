using System.Collections.Generic;

namespace Lueftungstool.Core.PressureLoss;

/// <summary>
/// Eigene Startwerte für die Widerstandsbeiwerte ζ von Formstücken: grobe, eher vorsichtig
/// gewählte Anhaltswerte aus der Strömungslehre – keine Norm- und keine Herstellerdaten.
/// Jeder Wert bezieht sich auf den Staudruck des Astes, in dem das Formstück gezählt wird,
/// und lässt sich in der Eingabe überschreiben.
///
/// Eine Stelle für alle: Die ζ-Hilfe der Druckverlusttabelle und das Leitungsnetz rechnen
/// mit denselben Zahlen.
/// </summary>
public static class ZetaStartwerte
{
    /// <summary>Rohrbogen 90° mit r/D ≈ 1,5.</summary>
    public const double RohrBogen90 = 0.30;

    /// <summary>Rohrbogen 90° mit r/D ≈ 1,0.</summary>
    public const double RohrBogen90Eng = 0.50;

    /// <summary>
    /// T-Stück, abzweigender Ast. Im Abzweig wird die Luft umgelenkt und eingeschnürt; der
    /// Verlust liegt in der Grössenordnung von ein bis zwei Staudrücken des Abzweigs.
    /// </summary>
    public const double TStueckAbzweig = 1.50;

    /// <summary>
    /// T-Stück, gerade durchgehender Ast. Die Luft wird nicht umgelenkt, es bleibt der Verlust
    /// aus der Verzögerung nach dem Abzweig – ein Bruchteil des Abzweigverlusts.
    /// </summary>
    public const double TStueckDurchgang = 0.30;

    /// <summary>Bezeichnung des Rohrbogens, dessen Wert auch das Leitungsnetz verwendet.</summary>
    public const string NameRohrBogen90 = "Rohrbogen 90° (r/D = 1,5)";

    /// <summary>Bezeichnung des T-Stücks im abzweigenden Ast.</summary>
    public const string NameTStueckAbzweig = "T-Stück Abzweig";

    /// <summary>Bezeichnung des T-Stücks im gerade durchgehenden Ast.</summary>
    public const string NameTStueckDurchgang = "T-Stück Durchgang";

    /// <summary>Ein Formstück mit seinem Startwert.</summary>
    public sealed record Formstueck(string Name, double Zeta);

    /// <summary>Alle Formstücke, wie sie die ζ-Hilfe anbietet (in dieser Reihenfolge).</summary>
    public static IReadOnlyList<Formstueck> Alle { get; } = new[]
    {
        new Formstueck("Bogen 90° Kanal (scharf)", 1.20),
        new Formstueck("Bogen 90° Kanal (mit Leitblechen)", 0.30),
        new Formstueck("Bogen 45° Kanal", 0.40),
        new Formstueck(NameRohrBogen90, RohrBogen90),
        new Formstueck("Rohrbogen 90° (r/D = 1,0)", RohrBogen90Eng),
        new Formstueck("Rohrbogen 45°", 0.20),
        new Formstueck(NameTStueckAbzweig, TStueckAbzweig),
        new Formstueck(NameTStueckDurchgang, TStueckDurchgang),
        new Formstueck("Erweiterung (Diffusor)", 0.50),
        new Formstueck("Verjüngung (Konfusor)", 0.30),
        new Formstueck("Lufteinlass", 0.50),
        new Formstueck("Luftauslass", 1.00),
        new Formstueck("Klappe (offen)", 0.20),
        new Formstueck("Flexschlauch (je Meter)", 0.80),
        new Formstueck("Sonstiges", 1.00),
    };
}
