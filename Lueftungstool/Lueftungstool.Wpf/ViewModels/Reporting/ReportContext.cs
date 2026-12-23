using Lueftungstool.Core.Domain.Tender;
using Lueftungstool.Core.Loads;
using Lueftungstool.Core.PressureLoss;
using Lueftungstool.Wpf.Factories;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services;
using Lueftungstool.Wpf.Settings;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Lueftungstool.Wpf.ViewModels.Reporting;

public sealed record ReportContext(
    DateTime CreatedAt,
    string ProjectTitle,
    string AnlageName,
    string AnlagenNummer,
    string AnlagenBezeichnung,
    string GebaeudeBereich,
    double Anlagenhoehe_m,
    double Volumenstrom_m3h,
    string AnlagenStandort,
    string KlimaStation,
    DuctLossSnapshot DuctLoss,
    SoundReportSnapshot Sound,
    byte[]? SchemaSnapshotPng,
    RoomBookSnapshot RoomBook,
    byte[]? HxSnapshotPngSummer,
    byte[]? HxSnapshotPngWinter,
    string FirmaName,
    string BearbeiterName,
    string Adresse,
    string LogoPfad,
    IReadOnlyList<MaterialauszugSnapshot> Materialauszug,
    MsrlSnapshot Msrl,
    ApparatedatenSnapshot? Apparatedaten = null,
    TemperaturenSnapshot? Temperaturen = null,
    HydraulicBalancingSnapshot? HydraulicBalancing = null,
    TenderSnapshot? Tender = null,
    PruefberichtSnapshot? Pruefbericht = null,
    string Phone = "",
    string Email = "",
    InbetriebnahmeSnapshot? Inbetriebnahme = null,
    WartungsdokumentSnapshot? Wartungsdokument = null,
    EnergieSnapshot? Energie = null,
    WirtschaftlichkeitSnapshot? Wirtschaftlichkeit = null,
    IReadOnlyList<RevisionSnapshot>? Revisionen = null,
    LeitungsnetzReportSnapshot? Leitungsnetz = null,
    VorblaetterSnapshot? Vorblaetter = null,
    // Volumenstrom je Luftseite; null = nicht getrennt angegeben (dann gilt Volumenstrom_m3h).
    double? SupplyVdot_m3h = null,
    double? ExtractVdot_m3h = null,
    // Luftseiten der Anlage: «nur Zuluft» und «nur Abluft» haben nur eine.
    bool HasSupplyAir = true,
    bool HasExhaustAir = true)
{
    /// <summary>
    /// Creates a <see cref="ReportContext"/> for an explicitly specified Anlage.
    /// <para>
    /// All plant-specific data (schema, IoList, sound, duct loss) is read from
    /// <paramref name="anlage"/> rather than from the currently active schema in
    /// the global ViewModel, enabling reproducible per-Anlage report generation
    /// and batch output across multiple plants.
    /// </para>
    /// </summary>
    /// <param name="anlage">The per-Anlage ViewModel that owns all plant-specific data.</param>
    /// <param name="projectInfo">Project-wide identification and sizing data.</param>
    /// <param name="rooms">Project-level room book.</param>
    /// <param name="schemaSnapshotPng">Optional PNG snapshot of the schema canvas.</param>
    /// <param name="hxSummer">Optional PNG snapshot of the HX summer diagram.</param>
    /// <param name="hxWinter">Optional PNG snapshot of the HX winter diagram.</param>
    public static ReportContext FromAnlage(
        AnlageContentVm anlage,
        AnlagenInfoViewModel projectInfo,
        RoomsViewModel rooms,
        byte[]? schemaSnapshotPng = null,
        byte[]? hxSummer = null,
        byte[]? hxWinter = null)
        => ReportContextFactory.CreateForAnlage(anlage, projectInfo, rooms, schemaSnapshotPng, hxSummer, hxWinter);

    /// <summary>
    /// Creates a <see cref="ReportContext"/> using the currently active Anlage,
    /// delegating to <see cref="FromAnlage"/> for a consistent, explicit per-Anlage context.
    /// <para>
    /// New code should prefer <see cref="FromAnlage"/> for reproducible, tab-independent output.
    /// This method will throw <see cref="InvalidOperationException"/> if no Anlage tabs exist.
    /// </para>
    /// </summary>
    /// <exception cref="InvalidOperationException">Thrown when no Anlage tabs exist in the project.</exception>
    public static ReportContext From(MainViewModel vm, byte[]? schemaSnapshotPng = null, byte[]? hxSummer = null, byte[]? hxWinter = null)
    {
        // Prefer an explicit per-Anlage context over the implicit active-schema proxy
        // so that output is not coupled to whichever tab happens to be selected.
        var anlage = vm.SelectedTopLevelTab as AnlageContentVm
            ?? vm.TopLevelTabs.OfType<AnlageContentVm>().FirstOrDefault();

        if (anlage != null)
            return FromAnlage(anlage, vm.AnlagenInfo, vm.Rooms, schemaSnapshotPng, hxSummer, hxWinter);

        // No Anlage tabs exist – fail with a clear diagnostic error instead of silent fallback.
        // Under normal circumstances this should never happen because SystemSizingViewModel
        // automatically creates a default Anlage ("Anlage 1") during initialization.
        throw new InvalidOperationException(
            "Report-Erzeugung erfordert mindestens eine Anlage. " +
            "Bitte erstellen Sie zunächst eine Anlage im Projekt. " +
            "Falls diese Fehlermeldung nach dem Projektstart erscheint, " +
            "liegt möglicherweise ein Initialisierungsproblem vor.");
    }
}

/// <summary>
/// Projektweiter Prüfbericht-Schnappschuss (zentrale Plausibilitäts-Checks).
/// Inhalt ist bewusst projektweit — in kombinierten Berichten wird der Block
/// genau einmal global gerendert, nicht pro Anlage.
/// </summary>
public sealed record PruefberichtSnapshot(
    IReadOnlyList<PruefEintragSnapshot> Eintraege,
    DateTime ErstelltAm
);

public sealed record PruefEintragSnapshot(
    string Severity,
    string Kategorie,
    string Quelle,
    string Titel,
    string Meldung
);

/// <summary>
/// Schnappschuss des Bereichs «Wartungsdokument»: Kopfangaben und die dort angekreuzten
/// Apparate mit ihren Zusatzangaben.
/// </summary>
public sealed record WartungsdokumentSnapshot(
    string Intervall,
    string VerantwortlicheStelle,
    string DatumRevisionsstand,
    IReadOnlyList<WartungsApparatSnapshot> Apparate
);

/// <summary>Ein Apparat des Wartungsdokuments mit seinen Arbeiten und Prüfpunkten.</summary>
public sealed record WartungsApparatSnapshot(
    string Name,
    string TypLabel,
    string Bezeichnung,
    string Einbauort,
    string Luftstrang,
    string Zugaenglichkeit,
    IReadOnlyList<string> Arbeiten,
    string Intervall,
    IReadOnlyList<string> Pruefpunkte,
    IReadOnlyList<string> Sicherheitshinweise
);

/// <summary>
/// Schnappschuss der erfassten Inbetriebnahme-Daten (Messprotokoll).
/// <c>Messpunkte</c> leer = noch nichts erfasst → der PDF-Block rendert das
/// Blanko-Formular zum Ausfüllen vor Ort (bisheriges Verhalten).
/// </summary>
public sealed record InbetriebnahmeSnapshot(
    string Pruefer,
    string DatumMessung,
    string AuftragNummer,
    string MaengelListe,
    IReadOnlyList<MesspunktSnapshot> Messpunkte,
    int AnzahlInOrdnung,
    int AnzahlAbweichungen,
    int AnzahlMaengel
);

/// <summary>Eine Messprotokoll-Zeile (Soll/Ist/Einreguliert + Status).</summary>
public sealed record MesspunktSnapshot(
    int Nr,
    string Bezeichnung,
    string MesspunktOrt,
    string Einheit,
    string SollWert,
    string IstWert,
    string EinreguliertWert,
    string StatusLabel,
    string Bemerkung
);

/// <summary>
/// Schnappschuss der energetischen Bewertung einer Anlage (Tab „Energie" im
/// Druckverlust-Bereich): WRG-Wärmerückgewinnung, Ventilatorenergie, SFP je Ventilator,
/// Vergleich der Rückwärmzahl mit dem Richtwert.
/// Vereinfachtes Gradtagzahl-Verfahren — Grobbewertung, kein Normnachweis.
/// </summary>
/// <param name="SfpValue_WPerM3s">Anlagenkennwert: Leistung beider Ventilatoren je grösserem Volumenstrom.</param>
/// <param name="SfpSupply">Wert des Zuluftventilators als Text; "–" ohne Ventilator.</param>
/// <param name="SfpExhaust">Wert des Abluftventilators als Text; "–" ohne Ventilator.</param>
/// <param name="WrgTargetMet">Rückwärmzahl erreicht den eigenen Richtwert; ohne Richtwert false.</param>
/// <param name="WrgTargetRemark">Klartext zum Vergleich mit dem Richtwert.</param>
public sealed record EnergieSnapshot(
    double OperatingHoursPerA,
    double Hdd_KdPerA,
    // Gesamtwirkungsgrad je Ventilator in % (Ventilator × Motor × Antrieb); 0 = Luftseite fehlt
    double EtaSupplyPercent,
    double EtaExhaustPercent,
    bool WrgEnabled,
    string WrgTyp,
    double WrgEfficiencyPercent,
    double HeatingEnergySaved_kWhPerA,
    double FanEnergy_kWhPerA,
    double SfpValue_WPerM3s,
    string SfpSupply,
    string SfpExhaust,
    bool WrgTargetMet,
    string WrgTargetRemark,
    // Volumenstrom und Gesamtdruck je Luftseite, mit denen gerechnet wurde (leer = nicht angegeben)
    string Basis = "",
    // Für den WRG-Typ ist ein eigener Richtwert hinterlegt (sonst gibt es kein «erreicht / nicht erreicht»)
    bool WrgTargetDefined = false,
    // Eigene Werte, die eine Übernahme aus anderen Programmteilen ersetzen (leer = alles übernommen)
    string EigeneWerte = ""
);

/// <summary>
/// Projektweiter Wirtschaftlichkeits-Schnappschuss (Tab „Wirtschaftlichkeit"):
/// Nutzerpreise + LCC-Ergebnisse je Anlage und Projekt-Gesamtwerte.
/// In kombinierten Berichten wird der Block genau einmal global gerendert.
/// </summary>
public sealed record WirtschaftlichkeitSnapshot(
    double StrompreisChfPerKwh,
    double WaermepreisChfPerKwh,
    int BetrachtungszeitraumJahre,
    double WrgMehrinvestitionChf,
    IReadOnlyList<WirtschaftlichkeitRowSnapshot> Rows,
    double TotalStromkostenChfPerA,
    double TotalEinsparungChfPerA,
    double TotalLccChf,
    double? AmortisationJahre,
    // Stromkosten für den Druckverlust der WRG; die Amortisation rechnet mit der Einsparung abzüglich dieser Kosten
    double TotalWrgStromkostenChfPerA = 0
);

/// <summary>Eine Wirtschaftlichkeits-Zeile (eine Anlage).</summary>
public sealed record WirtschaftlichkeitRowSnapshot(
    string AnlageName,
    double StromkostenChfPerA,
    double EinsparungChfPerA,
    double LccChf
);

/// <summary>
/// Eine Zeile des Revisionsverzeichnisses (Planungsstand A/B/C …).
/// Wird auf dem Berichts-Deckblatt gerendert, damit nachvollziehbar ist,
/// welcher Planungsstand dem Nachweis zugrunde liegt.
/// </summary>
public sealed record RevisionSnapshot(
    string Index,
    string Datum,
    string Bearbeiter,
    string Aenderung
);

/// <summary>
/// Schnappschuss des Leitungsnetz-Tabs (1-Strich auf dem Grundriss):
/// berechnete Teilstrecken und Stränge inkl. massgebendem Strang.
/// </summary>
public sealed record LeitungsnetzReportSnapshot(
    string SummaryText,
    IReadOnlyList<LeitungsnetzTeilstreckeSnapshot> Teilstrecken,
    IReadOnlyList<LeitungsnetzStrangSnapshot> Straenge,
    string Annahmen = ""
);

public sealed record LeitungsnetzTeilstreckeSnapshot(
    string Id,
    string Dimension,
    double LengthM,
    double Vdot_m3h,
    double VelocityMps,
    double DpPa,
    bool IsMassgebend
);

public sealed record LeitungsnetzStrangSnapshot(string Text, bool IsMassgebend);

// -------------------- Vorblätter (Ausschreibung, projektweit) --------------------

/// <summary>
/// Schnappschuss der projektweiten Vorblätter zur Ausschreibung
/// (Submissions-Vorblatt). Enthält nur exportierte Kapitel (<c>IsIncluded</c>)
/// mit gefüllten, exportierten Feldern; leere Kapitel entfallen komplett.
/// In kombinierten Berichten wird der Block genau einmal global gerendert.
/// </summary>
public sealed record VorblaetterSnapshot(
    IReadOnlyList<VorblattKapitelSnapshot> Kapitel,
    VorblattKostenSnapshot? Kosten = null
);

/// <summary>Kapitel-Art für das PDF-Layout (Titelblatt/Standard/Anlagen-Sektionen).</summary>
public enum VorblattKapitelArtSnapshot
{
    Standard,
    Titelblatt,
    AnlagenBeschriebe
}

/// <summary>Ein Vorblatt-Kapitel für die PDF-Ausgabe.</summary>
public sealed record VorblattKapitelSnapshot(
    string Title,
    string GroupTitle,
    VorblattKapitelArtSnapshot Art,
    IReadOnlyList<VorblattFeldSnapshot> Felder
);

/// <summary>Ein gefülltes Vorblatt-Feld (wirksamer Text, ggf. manuell übersteuert).</summary>
public sealed record VorblattFeldSnapshot(
    string Key,
    string Label,
    string Text,
    bool IsMultiline
);

/// <summary>Kostenzusammenstellung: generierte BKP-Blöcke mit Preis-Ausfülllinien.</summary>
public sealed record VorblattKostenSnapshot(
    string Vorbemerkung,
    IReadOnlyList<VorblattKostenBlockSnapshot> Bloecke
);

/// <summary>Ein BKP-Block der Kostenzusammenstellung (eine Anlage).</summary>
public sealed record VorblattKostenBlockSnapshot(
    string Title,
    IReadOnlyList<string> Subpositionen,
    string TotalLabel
);

public sealed record DuctLossSnapshot(
    IReadOnlyList<DuctRow> Supply,
    IReadOnlyList<DuctRow> Exhaust,
    double TotalSupplyPa,
    double TotalExhaustPa,
    // Aufteilung des Gesamtdrucks: Kanalnetz (Δp ext.) und Apparate inkl. WRG.
    // Total = Network + Device, unabhängig davon, ob die Apparate-Zeilen gezeigt werden.
    double NetworkSupplyPa = 0,
    double NetworkExhaustPa = 0,
    double DeviceSupplyPa = 0,
    double DeviceExhaustPa = 0,
    // Parallele Stränge: Im Gesamtdruck zählt nur der ungünstigste (leer = keine)
    string StrangHinweisSupply = "",
    string StrangHinweisExhaust = ""
);

public sealed record DuctRow(
    int Nr,
    string Label,
    DuctItemType ItemType,
    double Vdot_m3h,
    double Width_m,
    double Height_m,
    double Diameter_m,
    double Roughness_mm,
    double Length_m,
    double ZetaSum,
    double DeviceDp_Pa,
    double? Area_m2,
    double? Dh_m,
    double? w_mps,
    double? pDyn_Pa,
    double? Re,
    double? Lambda,
    double? dpPerM_PaPerM,
    double? dpR_Pa,
    double? dpZeta_Pa,
    double? dpTot_Pa,
    double? sumDp_Pa,
    bool IsAuto,
    // Zeile eines parallelen Strangs: zählt nicht im Gesamtdruck
    bool Parallel = false
);

// -------------------- Raumbuch --------------------

public sealed record RoomBookSnapshot(
    IReadOnlyList<RoomRowSnapshot> Rows,
    double Total_qV_Prov_m3h,
    double Total_qV_Rounded10_m3h,
    // Welche Räume aufgeführt sind (die der Anlage oder – ohne Zuordnung – alle des Projekts)
    string Hinweis = ""
);

public sealed record RoomRowSnapshot(
    string Name,
    string Nutzung,
    double ANR_m2,
    int Persons,
    RoomAirQualityCategory AirQualityCategory,
    double qV_e_ANR_m3h,
    double qV_e_P_m3h,
    double qV_e_C_m3h,
    double qV_Prov_m3h,
    double qV_Rounded10_m3h,
    // Hygienic airflow results
    double V_AUL_hyg_m3h,
    double V_ZUL_hyg_m3h,
    string HygienicMethodLabel,
    // Nennt den massgebenden Ansatz, wenn er nicht in den Spalten steht (Feuchtelast, Luftwechsel-Vorgabe)
    string Bemerkung = "",
    // false = Luftmengen stehen direkt am Raum; die RLQ-Stufe gilt dann nicht
    bool NachStufe = true
);

// -------------------- MSRL --------------------

public sealed record MsrlSnapshot(
    IReadOnlyList<IoEntrySnapshot> IoEntries,
    IReadOnlyList<OperatingStageSnapshot> OperatingStages,
    string FunktionsSequenzen,
    FanSequenceSnapshot? FanSequence = null,
    // Block-basierter Funktionsbeschrieb (generiert + Overrides gemergt) — alleinige PDF-Quelle.
    IReadOnlyList<FunctionBlockSnapshot>? FunctionBlocks = null
);

/// <summary>Ein Funktionsbeschrieb-Block (Überschrift + Inhalt) für die PDF-Ausgabe.</summary>
public sealed record FunctionBlockSnapshot(string Heading, string Content);

// -------------------- Fan Sequence --------------------

/// <summary>
/// Snapshot of the generalized fan sequence configuration for report output.
/// Supports CO₂+Stufen, CO₂+Stufenlos, and Druck+Stufenlos modes.
/// </summary>
public sealed record FanSequenceSnapshot(
    string Fuehrungsgroesse,
    string Sequenztyp,
    FanSequenceMode Mode,
    string InputUnit,
    double LinearStart,
    double LinearEnd,
    double MinAirflowSupply_m3h,
    double MaxAirflowSupply_m3h,
    double MinAirflowExtract_m3h,
    double MaxAirflowExtract_m3h,
    double PressureMinPa,
    double PressureMaxPa,
    IReadOnlyList<OperatingStageSnapshot> Stages
);

public sealed record OperatingStageSnapshot(
    int StageNo,
    string Label,
    double LowerBound,
    double UpperBound,
    double SupplyAirflow_m3h,
    double ExtractAirflow_m3h
);

public sealed record IoEntrySnapshot(
    int Nr,
    string Tag,
    string Bezeichnung,
    string IoTyp,
    string Kategorie,
    string Apparat,
    string Bemerkung
);

// -------------------- Apparatedaten --------------------

/// <summary>
/// Top-level snapshot of all schema apparatus data for a single Anlage/season.
/// </summary>
public sealed record ApparatedatenSnapshot(
    string Saisonlabel,
    string Berechnungsstand,
    IReadOnlyList<ApparateMediumSnapshot> Medien
);

/// <summary>
/// Groups apparatus entries by medium/Strang.
/// </summary>
public sealed record ApparateMediumSnapshot(
    string MediumCode,
    IReadOnlyList<ApparatReportSnapshot> Apparate
);

/// <summary>
/// Report-relevant data for a single apparatus.
/// </summary>
public sealed record ApparatReportSnapshot(
    string Id,
    string RefKey,
    string Name,
    string TypLabel,
    bool IsActiveInCurrentSeason,
    bool ActiveSummer,
    bool ActiveWinter,
    bool IncludePressure,
    bool IncludeSound,
    string LinkId,
    string ParamsSummary,
    string StatusText,
    string CondensationWarning,
    double RequiredDpPa,
    AirStateSnapshot? AirStateEntry,
    AirStateSnapshot? AirStateExit,
    IReadOnlyList<ApparatValueSnapshot> InputValues,
    IReadOnlyList<ApparatValueSnapshot> CalculatedValues
);

/// <summary>
/// Snapshot of an air-state point (entry or exit of an apparatus).
/// </summary>
public sealed record AirStateSnapshot(
    double Temperature_C,
    double RelativeHumidity,
    double AbsoluteHumidity_gPerKg,
    double Enthalpy_kJPerKg
);

/// <summary>
/// A single named value (input or calculated) for an apparatus in the report.
/// </summary>
public sealed record ApparatValueSnapshot(
    string FieldId,
    string Label,
    string Unit,
    string FormattedValue
);

// -------------------- Temperaturen --------------------

/// <summary>
/// Top-level snapshot of all air temperature / humidity input points for a single Anlage.
/// </summary>
public sealed record TemperaturenSnapshot(
    TemperatureSeasonSnapshot Sommer,
    TemperatureSeasonSnapshot Winter
);

/// <summary>
/// Air-state entries for one season (summer or winter).
/// </summary>
public sealed record TemperatureSeasonSnapshot(
    string SeasonLabel,
    IReadOnlyList<TemperatureAirStateSnapshot> AirStates
);

/// <summary>
/// A single air-state point (e.g. AUL, ZUL, ABL, FOL) for temperature reporting.
/// All numeric values are nullable to allow partial data (missing inputs are rendered as "—").
/// </summary>
public sealed record TemperatureAirStateSnapshot(
    string Code,
    string Label,
    double? T_C,
    double? Rh_Percent,
    double? X_gPerKg,
    double? H_kJPerKg
);

// -------------------- Hydraulischer Abgleich --------------------

/// <summary>
/// Hydraulischer Abgleich für den Bericht: die Stränge aus dem Druckverlust-Tab (je
/// Luftseite) und die Apparate je Raumanschluss aus dem Schema.
/// </summary>
public sealed record HydraulicBalancingSnapshot(
    IReadOnlyList<HydraulicBranchSnapshot> Branches,
    IReadOnlyList<HydraulicStrangSnapshot>? SupplyStraenge = null,
    IReadOnlyList<HydraulicStrangSnapshot>? ExhaustStraenge = null
);

/// <summary>
/// Ein Strang des hydraulischen Abgleichs, wie ihn der Druckverlust-Tab zeigt.
/// </summary>
public sealed record HydraulicStrangSnapshot(
    string Name,
    string Zeilen,
    double DpTotal_Pa,
    double DpBalance_Pa,
    bool IsIndex,
    bool NeedsThrottling,
    int ThrottleRowNr,
    double RequiredKv,
    double OrificeDiameter_mm,
    double RequiredZeta,
    string Hinweis
);

/// <summary>
/// A single branch result in the hydraulic balancing table.
/// </summary>
public sealed record HydraulicBranchSnapshot(
    string RoomName,
    string Medium,
    double DpStrang_Pa,
    double DpVentil_Pa,
    bool IsCritical
);