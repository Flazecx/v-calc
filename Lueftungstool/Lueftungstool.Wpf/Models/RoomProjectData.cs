using Lueftungstool.Core.Loads;

namespace Lueftungstool.Wpf.Models;

/// <summary>
/// DTO für die Übergabe von Projektdaten an RoomRowViewModel.ApplyProjectValues().
/// </summary>
public record RoomProjectData(
    string? Name,
    string? Nutzung,
    double Area_m2,
    int Persons,
    double RoomVolume_m3,
    double Ach_1h,
    double VdotPerPerson_m3h,
    double VdotPerArea_m3h,
    bool OverrideVdotPerPerson,
    bool OverrideVdotPerArea,
    double LaSoll_dBA,
    double QintSens_Wm2,
    double QintLat_Wm2,
    double QpersSens_Wp,
    double QpersLat_Wp,
    bool OverrideLAsoll,
    bool OverrideQintSens,
    bool OverrideQintLat,
    bool OverrideQpersSens,
    bool OverrideQpersLat,
    double DeltaT_K,
    double DeltaX_gkg,
    ActivityLevel ActivityLevel = ActivityLevel.Sitzend,
    RoomAirQualityCategory AirQualityCategory = RoomAirQualityCategory.Category2,
    double VentilationEffectiveness = 1.0,
    double OutdoorAirFraction = 1.0,
    AirflowSizingMethod SizingMethod = AirflowSizingMethod.Manuell,
    string? Geschoss = null,
    string? Bereich = null,
    string? Raumnummer = null,
    string? PersonenAktivitaet = null,   // Issue #424: Name-Referenz auf Personendaten-Bibliothek
    string? Notiz = null                 // Issue #424: übernommene Bemerkung/Notiz
);
