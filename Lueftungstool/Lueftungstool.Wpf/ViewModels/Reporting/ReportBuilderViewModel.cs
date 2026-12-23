using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Data;
using Lueftungstool.Wpf.Config;
using Lueftungstool.Wpf.Factories;
using Lueftungstool.Wpf.Services;
using Lueftungstool.Wpf.Utilities;
using Lueftungstool.Wpf.Views;

namespace Lueftungstool.Wpf.ViewModels.Reporting;

public partial class ReportBuilderViewModel : ObservableObject
{
    private readonly MainViewModel _main;
    private readonly IPdfPreviewService _pdfPreviewService;

    public ObservableCollection<ReportBlockSelectionVm> Blocks { get; } = new();

    /// <summary>Nach <see cref="ReportBlockSelectionVm.Category"/> gruppierte Ansicht der Blöcke
    /// für den Dialog. Die Gruppenreihenfolge folgt der Einfügereihenfolge in <see cref="Blocks"/>.
    /// Die RENDER-Reihenfolge ist davon entkoppelt und immer fix
    /// (<see cref="ReportBlockOrder.Canonical"/> — zentral im Composer sortiert).</summary>
    public ICollectionView GroupedBlocks { get; }

    // Block-Kategorien (Gruppenüberschriften im Dialog — lesen sich wie das Dokument)
    private const string CatGrundlagen = "Grundlagen";
    private const string CatBerechnung = "Berechnung";
    private const string CatSchall = "Schall";
    private const string CatMsrl = "Funktion & Regelung (MSRL)";
    private const string CatBetrieb = "Betrieb & Dokumente";
    private const string CatAusschreibung = "Ausschreibung";
    private const string CatNachweise = "Nachweise / Formeln";
    private const string CatProjekt = "Projekt (projektweit)";

    /// <summary>Live-Gliederung des entstehenden PDFs ("Dokumentstruktur" im Dialog).</summary>
    public ObservableCollection<ReportOutlineItemVm> DocumentOutline { get; } = new();
                    
    /// <summary>All Anlagen available for report output.</summary>
    public ObservableCollection<ReportAnlageSelectionVm> Anlagen { get; } = new();

    [ObservableProperty] private bool includeTableOfContents = true;
    [ObservableProperty] private string outputPath = "";
    [ObservableProperty] private string outputFolder = "";
    [ObservableProperty] private string fileNameBase = "v-calc_Bericht";
    [ObservableProperty] private string statusText = "";
    [ObservableProperty] private bool isBusy = false;
    [ObservableProperty] private ReportOutputMode outputMode = ReportOutputMode.CurrentAnlageOnly;

    public bool IsNotBusy => !IsBusy;

    /// <summary>True when a single output file path is used (CurrentAnlageOnly or SelectedAnlagenCombinedPdf).</summary>
    public bool IsFilePathMode => OutputMode != ReportOutputMode.SelectedAnlagenSeparatePdfs;           

    /// <summary>True when a target folder and filename base are used (SelectedAnlagenSeparatePdfs).</summary>
    public bool IsFolderMode => OutputMode == ReportOutputMode.SelectedAnlagenSeparatePdfs;

    /// <summary>True when Anlage selection controls are relevant (not CurrentAnlageOnly).</summary>
    public bool IsAnlageSelectionRelevant => OutputMode != ReportOutputMode.CurrentAnlageOnly;

    /// <summary>True when only the current Anlage is used (no explicit Anlage selection).</summary>
    public bool IsCurrentAnlageOnly => OutputMode == ReportOutputMode.CurrentAnlageOnly;

    partial void OnIsBusyChanged(bool value) => OnPropertyChanged(nameof(IsNotBusy));

    partial void OnOutputModeChanged(ReportOutputMode value)
    {
        OnPropertyChanged(nameof(IsFilePathMode));
        OnPropertyChanged(nameof(IsFolderMode));
        OnPropertyChanged(nameof(IsAnlageSelectionRelevant));
        OnPropertyChanged(nameof(IsCurrentAnlageOnly));
        RebuildDocumentOutline();
    }

    public ReportBuilderViewModel(MainViewModel main)
    {
        _main = main;
        _pdfPreviewService = new PdfPreviewService();

        // Kategorien + Registrierung je Kategorie in kanonischer Dokumentreihenfolge
        // (ReportBlockOrder.Canonical) — der Dialog liest sich wie das Dokument.
        // Grundlagen
        AddBlock(ReportBlockId.ProjectOverview, "Projektübersicht", CatGrundlagen, selected: true);
        AddBlock(ReportBlockId.Temperaturen, "Temperaturen", CatGrundlagen, selected: false);
        AddBlock(ReportBlockId.RoomBook, "Raumbuch", CatGrundlagen, selected: false);

        // Berechnung
        AddBlock(ReportBlockId.SchemaSnapshot, "Schema (Snapshot)", CatBerechnung, selected: true);
        AddBlock(ReportBlockId.Apparatedaten, "Apparatedaten (Schema)", CatBerechnung, selected: false);
        AddBlock(ReportBlockId.HxSnapshot, "HX (T-x) (Snapshot)", CatBerechnung, selected: true);
        AddBlock(ReportBlockId.DuctLoss, "Druckverlust (Zuluft/Abluft)", CatBerechnung, selected: true);
        AddBlock(ReportBlockId.Druckverlauf, "Druckverlauf", CatBerechnung, selected: false);
        AddBlock(ReportBlockId.HydraulischerAbgleich, "Hydraulischer Abgleich", CatBerechnung, selected: false);
        AddBlock(ReportBlockId.Leitungsnetz, "Leitungsnetz (1-Strich, Teilstrecken + Stränge)", CatBerechnung, selected: false);
        AddBlock(ReportBlockId.Energie, "Energetische Bewertung (SFP / WRG)", CatBerechnung, selected: false);

        // Schall
        AddBlock(ReportBlockId.Sound, "Schall (Oktavbänder + L_A Verlauf)", CatSchall, selected: true);

        // Funktion & Regelung (MSRL)
        // Funktionssequenzen sind seit dem einheitlichen Dokument ein Kapitel
        // des Funktionsbeschriebs — kein eigener Report-Block mehr (sonst doppelt).
        AddBlock(ReportBlockId.Funktionsbeschrieb, "Funktionsbeschrieb (inkl. Funktionssequenzen)", CatMsrl, selected: false);
        AddBlock(ReportBlockId.IoList, "I/O-Liste", CatMsrl, selected: false);
        AddBlock(ReportBlockId.Betriebsstufen, "Betriebsstufen / Ventilatorsequenz (inkl. Diagramm)", CatMsrl, selected: false);

        // Betrieb & Dokumente
        AddBlock(ReportBlockId.Wartungsdokument, "Wartungsdokument", CatBetrieb, selected: false);
        AddBlock(ReportBlockId.Inbetriebnahme, "Inbetriebnahme / Inbetriebnahmeprotokoll", CatBetrieb, selected: false);

        // Ausschreibung
        AddBlock(ReportBlockId.Vorblaetter, "Vorblätter (Ausschreibung, projektweit)", CatAusschreibung, selected: false);
        AddBlock(ReportBlockId.Ausschreibung, "Ausschreibung", CatAusschreibung, selected: false);
        AddBlock(ReportBlockId.Materialauszug, "Materialauszug", CatAusschreibung, selected: false);

        // Nachweise / Formeln
        AddBlock(ReportBlockId.FormulaDuctLoss, "Formel-Auszug – Druckverlust", CatNachweise, selected: true);
        AddBlock(ReportBlockId.FormulaSound, "Formel-Auszug – Schall", CatNachweise, selected: true);

        // Projekt (projektweit — Endmatter)
        AddBlock(ReportBlockId.Pruefbericht, "Prüfbericht (Plausibilitäts-Checks)", CatProjekt, selected: false);
        AddBlock(ReportBlockId.Wirtschaftlichkeit, "Wirtschaftlichkeit / LCC (projektweit)", CatProjekt, selected: false);

        GroupedBlocks = new ListCollectionView(Blocks);
        GroupedBlocks.GroupDescriptions.Add(
            new PropertyGroupDescription(nameof(ReportBlockSelectionVm.Category)));

        // Vorschlag: das Standard-Exportverzeichnis, solange das Projekt keinen eigenen Ort hat
        var desktop = StartOrdner.ExportOrdnerOder(
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
        OutputPath = Path.Combine(desktop, "v-calc_Bericht.pdf");
        OutputFolder = desktop;

        // Populate Anlage selection list; pre-select the currently active Anlage.
        var activeAnlage = ResolveActiveAnlage();
        foreach (var anlage in _main.TopLevelTabs.OfType<AnlageContentVm>())
            Anlagen.Add(new ReportAnlageSelectionVm(anlage, selected: anlage == activeAnlage));

        // Dokumentstruktur-Vorschau live halten (Block-/Anlagen-Auswahl, Ausgabemodus).
        foreach (var block in Blocks)
            block.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(ReportBlockSelectionVm.IsSelected))
                    RebuildDocumentOutline();
            };
        foreach (var anlage in Anlagen)
            anlage.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(ReportAnlageSelectionVm.IsSelected))
                    RebuildDocumentOutline();
            };
        RebuildDocumentOutline();
    }

    /// <summary>
    /// Baut die "Dokumentstruktur"-Vorschau neu: dieselbe Gliederung (Reihenfolge +
    /// Nummern), die der Composer rendern wird — aus <see cref="ReportDocumentPlan"/>.
    /// </summary>
    private void RebuildDocumentOutline()
    {
        var selected = Blocks
            .Where(b => b.IsSelected)
            .Select(b => new ReportBlockSpec(b.Id, b.Title))
            .ToList();

        var plan = OutputMode == ReportOutputMode.SelectedAnlagenCombinedPdf
            ? ReportDocumentPlan.CreateCombined(
                Anlagen.Where(a => a.IsSelected).Select(a => a.AnlageName).ToList(), selected)
            : ReportDocumentPlan.CreateSingle(selected);

        DocumentOutline.Clear();
        foreach (var entry in plan.Entries)
            DocumentOutline.Add(new ReportOutlineItemVm(entry));
    }

    private void AddBlock(ReportBlockId id, string title, string category, bool selected)
        => Blocks.Add(new ReportBlockSelectionVm(id, title, category, selected: selected));

    // ---------------- Path browsing ----------------

    [RelayCommand]
    private void BrowseOutputPath()
    {
        var dlg = new SaveFileDialog
        {
            Filter = "PDF (*.pdf)|*.pdf",
            FileName = Path.GetFileName(OutputPath),
            InitialDirectory = Directory.Exists(Path.GetDirectoryName(OutputPath))
                ? Path.GetDirectoryName(OutputPath)
                : Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)
        };

        if (dlg.ShowDialog() == true)
            OutputPath = dlg.FileName;
    }

    [RelayCommand]
    private void BrowseOutputFolder()
    {
        var dlg = new OpenFolderDialog
        {
            Title = "Zielordner für separate PDFs wählen",
            InitialDirectory = Directory.Exists(OutputFolder)
                ? OutputFolder
                : Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)
        };

        if (dlg.ShowDialog() == true)
            OutputFolder = dlg.FolderName;
    }

    // ---------------- Anlage quick-selection ----------------

    [RelayCommand]
    private void SelectCurrentAnlage()
    {
        var active = ResolveActiveAnlage();
        foreach (var a in Anlagen)
            a.IsSelected = a.AnlageVm == active;
    }

    [RelayCommand]
    private void SelectAllAnlagen()
    {
        foreach (var a in Anlagen)
            a.IsSelected = true;
    }

    [RelayCommand]
    private void ClearAnlagenSelection()
    {
        foreach (var a in Anlagen)
            a.IsSelected = false;
    }

    // ---------------- PDF generation ----------------

    [RelayCommand]
    private async Task GeneratePdf()
    {
        try
        {
            var selectedBlocks = Blocks
                .Where(b => b.IsSelected)
                .Select(b => new ReportBlockSpec(b.Id, b.Title))
                .ToList();

            if (selectedBlocks.Count == 0)
            {
                StatusText = "Bitte mindestens einen Block auswählen.";
                return;
            }

            if (IsFilePathMode && string.IsNullOrWhiteSpace(OutputPath))
            {
                StatusText = "Bitte zuerst einen Speicherpfad für das PDF wählen.";
                return;
            }

            IsBusy = true;
            StatusText = "PDF wird erstellt…";

            // Alle Anlagen frisch durchrechnen: der normale Recalc-Pfad ist lazy
            // (nur die gewählte Anlage), der Bericht darf aber keine veralteten
            // Ergebnisse nicht-gewählter Anlagen drucken.
            _main.RecalcAllAnlagen();

            switch (OutputMode)
            {
                case ReportOutputMode.CurrentAnlageOnly:
                {
                    var (schemaPng, hxSummer, hxWinter) = await CaptureSnapshotsAsync(selectedBlocks);
                    await GenerateSinglePdfAsync(ResolveActiveAnlage(), selectedBlocks, OutputPath, schemaPng, hxSummer, hxWinter);
                    StatusText = $"PDF erstellt: {OutputPath}";
                    break;
                }

                case ReportOutputMode.SelectedAnlagenCombinedPdf:
                {
                    var selectedAnlagen = GetSelectedAnlagen();
                    if (selectedAnlagen.Count == 0) { StatusText = "Bitte mindestens eine Anlage auswählen."; return; }
                    var snapshots = await CaptureSnapshotsForAllAnlagenAsync(selectedAnlagen, selectedBlocks);
                    var results = await GenerateCombinedPdfAsync(selectedAnlagen, selectedBlocks, OutputPath, snapshots);
                    StatusText = BuildBatchStatusText(results, $"Kombiniertes PDF erstellt: {OutputPath}");
                    break;
                }

                case ReportOutputMode.SelectedAnlagenSeparatePdfs:
                {
                    var selectedAnlagen = GetSelectedAnlagen();
                    if (selectedAnlagen.Count == 0) { StatusText = "Bitte mindestens eine Anlage auswählen."; return; }
                    if (string.IsNullOrWhiteSpace(OutputFolder)) { StatusText = "Bitte einen Zielordner wählen."; return; }
                    if (string.IsNullOrWhiteSpace(FileNameBase)) { StatusText = "Bitte einen Dateinamen angeben."; return; }
                    var snapshots = await CaptureSnapshotsForAllAnlagenAsync(selectedAnlagen, selectedBlocks);
                    var results = await GenerateSeparatePdfsAsync(selectedAnlagen, selectedBlocks, OutputFolder, FileNameBase, snapshots);
                    StatusText = BuildBatchStatusText(results, $"{results.Count(r => r.Success)} PDF(s) erstellt in: {OutputFolder}");
                    break;
                }
            }
        }
        catch (Exception ex)
        {
            StatusText = $"Fehler: {ex.Message}";
            System.Windows.MessageBox.Show(
                ex.ToString(),
                "PDF-Fehler",
                System.Windows.MessageBoxButton.OK,
                System.Windows.MessageBoxImage.Error);
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task PreviewPdf()
    {
        try
        {
            var selectedBlocks = Blocks
                .Where(b => b.IsSelected)
                .Select(b => new ReportBlockSpec(b.Id, b.Title))
                .ToList();

            if (selectedBlocks.Count == 0)
            {
                StatusText = "Bitte mindestens einen Block auswählen.";
                return;
            }

            IsBusy = true;
            StatusText = "Vorschau wird erstellt…";

            // Wie beim Export: alle Anlagen frisch durchrechnen (lazy Recalc-Pfad).
            _main.RecalcAllAnlagen();

            var previewDir = Path.Combine(Path.GetTempPath(), "v-calc-preview");
            Directory.CreateDirectory(previewDir);
            var previewPath = Path.Combine(previewDir, $"preview_{DateTime.Now:yyyyMMdd_HHmmss}.pdf");

            switch (OutputMode)
            {
                case ReportOutputMode.CurrentAnlageOnly:
                {
                    var (schemaPng, hxSummer, hxWinter) = await CaptureSnapshotsAsync(selectedBlocks);
                    var anlage = ResolveActiveAnlage();
                    var capturedBlocks = selectedBlocks;
                    var capturedToc = IncludeTableOfContents;

                    // ── FIX: Context auf UI-Thread erstellen ──
                    var ctx = CreateContext(anlage, schemaPng, hxSummer, hxWinter);

                    await Task.Run(() =>
                    {
                        _pdfPreviewService.GenerateAndPreview(() =>
                        {
                            var doc = MigraDocReportComposer.Build(ctx, capturedBlocks, capturedToc);
                            MigraDocPdfRenderer.SavePdf(doc, previewPath);
                            return previewPath;
                        });
                    });
                    break;
                }

                case ReportOutputMode.SelectedAnlagenCombinedPdf:
                {
                    var selectedAnlagen = GetSelectedAnlagen();
                    if (selectedAnlagen.Count == 0) { StatusText = "Bitte mindestens eine Anlage auswählen."; return; }
                    var snapshots = await CaptureSnapshotsForAllAnlagenAsync(selectedAnlagen, selectedBlocks);
                    await GenerateCombinedPdfAsync(selectedAnlagen, selectedBlocks, previewPath, snapshots);
                    _pdfPreviewService.GenerateAndPreview(() => previewPath);
                    break;
                }

                case ReportOutputMode.SelectedAnlagenSeparatePdfs:
                {
                    var selectedAnlagen = GetSelectedAnlagen();
                    if (selectedAnlagen.Count == 0) { StatusText = "Bitte mindestens eine Anlage auswählen."; return; }
                    var (schemaPng, hxSummer, hxWinter) = await CaptureSnapshotsForAnlageAsync(selectedAnlagen[0], selectedBlocks);
                    await GenerateSinglePdfAsync(selectedAnlagen[0], selectedBlocks, previewPath, schemaPng, hxSummer, hxWinter);
                    _pdfPreviewService.GenerateAndPreview(() => previewPath);
                    break;
                }
            }

            StatusText = "Vorschau geöffnet.";
        }
        catch (Exception ex)
        {
            StatusText = $"Fehler bei Vorschau: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    // ---------------- Internal helpers ----------------

    private List<AnlageContentVm> GetSelectedAnlagen()
        => Anlagen
            .Where(a => a.IsSelected)
            .Select(a => a.AnlageVm)
            .ToList();

    /// <summary>
    /// Creates a <see cref="ReportContext"/> on the current (UI) thread so that all
    /// <see cref="System.Collections.ObjectModel.ObservableCollection{T}"/> access
    /// happens safely on the Dispatcher thread.
    /// </summary>
    private ReportContext CreateContext(
        AnlageContentVm? anlage,
        byte[]? schemaPng,
        byte[]? hxSummer,
        byte[]? hxWinter)
    {
        var ctx = anlage != null
            ? ReportContext.FromAnlage(anlage, _main.AnlagenInfo, _main.Rooms, schemaPng, hxSummer, hxWinter)
            : ReportContext.From(_main, schemaPng, hxSummer, hxWinter);

        // Prüfbericht ist projektweit (alle Anlagen-Tabs) und wird hier auf dem
        // UI-Thread erzeugt; der Composer rendert ihn in Kombi-Berichten 1×.
        if (Blocks.Any(b => b.IsSelected && b.Id == ReportBlockId.Pruefbericht))
        {
            ctx = ctx with
            {
                Pruefbericht = ReportContextFactory.BuildPruefberichtSnapshot(
                    _main.TopLevelTabs.OfType<AnlageContentVm>().ToList(),
                    _main.Rooms,
                    _main.AnlagenInfo)
            };
        }

        // Wirtschaftlichkeit/LCC ist ebenfalls projektweit (aggregiert alle Anlagen)
        // und kommt aus dem Projekt-Tab; in Kombi-Berichten 1× global gerendert.
        if (Blocks.Any(b => b.IsSelected && b.Id == ReportBlockId.Wirtschaftlichkeit))
        {
            ctx = ctx with
            {
                Wirtschaftlichkeit = ReportContextFactory.BuildWirtschaftlichkeitSnapshot(
                    _main.ProjektTab.Wirtschaftlichkeit)
            };
        }

        // Vorblätter zur Ausschreibung sind projektweit (Submissions-Vorblatt aus dem
        // Projekt-Tab); in Kombi-Berichten 1× global als Frontmatter gerendert.
        if (Blocks.Any(b => b.IsSelected && b.Id == ReportBlockId.Vorblaetter))
        {
            ctx = ctx with
            {
                Vorblaetter = ReportContextFactory.BuildVorblaetterSnapshot(
                    _main.ProjektTab.Vorblaetter)
            };
        }

        return ctx;
    }

    /// <summary>
    /// Captures schema and HX snapshots on the UI thread for the currently active Anlage.
    /// Returns (null, null, null) when the corresponding blocks are not selected.
    /// Used only for <see cref="ReportOutputMode.CurrentAnlageOnly"/>; for multi-Anlage
    /// output use <see cref="CaptureSnapshotsForAnlageAsync"/> instead.
    /// </summary>
    private async Task<(byte[]? schemaPng, byte[]? hxSummer, byte[]? hxWinter)> CaptureSnapshotsAsync(
        IReadOnlyList<ReportBlockSpec> selectedBlocks)
    {
        var anlage = ResolveActiveAnlage();
        var previousSubTab = anlage?.SelectedSubTab;
        var previousTopTab = _main.SelectedTopLevelTab;

        // ── FIX: Modalen Dialog temporär verstecken, damit das MainWindow
        //    sichtbar wird und WPF die Tab-Inhalte tatsächlich rendert. ──
        var reportDialog = System.Windows.Application.Current.Windows
            .OfType<System.Windows.Window>()
            .FirstOrDefault(w => w is ReportBuilderDialog);
        reportDialog?.Hide();

        try
        {
            // Anlage als Top-Level-Tab aktivieren
            if (anlage != null && _main.SelectedTopLevelTab != anlage)
            {
                _main.SelectedTopLevelTab = anlage;
                await System.Windows.Application.Current.Dispatcher.InvokeAsync(
                    () => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                WindowHelper.FindMainWindow()?.UpdateLayout();
            }

            // MainWindow in den Vordergrund bringen
            var mainWin = WindowHelper.FindMainWindow();
            if (mainWin != null)
            {
                mainWin.Activate();
                await System.Windows.Application.Current.Dispatcher.InvokeAsync(
                    () => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            }

            byte[]? schemaPng = null;
            if (selectedBlocks.Any(s => s.Id == ReportBlockId.SchemaSnapshot))
            {
                if (anlage != null)
                {
                    anlage.SelectedSubTab = NavigationIndex.Anlage_Schema;

                    await System.Windows.Application.Current.Dispatcher.InvokeAsync(
                        () => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                    mainWin?.UpdateLayout();
                    await System.Windows.Application.Current.Dispatcher.InvokeAsync(
                        () => { }, System.Windows.Threading.DispatcherPriority.Render);

                    await Task.Delay(500);
                }

                try
                {
                    schemaPng = ReportVisualSnapshot.CaptureSchemaCanvasPng(dpi: 144);
                    if (schemaPng == null || schemaPng.Length == 0)
                    {
                        System.Diagnostics.Debug.WriteLine(
                            "[ReportBuilder] Schema-Snapshot konnte nicht erfasst werden. Schema wird im PDF übersprungen.");
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine(
                        $"[ReportBuilder] Fehler beim Erfassen des Schema-Snapshots: {ex.Message}. Schema wird übersprungen.");
                    schemaPng = null;
                }
            }

            byte[]? hxSummer = null;
            byte[]? hxWinter = null;

            if (selectedBlocks.Any(s => s.Id == ReportBlockId.HxSnapshot))
            {
                if (anlage != null)
                {
                    anlage.SelectedSubTab = NavigationIndex.Anlage_Hx;

                    await System.Windows.Application.Current.Dispatcher.InvokeAsync(
                        () => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                    mainWin?.UpdateLayout();
                    await System.Windows.Application.Current.Dispatcher.InvokeAsync(
                        () => { }, System.Windows.Threading.DispatcherPriority.Render);
                }

                await Task.Delay(500);

                // Gemeinsame Achsen für Sommer + Winter (Hülle über alle
                // genutzten Punkte inkl. Geräteprozesslinien). Beide PNGs
                // werden anschließend in identischem Hochformat-Ausschnitt
                // gerendert.
                var hxExport = await ComputeHxExportOptionsAsync(anlage);

                hxSummer = await TryCaptureHxAsync(anlage, useWinter: false, hxExport);
                hxWinter = await TryCaptureHxAsync(anlage, useWinter: true,  hxExport);
            }
            return (schemaPng, hxSummer, hxWinter);
        }
        finally
        {
            // Sub-Tab und Top-Level-Tab wiederherstellen
            if (anlage != null && previousSubTab.HasValue)
                anlage.SelectedSubTab = previousSubTab.Value;

            if (previousTopTab != null && _main.SelectedTopLevelTab != previousTopTab)
                _main.SelectedTopLevelTab = previousTopTab;

            await System.Windows.Application.Current.Dispatcher.InvokeAsync(
                () => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);

            // Dialog wieder anzeigen
            reportDialog?.Show();
        }
    }
    /// <summary>
    /// Captures schema and HX snapshots for a specific Anlage on the UI thread.
    /// Temporarily activates the Anlage's Schema and HX sub-tabs to ensure the
    /// corresponding views are materialized in the visual tree, then restores the
    /// previously active tab selection.
    /// </summary>
    private async Task<(byte[]? schemaPng, byte[]? hxSummer, byte[]? hxWinter)> CaptureSnapshotsForAnlageAsync(
        AnlageContentVm anlage,
        IReadOnlyList<ReportBlockSpec> selectedBlocks)
    {
        var previousTopTab = _main.SelectedTopLevelTab;
        var previousSubTab = anlage.SelectedSubTab;

        // ── FIX: Dialog temporär verstecken ──
        var reportDialog = System.Windows.Application.Current.Windows
            .OfType<System.Windows.Window>()
            .FirstOrDefault(w => w is ReportBuilderDialog);
        reportDialog?.Hide();

        try
        {
            _main.SelectedTopLevelTab = anlage;
            await System.Windows.Application.Current.Dispatcher.InvokeAsync(
                () => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);

            var mainWin = WindowHelper.FindMainWindow();
            if (mainWin != null)
            {
                mainWin.Activate();
                mainWin.UpdateLayout();
                await System.Windows.Application.Current.Dispatcher.InvokeAsync(
                    () => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            }

            byte[]? schemaPng = null;
            if (selectedBlocks.Any(s => s.Id == ReportBlockId.SchemaSnapshot))
            {
                anlage.SelectedSubTab = NavigationIndex.Anlage_Schema;
                await System.Windows.Application.Current.Dispatcher.InvokeAsync(
                    () => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                mainWin?.UpdateLayout();
                await System.Windows.Application.Current.Dispatcher.InvokeAsync(
                    () => { }, System.Windows.Threading.DispatcherPriority.Render);
                await Task.Delay(500);

                try
                {
                    schemaPng = ReportVisualSnapshot.CaptureSchemaCanvasPng(dpi: 144);
                    if (schemaPng == null || schemaPng.Length == 0)
                    {
                        System.Diagnostics.Debug.WriteLine(
                            $"[ReportBuilder] Schema-Snapshot für Anlage '{anlage.Title}' konnte nicht erfasst werden. Schema wird im PDF übersprungen.");
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine(
                        $"[ReportBuilder] Fehler beim Erfassen des Schema-Snapshots für Anlage '{anlage.Title}': {ex.Message}. Schema wird übersprungen.");
                    schemaPng = null;
                }
            }

            byte[]? hxSummer = null;
            byte[]? hxWinter = null;

            if (selectedBlocks.Any(s => s.Id == ReportBlockId.HxSnapshot))
            {
                anlage.SelectedSubTab = NavigationIndex.Anlage_Hx;
                await System.Windows.Application.Current.Dispatcher.InvokeAsync(
                    () => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                mainWin?.UpdateLayout();
                await System.Windows.Application.Current.Dispatcher.InvokeAsync(
                    () => { }, System.Windows.Threading.DispatcherPriority.Render);
                await Task.Delay(500);

                // Gemeinsame Achsen für Sommer + Winter (Hülle über alle
                // genutzten Punkte inkl. Geräteprozesslinien). Beide PNGs
                // werden anschließend in identischem Hochformat-Ausschnitt
                // gerendert.
                var hxExport = await ComputeHxExportOptionsAsync(anlage);

                hxSummer = await TryCaptureHxAsync(anlage, useWinter: false, hxExport);
                hxWinter = await TryCaptureHxAsync(anlage, useWinter: true,  hxExport);
                System.Diagnostics.Debug.WriteLine(
                    $"[ReportBuilder] HX Sommer bytes: {(hxSummer == null ? "null" : hxSummer.Length.ToString())}");
                System.Diagnostics.Debug.WriteLine(
                    $"[ReportBuilder] HX Winter bytes: {(hxWinter == null ? "null" : hxWinter.Length.ToString())}");
            }
            return (schemaPng, hxSummer, hxWinter);
        }
        finally
        {
            anlage.SelectedSubTab = previousSubTab;
            _main.SelectedTopLevelTab = previousTopTab;
            await System.Windows.Application.Current.Dispatcher.InvokeAsync(
                () => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);

            // Dialog wieder anzeigen
            reportDialog?.Show();
        }
    }

    /// <summary>
    /// Captures schema and HX snapshots for each of the given Anlagen in sequence on
    /// the UI thread, temporarily activating each Anlage's tabs for the capture.
    /// </summary>
    private async Task<Dictionary<AnlageContentVm, (byte[]? schemaPng, byte[]? hxSummer, byte[]? hxWinter)>>
        CaptureSnapshotsForAllAnlagenAsync(
            IReadOnlyList<AnlageContentVm> anlagen,
            IReadOnlyList<ReportBlockSpec> selectedBlocks)
    {
        var snapshots = new Dictionary<AnlageContentVm, (byte[]?, byte[]?, byte[]?)>();
        foreach (var anlage in anlagen)
            snapshots[anlage] = await CaptureSnapshotsForAnlageAsync(anlage, selectedBlocks);
        return snapshots;
    }

    private async Task GenerateSinglePdfAsync(
        AnlageContentVm? anlage,
        IReadOnlyList<ReportBlockSpec> blocks,
        string outputPath,
        byte[]? schemaPng,
        byte[]? hxSummer,
        byte[]? hxWinter)
    {
        var capturedToc = IncludeTableOfContents;

        // ── FIX: Context auf UI-Thread erstellen (ObservableCollections sicher lesen) ──
        var ctx = CreateContext(anlage, schemaPng, hxSummer, hxWinter);

        await Task.Run(() =>
        {
            var doc = MigraDocReportComposer.Build(ctx, blocks, capturedToc);
            MigraDocPdfRenderer.SavePdf(doc, outputPath);
        });
    }

    private async Task<IReadOnlyList<ReportBatchResult>> GenerateCombinedPdfAsync(
        IReadOnlyList<AnlageContentVm> anlagen,
        IReadOnlyList<ReportBlockSpec> blocks,
        string outputPath,
        IReadOnlyDictionary<AnlageContentVm, (byte[]? schemaPng, byte[]? hxSummer, byte[]? hxWinter)> snapshots)
    {
        var capturedToc = IncludeTableOfContents;

        // ── FIX: Alle Contexts auf UI-Thread erstellen ──
        var contexts = new List<(ReportContext ctx, string anlageName)>();
        var results = new List<ReportBatchResult>();

        for (int i = 0; i < anlagen.Count; i++)
        {
            var anlage = anlagen[i];
            var anlageName = anlage.Title;
            var (schema, hxS, hxW) = snapshots.TryGetValue(anlage, out var snap) ? snap : (null, null, null);

            try
            {
                var ctx = CreateContext(anlage, schema, hxS, hxW);
                contexts.Add((ctx, anlageName));
                results.Add(new ReportBatchResult(anlageName, Success: true, OutputPath: outputPath, ErrorMessage: null));
            }
            catch (Exception ex)
            {
                results.Add(new ReportBatchResult(anlageName, Success: false, OutputPath: null, ErrorMessage: ex.Message));
            }
        }

        if (contexts.Count > 0)
        {
            await Task.Run(() =>
            {
                var doc = MigraDocReportComposer.BuildCombined(contexts, blocks, capturedToc);
                MigraDocPdfRenderer.SavePdf(doc, outputPath);
            });
        }
        else
        {
            // All contexts failed to build - add a summary error result
            System.Diagnostics.Debug.WriteLine(
                "[ReportBuilder] Alle Anlagen-Kontexte sind fehlgeschlagen. Kein kombiniertes PDF kann erstellt werden.");
            if (results.All(r => !r.Success))
            {
                // All failed - this is already captured in results
            }
            else
            {
                // Some succeeded in creating result records but no contexts - shouldn't happen but log it
                System.Diagnostics.Debug.WriteLine(
                    "[ReportBuilder] Inkonsistenter Zustand: Einige Anlagen haben Erfolgsresultate, aber keine Kontexte wurden erstellt.");
            }
        }

        return results;
    }

    private async Task<IReadOnlyList<ReportBatchResult>> GenerateSeparatePdfsAsync(
        IReadOnlyList<AnlageContentVm> anlangen,
        IReadOnlyList<ReportBlockSpec> blocks,
        string folder,
        string fileNameBase,
        IReadOnlyDictionary<AnlageContentVm, (byte[]? schemaPng, byte[]? hxSummer, byte[]? hxWinter)> snapshots)
    {
        var capturedToc = IncludeTableOfContents;
        Directory.CreateDirectory(folder);

        var results = new List<ReportBatchResult>();

        for (int i = 0; i < anlangen.Count; i++)
        {
            var anlage = anlangen[i];
            var anlageName = anlage.Title;
            var (schema, hxS, hxW) = snapshots.TryGetValue(anlage, out var snap) ? snap : (null, null, null);

            var safeName = SanitizeFileName(anlageName);
            var fileName = anlangen.Count == 1
                ? $"{fileNameBase}.pdf"
                : $"{fileNameBase}_{safeName}.pdf";
            var filePath = Path.Combine(folder, fileName);

            try
            {
                // ── FIX: Context auf UI-Thread erstellen ──
                var ctx = CreateContext(anlage, schema, hxS, hxW);

                await Task.Run(() =>
                {
                    var doc = MigraDocReportComposer.Build(ctx, blocks, capturedToc);
                    MigraDocPdfRenderer.SavePdf(doc, filePath);
                });

                results.Add(new ReportBatchResult(anlageName, Success: true, OutputPath: filePath, ErrorMessage: null));
            }
            catch (Exception ex)
            {
                results.Add(new ReportBatchResult(anlageName, Success: false, OutputPath: null, ErrorMessage: ex.Message));
            }
        }

        return results;
    }

    private static string BuildBatchStatusText(IReadOnlyList<ReportBatchResult> results, string successSummary)
    {
        var failed = results.Where(r => !r.Success).ToList();
        if (failed.Count == 0)
            return successSummary;

        var lines = new System.Text.StringBuilder();
        lines.AppendLine($"{results.Count - failed.Count}/{results.Count} PDF(s) erstellt. Fehler:");
        foreach (var f in failed)
            lines.AppendLine($"  • {f.AnlageName}: {f.ErrorMessage}");
        return lines.ToString().TrimEnd();
    }

    private static string SanitizeFileName(string name)
    {
        foreach (var c in Path.GetInvalidFileNameChars())
            name = name.Replace(c, '_');
        return name;
    }

    // ---------------- Profile ----------------

    [RelayCommand]
    private void ApplyKurzProfil()
    {
        var ids = new[]
        {
            ReportBlockId.ProjectOverview,
            ReportBlockId.SchemaSnapshot,
            ReportBlockId.DuctLoss,
            ReportBlockId.HxSnapshot,
        };
        ApplyProfile(ids.ToHashSet(), toc: false);
        StatusText = "Profil gesetzt: Kurz";
    }

    [RelayCommand]
    private void ApplyNormalProfil()
    {
        var ids = new[]
        {
            ReportBlockId.ProjectOverview,
            ReportBlockId.SchemaSnapshot,
            ReportBlockId.Apparatedaten,
            ReportBlockId.DuctLoss,
            ReportBlockId.Druckverlauf,
            ReportBlockId.Sound,
            ReportBlockId.HxSnapshot,
        };
        ApplyProfile(ids.ToHashSet(), toc: true);
        StatusText = "Profil gesetzt: Normal";
    }

    [RelayCommand]
    private void ApplyVollnachweisProfil()
    {
        // „Voll" = alle im Dialog verfügbaren Blöcke,
        // in der aktuellen (kategorie-sortierten) Reihenfolge.
        var all = Blocks.Select(b => b.Id).ToList();
        ApplyProfile(all.ToHashSet(), toc: true);
        StatusText = "Profil gesetzt: Voll";
    }

    private void ApplyProfile(HashSet<ReportBlockId> selected, bool toc)
    {
        IncludeTableOfContents = toc;

        // Selektion setzen (nur für Blöcke, die im Dialog überhaupt sichtbar sind).
        // Die Render-Reihenfolge ist immer fix (ReportBlockOrder.Canonical).
        foreach (var b in Blocks)
            b.IsSelected = selected.Contains(b.Id);
    }

    // ---------------- Visual helpers ----------------

    private static HxView? FindHxView(AnlageContentVm? anlage)
    {
        // Nicht Application.Current.MainWindow verwenden – kann während
        // ShowDialog() auf den Dialog zeigen statt auf das Hauptfenster.
        var main = System.Windows.Application.Current?.Windows
            .OfType<System.Windows.Window>()
            .FirstOrDefault(w => 
                ReportVisualSnapshot.FindVisualChild<System.Windows.Controls.TabControl>(w) != null);

        if (main is null) return null;

        if (anlage?.Schema is not null)
        {
            var bySchema = FindHxViewByDataContext(main, anlage.Schema);
            if (bySchema is not null)
                return bySchema;
        }

        return FindVisualChild<HxView>(main);
    }

    private static HxView? FindHxViewByDataContext(
        System.Windows.DependencyObject root,
        object? dataContext)
    {
        int count = System.Windows.Media.VisualTreeHelper.GetChildrenCount(root);
        for (int i = 0; i < count; i++)
        {
            var child = System.Windows.Media.VisualTreeHelper.GetChild(root, i);

            if (child is HxView hx && ReferenceEquals(hx.DataContext, dataContext))
                return hx;

            var rec = FindHxViewByDataContext(child, dataContext);
            if (rec is not null)
                return rec;
        }

        return null;
    }

    /// <summary>
    /// Returns the currently active <see cref="AnlageContentVm"/>, preferring the
    /// explicitly selected tab and falling back to the first available Anlage tab.
    /// Returns <c>null</c> when no Anlage tabs exist yet.
    /// </summary>
    private AnlageContentVm? ResolveActiveAnlage()
        => _main.SelectedTopLevelTab as AnlageContentVm
            ?? _main.TopLevelTabs.OfType<AnlageContentVm>().FirstOrDefault();
    private async Task<byte[]?> CaptureHxWithRetryAsync(
        AnlageContentVm? anlage,
        bool useWinter)
        => await CaptureHxWithRetryAsync(anlage, useWinter, export: null);

    private async Task<byte[]?> CaptureHxWithRetryAsync(
        AnlageContentVm? anlage,
        bool useWinter,
        Lueftungstool.Wpf.Models.HxDiagram.HxExportOptions? export)
    {
        Exception? lastException = null;

        // Sicherstellen, dass die Anlage auch als Top-Level-Tab aktiv ist,
        // damit der WPF-TabControl den HxView-Content materialisiert.
        var previousTopTab = _main.SelectedTopLevelTab;
        if (anlage != null && _main.SelectedTopLevelTab != anlage)
        {
            _main.SelectedTopLevelTab = anlage;
            await System.Windows.Application.Current.Dispatcher.InvokeAsync(
                () => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        }

        // Explizites UpdateLayout erzwingen, damit der Visual Tree aktualisiert wird
        WindowHelper.FindMainWindow()?.UpdateLayout();

        try
        {
            for (int attempt = 1; attempt <= 25; attempt++)
            {
                await System.Windows.Application.Current.Dispatcher.InvokeAsync(
                    () => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);

                var hxView = FindHxView(anlage);

                if (hxView != null && hxView.IsLoaded)
                {
                    try
                    {
                        var png = await hxView.CaptureModernDiagramPngAsync(useWinter, export);
                        if (png != null && png.Length > 0)
                            return png;
                    }
                    catch (Exception ex)
                    {
                        lastException = ex;
                        System.Diagnostics.Debug.WriteLine(
                            $"[ReportBuilder] HX capture attempt {attempt}/25 failed: {ex.Message}");
                    }
                }
                else
                {
                    System.Diagnostics.Debug.WriteLine(
                        $"[ReportBuilder] HX capture attempt {attempt}/25: HxView {(hxView == null ? "not found" : "not loaded")}");
                }

                await Task.Delay(200);
            }
        }
        finally
        {
            // Top-Level-Tab wiederherstellen falls geändert
            if (_main.SelectedTopLevelTab != previousTopTab)
                _main.SelectedTopLevelTab = previousTopTab;
        }

        var anlageName = anlage?.Title ?? "aktuelle Anlage";

        throw new InvalidOperationException(
            $"HX-Diagramm konnte für '{anlageName}' nicht rechtzeitig initialisiert und erfasst werden.",
            lastException);
    }

    private async Task<byte[]?> TryCaptureHxAsync(AnlageContentVm? anlage, bool useWinter)
        => await TryCaptureHxAsync(anlage, useWinter, export: null);

    private async Task<byte[]?> TryCaptureHxAsync(
        AnlageContentVm? anlage,
        bool useWinter,
        Lueftungstool.Wpf.Models.HxDiagram.HxExportOptions? export)
    {
        try
        {
            return await CaptureHxWithRetryAsync(anlage, useWinter, export);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"[ReportBuilder] HX-Capture {(useWinter ? "Winter" : "Sommer")} fehlgeschlagen für '{anlage?.Title ?? "aktuelle Anlage"}': {ex}");

            return null;
        }
    }

    /// <summary>
    /// Bestimmt für die Report-Ausgabe gemeinsame Achsen aus Sommer- und Winter-
    /// Datenstand (Hülle über alle genutzten HX-Punkte inkl. Heizung/Kühlung/
    /// Befeuchter/WRG). Sommer- und Winter-PNG werden danach im selben Ausschnitt
    /// und im selben Hochformat gerendert. <see cref="SchemaViewModel.UseWinter"/>
    /// wird nach der Messung wieder auf den Ausgangswert gesetzt.
    /// </summary>
    private async Task<Lueftungstool.Wpf.Models.HxDiagram.HxExportOptions?>
        ComputeHxExportOptionsAsync(AnlageContentVm? anlage)
    {
        var hxView = FindHxView(anlage);
        if (hxView?.DataContext is not SchemaViewModel vm)
            return null;

        var prevSeason = vm.UseWinter;
        try
        {
            double tMin = double.PositiveInfinity;
            double tMax = double.NegativeInfinity;
            double xMax = double.NegativeInfinity;
            bool any = false;

            async Task ProbeAsync(bool winter)
            {
                if (vm.UseWinter != winter) vm.UseWinter = winter;

                // Recalc läuft über MainViewModel-Debouncer – Dispatcher
                // pumpen + kurze Wartezeit reicht analog zum bestehenden
                // Capture-Flow.
                await System.Windows.Application.Current.Dispatcher.InvokeAsync(
                    () => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                await Task.Delay(400);
                await System.Windows.Application.Current.Dispatcher.InvokeAsync(
                    () => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);

                if (vm.TryGetHxUsedRange(out var t0, out var t1, out _, out var x1))
                {
                    if (t0 < tMin) tMin = t0;
                    if (t1 > tMax) tMax = t1;
                    if (x1 > xMax) xMax = x1;
                    any = true;
                }
            }

            await ProbeAsync(false);
            await ProbeAsync(true);

            if (!any) return null;

            return Lueftungstool.Wpf.Models.HxDiagram.HxExportOptions
                .ForPortraitReport(tMin, tMax, xMax);
        }
        finally
        {
            if (vm.UseWinter != prevSeason)
                vm.UseWinter = prevSeason;
        }
    }

    private static T? FindVisualChild<T>(System.Windows.DependencyObject root) where T : System.Windows.DependencyObject
    {
        int count = System.Windows.Media.VisualTreeHelper.GetChildrenCount(root);
        for (int i = 0; i < count; i++)
        {
            var child = System.Windows.Media.VisualTreeHelper.GetChild(root, i);
            if (child is T t) return t;
            var rec = FindVisualChild<T>(child);
            if (rec is not null) return rec;
        }
        return null;
    }
}
