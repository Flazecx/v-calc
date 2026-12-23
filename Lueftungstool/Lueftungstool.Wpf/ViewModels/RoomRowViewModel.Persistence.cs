using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Persistence;

namespace Lueftungstool.Wpf.ViewModels;

/// <summary>
/// Raum ↔ Projektdatei. Schreiben und Lesen stehen bewusst nebeneinander: Jeder Wert, den
/// <see cref="ToDto"/> schreibt, wird von <see cref="ApplyDto"/> wieder gelesen.
/// </summary>
public partial class RoomRowViewModel
{
    /// <summary>
    /// Stand der Raumwerte in der Projektdatei. Ab 1 sind die Felder Schallanforderung, innere
    /// Lasten, Personenwerte und ΔT samt ihren «eigener Wert»-Marken massgebend.
    /// </summary>
    public const int AktuellerWertestand = 1;

    /// <summary>Der Raum, wie er in die Projektdatei geschrieben wird.</summary>
    public RoomDto ToDto() => new()
    {
        Wertestand = AktuellerWertestand,

        RoomId = RoomId,
        Raumnummer = Raumnummer?.Trim(),
        Name = Name?.Trim(),
        Nutzung = Nutzung?.Trim(),
        Geschoss = Geschoss?.Trim(),
        Bereich = Bereich?.Trim(),

        Area_m2 = Area_m2,
        Persons = Persons,
        RoomVolume_m3 = RoomVolume_m3,
        Ach_1h = Ach_1h,

        VdotPerPerson_m3h = VdotPerPerson_m3h,
        VdotPerArea_m3h = VdotPerArea_m3h,
        OverrideVdotPerPerson = OverrideVdotPerPerson,
        OverrideVdotPerArea = OverrideVdotPerArea,

        LH_dBA = LH_dBA,
        PhiInt_Wm2 = PhiInt_Wm2,
        GInt_ghm2 = GInt_ghm2,
        PhiP_Wp = PhiP_Wp,
        GP_ghp = GP_ghp,
        DeltaT_SupIda_K = DeltaT_SupIda_K,

        OverrideLH = OverrideLH,
        OverridePhiInt = OverridePhiInt,
        OverrideGInt = OverrideGInt,
        OverridePhiP = OverridePhiP,
        OverrideGP = OverrideGP,
        OverrideDeltaT = OverrideDeltaT,

        ActivityLevel = ActivityLevel,
        PersonenAktivitaet = PersonenAktivitaet,
        Notiz = Notiz,

        AirQualityCategory = AirQualityCategory,
        SizingMethod = SizingMethod,
        VentilationEffectiveness = VentilationEffectiveness,
        OutdoorAirFraction = OutdoorAirFraction,

        TransferAirflow_m3h = TransferAirflow_m3h,
        TransferTargetRoomId = TransferTargetRoomId,
        PressureOffsetAirflow_m3h = PressureOffsetAirflow_m3h,

        DeltaT_K = DeltaT_K,
        DeltaX_gkg = DeltaX_gkg,
    };

    /// <summary>
    /// Stellt den Raum aus der Projektdatei her. Die Überströmung (Menge und Zielraum) setzt der
    /// Aufrufer danach, wenn alle Räume vorhanden sind – der Zielraum muss existieren.
    /// </summary>
    public void ApplyDto(RoomDto dto)
    {
        if (!string.IsNullOrWhiteSpace(dto.RoomId))
            RoomId = dto.RoomId;

        // Grundwerte; für ältere Dateien zugleich die Umrechnung aus den früheren Feldern
        ApplyProjectValues(new RoomProjectData(
            dto.Name,
            dto.Nutzung,
            dto.Area_m2,
            dto.Persons,
            dto.RoomVolume_m3,
            dto.Ach_1h,
            dto.VdotPerPerson_m3h,
            dto.VdotPerArea_m3h,
            dto.OverrideVdotPerPerson,
            dto.OverrideVdotPerArea,
            dto.LAsoll_dBA,
            dto.QintSens_Wm2,
            dto.QintLat_Wm2,
            dto.QpersSens_Wp,
            dto.QpersLat_Wp,
            dto.OverrideLAsoll,
            dto.OverrideQintSens,
            dto.OverrideQintLat,
            dto.OverrideQpersSens,
            dto.OverrideQpersLat,
            dto.DeltaT_K,
            dto.DeltaX_gkg,
            dto.ActivityLevel,
            dto.AirQualityCategory,
            dto.VentilationEffectiveness,
            dto.OutdoorAirFraction,
            dto.SizingMethod,
            dto.Geschoss,
            dto.Bereich,
            dto.Raumnummer,
            dto.PersonenAktivitaet,
            dto.Notiz));

        if (HatHeutigeWerte(dto))
        {
            // Die Werte, die das Speichern tatsächlich schreibt – samt den Marken «eigener Wert».
            // Erst die Werte, dann die Marken: Das Setzen eines Werts gilt sonst als Eingabe.
            _suppressOverrideTracking = true;
            try
            {
                LH_dBA = dto.LH_dBA;
                PhiInt_Wm2 = dto.PhiInt_Wm2;
                GInt_ghm2 = dto.GInt_ghm2;
                PhiP_Wp = dto.PhiP_Wp;
                GP_ghp = dto.GP_ghp;
                DeltaT_SupIda_K = dto.DeltaT_SupIda_K;

                OverrideLH = dto.OverrideLH;
                OverridePhiInt = dto.OverridePhiInt;
                OverrideGInt = dto.OverrideGInt;
                OverridePhiP = dto.OverridePhiP;
                OverrideGP = dto.OverrideGP;
                OverrideDeltaT = dto.OverrideDeltaT;
            }
            finally
            {
                _suppressOverrideTracking = false;
            }
        }

        PressureOffsetAirflow_m3h = dto.PressureOffsetAirflow_m3h;
        RaiseAll();
    }

    /// <summary>
    /// Ob die Datei die heutigen Felder trägt. Massgebend ist der Wertestand; Dateien ohne ihn
    /// werden am Inhalt erkannt: Eine ältere Datei kennt diese Felder nicht (alle 0, keine Marke).
    /// </summary>
    internal static bool HatHeutigeWerte(RoomDto dto)
        => dto.Wertestand >= AktuellerWertestand
           || dto.DeltaT_SupIda_K != 0 || dto.LH_dBA != 0
           || dto.PhiInt_Wm2 != 0 || dto.GInt_ghm2 != 0
           || dto.PhiP_Wp != 0 || dto.GP_ghp != 0
           || dto.OverrideLH || dto.OverridePhiInt || dto.OverrideGInt
           || dto.OverridePhiP || dto.OverrideGP || dto.OverrideDeltaT;
}
