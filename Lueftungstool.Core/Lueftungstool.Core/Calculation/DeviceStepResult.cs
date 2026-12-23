using Lueftungstool.Core.Psychrometrics;

namespace Lueftungstool.Core.Calculation;

/// <summary>
/// Ergebnis eines Apparats in der Kette.
/// </summary>
/// <param name="DeviceId">Id des Apparats.</param>
/// <param name="Inlet">Luftzustand am Eintritt.</param>
/// <param name="Outlet">Luftzustand am Austritt.</param>
/// <param name="DpLossPa">Luftseitiger Druckverlust in Pa.</param>
/// <param name="DpFanPa">Druckerhöhung in Pa (nur Ventilator).</param>
/// <param name="Note">Hinweis zum Schritt.</param>
/// <param name="UmluftTapState">Zustand der beigemischten Umluft (nur Mischbox).</param>
/// <param name="IsActive">
/// <c>false</c>, wenn der Apparat in der gerechneten Jahreszeit ausser Betrieb ist: Er
/// lässt den Luftzustand unverändert, sein Druckverlust zählt trotzdem.
/// </param>
public sealed record DeviceStepResult(
    int DeviceId,
    AirState Inlet,
    AirState Outlet,
    double DpLossPa,
    double DpFanPa,
    string? Note,
    AirState? UmluftTapState,
    bool IsActive = true
);
