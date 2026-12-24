
// ProjektDto.cs
using Lueftungstool.Core.Loads;
using Lueftungstool.Wpf.Models;
using System;
using System.Collections.Generic;

namespace Lueftungstool.Wpf.Persistence;

public sealed class ProjectDto
{
    public string FileType { get; set; } = "Project";
    public int Version { get; set; } = 1;
    public DateTime SavedUtc { get; set; } = DateTime.UtcNow;

    // Global
    /// <remarks>Obsolete: AnlagenHoehe_m_text is the authoritative text field. This double field is retained only for backward compatibility with project files that do not have AnlagenHoehe_m_text.</remarks>
    [Obsolete("Use AnlagenHoehe_m_text instead. This field is no longer written on save and exists only for backward compatibility.")]
    public double Anlagenhoehe_m { get; set; }

    public string? AnlagenHoehe_m_text { get; set; }
    // Volumenstrom
    public string? Volumenstrom_m3h_text { get; set; }

    // Standort / Klimadaten
    public string? ProjektName { get; set; }
    public string? Plz { get; set; }
    public string? AnlagenStandort { get; set; }
    public string? KlimaStation { get; set; }
    public string? Sachbearbeiter { get; set; }

    // ── Wirtschaftlichkeit / LCC (projektweite Eingaben; nullable/additiv → keine Migration) ──
    public double? LccStrompreisChfPerKwh { get; set; }
    public double? LccWaermepreisChfPerKwh { get; set; }
    public int? LccBetrachtungszeitraumJahre { get; set; }
    public double? LccWrgMehrinvestitionChf { get; set; }

    // ── Reiter «Thermische Behaglichkeit» und «WRG-Vergleich» (projektweit; nullable/additiv → keine Migration) ──
    /// <summary>Eingaben der thermischen Behaglichkeit: Feldname → Text (Schalter als "1" / "0").</summary>
    public Dictionary<string, string>? BehaglichkeitEingaben { get; set; }

    /// <summary>Eingaben des WRG-Vergleichs: Luftzustände und Szenarien.</summary>
    public WrgVergleichDto? WrgVergleich { get; set; }

    // Geschosse / lichte Höhen
    public List<GeschossHoeheDto> Geschosse { get; set; } = new();

    // Revisionsverzeichnis (Planungsstände A/B/C …); null = älteres Projektfile.
    public List<RevisionEntryDto>? Revisionen { get; set; }

    // Änderungsprotokoll (Issue #432), neueste zuerst, max. 200; null = älteres Projektfile.
    public List<ChangeLogEntryDto>? ChangeLog { get; set; }

    /// <summary>
    /// Projektweite Vorblätter zur Ausschreibung (Submissions-Vorblatt, Projekt-Tab).
    /// <c>null</c> für ältere Projektdateien — beim Laden bleibt dann der
    /// frisch gebaute feste Kapitelsatz stehen (keine Migration nötig).
    /// </summary>
    public Tender.VorblaetterDto? Vorblaetter { get; set; }

    // WRG
    public bool WrgEnabled { get; set; }
    public WrgTyp SelectedWrgTyp { get; set; }
    public string WrgEpsT_text { get; set; } = "75";
    public string WrgEpsX_text { get; set; } = "0";
    public bool UseWinter { get; set; }
    public bool FrostschutzEnabled { get; set; } = true;
    public string FrostLimit_C_text { get; set; } = "3.0";

    // Optional UI Toggles (kannst du auch weglassen)
    public bool ShowDeviceTextOnBlocks { get; set; }

    public List<DeviceDto> Devices { get; set; } = new();
    // Schall (nicht Teil vom Schema-Devices)
    public List<DeviceDto> GlobalSoundDevices { get; set; } = new();
    public List<DeviceDto> ManualSoundDevices { get; set; } = new();
    public double SoundGrenzwert { get; set; }
    public SoundRoomDto? SoundRoom { get; set; }
    /// <summary>
    /// Eigene Reihenfolge der Schallkette je Strang (Schlüssel AUL/ZUL/ABL/FOL, Werte = Apparate-IDs
    /// vom Gerät weg). Fehlt der Strang, gilt die Reihenfolge aus dem Schema. null = Projekt aus
    /// der Zeit vor der eigenen Reihenfolge.
    /// </summary>
    public Dictionary<string, List<int>>? SoundOrder { get; set; }
    public AirPointDto AulSommer { get; set; } = new();
    public AirPointDto AblSommer { get; set; } = new();
    public AirPointDto AulWinter { get; set; } = new();
    public AirPointDto AblWinter { get; set; } = new();
    public DuctLossDto? DuctLoss { get; set; }
    // Stammdaten / Raumbuch
    public List<NutzungsdatenDto> Nutzungsdaten { get; set; } = new();
    public List<RoomDto> Rooms { get; set; } = new();

    /// <summary>Verwaltete Bereiche/Zonen des Raumbuchs (z. B. Lüftungszone, Brandabschnitt).</summary>
    public List<string> Bereiche { get; set; } = new();

    // Anlagenauslegung
    public List<AnlageDto> Anlagen { get; set; } = new();

    /// <summary>Room links for backward-compat path (copied into SchemaDto on save).</summary>
    public List<RoomLinkDto> RoomLinks { get; set; } = new();

    // Inbetriebnahme / Messprotokoll
    public InbetriebnahmeDto? Inbetriebnahme { get; set; }

    // Floor plan (Grundriss)
    public FloorPlanDataDto? FloorPlan { get; set; }

    // Material Import Sessions (audit trail)
    public List<MaterialImportSessionDto> MaterialImportSessions { get; set; } = new();

    // Regeltechnik – allgemeine Funktionen
    public bool ReglNachtAuskuehlung { get; set; }
    public bool ReglCo2Steuerung { get; set; }
    public bool ReglVav { get; set; }
    public bool ReglKvr { get; set; }
    public bool ReglWrgSteuerung { get; set; }
    public bool ReglFrostschutzSteuerung { get; set; }
    public bool ReglBedarfsgefuehrt { get; set; }
    public bool ReglAnwesenheit { get; set; }
    public string? ReglBetriebsart { get; set; }
    public bool ReglBrandfall { get; set; }
    public bool ReglFreigabeNachlauf { get; set; }
}

public class DeviceDto
{
    public int Id { get; set; }
    public Medium Medium { get; set; }
    public ApparatTyp Typ { get; set; }
    public string Name { get; set; } = "";
    public double X { get; set; }
    public double Y { get; set; }
    public double? Width { get; set; }
    public double? Height { get; set; }
    public Dictionary<string, string> Params { get; set; } = new();
    // Saisonale Overrides (optional; Version >= 2).
    public Dictionary<string, string>? ParamsSummer { get; set; }
    public Dictionary<string, string>? ParamsWinter { get; set; }
    public string? LinkId { get; set; }   // <-- NEU

    /// <summary>Importiertes Symbol aus der Schema-Symbolbibliothek (null = Standardsymbol nach Typ).</summary>
    public string? CustomSymbolId { get; set; }

    // Anlageninfo-Input (Text wie im UI)
    /// <remarks>Obsolete: Anlagenhöhe is stored in <see cref="ProjectDto.AnlagenHoehe_m_text"/>. This device-level copy was never written during save and is no longer used.</remarks>
    [Obsolete("Use ProjectDto.AnlagenHoehe_m_text instead. This field was never actively written and is kept only for deserialization compatibility.")]
    public string? AnlagenHoehe_m_text { get; set; }

    // Temperatur-Inputs (Textfelder)
    /// <remarks>Obsolete: Project-level temperature inputs are stored in <see cref="ProjectDto.AulSommer"/>. These device-level copies were never written during save.</remarks>
    [Obsolete("Use ProjectDto.AulSommer instead. This field was never actively written and is kept only for deserialization compatibility.")]
    public AirPointDto AulSommer { get; set; } = new();
    /// <remarks>Obsolete: Project-level temperature inputs are stored in <see cref="ProjectDto.AblSommer"/>. These device-level copies were never written during save.</remarks>
    [Obsolete("Use ProjectDto.AblSommer instead. This field was never actively written and is kept only for deserialization compatibility.")]
    public AirPointDto AblSommer { get; set; } = new();
    /// <remarks>Obsolete: Project-level temperature inputs are stored in <see cref="ProjectDto.AulWinter"/>. These device-level copies were never written during save.</remarks>
    [Obsolete("Use ProjectDto.AulWinter instead. This field was never actively written and is kept only for deserialization compatibility.")]
    public AirPointDto AulWinter { get; set; } = new();
    /// <remarks>Obsolete: Project-level temperature inputs are stored in <see cref="ProjectDto.AblWinter"/>. These device-level copies were never written during save.</remarks>
    [Obsolete("Use ProjectDto.AblWinter instead. This field was never actively written and is kept only for deserialization compatibility.")]
    public AirPointDto AblWinter { get; set; } = new();
    public bool ActiveSummer { get; set; } = true;
    public bool ActiveWinter { get; set; } = true;

    // --- Zusatzberechnungen ---
    public bool IncludePressure { get; set; } = true;
    public bool IncludeSound { get; set; } = false;
    public SchallBeitragTyp SoundMode { get; set; } = SchallBeitragTyp.Erzeugung;
    public bool SoundIsSource { get; set; }
    public bool SoundIsDamper { get; set; }
    public int SoundCount { get; set; } = 1;

    // Regeltechnik
    public string? RegelTyp { get; set; }

    // falls du einen Mode speicherst (string oder enum – je nachdem was du hast)

}
public sealed class SoundDeviceDto
{
    public List<DeviceDto>? GlobalSoundDevices { get; set; }
    public List<DeviceDto>? ManualSoundDevices { get; set; }

    public int Id { get; set; }

    public Medium Medium { get; set; }
    public ApparatTyp Typ { get; set; } = ApparatTyp.Geraet;

    public string Name { get; set; } = "";

    public bool IncludeSound { get; set; } = true;

    // Quelle / Dämpfer (kann auch beides sein)
    public bool SoundIsSource { get; set; }
    public bool SoundIsDamper { get; set; }

    // Für manuelle Zeilen (Dropdown), plus Fallback
    public SchallBeitragTyp SoundMode { get; set; } = SchallBeitragTyp.Erzeugung;

    public int SoundCount { get; set; } = 1;

    // Oktavbandwerte und sonstige Schall-Parameter (z.B. lw_63 ... lw_8000, il_63 ... il_8000)
    public Dictionary<string, string> Params { get; set; } = new();
}

/// <summary>
/// Referenzraum-Parameter für die Schalldruck-Berechnung (Lp) im Schall-Tab.
/// Optional (ältere Projekte = null → Defaults). Nur Geometrie/Akustik-Eingaben,
/// keine genormten Werte.
/// </summary>
public sealed class SoundRoomDto
{
    public double Volume_m3 { get; set; } = 60;
    public int OutletCount { get; set; } = 1;
    public double OutletDiameter_mm { get; set; } = 160;
    public double Distance_m { get; set; } = 2;
    public double DirectivityQ { get; set; } = 2;
    public double MeanAlpha { get; set; } = 0.15;
}

public sealed class AirPointDto
{
    public string? TC { get; set; }
    public string? RhPercent { get; set; }
}

public sealed class GeschossHoeheDto
{
    public string? Geschoss { get; set; }
    public string? LichteHoehe_m_text { get; set; }
}

/// <summary>Eine Zeile des Revisionsverzeichnisses (Planungsstand).</summary>
public sealed class RevisionEntryDto
{
    public string? Index { get; set; }
    public string? Datum { get; set; }
    public string? Bearbeiter { get; set; }
    public string? Aenderung { get; set; }
}

/// <summary>Ein Eintrag des Änderungsprotokolls (Issue #432).</summary>
public sealed class ChangeLogEntryDto
{
    public string? User { get; set; }
    public DateTime Timestamp { get; set; }
    public string? Tab { get; set; }
    public string? Subject { get; set; }
    public string? OldValue { get; set; }
    public string? NewValue { get; set; }
}

public sealed record DuctLossDto(
    double AirTempC,
    double KinematicViscosityMm2s,
    double FullLoadHoursHPerA,
    List<DuctSegmentDto> Supply,
    List<DuctSegmentDto> Exhaust)
{
    public double WrgDpPa { get; init; } = 0.0;

    /// <summary>Apparate in der Druckverlustberechnung berücksichtigen (Issue #450).</summary>
    public bool IncludeApparate { get; init; } = true;

    /// <summary>
    /// Die Viskosität folgt Temperatur und Höhe der Anlage. null bei älteren Projektdateien,
    /// die die Einstellung nicht kennen.
    /// </summary>
    public bool? AutoViscosity { get; init; }

    public List<HydraulicStrangDto> HydraulicSupply { get; init; } = new();
    public List<HydraulicStrangDto> HydraulicExhaust { get; init; } = new();
};

public sealed record DuctSegmentDto(
    int Nr,
    double VdotM3h,
    Lueftungstool.Core.PressureLoss.DuctItemType ItemType,
    double WidthM,
    double HeightM,
    double DiameterM,
    string Material,
    double RoughnessMm,
    double LengthM,
    double ZetaSum,
    double DeviceDpPa,
    // Bezeichnung der Zeile (null = Projekt aus der Zeit, als sie noch nicht gespeichert wurde)
    string? Label = null,
    // Zeile wurde aus dem Leitungsnetz-Tab übernommen
    bool IsFromLeitungsnetz = false,
    // Zeile folgt dem Volumenstrom der Anlage. null = älteres Projekt ohne diese Angabe:
    // dort gilt wie bisher jede Zeile mit eingetragenem Volumenstrom als von Hand gesetzt.
    bool? AutoVdot = null
);

public sealed record HydraulicStrangDto(string Name, string SegmentNrsText);
public sealed class NutzungsdatenDto
{
    public string? Nutzung { get; set; }
    public string? VdotProPerson_m3h { get; set; }     // [m³/h·Pers]
    public string? VdotProFlaeche_m3hm2 { get; set; }   // [m³/h·m²]
    public string? TSoll_C { get; set; }               // [°C]
    public string? RhSoll_pct { get; set; }            // [%]

    public string? Lh_dB { get; set; }
    public string? PhiInt_Wm2 { get; set; }
    public string? GInt_ghm2 { get; set; }
    public string? PhiP_Wp { get; set; }
    public string? GP_ghp { get; set; }
    public string? DeltaT_SupIda_K { get; set; }

    public string? Bemerkung { get; set; }
}

public sealed class RoomDto
{
    /// <summary>Stable unique ID for room assignment persistence.</summary>
    public string? RoomId { get; set; }
    public string? Raumnummer { get; set; }
    public string? Name { get; set; }
    public string? Nutzung { get; set; }

    // Struktur (Gruppierung)
    public string? Geschoss { get; set; }
    public string? Bereich { get; set; }

    public double Area_m2 { get; set; }
    public int Persons { get; set; }

    public double RoomVolume_m3 { get; set; }
    public double Ach_1h { get; set; }

    // gespeicherte Werte (für Overrides)
    public double VdotPerPerson_m3h { get; set; }
    public double VdotPerArea_m3h { get; set; }

    public bool OverrideVdotPerPerson { get; set; }
    public bool OverrideVdotPerArea { get; set; }

    public double LAsoll_dBA { get; set; }

    public double QintSens_Wm2 { get; set; }
    public double QintLat_Wm2 { get; set; }
    public double QpersSens_Wp { get; set; }
    public double QpersLat_Wp { get; set; }

    public bool OverrideLAsoll { get; set; }
    public bool OverrideQintSens { get; set; }
    public bool OverrideQintLat { get; set; }
    public bool OverrideQpersSens { get; set; }
    public bool OverrideQpersLat { get; set; }

    public double DeltaT_K { get; set; } = 8.0;
    public double DeltaX_gkg { get; set; } = 0.0;
    public double LH_dBA { get; set; }
    public double PhiInt_Wm2 { get; set; }
    public double GInt_ghm2 { get; set; }
    public double PhiP_Wp { get; set; }
    public double GP_ghp { get; set; }
    public double DeltaT_SupIda_K { get; set; }

    public bool OverrideLH { get; set; }
    public bool OverridePhiInt { get; set; }
    public bool OverrideGInt { get; set; }
    public bool OverridePhiP { get; set; }
    public bool OverrideGP { get; set; }
    public bool OverrideDeltaT { get; set; }

    // Activity-based occupant loads
    public ActivityLevel ActivityLevel { get; set; } = ActivityLevel.Sitzend;

    // Issue #424: Kopplung an die Personendaten-Bibliothek (nullable → keine Migration).
    // PersonenAktivitaet = Name-Referenz auf eine Bibliothekszeile; Notiz = übernommene Bemerkung.
    public string? PersonenAktivitaet { get; set; }
    public string? Notiz { get; set; }

    // Room air quality category (Raumluftqualitätsstufe)
    public RoomAirQualityCategory AirQualityCategory { get; set; } = RoomAirQualityCategory.Category2;

    // Airflow sizing method (default Manuell for backwards compatibility with old projects)
    [System.Text.Json.Serialization.JsonConverter(typeof(AirflowSizingMethodJsonConverter))]
    public AirflowSizingMethod SizingMethod { get; set; } = AirflowSizingMethod.Manuell;

    // Hygienic airflow correction factors
    public double VentilationEffectiveness { get; set; } = 1.0;
    public double OutdoorAirFraction { get; set; } = 1.0;

    // Überströmung (Transfer Air)
    public double TransferAirflow_m3h { get; set; }
    public string? TransferTargetRoomId { get; set; }

    /// <summary>Druck-Offset des Raums [m³/h]: positiv = Überdruck (mehr Zuluft), negativ = Unterdruck.</summary>
    public double PressureOffsetAirflow_m3h { get; set; }

    /// <summary>
    /// Stand der Raumwerte. Ab 1 sind LH_dBA, PhiInt_Wm2, GInt_ghm2, PhiP_Wp, GP_ghp,
    /// DeltaT_SupIda_K und ihre Override-Marken massgebend. Fehlt der Wert (0), entscheidet der
    /// Inhalt: Ältere Dateien tragen stattdessen LAsoll_dBA, Qint…/Qpers… und DeltaT_K.
    /// </summary>
    public int Wertestand { get; set; }

}

// ── Inbetriebnahme / Messprotokoll ──────────────────────────────────────────

public sealed class InbetriebnahmeDto
{
    /// <remarks>Obsolete: ProjektName is stored in <see cref="ProjectDto.ProjektName"/>. Kept for backward compatibility with old project files.</remarks>
    [Obsolete("Use ProjectDto.ProjektName instead. This field is no longer written on save.")]
    public string? ProjektName { get; set; }

    /// <remarks>Obsolete: AnlagenNummer is stored in <see cref="AnlageInfoDto.AnlagenNummer"/>. Kept for backward compatibility with old project files.</remarks>
    [Obsolete("Use AnlageInfoDto.AnlagenNummer instead. This field is no longer written on save.")]
    public string? AnlagenNummer { get; set; }

    /// <remarks>Obsolete: AnlagenBezeichnung is stored in <see cref="AnlageInfoDto.AnlagenBezeichnung"/>. Kept for backward compatibility with old project files.</remarks>
    [Obsolete("Use AnlageInfoDto.AnlagenBezeichnung instead. This field is no longer written on save.")]
    public string? AnlagenBezeichnung { get; set; }

    /// <remarks>Obsolete: Standort is stored in <see cref="ProjectDto.AnlagenStandort"/>. Kept for backward compatibility with old project files.</remarks>
    [Obsolete("Use ProjectDto.AnlagenStandort instead. This field is no longer written on save.")]
    public string? Standort { get; set; }

    public string? Pruefer { get; set; }
    public string? DatumMessung { get; set; }
    public string? AuftragNummer { get; set; }
    public string? MaengelListe { get; set; }
    public List<MesspunktDto> Messpunkte { get; set; } = new();
}

public sealed class MesspunktDto
{
    public int Nr { get; set; }
    public string? Bezeichnung { get; set; }
    public string? MesspunktOrt { get; set; }
    public string? Einheit { get; set; }
    public string? SollWert { get; set; }
    public string? IstWert { get; set; }
    public string? EinreguliertWert { get; set; }
    public string? Status { get; set; }
    public string? Bemerkung { get; set; }
}

public sealed class AnlageDto
{
    /// <summary>
    /// Stable technical identity for this Anlage.
    /// <c>null</c> for old project files; a new GUID is generated on load in that case.
    /// </summary>
    public string? AnlageId { get; set; }

    public string? Name { get; set; }
    public double Gleichzeitigkeit { get; set; } = 1.0;
    /// <summary>RoomIds of rooms assigned to this system.</summary>
    public List<string> AssignedRoomIds { get; set; } = new();
    /// <summary>Per-anlage schema data (null for old project files).</summary>
    public SchemaDto? Schema { get; set; }
    /// <summary>Per-anlage shared identification fields (null for old project files).</summary>
    public AnlageInfoDto? AnlageInfo { get; set; }
    /// <summary>
    /// Per-anlage central component registry.
    /// <c>null</c> for old project files that pre-date this field; in that case the
    /// registry is rebuilt automatically from the schema and control concept on load.
    /// </summary>
    public List<PlantComponentEntryDto>? PlantComponentRegistry { get; set; }

    /// <summary>
    /// Per-Anlage Inbetriebnahme / Messprotokoll data.
    /// <c>null</c> for old project files that stored Inbetriebnahme at the project
    /// level (<see cref="ProjectDto.Inbetriebnahme"/>); in that case the project-level
    /// value is migrated into the first Anlage on load.
    /// </summary>
    public InbetriebnahmeDto? Inbetriebnahme { get; set; }

    /// <summary>
    /// Per-Anlage manually added material positions.
    /// <c>null</c> for old project files that pre-date this field; an empty list
    /// indicates no manual positions were added.
    /// </summary>
    public List<MaterialPositionDto>? ManualMaterialPositions { get; set; }

    /// <summary>
    /// Per-Anlage imported material positions with review state.
    /// <c>null</c> for old project files that pre-date this field; an empty list
    /// indicates no imported positions exist.
    /// Imported positions must be explicitly accepted before being included
    /// in the authoritative material list.
    /// </summary>
    public List<ImportedMaterialPositionDto>? ImportedMaterialPositions { get; set; }

    /// <summary>
    /// Per-Anlage manually assigned tender positions (snapshots).
    /// <c>null</c> for old project files that pre-date this field; an empty list
    /// indicates no tender positions have been assigned.
    /// These are full copies of catalog positions at the time of assignment and
    /// are independent from the global tender catalog.
    /// </summary>
    public List<Tender.AssignedTenderPositionDto>? TenderPositions { get; set; }

    /// <summary>
    /// Per-Anlage „KI/Freitext"-Funktionsbeschrieb (Ausgabe-Tab):
    /// geschützter KI-/Handtext, KI-Notizen und Anlagenzweck.
    /// <c>null</c> für ältere Projektdateien (vorher wurde dieser Zustand
    /// gar nicht gespeichert — KI-Text ging beim Neuladen verloren).
    /// </summary>
    public FunktionsbeschriebFreitextDto? FunktionsbeschriebFreitext { get; set; }

    /// <summary>
    /// Per-Anlage 1-Strich-Leitungsnetz (Leitungsnetz-Tab, ZUL+ABL getrennt).
    /// <c>null</c> für ältere Projektdateien. Koordinaten in realen Metern (3D).
    /// </summary>
    public LeitungsnetzDto? Leitungsnetz { get; set; }

    /// <summary>
    /// Per-Anlage Schaltschrank-Board (Schaltschrank-Tab).
    /// <c>null</c> für ältere Projektdateien.
    /// </summary>
    public SchaltschrankDto? Schaltschrank { get; set; }

    /// <summary>
    /// Kopfangaben des Wartungsdokuments dieser Anlage.
    /// <c>null</c> für ältere Projektdateien.
    /// </summary>
    public WartungsdokumentDto? Wartungsdokument { get; set; }
}

/// <summary>Kopfangaben des Wartungsdokuments einer Anlage.</summary>
public sealed class WartungsdokumentDto
{
    /// <summary>Vom Anwender gewähltes Intervall; nur massgebend, wenn <see cref="WartungsIntervallIsManual"/>.</summary>
    public string? WartungsIntervall { get; set; }
    public bool WartungsIntervallIsManual { get; set; }
    public string? VerantwortlicheStelle { get; set; }
    /// <summary>Eingetragenes Datum; <c>null</c>, solange das Tagesdatum gilt.</summary>
    public string? DatumRevisionsstand { get; set; }
    /// <summary>Von Hand angefügte Apparate und Angaben, die von der Vorgabe abweichen; <c>null</c> ohne solche.</summary>
    public List<WartungsApparatDto>? Apparate { get; set; }
}

/// <summary>
/// Angaben des Anwenders zu einem Apparat des Wartungsdokuments. Gespeichert wird nur, was von der
/// Vorgabe abweicht; <c>null</c> heisst «wie vorgegeben». Die Apparate selbst kommen aus der Anlage.
/// </summary>
public sealed class WartungsApparatDto
{
    /// <summary>Welcher Apparat gemeint ist; <c>null</c> bei einem von Hand angefügten.</summary>
    public string? Schluessel { get; set; }
    public bool? Gewaehlt { get; set; }
    public string? Bezeichnung { get; set; }
    public string? Einbauort { get; set; }
    public string? Medium { get; set; }
    public string? Filterklasse { get; set; }
    public string? VentilatorAntrieb { get; set; }
    public string? WrgTypBezeichnung { get; set; }
    public string? HeizKuehlMedium { get; set; }
    public string? BefeuchterTyp { get; set; }
    public bool? BrandschutzRelevant { get; set; }
    public bool? HygieneRelevant { get; set; }
    public string? Zugaenglichkeit { get; set; }
}

// ── Schaltschrank-Board DTOs ────────────────────────────────────────────────

/// <summary>
/// Gespeicherter Zustand des Schaltschrank-Boards. Bewusst <b>ohne</b> Knoten und
/// Kanten: die werden bei jedem Laden aus der IO-Liste neu abgeleitet, damit das
/// Board nicht veraltet, wenn sich die Gerätekette ändert. Persistiert werden nur
/// Stammdaten und die Korrektur-Offsets des Nutzers.
/// Siehe docs/SCHALTSCHRANK_KONZEPT.md.
/// </summary>
public sealed class SchaltschrankDto
{
    /// <summary>Anzeigename des Schranks, z. B. „MSR-Schrank Anlage 1".</summary>
    public string? Bezeichnung { get; set; }

    public string? Standort { get; set; }

    /// <summary>Einzelne Anschlusslinien statt Bündellinien je Gerät.</summary>
    public bool KantenAufgeklappt { get; set; }

    public List<SchrankNodeOffsetDto> NodeOffsets { get; set; } = new();
}

/// <summary>
/// Verschiebung eines Knotens gegen seine berechnete Position. Schlüssel ist die
/// stabile Knoten-Id (<c>SCHRANK</c>, <c>DEV{Geräte-Id}</c>, <c>ANLAGE</c>), damit
/// die Korrektur eine Regenerierung überlebt.
/// </summary>
public sealed class SchrankNodeOffsetDto
{
    public string? NodeKey { get; set; }
    public double Dx { get; set; }
    public double Dy { get; set; }
}

// ── Leitungsnetz (1-Strich auf dem Grundriss) DTOs ──────────────────────────

public sealed class LeitungsnetzDto
{
    public DuctNetDto? Zuluft { get; set; }
    public DuctNetDto? Abluft { get; set; }
    /// <summary>Montagehöhe für neue Knoten [m]; <c>null</c> für ältere Projektdateien.</summary>
    public double? MontagehoeheM { get; set; }
}

public sealed class DuctNetDto
{
    public List<DuctNodeDto> Nodes { get; set; } = new();
    public List<DuctEdgeDto> Edges { get; set; } = new();
}

public sealed class DuctNodeDto
{
    public string Id { get; set; } = "";
    public double X_m { get; set; }
    public double Y_m { get; set; }
    public double Z_m { get; set; }
    /// <summary>Punkt / Auslass / Festpunkt (string für Vorwärtskompatibilität).</summary>
    public string Kind { get; set; } = "Punkt";
    public string? RoomId { get; set; }
    public double Vdot_m3h { get; set; }
    public string? Label { get; set; }
}

public sealed class DuctEdgeDto
{
    public string Id { get; set; } = "";
    public string FromNodeId { get; set; } = "";
    public string ToNodeId { get; set; } = "";
    public double? DiameterM { get; set; }
    public double? WidthM { get; set; }
    public double? HeightM { get; set; }
}

/// <summary>
/// Persistierter Funktionsbeschrieb-Zustand einer Anlage: KI-Notizen, Anlagenzweck
/// und die Detailfelder (Medien, WRG-Details, Sollwerte).
/// <para>
/// <see cref="Text"/>/<see cref="TextGeschuetzt"/> stammen aus dem früheren
/// „KI/Freitext"-Tab: Beim Laden eines Altprojekts wird ein geschützter Freitext
/// einmalig als manuelles Kapitel ins einheitliche Dokument migriert; neue
/// Speicherstände schreiben diese Felder nicht mehr.
/// </para>
/// </summary>
public sealed class FunktionsbeschriebFreitextDto
{
    /// <summary>Legacy: geschützter Freitext (wird beim Laden als manuelles Kapitel migriert).</summary>
    public string? Text { get; set; }
    /// <summary>Legacy: Schutz-Flag des Freitexts.</summary>
    public bool TextGeschuetzt { get; set; }
    public string? KiNotizen { get; set; }
    public string? Anlagenzweck { get; set; }

    // ── Detailfelder (FunctionalDescriptionOptions) ──
    // Nullable, damit Altprojekte ohne diese Felder die Defaults behalten.

    public string? WrgTypText { get; set; }
    public bool? WrgFeuchterueckgewinnung { get; set; }
    public bool? WrgSpuelzone { get; set; }
    public bool? WrgDrehzahlregelung { get; set; }
    public bool? VavReferenzraum { get; set; }
    public string? VavBetriebsstufen { get; set; }
    public string? Heizmedium { get; set; }
    public string? SollZulufttemperaturHeizfall { get; set; }
    public string? KuehlartTyp { get; set; }
    public string? Kuehlmedium { get; set; }
    public string? SollZulufttemperaturKuehlung { get; set; }
    public string? VavCo2Grenzwert { get; set; }
    public string? FrostschutzAusloesetemperatur { get; set; }
    public bool? FrostschutzVerriegelung { get; set; }
    public string? FrostschutzWiederanlaufbedingung { get; set; }
    public bool? BrandfallKlappenSchliessen { get; set; }
    public bool? BrandfallVentilatorenStoppen { get; set; }
    public bool? BrandfallRueckmeldungUeberwachen { get; set; }
}

/// <summary>
/// Holds the anlage-specific identification fields for one ventilation system (Anlage).
/// Project-wide fields (ProjektName, Standort, etc.) are stored at the <see cref="ProjectDto"/> level.
/// Corresponds to <see cref="Lueftungstool.Wpf.ViewModels.AnlageInfoVm"/>.
/// </summary>
public sealed class AnlageInfoDto
{
    public string? AnlagenNummer { get; set; }
    public string? AnlagenBezeichnung { get; set; }
    public string? GebaeudeBereich { get; set; }
}

/// <summary>
/// Holds all schema-specific data for a single Anlage (Schema, HX, pressure, sound, control).
/// </summary>
public sealed class SchemaDto
{
    public bool WrgEnabled { get; set; }
    public WrgTyp SelectedWrgTyp { get; set; }
    public string WrgEpsT_text { get; set; } = "75";
    public string WrgEpsX_text { get; set; } = "0";
    public bool UseWinter { get; set; }
    public bool FrostschutzEnabled { get; set; } = true;
    public string FrostLimit_C_text { get; set; } = "3.0";
    public bool ShowDeviceTextOnBlocks { get; set; }

    /// <summary>
    /// Art der Anlage (Zu-/Abluft vs. nur Zuluft / nur Abluft). Default = ZuUndAbluft (Wert 0),
    /// daher laden ältere Projekte ohne dieses Feld korrekt als bidirektionale Anlage.
    /// </summary>
    public Lueftungstool.Wpf.Models.AnlagenArt AnlagenArt { get; set; }

    /// <summary>Show occupant load overlay in the h-x diagram.</summary>
    public bool HxShowOccupantLoad { get; set; }

    /// <summary>
    /// Luftaufbereitungsgerät: Gehäuse-Rechteck im Schema (Position/Grösse, frei ziehbar).
    /// GeraetWidth == 0 bedeutet "noch nicht gesetzt" → wird beim Laden um die Apparatekette gelegt.
    /// GeraetRahmenVisible-Default true, damit ältere Projekte den Rahmen anzeigen.
    /// </summary>
    public bool GeraetRahmenVisible { get; set; } = true;
    public double GeraetX { get; set; }
    public double GeraetY { get; set; }
    public double GeraetWidth { get; set; }
    public double GeraetHeight { get; set; }

    public List<DeviceDto> Devices { get; set; } = new();
    public List<DeviceDto> GlobalSoundDevices { get; set; } = new();
    public List<DeviceDto> ManualSoundDevices { get; set; } = new();
    public double SoundGrenzwert { get; set; }
    public SoundRoomDto? SoundRoom { get; set; }
    /// <summary>
    /// Eigene Reihenfolge der Schallkette je Strang (Schlüssel AUL/ZUL/ABL/FOL, Werte = Apparate-IDs
    /// vom Gerät weg). Fehlt der Strang, gilt die Reihenfolge aus dem Schema. null = Projekt aus
    /// der Zeit vor der eigenen Reihenfolge.
    /// </summary>
    public Dictionary<string, List<int>>? SoundOrder { get; set; }
    public DuctLossDto? DuctLoss { get; set; }

    // Floor Plan (Feature 5) — Grundriss-Hinterlegung im Schema-Canvas.
    // Persistiert wird nur der Datei-Pfad + Darstellungsparameter; die Geometrie
    // wird beim Laden aus der DXF re-importiert (SchemaViewModel.RestoreFloorPlan).
    public string? FloorPlanDxfPath { get; set; }
    public double FloorPlanScale { get; set; } = 1.0;
    public double FloorPlanOffsetX { get; set; }
    public double FloorPlanOffsetY { get; set; }
    public double FloorPlanOpacity { get; set; } = 0.3;
    public bool FloorPlanVisible { get; set; } = true;

    // Eingaben der energetischen Bewertung
    public double EnergyOperatingHoursPerA { get; set; } = 6000;
    // Heizgradtage des Standorts in Kd/a (Eingabe des Anwenders); null = älteres Projekt ohne diese Angabe
    public double? EnergyHdd_KdPerA { get; set; }
    // Nur noch zum Lesen älterer Projekte: Ventilator- und Motorwirkungsgrad galten für beide
    // Ventilatoren. Heute trägt jeder Ventilator im Schema seinen Gesamtwirkungsgrad.
    public double EnergyEtaFanPercent { get; set; } = 65;
    public double EnergyEtaMotorPercent { get; set; } = 90;
    // true = Projekt mit einem Gesamtwirkungsgrad je Ventilator (am Ventilator im Schema).
    // false = älteres Projekt: Sein bisheriger Wirkungsgrad (Ventilator × Motor) bleibt als
    // eigener Wert der Energiebewertung erhalten, damit sich kein Ergebnis still ändert.
    public bool EnergyEtaJeVentilator { get; set; }
    // Eigene Werte der Energiebewertung anstelle der übernommenen (Volumenstrom aus der Anlage,
    // Gesamtdruck aus dem Druckverlust-Tab, Rückwärmzahl von der WRG); null = der Wert wird übernommen
    public double? EnergyOwnVdotSupply_m3h { get; set; }
    public double? EnergyOwnVdotExhaust_m3h { get; set; }
    public double? EnergyOwnDpSupply_Pa { get; set; }
    public double? EnergyOwnDpExhaust_Pa { get; set; }
    public double? EnergyOwnWrgEpsT_Percent { get; set; }
    // Eigener Gesamtwirkungsgrad je Ventilator anstelle des Werts am Ventilator im Schema
    public double? EnergyOwnEtaSupply_Percent { get; set; }
    public double? EnergyOwnEtaExhaust_Percent { get; set; }
    public bool ReglNachtAuskuehlung { get; set; }
    public bool ReglCo2Steuerung { get; set; }
    public bool ReglVav { get; set; }
    public bool ReglKvr { get; set; }
    public bool ReglWrgSteuerung { get; set; }
    public bool ReglFrostschutzSteuerung { get; set; }
    public bool ReglBedarfsgefuehrt { get; set; }
    public bool ReglAnwesenheit { get; set; }
    /// <summary>Betriebsart der Anlage; <c>null</c> = nicht gewählt (auch bei Dateien ohne diese Angabe).</summary>
    public string? ReglBetriebsart { get; set; }
    public bool ReglBrandfall { get; set; }
    public bool ReglFreigabeNachlauf { get; set; }
    /// <summary>Room link connections displayed in the schema for this Anlage.</summary>
    public List<RoomLinkDto> RoomLinks { get; set; } = new();
    /// <summary>IO points placed in the schema for this Anlage.</summary>
    public List<IoPointDto> IoPoints { get; set; } = new();
    /// <summary>Von Hand verschobene Regler der Regelkreise; null = alle auf ihrem selbsttätigen Platz.</summary>
    public List<RegelkreisOffsetDto>? RegelkreisOffsets { get; set; }
    /// <summary>
    /// Tags of IO list entries that were deactivated because their linked schema IO point was deleted.
    /// Preserved across saves so the deactivated state survives project reloads.
    /// </summary>
    public List<string> DeactivatedIoEntryTags { get; set; } = new();
    /// <summary>
    /// Manual overrides for generated IO list entries.
    /// Keyed by IoEntry stable ID; applied on top of each regeneration cycle.
    /// </summary>
    public List<IoPointOverrideDto> IoPointOverrides { get; set; } = new();
    /// <summary>
    /// IO entries added manually by the user (not generated from the control concept).
    /// </summary>
    public List<ManualIoEntryDto> ManualIoEntries { get; set; } = new();
    /// <summary>
    /// Manual overrides for generated Funktionsbeschrieb text blocks.
    /// Matched by SectionKey; applied on top of each generation cycle.
    /// </summary>
    public List<TextBlockOverrideDto> TextBlockOverrides { get; set; } = new();

    /// <summary>
    /// Manually added Funktionsbeschrieb chapters (unified document).
    /// <c>null</c> for project files that pre-date the unified document.
    /// </summary>
    public List<ManualTextBlockDto>? ManualTextBlocks { get; set; }

    /// <summary>
    /// Per-Anlage control-concept definition (Funktion &amp; Regelung).
    /// <para>
    /// Stores user-editable values that are not derivable from the schema state,
    /// such as setpoints, startup logic, and frost-protection strategy.
    /// </para>
    /// <para>
    /// <c>null</c> for old project files that pre-date this field; in that case the
    /// control concept is derived entirely from the legacy <c>ReglXxx</c> flags and
    /// device inventory via <c>SchemaToControlConceptMapper</c>.
    /// </para>
    /// </summary>
    public ControlConceptDefinition? ControlConcept { get; set; }
}

/// <summary>
/// Persistence DTO for a single room connection symbol in the schema.
/// Volumenstrom is NOT stored here – it is read live from the room book via RoomId.
/// </summary>
public sealed class RoomLinkDto
{
    /// <summary>Stable unique identifier for this link (one room can have multiple links per medium).</summary>
    public string Id { get; set; } = "";
    /// <summary>Reference to the room in the room book.</summary>
    public string RoomId { get; set; } = "";
    /// <summary>Air stream direction of this connection.</summary>
    public Medium Medium { get; set; } = Medium.Zuluft;
    /// <summary>Horizontal position of the symbol on the schema canvas.</summary>
    public double X { get; set; }
}

/// <summary>
/// Persistence DTO for an IO point placed in the schema.
/// </summary>
public sealed class IoPointDto
{
    /// <summary>Unique identifier of the IO point.</summary>
    public Guid Id { get; set; }
    /// <summary>Display name of the IO point.</summary>
    public string Name { get; set; } = "";
    /// <summary>Functional type of the IO point.</summary>
    public Lueftungstool.Wpf.Models.IoPointType Type { get; set; }
    /// <summary>Reference to the attached schema component (device).</summary>
    public Guid? AttachedComponentId { get; set; }
    /// <summary>Integer ID of the schema device this IO point is visually attached to.</summary>
    public int? AttachedSchemaDeviceId { get; set; }
    /// <summary>Placement of the IO point relative to its attached device.</summary>
    public Lueftungstool.Wpf.Models.IoPlacement Placement { get; set; } = Lueftungstool.Wpf.Models.IoPlacement.Above;
    /// <summary>Signal type: AI, AO, DI, or DO.</summary>
    public string SignalType { get; set; } = "";
    /// <summary>Engineering unit (e.g. "°C", "Pa", "%").</summary>
    public string Unit { get; set; } = "";
    /// <summary>Whether this IO point is required for the functional description.</summary>
    public bool IsRequiredForFunction { get; set; }
    /// <summary>Optional reference to a logical IoEntry for I/O lists and MSRL reports.</summary>
    public Guid? IoEntryReferenceId { get; set; }
    /// <summary>Function description of the IO point (e.g., "Regelgrösse Zulufttemperatur").</summary>
    public string Funktion { get; set; } = "";

    /// <summary>
    /// When <see langword="true"/>, the user has manually dragged this IO point and
    /// <see cref="ManualOffsetX"/>/<see cref="ManualOffsetY"/> apply on top of the auto-layout anchor.
    /// Nullable/additive → no migration needed for older project files.
    /// </summary>
    public bool? HasManualPosition { get; set; }
    /// <summary>Manual horizontal offset relative to the auto-computed anchor position.</summary>
    public double? ManualOffsetX { get; set; }
    /// <summary>Manual vertical offset relative to the auto-computed anchor position.</summary>
    public double? ManualOffsetY { get; set; }
}

/// <summary>Versatz eines von Hand verschobenen Reglers gegenüber seinem selbsttätigen Platz im Schema.</summary>
public sealed class RegelkreisOffsetDto
{
    /// <summary>Schlüssel des Regelkreises, z. B. «Zulufttemperatur».</summary>
    public string Key { get; set; } = "";
    public double OffsetX { get; set; }
    public double OffsetY { get; set; }
}

/// <summary>
/// Persistence DTO for a manual override applied to a generated <see cref="Lueftungstool.Wpf.Models.IoEntry"/>.
/// </summary>
public sealed class IoPointOverrideDto
{
    /// <summary>Stable ID of the IoEntry this override targets.</summary>
    public Guid SourceId { get; set; }
    /// <summary>Overridden tag / address label. <c>null</c> = keep generated value.</summary>
    public string? Tag { get; set; }
    /// <summary>Overridden functional description. <c>null</c> = keep generated value.</summary>
    public string? Bezeichnung { get; set; }
    /// <summary>Overridden engineering unit. <c>null</c> = keep generated value.</summary>
    public string? Einheit { get; set; }
    /// <summary>Overridden remark / comment. <c>null</c> = keep generated value.</summary>
    public string? Bemerkung { get; set; }
    /// <summary>Overridden signal type string (AI/AO/DI/DO). <c>null</c> = derive from entry.</summary>
    public string? SignalType { get; set; }
    /// <summary>When <c>true</c>, the generated entry is suppressed from the effective IO list.</summary>
    public bool IsDeactivated { get; set; }
}

/// <summary>
/// Persistence DTO for a manually added IO entry (not generated from the control concept).
/// </summary>
public sealed class ManualIoEntryDto
{
    public Guid Id { get; set; }
    public string Tag { get; set; } = "";
    public string Bezeichnung { get; set; } = "";
    public string IoTyp { get; set; } = "DI";
    public string Kategorie { get; set; } = "Sensor";
    public string Apparat { get; set; } = "";
    public string Einheit { get; set; } = "";
    public string Bemerkung { get; set; } = "";
}

/// <summary>
/// Persistence DTO for a manual override applied to a generated
/// <see cref="Lueftungstool.Wpf.Models.FunctionTextBlock"/>.
/// </summary>
public sealed class TextBlockOverrideDto
{
    /// <summary>SectionKey of the target text block (e.g. "Fan", "Safety.Frost").</summary>
    public string SectionKey { get; set; } = "";
    /// <summary>Overridden heading text. <c>null</c> = keep generated value.</summary>
    public string? Heading { get; set; }
    /// <summary>Overridden content text. <c>null</c> = keep generated value.</summary>
    public string? Content { get; set; }
    /// <summary>When <c>true</c>, the generated block is suppressed from the output.</summary>
    public bool IsDeactivated { get; set; }
    /// <summary>Generated content snapshot at override time (stale detection). <c>null</c> for legacy data.</summary>
    public string? GeneratedContentBaseline { get; set; }
    /// <summary>Generated heading snapshot at override time (stale detection). <c>null</c> for legacy data.</summary>
    public string? GeneratedHeadingBaseline { get; set; }
}

/// <summary>
/// Persistence DTO for a manually added Funktionsbeschrieb chapter
/// (not derived from the generator; SectionKey has the "Manual." prefix).
/// </summary>
public sealed class ManualTextBlockDto
{
    public string SectionKey { get; set; } = "";
    public string Heading { get; set; } = "";
    public string Content { get; set; } = "";
    public int SortOrder { get; set; }
}

/// <summary>
/// Persistence DTO for a single entry in the per-Anlage component registry
/// (<see cref="AnlageDto.PlantComponentRegistry"/>).
/// </summary>
public sealed class PlantComponentEntryDto
{
    /// <summary>Stable unique identifier for this registry entry.</summary>
    public Guid Id { get; set; }
    /// <summary>Short name / label for the component (e.g. "Zuluftventilator").</summary>
    public string Name { get; set; } = "";
    /// <summary>Optional longer designation used in document output.</summary>
    public string Bezeichnung { get; set; } = "";
    /// <summary>Functional type of the component.</summary>
    public PlantComponentType Typ { get; set; }
    /// <summary>Origin source of this entry (schema-derived, control-concept-derived, or manual).</summary>
    public PlantComponentSource Source { get; set; } = PlantComponentSource.Manual;
    /// <summary>Optional reference to the schema device this entry was derived from.</summary>
    public Guid? SchemaDeviceId { get; set; }
    /// <summary>Nummer des Apparats im Schema, von dem der Eintrag stammt.</summary>
    public int? SchemaApparatId { get; set; }
    /// <summary>Luftstrang des Apparats im Schema.</summary>
    public string? Luftstrang { get; set; }
    /// <summary>Optional reference to the room this entry was derived from (for room-book-derived entries).</summary>
    public string? RoomId { get; set; }
    /// <summary>Whether this component is relevant for the Funktionsbeschrieb document module.</summary>
    public bool RelevantForFunktionsbeschrieb { get; set; }
    /// <summary>Whether this component is relevant for the Wartungsdokument module.</summary>
    public bool RelevantForWartungsdokument { get; set; }
    /// <summary>Whether this component is relevant for the Inbetriebnahme module.</summary>
    public bool RelevantForInbetriebnahme { get; set; }
    /// <summary>Whether the entry was proposed automatically rather than added by the user.</summary>
    public bool IsAutoSuggested { get; set; }
    /// <summary>Human-readable description of how / why this entry was added.</summary>
    public string Herkunft { get; set; } = "";
    /// <summary>Optional label used specifically in document output, overriding Name when non-empty.</summary>
    public string DokumentBezeichnung { get; set; } = "";
    /// <summary>
    /// Whether the entry is active and participates in document modules and re-generation logic.
    /// Defaults to <c>true</c>; older project files that do not contain this field will deserialise
    /// to <c>true</c> so existing entries remain fully active after migration.
    /// </summary>
    public bool IsActive { get; set; } = true;
    /// <summary>
    /// Whether the entry is explicitly suppressed from all document output.
    /// Defaults to <c>false</c>; older project files deserialise to <c>false</c>.
    /// </summary>
    public bool IsSuppressed { get; set; }
    /// <summary>
    /// Indicates whether the effective maintenance interval was derived automatically
    /// (<see cref="MaintenanceIntervalSource.Auto"/>) or set by the user
    /// (<see cref="MaintenanceIntervalSource.Manual"/>).
    /// Defaults to <see cref="MaintenanceIntervalSource.Auto"/> for backward compatibility.
    /// </summary>
    public MaintenanceIntervalSource MaintenanceIntervalSource { get; set; } = MaintenanceIntervalSource.Auto;
    /// <summary>
    /// The effective maintenance interval that is actually used.
    /// When <see cref="MaintenanceIntervalSource"/> is <see cref="MaintenanceIntervalSource.Manual"/>
    /// this holds the user-defined override; otherwise the value is recomputed from
    /// <see cref="Typ"/> on restore and this field is ignored.
    /// </summary>
    public string? EffectiveMaintenanceInterval { get; set; }
}

/// <summary>
/// Serializable DTO for a MaterialPosition.
/// Used to persist manually added material positions.
/// </summary>
public sealed class MaterialPositionDto
{
    public Guid Id { get; set; }
    public MaterialSourceType SourceType { get; set; }
    public string? SourceReference { get; set; }
    public string Category { get; set; } = "";
    public string? SubCategory { get; set; }
    public string Designation { get; set; } = "";
    public double Quantity { get; set; }
    public string Unit { get; set; } = "";
    public string? DimensionText { get; set; }
    public string? Medium { get; set; }
    public string? Manufacturer { get; set; }
    public string? TypeCode { get; set; }
    public string? ArticleNumber { get; set; }
    public string? Remarks { get; set; }
    public string? AnlageId { get; set; }
    public string? RoomId { get; set; }
}

// ── Floor Plan (Grundriss) DTOs ─────────────────────────────────────────────

public sealed class FloorPlanDataDto
{
    public double OriginalWidthMm { get; set; }
    public double OriginalHeightMm { get; set; }

    /// <summary>Beim Import gewählte Einheiten-Skalierung (DXF-Einheit → mm).</summary>
    public double UnitScaleToMm { get; set; } = 1.0;

    public List<FloorPlanLineDto> Lines { get; set; } = new();
    public List<FloorPlanTextDto> Texts { get; set; } = new();
    public List<FloorPlanRoomDto> Rooms { get; set; } = new();
}

public sealed class FloorPlanLineDto
{
    public double X1 { get; set; }
    public double Y1 { get; set; }
    public double X2 { get; set; }
    public double Y2 { get; set; }
    public string Layer { get; set; } = "";
}

public sealed class FloorPlanTextDto
{
    public double X { get; set; }
    public double Y { get; set; }
    public string Content { get; set; } = "";
    public double Height { get; set; }
    public string Layer { get; set; } = "";
}

public sealed class FloorPlanRoomDto
{
    public string RoomId { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Nutzung { get; set; }
    public double AreaM2 { get; set; }
    public List<FloorPlanPointDto> Polygon { get; set; } = new();
}

public sealed class FloorPlanPointDto
{
    public double X { get; set; }
    public double Y { get; set; }
}

/// <summary>Eingaben des Reiters «WRG-Vergleich» – Texte, wie sie in den Feldern stehen.</summary>
public sealed class WrgVergleichDto
{
    public string? OutdoorTemp_C { get; set; }
    public string? OutdoorRh_Percent { get; set; }
    public string? ExhaustTemp_C { get; set; }
    public string? ExhaustRh_Percent { get; set; }
    public string? Altitude_m { get; set; }
    public string? TargetRoomTemp_C { get; set; }
    public List<WrgSzenarioDto> Szenarien { get; set; } = new();
}

/// <summary>Ein Szenario des WRG-Vergleichs.</summary>
public sealed class WrgSzenarioDto
{
    public string? Name { get; set; }
    public string? SensibleEfficiency { get; set; }
    public string? LatentEfficiency { get; set; }
    public bool IsEnabled { get; set; } = true;
}
