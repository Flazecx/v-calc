using Lueftungstool.Core.Acoustics;
using Lueftungstool.Core.Domain.Tender;
using Lueftungstool.Core.Energy;
using Lueftungstool.Core.Parsing;
using Lueftungstool.Core.PressureLoss;
using Lueftungstool.Core.Psychrometrics;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services;
using Lueftungstool.Wpf.Services.Material;
using Lueftungstool.Wpf.Settings;
using Lueftungstool.Wpf.Utilities;
using Lueftungstool.Wpf.ViewModels;
using Lueftungstool.Wpf.ViewModels.Reporting;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Lueftungstool.Wpf.Factories;

/// <summary>
/// Creates a <see cref="ReportContext"/> for a specific Anlage from its explicit data
/// sources, instead of reading from the globally active schema.
/// <para>
/// Project-wide data (Firma, Bearbeiter, Logo) is still read from
/// <see cref="App.CurrentSettings"/>; all plant-specific data is taken exclusively
/// from the provided <paramref name="anlage"/> and <paramref name="projectInfo"/>.
/// This makes batch generation across multiple Anlagen possible and removes the
/// hidden dependency on the currently selected schema in the UI.
/// </para>
/// </summary>
public static class ReportContextFactory
{
    /// <summary>
    /// Baut den projektweiten Prüfbericht-Schnappschuss über alle Anlagen-Tabs
    /// (gleiche Datenquelle wie das Prüfbericht-Panel: ProjektPruefDatenFactory).
    /// Wird vom ReportBuilder einmal pro Lauf erzeugt und per <c>with</c> in die
    /// per-Anlage-Kontexte kopiert.
    /// </summary>
    internal static PruefberichtSnapshot BuildPruefberichtSnapshot(
        IReadOnlyList<AnlageContentVm> anlagen,
        RoomsViewModel rooms,
        AnlagenInfoViewModel anlagenInfo)
    {
        var daten = Services.Pruefung.ProjektPruefDatenFactory.Build(anlagen, rooms, anlagenInfo);
        var befunde = Services.Pruefung.ProjektPruefungService.Build(daten);

        var eintraege = befunde
            .Select(e => new PruefEintragSnapshot(
                e.Severity.ToString(),
                e.Kategorie.ToString(),
                NormalizePdfText(e.Quelle),
                NormalizePdfText(e.Titel),
                NormalizePdfText(e.Meldung)))
            .ToList();

        return new PruefberichtSnapshot(eintraege, DateTime.Now);
    }

    /// <summary>
    /// Nennt den massgebenden Ansatz eines Raums, wenn er in den Spalten des Berichts nicht
    /// vorkommt: Feuchtelast oder Luftwechsel-Vorgabe. Sonst leer.
    /// </summary>
    internal static string RaumBemerkung(RoomRowViewModel r)
    {
        var inSpalten = Math.Max(r.Qv_e_Hyg_m3h, r.Qv_e_C_m3h);
        if (r.Qv_e_Ach_m3h > inSpalten && r.Qv_e_Ach_m3h >= r.Qv_e_X_m3h)
            return $"Luftwechsel-Vorgabe massgebend: {r.Ach_1h:0.##} 1/h × {r.RoomVolume_m3:0.#} m³ = {r.Qv_e_Ach_m3h:0} m³/h";
        if (r.Qv_e_X_m3h > inSpalten)
            return $"Feuchtelast massgebend: {r.Qv_e_X_m3h:0} m³/h";
        return "";
    }

    /// <summary>Length of the octave-band parameter prefixes "lw_" and "il_".</summary>
    private const int OctavePrefixLength = 3;

    /// <summary>
    /// Creates a <see cref="ReportContext"/> for the given <paramref name="anlage"/>.
    /// </summary>
    /// <param name="anlage">
    /// The per-Anlage ViewModel that owns the Schema, AnlageInfo, and all document modules.
    /// </param>
    /// <param name="projectInfo">
    /// Project-wide identification data (Anlagenhoehe, Volumenstrom, Standort, KlimaStation, ProjektName).
    /// </param>
    /// <param name="rooms">
    /// The project-level room book, used to build the Raumbuch section of the report.
    /// </param>
    /// <param name="schemaSnapshotPng">Optional PNG snapshot of the schema canvas.</param>
    /// <param name="hxSummer">Optional PNG snapshot of the HX summer diagram.</param>
    /// <param name="hxWinter">Optional PNG snapshot of the HX winter diagram.</param>
    /// <returns>A fully populated <see cref="ReportContext"/> for the given Anlage.</returns>
    public static ReportContext CreateForAnlage(
        AnlageContentVm anlage,
        AnlagenInfoViewModel projectInfo,
        RoomsViewModel rooms,
        byte[]? schemaSnapshotPng = null,
        byte[]? hxSummer = null,
        byte[]? hxWinter = null)
    {
        var schema = anlage.Schema;
        var anlageName = anlage.Title;

        // --- Druckverlust Snapshot ---
        var ductSnap = BuildDuctLossSnapshot(schema);

        // --- Raumbuch Snapshot: die Räume dieser Anlage ---
        // Ohne Zuordnung (kein Raum der Anlage zugewiesen) erscheinen alle Räume des Projekts,
        // mit einem Hinweis im Kapitel – sonst stünde dort eine Summe, die nicht zur Anlage gehört.
        var alleRaeume = rooms.Rooms.ToList();
        var raeumeDerAnlage = anlage.Anlage.RoomAssignments
            .Where(ra => ra.IsAssigned)
            .Select(ra => ra.Room)
            .ToList();
        var raumQuelle = raeumeDerAnlage.Count > 0 ? raeumeDerAnlage : alleRaeume;
        var raumHinweis = raeumeDerAnlage.Count > 0
            ? (raeumeDerAnlage.Count < alleRaeume.Count
                ? $"Räume dieser Anlage ({raeumeDerAnlage.Count} von {alleRaeume.Count} Räumen des Projekts)."
                : "")
            : (alleRaeume.Count > 0
                ? "Dieser Anlage sind keine Räume zugeordnet – aufgeführt sind alle Räume des Projekts."
                : "");

        var roomRows = raumQuelle
            .Select(r => new RoomRowSnapshot(
                Name: r.Name ?? "",
                Nutzung: r.Nutzung ?? "",
                ANR_m2: r.Area_m2,
                Persons: r.Persons,
                AirQualityCategory: r.AirQualityCategory,
                qV_e_ANR_m3h: r.Qv_e_ANR_m3h,
                qV_e_P_m3h: r.Qv_e_P_P_m3h,
                qV_e_C_m3h: r.Qv_e_C_m3h,
                qV_Prov_m3h: r.QvProv_m3h,
                qV_Rounded10_m3h: r.Qv_m3h,
                // Hygienischer Bedarf, der in die Rechnung eingeht: nach Stufe aus den hinterlegten Raten,
                // bei «Manuell» der grössere Wert aus Fläche und Personen.
                V_AUL_hyg_m3h: r.IsStufenMode ? r.V_AUL_hyg_m3h : r.Qv_e_Hyg_m3h,
                V_ZUL_hyg_m3h: r.IsStufenMode ? r.V_ZUL_hyg_m3h : r.Qv_e_Hyg_m3h,
                HygienicMethodLabel: r.IsStufenMode ? r.HygienicMethodLabel : "Manuell: grösserer Wert aus Fläche und Personen",
                Bemerkung: NormalizePdfText(RaumBemerkung(r)),
                NachStufe: r.IsStufenMode
            ))
            .ToList();

        var roomSnap = new RoomBookSnapshot(
            Rows: roomRows,
            Total_qV_Prov_m3h: roomRows.Sum(x => x.qV_Prov_m3h),
            Total_qV_Rounded10_m3h: roomRows.Sum(x => x.qV_Rounded10_m3h),
            Hinweis: NormalizePdfText(raumHinweis)
        );

        // --- MSRL Snapshot ---
        // Deaktivierte Punkte gehören nicht in den Bericht – wie in der Zählung auf dem
        // Bildschirm und im Schaltschrank.
        var ioRows = schema.IoList
            .Where(e => !e.IsDeactivated)
            .Select(e => new IoEntrySnapshot(
                Nr: e.Nr,
                Tag: e.Tag,
                Bezeichnung: e.Bezeichnung,
                IoTyp: e.IoTyp,
                Kategorie: e.KategorieLabel,
                Apparat: e.Apparat,
                Bemerkung: e.Bemerkung))
            .ToList();

        var operatingStageRows = schema.OperatingStageRows
        .OrderBy(s => s.StageNo)
        .Select(s => new OperatingStageSnapshot(
        StageNo: s.StageNo,
        Label: s.Label,
        LowerBound: s.LowerBound,
        UpperBound: s.UpperBound,
        SupplyAirflow_m3h: s.SupplyAirflow_m3h,
        ExtractAirflow_m3h: s.ExtractAirflow_m3h))
        .ToList();

        // Einheitliches Funktionsbeschrieb-Dokument: gleiche Pipeline wie der
        // Ausgabe-Tab (Rules + Regelkreise + Zusatz-Kapitel + manuelle Kapitel,
        // Overrides angewendet, deaktivierte Kapitel entfernt).
        var functionBlockSnaps = schema.BuildReportFunctionBlocks()
            .Select(b => new FunctionBlockSnapshot(b.Heading, b.Content))
            .ToList();

        var msrlSnap = new MsrlSnapshot(
            IoEntries: ioRows,
            OperatingStages: operatingStageRows,
            FunktionsSequenzen: schema.FunktionsSequenzen,
            FanSequence: BuildFanSequenceSnapshot(schema.DerivedControlConcept.FanSequence),
            FunctionBlocks: functionBlockSnaps);

        var projectTitle = !string.IsNullOrWhiteSpace(projectInfo.ProjektName)
            ? projectInfo.ProjektName
            : anlageName;

        // Build authoritative material providers for PDF report
        // Only manual and accepted imported positions should appear in the PDF material extract
        var authoritativeProviders = new List<IMaterialPositionProvider>();

        // Add manual material provider if there are manual positions
        if (anlage.ManualMaterialPositions.Count > 0)
        {
            authoritativeProviders.Add(new ManualMaterialProvider(anlage.ManualMaterialPositions));
        }

        // Add imported material provider if there are imported positions
        // (Only accepted positions will be included via the provider's filter logic)
        if (anlage.ImportedMaterialPositions.Count > 0)
        {
            authoritativeProviders.Add(new ImportedMaterialProviderFromCollection(anlage.ImportedMaterialPositions));
        }

        // Use per-Anlage design airflow; fall back to global input if no rooms assigned
        var volumenstrom = (anlage.Anlage.DesignVdot_m3h > 0)
            ? anlage.Anlage.DesignVdot_m3h
            : projectInfo.Volumenstrom_m3h_Parsed;

        return new ReportContext(
            CreatedAt: DateTime.Now,
            ProjectTitle: projectTitle,
            AnlageName: anlageName,
            AnlagenNummer: anlage.AnlageInfo.AnlagenNummer ?? "",
            AnlagenBezeichnung: anlage.AnlageInfo.AnlagenBezeichnung ?? "",
            GebaeudeBereich: anlage.AnlageInfo.GebaeudeBereich ?? "",
            Anlagenhoehe_m: projectInfo.Hoehe_m_Parsed,
            Volumenstrom_m3h: volumenstrom,
            AnlagenStandort: projectInfo.AnlagenStandort ?? "",
            KlimaStation: projectInfo.KlimaStation ?? "",
            DuctLoss: ductSnap,
            Sound: schema.BuildSoundReportSnapshot(),
            RoomBook: roomSnap,
            SchemaSnapshotPng: schemaSnapshotPng,
            HxSnapshotPngSummer: hxSummer,
            HxSnapshotPngWinter: hxWinter,
            FirmaName: App.CurrentSettings.FirmaName,
            BearbeiterName: App.CurrentSettings.BearbeiterName,
            Adresse: App.CurrentSettings.Adresse,
            LogoPfad: App.CurrentSettings.LogoPfad,
            Materialauszug: MaterialauszugService.BuildAuthoritativeForAnlage(anlageName, schema, authoritativeProviders),
            Msrl: msrlSnap,
            Apparatedaten: BuildApparatedatenSnapshot(schema, schema.UseWinter),
            Temperaturen: BuildTemperaturenSnapshot(anlage.Temperaturen, projectInfo.Hoehe_m_Parsed),
            HydraulicBalancing: BuildHydraulicBalancingSnapshot(schema),
            Tender: BuildTenderSnapshot(anlage),
            Phone: App.CurrentSettings.Phone,
            Email: App.CurrentSettings.Email,
            Inbetriebnahme: BuildInbetriebnahmeSnapshot(anlage.Inbetriebnahme),
            Wartungsdokument: BuildWartungsdokumentSnapshot(anlage.MaintenanceDocument),
            Energie: BuildEnergieSnapshot(schema),
            Revisionen: BuildRevisionSnapshots(projectInfo),
            Leitungsnetz: BuildLeitungsnetzSnapshot(anlage.Leitungsnetz),
            SupplyVdot_m3h: SideVolumeFlow(schema, Medium.Zuluft, volumenstrom),
            ExtractVdot_m3h: SideVolumeFlow(schema, Medium.Abluft, volumenstrom),
            HasSupplyAir: schema.HasSupplyAir,
            HasExhaustAir: schema.HasExhaustAir
        );
    }

    /// <summary>
    /// Volumenstrom einer Luftseite für den Bericht: der Wert des Mediums aus dem Schema,
    /// ersatzweise der Auslegungsvolumenstrom der Anlage. null für eine Luftseite, die es in
    /// der Anlagenart nicht gibt (nur Zuluft / nur Abluft).
    /// </summary>
    private static double? SideVolumeFlow(SchemaViewModel schema, Medium medium, double anlagenVolumenstrom_m3h)
    {
        if (!schema.HasMedium(medium)) return null;

        var v = schema.VolumeFlowOf(medium);
        return v > 0 ? v : anlagenVolumenstrom_m3h;
    }

    /// <summary>
    /// Builds the <see cref="VorblaetterSnapshot"/> from the projektweiten Vorblätter
    /// editor. Only chapters marked for export and only filled, exported fields are
    /// included; chapters without any filled field are dropped entirely.
    /// The Kosten chapter maps to <see cref="VorblattKostenSnapshot"/> (generated blocks).
    /// </summary>
    internal static VorblaetterSnapshot BuildVorblaetterSnapshot(ViewModels.Tender.VorblaetterViewModel vm)
    {
        // Anlagen-Sektionen + Auto-Werte frisch synchronisieren — der Snapshot
        // muss den aktuellen Anlagenbestand zeigen, unabhängig von der Tab-Aktivierung.
        vm.RebuildAnlagenSections();
        vm.RefreshAutoValues();

        var kapitel = new List<VorblattKapitelSnapshot>();
        VorblattKostenSnapshot? kosten = null;

        foreach (var chapter in vm.Chapters)
        {
            if (!chapter.IsIncluded)
                continue;

            if (chapter.Art == ViewModels.Tender.VorblattKapitelArt.Kosten)
            {
                if (vm.KostenPreview.Count == 0)
                    continue;

                var vorbemerkung = chapter.Fields
                    .FirstOrDefault(f => f.Key == "KST.Vorbemerkung" && f.IsIncluded && f.IsFilled)
                    ?.EffectiveText ?? "";

                kosten = new VorblattKostenSnapshot(
                    Vorbemerkung: NormalizePdfText(vorbemerkung),
                    Bloecke: vm.KostenPreview
                        .Select(b => new VorblattKostenBlockSnapshot(
                            Title: NormalizePdfText(b.Title),
                            Subpositionen: b.Subpositionen.Select(NormalizePdfText).ToList(),
                            TotalLabel: NormalizePdfText(b.TotalLabel)))
                        .ToList());
                continue;
            }

            var felder = chapter.Fields
                .Where(f => f.IsIncluded && f.IsFilled)
                .Select(f => new VorblattFeldSnapshot(
                    Key: f.Key,
                    Label: NormalizePdfText(f.Label),
                    Text: NormalizePdfText(f.EffectiveText),
                    IsMultiline: f.IsMultiline))
                .ToList();

            if (felder.Count == 0)
                continue;

            var art = chapter.Key == "titelblatt"
                ? VorblattKapitelArtSnapshot.Titelblatt
                : chapter.Art == ViewModels.Tender.VorblattKapitelArt.AnlagenBeschriebe
                    ? VorblattKapitelArtSnapshot.AnlagenBeschriebe
                    : VorblattKapitelArtSnapshot.Standard;

            kapitel.Add(new VorblattKapitelSnapshot(
                Title: NormalizePdfText(chapter.Title),
                GroupTitle: NormalizePdfText(chapter.GroupTitle),
                Art: art,
                Felder: felder));
        }

        return new VorblaetterSnapshot(kapitel, kosten);
    }

    /// <summary>
    /// Builds the <see cref="LeitungsnetzReportSnapshot"/> from the per-Anlage
    /// Leitungsnetz tab. Triggers a fresh analysis so the tables match the
    /// current drawing; returns an empty snapshot for empty networks.
    /// </summary>
    internal static LeitungsnetzReportSnapshot BuildLeitungsnetzSnapshot(
        ViewModels.Leitungsnetz.LeitungsnetzViewModel leitungsnetz)
    {
        leitungsnetz.RunAnalyze();

        return new LeitungsnetzReportSnapshot(
            SummaryText: NormalizePdfText(leitungsnetz.SummaryText),
            Teilstrecken: leitungsnetz.Teilstrecken
                .Select(t => new LeitungsnetzTeilstreckeSnapshot(
                    Id: t.Id,
                    Dimension: NormalizePdfText(t.DimensionText),
                    LengthM: t.LengthM,
                    Vdot_m3h: t.Vdot_m3h,
                    VelocityMps: t.VelocityMps,
                    DpPa: t.DpTotalPa,
                    IsMassgebend: t.IsMassgebend))
                .ToList(),
            Straenge: leitungsnetz.StrangRows
                .Select(s => new LeitungsnetzStrangSnapshot(NormalizePdfText(s.Text), s.IsMassgebend))
                .ToList(),
            Annahmen: NormalizePdfText(leitungsnetz.AnnahmenText));
    }

    /// <summary>
    /// Builds the revision-history snapshots (Revisionsverzeichnis) from the
    /// project-wide identification data. Empty rows are skipped.
    /// </summary>
    internal static IReadOnlyList<RevisionSnapshot> BuildRevisionSnapshots(AnlagenInfoViewModel projectInfo)
        => projectInfo.Revisionen
            .Where(r => !string.IsNullOrWhiteSpace(r.Index)
                     || !string.IsNullOrWhiteSpace(r.Datum)
                     || !string.IsNullOrWhiteSpace(r.Aenderung))
            .Select(r => new RevisionSnapshot(
                Index: NormalizePdfText(r.Index),
                Datum: NormalizePdfText(r.Datum),
                Bearbeiter: NormalizePdfText(r.Bearbeiter),
                Aenderung: NormalizePdfText(r.Aenderung)))
            .ToList();

    /// <summary>
    /// Builds the <see cref="EnergieSnapshot"/> for the given schema. Triggers a fresh
    /// <see cref="EnergyReportViewModel.Recalc"/> so the KPIs match the current duct-loss
    /// totals (which are recalculated for all Anlagen before every PDF export).
    /// </summary>
    internal static EnergieSnapshot BuildEnergieSnapshot(SchemaViewModel schema)
    {
        var er = schema.EnergyReport;
        er.Recalc();

        return new EnergieSnapshot(
            OperatingHoursPerA: er.OperatingHoursPerA,
            Hdd_KdPerA: er.Heizgradtage,
            EtaSupplyPercent: schema.HasSupplyAir ? er.EtaZuluft.Wert : 0.0,
            EtaExhaustPercent: schema.HasExhaustAir ? er.EtaAbluft.Wert : 0.0,
            WrgEnabled: schema.WrgEnabled,
            WrgTyp: schema.WrgEnabled ? ApparatUtilities.GetLabel(schema.SelectedWrgTyp) : "",
            WrgEfficiencyPercent: er.WrgEfficiency,
            HeatingEnergySaved_kWhPerA: er.HeatingEnergySaved,
            FanEnergy_kWhPerA: er.FanEnergy,
            SfpValue_WPerM3s: er.SfpValue,
            SfpSupply: NormalizePdfText(er.SfpSupplyText),
            SfpExhaust: NormalizePdfText(er.SfpExhaustText),
            WrgTargetMet: er.WrgTargetMet,
            WrgTargetRemark: NormalizePdfText(er.WrgTargetRemarkText),
            Basis: NormalizePdfText(er.BasisText),
            WrgTargetDefined: er.WrgTargetDefined,
            EigeneWerte: NormalizePdfText(er.EigeneWerteText));
    }

    /// <summary>
    /// Builds the project-wide <see cref="WirtschaftlichkeitSnapshot"/> from the
    /// Wirtschaftlichkeit tab. Triggers a fresh <see cref="WirtschaftlichkeitViewModel.Recalculate"/>
    /// so the LCC rows reflect the current per-Anlage energy KPIs.
    /// </summary>
    internal static WirtschaftlichkeitSnapshot BuildWirtschaftlichkeitSnapshot(WirtschaftlichkeitViewModel vm)
    {
        vm.Recalculate();

        return new WirtschaftlichkeitSnapshot(
            StrompreisChfPerKwh: vm.StrompreisChfPerKwh,
            WaermepreisChfPerKwh: vm.WaermepreisChfPerKwh,
            BetrachtungszeitraumJahre: vm.BetrachtungszeitraumJahre,
            WrgMehrinvestitionChf: vm.WrgMehrinvestitionChf,
            Rows: vm.Rows
                .Select(r => new WirtschaftlichkeitRowSnapshot(
                    AnlageName: NormalizePdfText(r.AnlageName),
                    StromkostenChfPerA: r.StromkostenChfPerA,
                    EinsparungChfPerA: r.EinsparungChfPerA,
                    LccChf: r.LccChf))
                .ToList(),
            TotalStromkostenChfPerA: vm.TotalStromkostenChfPerA,
            TotalEinsparungChfPerA: vm.TotalEinsparungChfPerA,
            TotalLccChf: vm.TotalLccChf,
            AmortisationJahre: vm.AmortisationJahre,
            TotalWrgStromkostenChfPerA: vm.TotalWrgStromkostenChfPerA);
    }

    /// <summary>
    /// Bereich «Wartungsdokument» für den Bericht: Kopfangaben und die angekreuzten Apparate. Die
    /// Arbeiten je Apparat kommen aus derselben Quelle wie die Vorschau im Programm.
    /// </summary>
    internal static WartungsdokumentSnapshot BuildWartungsdokumentSnapshot(MaintenanceDocumentViewModel vm)
    {
        static IReadOnlyList<string> Zeilen(IEnumerable<string> texte) => texte.Select(NormalizePdfText).ToList();

        return new WartungsdokumentSnapshot(
            Intervall: NormalizePdfText(vm.WartungsIntervall),
            VerantwortlicheStelle: NormalizePdfText(vm.VerantwortlicheStelle),
            DatumRevisionsstand: NormalizePdfText(vm.DatumRevisionsstand),
            Apparate: vm.AvailableDevices
                .Where(d => d.IsSelected)
                .Select(d => new WartungsApparatSnapshot(
                    Name: NormalizePdfText(d.Name),
                    TypLabel: NormalizePdfText(d.TypLabel),
                    Bezeichnung: NormalizePdfText(d.Bezeichnung),
                    Einbauort: NormalizePdfText(d.Einbauort),
                    Luftstrang: NormalizePdfText(d.Medium),
                    Zugaenglichkeit: NormalizePdfText(d.Zugaenglichkeit),
                    Arbeiten: Zeilen(MaintenanceDocumentBuilder.GetMaintenanceItems(d)),
                    Intervall: NormalizePdfText(MaintenanceDocumentBuilder.GetRecommendedInterval(d.Typ)),
                    Pruefpunkte: Zeilen(MaintenanceDocumentBuilder.GetMeasurePoints(d)),
                    Sicherheitshinweise: Zeilen(MaintenanceDocumentBuilder.GetSafetyNotes(d))))
                .ToList());
    }

    /// <summary>
    /// Builds the <see cref="InbetriebnahmeSnapshot"/> from the per-Anlage commissioning
    /// module so the recorded Soll/Ist measurements reach the PDF protocol (previously
    /// the PDF only rendered a blank form and the data existed only as clipboard text).
    /// </summary>
    internal static InbetriebnahmeSnapshot BuildInbetriebnahmeSnapshot(InbetriebnahmeViewModel vm)
    {
        static string StatusLabel(MesspunktStatus s) => s switch
        {
            MesspunktStatus.InOrdnung  => "i.O.",
            MesspunktStatus.Abweichung => "Abweichung",
            MesspunktStatus.Mangel     => "Mangel",
            _                          => "offen",
        };

        var punkte = vm.Messpunkte
            .OrderBy(m => m.Nr)
            .Select(m => new MesspunktSnapshot(
                Nr: m.Nr,
                Bezeichnung: NormalizePdfText(m.Bezeichnung),
                MesspunktOrt: NormalizePdfText(m.MesspunktOrt),
                Einheit: NormalizePdfText(m.Einheit),
                SollWert: NormalizePdfText(m.SollWert),
                IstWert: NormalizePdfText(m.IstWert),
                EinreguliertWert: NormalizePdfText(m.EinreguliertWert),
                StatusLabel: StatusLabel(m.Status),
                Bemerkung: NormalizePdfText(m.Bemerkung)))
            .ToList();

        return new InbetriebnahmeSnapshot(
            Pruefer: NormalizePdfText(vm.Pruefer),
            DatumMessung: NormalizePdfText(vm.DatumMessung),
            AuftragNummer: NormalizePdfText(vm.AuftragNummer),
            MaengelListe: NormalizePdfText(vm.MaengelListe),
            Messpunkte: punkte,
            AnzahlInOrdnung: vm.AnzahlInOrdnung,
            AnzahlAbweichungen: vm.AnzahlAbweichungen,
            AnzahlMaengel: vm.AnzahlMaengel);
    }

    /// <summary>
    /// Builds the <see cref="ApparatedatenSnapshot"/> from all devices in the schema,
    /// grouped by medium/Strang, in Luftrichtung, with resolved seasonal parameters
    /// and structured input/calculated values.
    /// </summary>
    internal static ApparatedatenSnapshot BuildApparatedatenSnapshot(
        SchemaViewModel schema,
        bool useWinter)
    {
        var saisonlabel = useWinter ? "Winter" : "Sommer";
        var berechnungsstand = DateTime.Now.ToString("yyyy-MM-dd HH:mm");

        // Group devices by Medium, sort groups by Medium enum value for stable output,
        // list devices within each group in Luftrichtung – dieselbe Reihenfolge wie in der Rechnung.
        var medien = schema.Devices
            .GroupBy(d => d.Medium)
            .OrderBy(g => (int)g.Key)
            .Select(g => new ApparateMediumSnapshot(
                MediumCode: MediumLabel(g.Key),
                Apparate: schema.DevicesInFlowOrder(g.Key)
                    .Select(d => BuildApparatSnapshot(schema, d, useWinter))
                    .ToList()
            ))
            .ToList();

        return new ApparatedatenSnapshot(
            Saisonlabel: saisonlabel,
            Berechnungsstand: berechnungsstand,
            Medien: medien
        );
    }

    private static string MediumLabel(Medium medium) => medium switch
    {
        Medium.Aussenluft => "AUL",
        Medium.Abluft     => "ABL",
        Medium.Zuluft     => "ZUL",
        Medium.Fortluft   => "FOL",
        _                 => medium.ToString()
    };

    private static ApparatReportSnapshot BuildApparatSnapshot(
        SchemaViewModel schema,
        DeviceViewModel dev,
        bool useWinter)
    {
        var isActiveInCurrentSeason = useWinter ? dev.ActiveWinter : dev.ActiveSummer;

        return new ApparatReportSnapshot(
            Id: dev.Id.ToString(),
            RefKey: dev.RefKey,
            Name: dev.Name,
            TypLabel: SchemaViewModel.ApparatTypLabel(dev.Typ),
            IsActiveInCurrentSeason: isActiveInCurrentSeason,
            ActiveSummer: dev.ActiveSummer,
            ActiveWinter: dev.ActiveWinter,
            IncludePressure: dev.IncludePressure,
            IncludeSound: dev.IncludeSound,
            LinkId: dev.LinkId ?? "",
            ParamsSummary: dev.ParamsSummary,
            StatusText: NormalizePdfText(dev.StatusText),
            CondensationWarning: NormalizePdfText(dev.CondensationWarning ?? ""),
            RequiredDpPa: dev.RequiredDpPa,
            AirStateEntry: MapAirState(dev.InletState),
            AirStateExit: MapAirState(dev.OutletState),
            InputValues: BuildInputValues(dev, useWinter),
            CalculatedValues: BuildCalculatedValues(schema, dev)
        );
    }

    private static AirStateSnapshot? MapAirState(AirState? state)
    {
        if (state is null)
            return null;

        return new AirStateSnapshot(
            Temperature_C: state.Value.T_C,
            RelativeHumidity: state.Value.Rh_Percent,
            AbsoluteHumidity_gPerKg: state.Value.X_gPerKg,
            Enthalpy_kJPerKg: state.Value.H_kJPerKg
        );
    }

    /// <summary>
    /// Normalizes text for PDF output by replacing characters that may be
    /// problematic in certain PDF renderers.
    /// </summary>
    private static string NormalizePdfText(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return "";

        return text
            .Replace('\0', ' ')          // null bytes
            .Replace('\u00AD', '-')      // soft hyphen
            .Replace('\u2013', '-')      // en dash
            .Replace('\u2014', '-')      // em dash
            .Trim();
    }

    /// <summary>
    /// Resolves the active parameter value for the given key, respecting seasonal overrides.
    /// Mirrors <c>DeviceViewModel.GetParamActive</c> logic but uses the supplied season flag
    /// so the factory can build snapshots for either season without mutating the ViewModel.
    /// </summary>
    private static string? ResolveParamActive(DeviceViewModel dev, string key, bool useWinter)
    {
        if (ApparatUtilities.IsSeasonalParam(dev.Typ, key))
        {
            var dict = useWinter ? dev.ParamsWinter : dev.ParamsSummer;
            if (dict.TryGetValue(key, out var v) && !string.IsNullOrWhiteSpace(v))
                return v;
        }

        return dev.Params.TryGetValue(key, out var v2) ? v2 : null;
    }

    /// <summary>
    /// Builds the ordered list of input value snapshots for an apparatus.
    /// Labels and ordering follow <c>SchemaViewModel.APPARAT_FELDER</c>.
    /// Sound octave-band parameters and other non-standard params are appended afterwards.
    /// </summary>
    private static IReadOnlyList<ApparatValueSnapshot> BuildInputValues(DeviceViewModel dev, bool useWinter)
    {
        var result = new List<ApparatValueSnapshot>();
        var addedKeys = new HashSet<string>(StringComparer.Ordinal);

        // 1. Fields from APPARAT_FELDER – ordered, with proper labels
        if (SchemaViewModel.APPARAT_FELDER.TryGetValue(dev.Typ, out var defs))
        {
            foreach (var d in defs)
            {
                var rawValue = ResolveParamActive(dev, d.Key, useWinter);
                if (string.IsNullOrWhiteSpace(rawValue))
                    continue;

                var (label, unit) = SplitLabelUnit(d.Label);
                result.Add(new ApparatValueSnapshot(
                    FieldId: d.Key,
                    Label: label,
                    Unit: unit,
                    FormattedValue: rawValue
                ));
                addedKeys.Add(d.Key);
            }
        }

        // 2. Sound octave-band parameters (lw_*, il_*) – added after standard params
        if (dev.IncludeSound)
        {
            foreach (var hz in SoundMath.OctaveHz)
            {
                if (dev.SoundIsSource)
                {
                    var lwKey = $"lw_{hz}";
                    if (!addedKeys.Contains(lwKey)
                        && dev.Params.TryGetValue(lwKey, out var lwVal)
                        && !string.IsNullOrWhiteSpace(lwVal))
                    {
                        result.Add(new ApparatValueSnapshot(
                            FieldId: lwKey,
                            Label: $"Schallleistung {hz} Hz",
                            Unit: "dB",
                            FormattedValue: lwVal
                        ));
                        addedKeys.Add(lwKey);
                    }
                }

                if (dev.SoundIsDamper)
                {
                    var ilKey = $"il_{hz}";
                    if (!addedKeys.Contains(ilKey)
                        && dev.Params.TryGetValue(ilKey, out var ilVal)
                        && !string.IsNullOrWhiteSpace(ilVal))
                    {
                        result.Add(new ApparatValueSnapshot(
                            FieldId: ilKey,
                            Label: $"Einfügungsdämpfung {hz} Hz",
                            Unit: "dB",
                            FormattedValue: ilVal
                        ));
                        addedKeys.Add(ilKey);
                    }
                }

                if (dev.SoundHasEigen)
                {
                    var lweKey = $"lwe_{hz}";
                    if (!addedKeys.Contains(lweKey)
                        && dev.Params.TryGetValue(lweKey, out var lweVal)
                        && !string.IsNullOrWhiteSpace(lweVal))
                    {
                        result.Add(new ApparatValueSnapshot(
                            FieldId: lweKey,
                            Label: $"Eigengeräusch {hz} Hz",
                            Unit: "dB",
                            FormattedValue: lweVal
                        ));
                        addedKeys.Add(lweKey);
                    }
                }
            }
        }

        // 3. Any remaining non-empty params not yet covered (e.g. il_dB, l_mm)
        foreach (var kv in dev.Params)
        {
            if (addedKeys.Contains(kv.Key))
                continue;
            if (string.IsNullOrWhiteSpace(kv.Value))
                continue;
            // Schallwerte stehen weiter oben, wenn sie in die Rechnung eingehen. Was hier übrig
            // bleibt, wirkt nicht (Schall ausgeschaltet, andere Rolle, alter Einzelwert) und
            // gehört nicht als Eingabe in den Bericht.
            if (kv.Key == "sound_eigen" || kv.Key == "sound_auslass"
                || kv.Key.StartsWith("lwe_", StringComparison.Ordinal)
                || kv.Key.StartsWith("lw_", StringComparison.Ordinal)
                || kv.Key.StartsWith("il_", StringComparison.Ordinal))
                continue;

            var (label, unit) = GetFallbackLabel(kv.Key);
            result.Add(new ApparatValueSnapshot(
                FieldId: kv.Key,
                Label: label,
                Unit: unit,
                FormattedValue: kv.Value
            ));
            addedKeys.Add(kv.Key);
        }

        return result;
    }

    /// <summary>
    /// Builds the list of calculated value snapshots for an apparatus.
    /// Only finite, meaningful values are included.
    /// </summary>
    private static IReadOnlyList<ApparatValueSnapshot> BuildCalculatedValues(
        SchemaViewModel schema,
        DeviceViewModel dev)
    {
        var result = new List<ApparatValueSnapshot>();

        // Ventilator: required pressure rise
        if (dev.Typ == ApparatTyp.Ventilator
            && double.IsFinite(dev.RequiredDpPa)
            && dev.RequiredDpPa > 0)
        {
            result.Add(new ApparatValueSnapshot(
                FieldId: "required_dp_Pa",
                Label: "Benötigter Druckgewinn",
                Unit: "Pa",
                FormattedValue: $"{dev.RequiredDpPa:0.0}"
            ));
        }

        // Ventilator: Erwärmung der Luft (Druck aus dem Druckverlust-Tab, Wirkungsgrad am Ventilator)
        if (dev.Typ == ApparatTyp.Ventilator && dev.InletState.HasValue && dev.OutletState.HasValue)
        {
            var dT = dev.OutletState.Value.T_C - dev.InletState.Value.T_C;
            if (double.IsFinite(dT) && dT >= 0.05)
            {
                result.Add(new ApparatValueSnapshot(
                    FieldId: "fan_heat_K",
                    Label: "Erwärmung der Luft",
                    Unit: "K",
                    FormattedValue: $"{dT:0.0}"
                ));
            }
        }

        // Lufterhitzer / Luftkühler: Leistung und Kondensat kommen aus dem Schema – dieselbe
        // Rechnung und derselbe Volumenstrom des Mediums (Zuluft bzw. Abluft) wie am Bildschirm.
        if ((dev.Typ == ApparatTyp.Lufterhitzer || dev.Typ == ApparatTyp.Luftkuehler)
            && dev.InletState.HasValue
            && dev.OutletState.HasValue)
        {
            var powerKw = schema.AirPowerOf_kW(dev);

            if (double.IsFinite(powerKw) && powerKw > 0)
            {
                var powerLabel = dev.Typ == ApparatTyp.Lufterhitzer
                    ? "Luftseitige Heizleistung"
                    : "Kühlleistung";

                result.Add(new ApparatValueSnapshot(
                    FieldId: "air_power_kW",
                    Label: powerLabel,
                    Unit: "kW",
                    FormattedValue: $"{powerKw:0.0}"
                ));
            }

            // Luftkühler: condensate flow and condensation warning
            if (dev.Typ == ApparatTyp.Luftkuehler)
            {
                var kondensatGh = schema.CondensateOf_gPerH(dev);
                if (double.IsFinite(kondensatGh) && kondensatGh > 0)
                {
                    result.Add(new ApparatValueSnapshot(
                        FieldId: "condensate_g_h",
                        Label: "Kondensatmenge",
                        Unit: "g/h",
                        FormattedValue: $"{kondensatGh:0}"
                    ));
                }

                if (!string.IsNullOrWhiteSpace(dev.CondensationWarning))
                {
                    result.Add(new ApparatValueSnapshot(
                        FieldId: "condensation_warning",
                        Label: "Kondensationshinweis",
                        Unit: "",
                        FormattedValue: NormalizePdfText(dev.CondensationWarning)
                    ));
                }
            }
        }

        return result;
    }

    /// <summary>
    /// Splits a field label like "Δp [Pa]" or "T aus [°C]" into (label, unit) parts.
    /// Falls back to (fullLabel, "") when the pattern is not found.
    /// </summary>
    private static (string label, string unit) SplitLabelUnit(string fullLabel)
    {
        var idx = fullLabel.LastIndexOf('[');
        if (idx > 0 && fullLabel.EndsWith(']'))
        {
            var label = fullLabel.Substring(0, idx).Trim();
            var unit  = fullLabel.Substring(idx + 1, fullLabel.Length - idx - 2).Trim();
            return (label, unit);
        }

        return (fullLabel, "");
    }

    /// <summary>
    /// Returns a human-readable (label, unit) pair for well-known parameter keys
    /// that are not defined in <c>APPARAT_FELDER</c>.
    /// Unknown keys fall back to using the raw key as the label.
    /// </summary>
    private static (string label, string unit) GetFallbackLabel(string key)
    {
        // Well-known special keys take priority
        switch (key)
        {
            case "il_dB": return ("Einfügungsdämpfung", "dB");
            case "l_mm":  return ("Länge", "mm");
            case "dp_Pa": return ("Druckverlust", "Pa");
            case "eta":   return ("Gesamtwirkungsgrad", "%");
            case "t_out": return ("Ausblastemperatur", "°C");
        }

        // Generic octave-band keys: lw_63, lw_125, ..., il_63, il_125, ...
        if (key.StartsWith("lw_", StringComparison.Ordinal))
            return ($"Schallleistung {key[OctavePrefixLength..]} Hz", "dB");
        if (key.StartsWith("il_", StringComparison.Ordinal))
            return ($"Einfügungsdämpfung {key[OctavePrefixLength..]} Hz", "dB");

        return (key, "");
    }

    /// <summary>
    /// Builds a <see cref="FanSequenceSnapshot"/> from a <see cref="FanSequenceDefinition"/>.
    /// Returns <c>null</c> when <paramref name="fanSeq"/> is <c>null</c>.
    /// </summary>
    private static FanSequenceSnapshot? BuildFanSequenceSnapshot(FanSequenceDefinition? fanSeq)
    {
        if (fanSeq is null)
            return null;

        var fuehrungsgroesse = fanSeq.InputType switch
        {
            FanSequenceInputType.Druck        => "Druck",
            FanSequenceInputType.Praesenz     => "Präsenz",
            FanSequenceInputType.Zeitprogramm => "Zeitprogramm",
            FanSequenceInputType.Hand         => "Hand",
            _                                 => "CO₂",
        };

        var sequenztyp = fanSeq.Mode switch
        {
            FanSequenceMode.Stufenlos    => "Stufenlos",
            FanSequenceMode.Konstantdruck => "Konstantdruck",
            FanSequenceMode.KVR          => "KVR",
            _                            => "Stufen",
        };

        var stages = fanSeq.Stages
            .OrderBy(s => s.StageNo)
            .Select(s => new OperatingStageSnapshot(
                StageNo: s.StageNo,
                Label: s.Label,
                LowerBound: s.LowerBound,
                UpperBound: s.UpperBound,
                SupplyAirflow_m3h: s.SupplyAirflow_m3h,
                ExtractAirflow_m3h: s.ExtractAirflow_m3h))
            .ToList();

        return new FanSequenceSnapshot(
            Fuehrungsgroesse: fuehrungsgroesse,
            Sequenztyp: sequenztyp,
            Mode: fanSeq.Mode,
            InputUnit: fanSeq.InputUnit,
            LinearStart: fanSeq.LinearStart,
            LinearEnd: fanSeq.LinearEnd,
            MinAirflowSupply_m3h: fanSeq.MinAirflowSupply_m3h,
            MaxAirflowSupply_m3h: fanSeq.MaxAirflowSupply_m3h,
            MinAirflowExtract_m3h: fanSeq.MinAirflowExtract_m3h,
            MaxAirflowExtract_m3h: fanSeq.MaxAirflowExtract_m3h,
            PressureMinPa: fanSeq.PressureMinPa,
            PressureMaxPa: fanSeq.PressureMaxPa,
            Stages: stages
        );
    }

    /// <summary>
    /// Builds a <see cref="TemperaturenSnapshot"/> from the per-Anlage
    /// <see cref="TemperaturenViewModel"/> input points.
    /// <para>
    /// Only AUL and ABL air states are available from the Temperaturen tab.
    /// x (absolute humidity) and h (enthalpy) are derived from T and rF using the
    /// existing <see cref="Psychrometrics"/> helpers if both inputs are present;
    /// otherwise the values are left as <c>null</c> and rendered as "—" in the report.
    /// </para>
    /// </summary>
    internal static TemperaturenSnapshot BuildTemperaturenSnapshot(
        TemperaturenViewModel vm,
        double anlagenhoehe_m)
    {
        static TemperatureAirStateSnapshot SnapPoint(string code, string label, AirPointInput p, double hoehe)
        {
            var t = Parse.DoubleOrNull(p.TC);
            var rh = Parse.DoubleOrNull(p.RhPercent);

            if (t is null || rh is null)
                return new TemperatureAirStateSnapshot(code, label, t, rh, null, null);

            var rhClamped = Parse.Clamp(rh.Value, 0, 100);
            var x = Psychrometrics.AbsoluteHumidity_gPerKg(t.Value, rhClamped, hoehe);
            var h = Psychrometrics.Enthalpy_kJPerKg(t.Value, x);
            return new TemperatureAirStateSnapshot(code, label, t.Value, rh.Value, x, h);
        }

        var sommer = new TemperatureSeasonSnapshot(
            SeasonLabel: "Sommer",
            AirStates: new[]
            {
                SnapPoint("AUL", "Aussenluft", vm.AulSommer, anlagenhoehe_m),
                SnapPoint("ABL", "Abluft",     vm.AblSommer, anlagenhoehe_m),
            });

        var winter = new TemperatureSeasonSnapshot(
            SeasonLabel: "Winter",
            AirStates: new[]
            {
                SnapPoint("AUL", "Aussenluft", vm.AulWinter, anlagenhoehe_m),
                SnapPoint("ABL", "Abluft",     vm.AblWinter, anlagenhoehe_m),
            });

        return new TemperaturenSnapshot(Sommer: sommer, Winter: winter);
    }

    /// <summary>
    /// Builds a <see cref="HydraulicBalancingSnapshot"/> from the schema's hydraulic branch results.
    /// </summary>
    private static HydraulicBalancingSnapshot BuildHydraulicBalancingSnapshot(SchemaViewModel schema)
    {
        var branches = schema.HydraulicBranches
            .Select(b => new HydraulicBranchSnapshot(
                RoomName: b.RoomName ?? "",
                Medium: b.Medium.ToString(),
                DpStrang_Pa: b.DpStrang_Pa,
                DpVentil_Pa: b.DpVentil_Pa,
                IsCritical: b.IsCritical))
            .ToList();

        // Die Stränge, wie sie der Tab «Hydraulischer Abgleich» zeigt – nur für Luftseiten, die es gibt
        static List<HydraulicStrangSnapshot> Straenge(IEnumerable<HydraulicStrangViewModel> straenge)
            => straenge.Select(s => new HydraulicStrangSnapshot(
                    Name: s.Name ?? "",
                    Zeilen: s.SegmentNrsText ?? "",
                    DpTotal_Pa: s.DpTotalPa,
                    DpBalance_Pa: s.DpBalancePa,
                    IsIndex: s.IsMainStrang,
                    NeedsThrottling: s.NeedsThrottling,
                    ThrottleRowNr: s.ThrottleRowNr,
                    RequiredKv: s.RequiredKv,
                    OrificeDiameter_mm: s.OrificeDiameterMm,
                    RequiredZeta: s.RequiredZeta,
                    Hinweis: s.Hinweis ?? ""))
                .ToList();

        var duct = schema.DuctLoss;
        return new HydraulicBalancingSnapshot(
            Branches: branches,
            SupplyStraenge: duct.HasSupply ? Straenge(duct.HydraulicBalancing.SupplyStraenge) : new(),
            ExhaustStraenge: duct.HasExhaust ? Straenge(duct.HydraulicBalancing.ExhaustStraenge) : new());
    }

    /// <summary>
    /// Builds a <see cref="TenderSnapshot"/> from the Anlage's assigned tender positions.
    /// Only positions where <c>IsIncluded == true</c> are included.
    /// Positions are grouped by BKP code, sorted by BKP code, then by SortOrder,
    /// PositionNumber, and Title within each group.
    /// BKP chapter titles are resolved via <see cref="TenderBkpTitles.GetTitle"/>.
    /// Internal remarks are never included.
    /// </summary>
    private static TenderSnapshot BuildTenderSnapshot(AnlageContentVm anlage)
        => BuildTenderSnapshotFromPositions(anlage.TenderPositions, anlage.Title);

    /// <summary>
    /// Builds a <see cref="TenderSnapshot"/> from an explicit list of assigned tender positions.
    /// Only positions where <c>IsIncluded == true</c> are included.
    /// Positions are grouped by BKP code, sorted by BKP code, then by SortOrder,
    /// PositionNumber, and Title within each group.
    /// BKP chapter titles are resolved via <see cref="TenderBkpTitles.GetTitle"/>.
    /// Internal remarks are never included in the snapshot.
    /// <para>
    /// This overload is exposed as <c>internal</c> to allow unit testing of the snapshot logic
    /// without creating a full <see cref="AnlageContentVm"/> object graph.
    /// </para>
    /// </summary>
    internal static TenderSnapshot BuildTenderSnapshotFromPositions(
        IEnumerable<AssignedTenderPosition> positions,
        string anlageName)
    {
        var chapters = positions
            .Where(p => p.IsIncluded)
            .GroupBy(p => p.BkpCode ?? "")
            .OrderBy(g => g.Key)
            .Select(g => new TenderChapterSnapshot(
                BkpCode: g.Key,
                Title: TenderBkpTitles.GetTitle(g.Key),
                Positions: g
                    .OrderBy(p => p.SortOrder)
                    .ThenBy(p => p.PositionNumber)
                    .ThenBy(p => p.Title)
                    .Select(p => new TenderPositionSnapshot(
                        PositionNumber: p.PositionNumber,
                        BkpCode: p.BkpCode ?? "",
                        Title: p.Title,
                        TenderText: p.TenderText,
                        Quantity: p.Quantity,
                        Unit: p.Unit,
                        PrintRemarks: p.PrintRemarks,
                        IsOptional: p.IsOptional,
                        QuantityLabel: p.QuantityLabel,
                        ShowPriceFields: p.ShowPriceFields,
                        UnitPricePlaceholder: p.UnitPricePlaceholder,
                        TotalPricePlaceholder: p.TotalPricePlaceholder
                    ))
                    .ToList()
            ))
            .ToList();

        return new TenderSnapshot(
            AnlageName: anlageName,
            Chapters: chapters
        );
    }

    /// <summary>
    /// Druckverlust-Tabelle und Summen für den Bericht. Der Gesamtdruck enthält immer
    /// Kanalnetz, Apparate und WRG; die Aufteilung wird mitgegeben.
    /// </summary>
    internal static DuctLossSnapshot BuildDuctLossSnapshot(SchemaViewModel schema)
    {
        var duct = schema.DuctLoss;

        // Wie in der Tabelle: ausgeblendete Apparate-Zeilen erscheinen auch im Bericht nicht.
        // Die Summen darunter enthalten sie trotzdem.
        List<DuctRow> Snap(System.Collections.ObjectModel.ObservableCollection<DuctSegmentViewModel> segs)
            => segs.Where(duct.IsRowVisible).Select(s => new DuctRow(
                    Nr: s.Nr,
                    Label: s.Label ?? "",
                    ItemType: s.ItemType,
                    Vdot_m3h: s.VdotM3h,
                    Width_m: s.WidthM,
                    Height_m: s.HeightM,
                    Diameter_m: s.DiameterM,
                    Roughness_mm: s.RoughnessMm,
                    Length_m: s.LengthM,
                    ZetaSum: s.ZetaSum,
                    DeviceDp_Pa: s.DeviceDpPa,
                    Area_m2: s.AreaM2,
                    Dh_m: s.DhM,
                    w_mps: s.VelocityMps,
                    pDyn_Pa: s.PdynPa,
                    Re: s.Re,
                    Lambda: s.Lambda,
                    dpPerM_PaPerM: s.DpPerMPaPerM,
                    dpR_Pa: s.DpRPa,
                    dpZeta_Pa: s.DpEPa,
                    dpTot_Pa: s.DpTotalPa,
                    sumDp_Pa: s.CumSumPa,
                    IsAuto: s.IsAutoFromSchema,
                    Parallel: s.NichtImGesamtdruck
                ))
                .ToList();

        return new DuctLossSnapshot(
            // Eine Luftseite, die es in der Anlagenart nicht gibt, erscheint nicht im Bericht
            Supply: duct.HasSupply ? Snap(duct.SupplySegments) : new List<DuctRow>(),
            Exhaust: duct.HasExhaust ? Snap(duct.ExhaustSegments) : new List<DuctRow>(),
            TotalSupplyPa: duct.TotalSupplyPa,
            TotalExhaustPa: duct.TotalExhaustPa,
            NetworkSupplyPa: duct.NetworkSupplyPa,
            NetworkExhaustPa: duct.NetworkExhaustPa,
            DeviceSupplyPa: duct.DeviceSupplyPa,
            DeviceExhaustPa: duct.DeviceExhaustPa,
            StrangHinweisSupply: duct.HasSupply ? duct.StrangHinweisSupply : "",
            StrangHinweisExhaust: duct.HasExhaust ? duct.StrangHinweisExhaust : ""
        );
    }
}
