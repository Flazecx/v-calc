using Lueftungstool.Core.Domain;
using Lueftungstool.Core.Psychrometrics;

namespace Lueftungstool.Core.Calculation;

/// <summary>
/// Auftrag für die Berechnung einer Apparatekette eines Mediums.
/// </summary>
/// <param name="Medium">Medium der Kette.</param>
/// <param name="StartState">Luftzustand am Eintritt der Kette.</param>
/// <param name="Height_m">Anlagenhöhe in m ü. M.</param>
/// <param name="Devices">Apparate des Mediums in beliebiger Reihenfolge.</param>
/// <param name="UmluftTaps">Bereits bekannte Umluft-Abgriffe (LinkId → Zustand).</param>
/// <param name="FlowsLeftToRight">
/// Gezeichnete Luftrichtung: <c>true</c> = die Luft strömt in der Zeichnung von links nach
/// rechts (aufsteigendes X), <c>false</c> = von rechts nach links. Ohne Angabe gilt die
/// Anordnung der Zu-/Abluftanlage: Aussen- und Zuluft links → rechts, Ab- und Fortluft
/// rechts → links. Reine Abluftanlagen zeichnen die Abluft links → rechts und müssen die
/// Richtung deshalb angeben.
/// </param>
public sealed record ChainCalculationRequest(
    Medium Medium,
    AirState StartState,
    double Height_m,
    IReadOnlyList<DeviceSpec> Devices,
    IReadOnlyDictionary<string, AirState>? UmluftTaps = null,
    bool? FlowsLeftToRight = null
);
