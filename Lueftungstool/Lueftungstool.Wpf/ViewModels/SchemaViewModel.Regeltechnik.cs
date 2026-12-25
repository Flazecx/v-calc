using CommunityToolkit.Mvvm.ComponentModel;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services;
using Lueftungstool.Wpf.Services.Regeltechnik;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Text;

namespace Lueftungstool.Wpf.ViewModels;

public partial class SchemaViewModel
{
    // ── Allgemeine Funktionen ──────────────────────────────────────────────

    [ObservableProperty] private bool reglNachtAuskuehlung;
    [ObservableProperty] private bool reglCo2Steuerung;
    [ObservableProperty] private bool reglVav;
    [ObservableProperty] private bool reglKvr;
    [ObservableProperty] private bool reglWrgSteuerung;
    [ObservableProperty] private bool reglFrostschutzSteuerung;
    [ObservableProperty] private bool reglBedarfsgefuehrt;
    [ObservableProperty] private bool reglAnwesenheit;

    [ObservableProperty] private bool reglBrandfall;
    [ObservableProperty] private bool reglFreigabeNachlauf;

    // ── Betriebsart ───────────────────────────────────────────────────────
    public static IReadOnlyList<string> AvailableBetriebsarten { get; } = new[]
    {
        "",
        "Betriebsprogramm",
        "Volumenstromstufen",
    };

    [ObservableProperty] private string reglBetriebsart = "";

    private const string SequenceModuleVentilator = "Ventilator / Betriebsstufen";
    private const string SequenceModuleWrg = "WRG";
    private const string SequenceModuleHeater = "Lufterhitzer";
    private const string SequenceModuleCooler = "Luftkühler";
    private const string SequenceModuleHumidifier = "Befeuchter";
    private const string SequenceModuleSafety = "Sicherheit";

    public ObservableCollection<string> AvailableSequenceModules { get; } = new();

    [ObservableProperty] private string selectedSequenceModule = "";

    public bool HasSequenceModules => AvailableSequenceModules.Any();
    public bool HasNoSequenceModules => !AvailableSequenceModules.Any();

    public bool IsVentilatorSequenceModuleSelected => SelectedSequenceModule == SequenceModuleVentilator;
    public bool IsWrgSequenceModuleSelected => SelectedSequenceModule == SequenceModuleWrg;
    public bool IsHeaterSequenceModuleSelected => SelectedSequenceModule == SequenceModuleHeater;
    public bool IsCoolerSequenceModuleSelected => SelectedSequenceModule == SequenceModuleCooler;
    public bool IsHumidifierSequenceModuleSelected => SelectedSequenceModule == SequenceModuleHumidifier;
    public bool IsSafetySequenceModuleSelected => SelectedSequenceModule == SequenceModuleSafety;

    partial void OnSelectedSequenceModuleChanged(string value)
    {
        OnPropertyChanged(nameof(IsVentilatorSequenceModuleSelected));
        OnPropertyChanged(nameof(IsWrgSequenceModuleSelected));
        OnPropertyChanged(nameof(IsHeaterSequenceModuleSelected));
        OnPropertyChanged(nameof(IsCoolerSequenceModuleSelected));
        OnPropertyChanged(nameof(IsHumidifierSequenceModuleSelected));
        OnPropertyChanged(nameof(IsSafetySequenceModuleSelected));
    }

    partial void OnSelectedFuehrungsgroesseChanged(string value)
    {
        UpdateFanSequenceModeFlags();
        if (!_syncingFanSequenceFromModel) PersistFanSequenceSelectorToModel();
    }

    partial void OnSelectedSequenztypChanged(string value)
    {
        UpdateFanSequenceModeFlags();
        if (!_syncingFanSequenceFromModel) PersistFanSequenceSelectorToModel();
    }

    partial void OnFanStageCountChanged(int value)
    {
        if (!_syncingFanSequenceFromModel) RebuildStageRowsForCount(value);
    }

    partial void OnFanLinearStartChanged(double value)   { if (!_syncingFanSequenceFromModel) PersistFanSequenceLinearFieldsToModel(); RefreshStufenlosDiagram(); }
    partial void OnFanLinearEndChanged(double value)     { if (!_syncingFanSequenceFromModel) PersistFanSequenceLinearFieldsToModel(); RefreshStufenlosDiagram(); }
    partial void OnFanMinSupplyChanged(double value)     { if (!_syncingFanSequenceFromModel) PersistFanSequenceLinearFieldsToModel(); RefreshStufenlosDiagram(); }
    partial void OnFanMaxSupplyChanged(double value)     { if (!_syncingFanSequenceFromModel) PersistFanSequenceLinearFieldsToModel(); RefreshStufenlosDiagram(); }
    partial void OnFanMinExtractChanged(double value)    { if (!_syncingFanSequenceFromModel) PersistFanSequenceLinearFieldsToModel(); RefreshStufenlosDiagram(); }
    partial void OnFanMaxExtractChanged(double value)    { if (!_syncingFanSequenceFromModel) PersistFanSequenceLinearFieldsToModel(); RefreshStufenlosDiagram(); }

    // ── Regeltechnik-Zeilen (ein Eintrag pro regelbarem Apparat) ──────────

    public ObservableCollection<RegeltechnikRowViewModel> RegeltechnikRows { get; } = new();
    public ObservableCollection<OperatingStageRowViewModel> OperatingStageRows { get; } = new();

    // ── I/O-Liste ─────────────────────────────────────────────────────────

    public ObservableCollection<IoEntry> IoList { get; } = new();

    /// <summary>
    /// Tags of <see cref="IoEntry"/> instances that were deactivated because their linked
    /// <see cref="IoPointViewModel"/> was removed from the schema (Rule 2).
    /// Persisted so the deactivated state survives project reloads.
    /// Uses <see cref="IoEntry.SourceKey"/> (the original generated tag) so the mapping
    /// remains valid even when the displayed tag has been overridden.
    /// </summary>
    private readonly HashSet<string> _deactivatedIoEntryTags = new();

    /// <summary>
    /// Manual field-level overrides for generated <see cref="IoEntry"/> records.
    /// Keyed by <see cref="IoEntry.Id"/>; applied on top of every regeneration cycle
    /// so manual changes survive re-generation.
    /// </summary>
    private readonly Dictionary<Guid, IoPointOverride> _ioPointOverrides = new();

    /// <summary>
    /// Manual field-level overrides for generated <see cref="FunctionTextBlock"/> records.
    /// Matched by <see cref="TextBlockOverride.SectionKey"/> against
    /// <see cref="FunctionTextBlock.SectionKey"/>; applied via <see cref="MergeTextBlockOverrides"/>.
    /// </summary>
    private readonly List<TextBlockOverride> _textBlockOverrides = new();

    /// <summary>
    /// Letzter roher (un-gemergter) generierter Block-Stand. Quelle für die
    /// Stale-Baseline beim Setzen eines Overrides und für den Diff-Vergleich.
    /// </summary>
    private List<FunctionTextBlock> _lastGeneratedTextBlocks = new();

    /// <summary>
    /// IO entries added manually by the user (not derived from the generator).
    /// Appended to the generated list in <see cref="UpdateIoList"/>.
    /// </summary>
    private readonly List<IoEntry> _manualIoEntries = new();

    /// <summary>Read-only view of the current IO point overrides (keyed by IoEntry.Id).</summary>
    public IReadOnlyDictionary<Guid, IoPointOverride> IoPointOverrides => _ioPointOverrides;

    /// <summary>Read-only view of manually added IO entries.</summary>
    public IReadOnlyList<IoEntry> ManualIoEntries => _manualIoEntries;

    /// <summary>Read-only view of the current text block overrides.</summary>
    public IReadOnlyList<TextBlockOverride> TextBlockOverrides => _textBlockOverrides;

    /// <summary>
    /// Block-basierter Funktionsbeschrieb (generiert + Overrides gemergt), wie er
    /// im strukturierten Funktionsbeschrieb-Tab angezeigt wird. Wird von
    /// <see cref="RebuildFunctionBlocks"/> bei jedem Regeltechnik-Rebuild neu aufgebaut.
    /// </summary>
    public ObservableCollection<FunctionBlockViewModel> FunctionBlocks { get; } = new();

    // ── Gefilterte I/O-Liste ──────────────────────────────────────────────

    public ObservableCollection<IoEntry> FilteredIoList { get; } = new();

    // ── I/O-Filter ────────────────────────────────────────────────────────

    [ObservableProperty] private string ioFilterText = "";
    [ObservableProperty] private string ioFilterTyp = "";
    [ObservableProperty] private bool showDeactivatedIoEntries;

    public static IReadOnlyList<string> AvailableIoFilterTypen { get; } = new[]
    {
        "", "DI", "DO", "AI", "AO"
    };

    partial void OnIoFilterTextChanged(string value) => RebuildFilteredIoList();
    partial void OnIoFilterTypChanged(string value) => RebuildFilteredIoList();
    partial void OnShowDeactivatedIoEntriesChanged(bool value) => RebuildFilteredIoList();

    // ── I/O-Kennwerte (Summary) ───────────────────────────────────────────

    // Deaktivierte Einträge zählen nicht mit — die Summen müssen zur
    // wirksamen IO-Liste (Ausgabe/PDF) passen, nicht zum Rohbestand.
    public int IoTotalCount => IoList.Count(e => !e.IsDeactivated);
    public int IoDiCount => IoList.Count(e => !e.IsDeactivated && e.IoTyp == "DI");
    public int IoDoCount => IoList.Count(e => !e.IsDeactivated && e.IoTyp == "DO");
    public int IoAiCount => IoList.Count(e => !e.IsDeactivated && e.IoTyp == "AI");
    public int IoAoCount => IoList.Count(e => !e.IsDeactivated && e.IoTyp == "AO");

    // ── Generierte Funktionssequenzen ──────────────────────────────────────

    [ObservableProperty] private string funktionsSequenzen = "";

    // ── Leer-Zustand Hinweise ─────────────────────────────────────────────

    public bool HatRegelbarApparate => RegeltechnikRows.Any();
    public bool HatOperatingStageRows => OperatingStageRows.Any();
    public bool HatKeineOperatingStageRows => !OperatingStageRows.Any();
    public bool HatKeineRegelbarApparate => !RegeltechnikRows.Any();
    public bool IoListeLeer => IoList.Count == 0;
    public bool FilteredIoListeLeer => FilteredIoList.Count == 0;

    // ── Summary-Panel (Komplettheitsgrad & Kennzahlen) ───────────────────

    public int MsrlApparateGesamt => RegeltechnikRows.Count;
    public int MsrlApparateKonfiguriert => RegeltechnikRows.Count(r => r.HasRegelTyp);

    public int MsrlKomplettheitProzent =>
        MsrlApparateGesamt == 0 ? 0 : (int)Math.Round(100.0 * MsrlApparateKonfiguriert / MsrlApparateGesamt);

    public bool MsrlIstVollstaendig => MsrlApparateGesamt > 0 && MsrlApparateKonfiguriert == MsrlApparateGesamt;

    public int MsrlAktiveFunktionenCount
    {
        get
        {
            int count = 0;
            if (ReglNachtAuskuehlung) count++;
            if (ReglCo2Steuerung) count++;
            if (ReglVav) count++;
            if (ReglKvr) count++;
            if (ReglWrgSteuerung) count++;
            if (ReglFrostschutzSteuerung) count++;
            if (ReglBedarfsgefuehrt) count++;
            if (ReglAnwesenheit) count++;
            if (ReglBrandfall) count++;
            if (ReglFreigabeNachlauf) count++;
            return count;
        }
    }

    // ── Kontextuelle Empfehlungen ────────────────────────────────────────

    public ObservableCollection<MsrlEmpfehlung> MsrlEmpfehlungen { get; } = new();

    public bool HatMsrlEmpfehlungen => MsrlEmpfehlungen.Count > 0;

    private void RebuildMsrlEmpfehlungen()
    {
        var rows = RegeltechnikRows
            .Select(r => new MsrlRecommendationService.Row(r.Device.Typ, r.DisplayName, r.HasRegelTyp))
            .ToList();

        MsrlEmpfehlungen.Clear();
        foreach (var empfehlung in MsrlRecommendationService.Build(
                     rows,
                     WrgEnabled,
                     ReglFrostschutzSteuerung,
                     ReglWrgSteuerung,
                     ReglCo2Steuerung,
                     ReglVav,
                     ReglBrandfall,
                     ReglBetriebsart))
        {
            MsrlEmpfehlungen.Add(empfehlung);
        }

        OnPropertyChanged(nameof(HatMsrlEmpfehlungen));
    }

    /// <summary>
    /// I/O-Liste als Excel exportieren (Übergabe an Elektro-/MSR-Fachplaner).
    /// </summary>
    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void ExportIoListe()
    {
        if (IoList.Count == 0) return;

        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            Filter = "Excel-Datei (*.xlsx)|*.xlsx",
            DefaultExt = ".xlsx",
            FileName = $"IO-Liste {DateTime.Now:yyyy-MM-dd}.xlsx",
            Title = "I/O-Liste exportieren",
        };
        Services.StartOrdner.FuerExport(dlg);
        if (dlg.ShowDialog() != true) return;

        try
        {
            new Services.ExcelExportService().ExportIoListeExcel(dlg.FileName, "", IoList.ToList());
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(
                $"Export fehlgeschlagen:\n{ex.Message}", "I/O-Liste",
                System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
            return;
        }

        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = dlg.FileName,
                UseShellExecute = true
            });
        }
        catch
        {
            // Datei öffnen ist optional; Export war erfolgreich
        }
    }

    /// <summary>
    /// Quick-Fix einer MSRL-Empfehlung ausführen. Die Zustandsänderung löst über
    /// die bestehenden PropertyChanged-Hooks den vollen Regeltechnik-Rebuild aus,
    /// wodurch die Empfehlung verschwindet.
    /// </summary>
    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void ApplyMsrlFix(MsrlEmpfehlung? empfehlung)
    {
        switch (empfehlung?.FixAction)
        {
            case MsrlFixAction.FrostschutzAktivieren:
                ReglFrostschutzSteuerung = true;
                break;
            case MsrlFixAction.WrgSteuerungAktivieren:
                ReglWrgSteuerung = true;
                break;
            case MsrlFixAction.VavAktivieren:
                ReglVav = true;
                break;
            case MsrlFixAction.BrandfallAktivieren:
                ReglBrandfall = true;
                break;
            case MsrlFixAction.BetriebsartBetriebsprogramm:
                ReglBetriebsart = "Betriebsprogramm";
                break;
            case MsrlFixAction.StandardRegelTypenZuweisen:
                foreach (var row in RegeltechnikRows.Where(r => !r.HasRegelTyp))
                {
                    var standard = RegelTypDefaults.For(row.Device.Typ);
                    if (standard is not null) row.RegelTyp = standard;
                }
                break;
        }
    }

    // ── Inline-Vorschauen (Kurztext pro Funktionsgruppe) ─────────────────

    public string VorschauVolumenstrom
    {
        get
        {
            var parts = new List<string>();
            if (ReglVav) parts.Add("VAV aktiv → Frequenzumrichter steuert Volumenstrom");
            if (ReglKvr) parts.Add("KVR aktiv → Konstanter Volumenstrom");
            if (!string.IsNullOrWhiteSpace(ReglBetriebsart))
                parts.Add($"Betriebsart: {ReglBetriebsart}");
            if (OperatingStageRows.Any())
                parts.Add($"{OperatingStageRows.Count} Betriebsstufe(n) definiert");
            return parts.Count > 0 ? string.Join(" · ", parts) : "";
        }
    }

    public string VorschauKomfort
    {
        get
        {
            var parts = new List<string>();
            if (ReglNachtAuskuehlung) parts.Add("Nacht-Auskühlung");
            if (ReglCo2Steuerung) parts.Add("CO₂-Sensor");
            if (ReglBedarfsgefuehrt) parts.Add("Bedarfsgeführt");
            if (ReglAnwesenheit) parts.Add("Präsenzmelder");
            return parts.Count > 0 ? string.Join(" · ", parts) : "";
        }
    }

    public string VorschauSicherheit
    {
        get
        {
            var parts = new List<string>();
            if (ReglWrgSteuerung) parts.Add("WRG-Steuerung");
            if (ReglFrostschutzSteuerung) parts.Add("Frostschutz");
            if (ReglBrandfall) parts.Add("Brandfall");
            if (ReglFreigabeNachlauf) parts.Add("Freigabe/Nachlauf");
            return parts.Count > 0 ? string.Join(" · ", parts) : "";
        }
    }

    public bool HatVorschauVolumenstrom => !string.IsNullOrEmpty(VorschauVolumenstrom);
    public bool HatVorschauKomfort => !string.IsNullOrEmpty(VorschauKomfort);
    public bool HatVorschauSicherheit => !string.IsNullOrEmpty(VorschauSicherheit);

    private void NotifyMsrlSummaryChanged()
    {
        OnPropertyChanged(nameof(MsrlApparateGesamt));
        OnPropertyChanged(nameof(MsrlApparateKonfiguriert));
        OnPropertyChanged(nameof(MsrlKomplettheitProzent));
        OnPropertyChanged(nameof(MsrlIstVollstaendig));
        OnPropertyChanged(nameof(MsrlAktiveFunktionenCount));
        OnPropertyChanged(nameof(VorschauVolumenstrom));
        OnPropertyChanged(nameof(VorschauKomfort));
        OnPropertyChanged(nameof(VorschauSicherheit));
        OnPropertyChanged(nameof(HatVorschauVolumenstrom));
        OnPropertyChanged(nameof(HatVorschauKomfort));
        OnPropertyChanged(nameof(HatVorschauSicherheit));
        RebuildMsrlEmpfehlungen();
    }

    // ── Fan Sequence Editor – Führungsgröße + Sequenztyp ─────────────────

    public static IReadOnlyList<string> AvailableFuehrungsgroessen { get; } = new[]
    {
        "CO₂", "Druck", "Präsenz", "Zeitprogramm", "Hand",
    };

    public static IReadOnlyList<string> AvailableSequenztypen { get; } = new[]
    {
        "Stufen", "Stufenlos", "Konstantdruck", "KVR",
    };

    [ObservableProperty] private string selectedFuehrungsgroesse = "CO₂";
    [ObservableProperty] private string selectedSequenztyp = "Stufen";

    [ObservableProperty] private int fanStageCount = 4;

    [ObservableProperty] private double fanLinearStart;
    [ObservableProperty] private double fanLinearEnd;
    [ObservableProperty] private double fanMinSupply;
    [ObservableProperty] private double fanMaxSupply;
    [ObservableProperty] private double fanMinExtract;
    [ObservableProperty] private double fanMaxExtract;

    public bool IsCo2StufeMode       => SelectedFuehrungsgroesse == "CO₂"  && SelectedSequenztyp == "Stufen";
    public bool IsCo2StufenlosMode   => SelectedFuehrungsgroesse == "CO₂"  && SelectedSequenztyp == "Stufenlos";
    public bool IsDruckStufenlosMode => SelectedFuehrungsgroesse == "Druck" && SelectedSequenztyp == "Stufenlos";
    public bool IsFanSequencePlaceholderMode => !IsCo2StufeMode && !IsCo2StufenlosMode && !IsDruckStufenlosMode;

    private bool _syncingFanSequenceFromModel;

    // ── WRG-Kontext (für kontextbezogene Funktionshinweise) ───────────────

    public bool HatWrgKontext => WrgEnabled;

    // ── Regeltechnik-Rebuild-Koordinator ──────────────────────────────────

    /// <summary>
    /// Raised after the full Regeltechnik rebuild chain has completed.
    /// Carries the <see cref="ChangeTrigger"/> that caused the rebuild (if any).
    /// <para>
    /// <see cref="AnlageContentVm"/> subscribes to this event to trigger a
    /// <c>PlantComponentRegistry</c> rebuild — replacing the former implicit
    /// <c>PropertyChanged(DerivedControlConcept)</c> snooping.
    /// </para>
    /// </summary>
    public event EventHandler<ChangeTrigger?>? RegeltechnikRebuilt;

    /// <summary>
    /// Single entry-point for the Regeltechnik rebuild chain.  Every change that
    /// affects the Regeltechnik state (device add/remove, flag toggle, RegelTyp
    /// change, WRG toggle) should call this method instead of triggering a
    /// multi-level <c>PropertyChanged</c> cascade.
    /// <para>
    /// Steps (explicit, sequential, no hidden cascading):
    /// <list type="number">
    ///   <item><see cref="RebuildRegeltechnikRows"/> — syncs rows with current Devices</item>
    ///   <item><see cref="UpdateIoList"/> — regenerates IO entries + syncs IoPoints</item>
    ///   <item><see cref="UpdateFunktionsSequenzen"/> — regenerates sequence text</item>
    ///   <item><see cref="RebuildDerivedControlConcept"/> — maps schema → ControlConceptDefinition</item>
    ///   <item>Fires <see cref="RegeltechnikRebuilt"/> so downstream modules react</item>
    /// </list>
    /// </para>
    /// </summary>
    public void OnRegeltechnikStateChanged()
    {
        RebuildRegeltechnikRows();
        RebuildDerivedControlConcept();
        RebuildSequenceEditorModules();
        UpdateIoList();
        UpdateFunktionsSequenzen();
        NotifyMsrlSummaryChanged();

        // Nach IO-Liste + Sequenzen erneut aufbauen, damit die Kapitel
        // „Funktionssequenzen" und „MSR-Punkte" den aktuellen Stand zeigen
        // (RebuildDerivedControlConcept läuft davor und wäre einen Schritt hinterher).
        RebuildFunctionBlocks();

        var trigger = LastChangeTrigger;
        RegeltechnikRebuilt?.Invoke(this, trigger);
    }
    // ── Initialisierung (wird vom Konstruktor der Haupt-Partial aufgerufen) ─


    private void InitRegeltechnik()
    {
        // Wenn sich die Geräteliste ändert → voller Rebuild
        Devices.CollectionChanged += (_, e) =>
        {
            LastChangeTrigger = ResolveDeviceChangeTrigger(e);
            OnRegeltechnikStateChanged();
        };

        // Wenn allgemeine Funktionen sich ändern → voller Rebuild
        PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is
                nameof(ReglNachtAuskuehlung) or
                nameof(ReglCo2Steuerung) or
                nameof(ReglVav) or
                nameof(ReglKvr) or
                nameof(ReglWrgSteuerung) or
                nameof(ReglFrostschutzSteuerung) or
                nameof(ReglBedarfsgefuehrt) or
                nameof(ReglAnwesenheit) or
                nameof(ReglBetriebsart) or
                nameof(ReglBrandfall) or
                nameof(ReglFreigabeNachlauf))
            {
                LastChangeTrigger = ResolveRegeltechnikTrigger(e.PropertyName);
                OnRegeltechnikStateChanged();
            }

            if (e.PropertyName == nameof(WrgEnabled))
            {
                OnPropertyChanged(nameof(HatWrgKontext));
            }

            // WRG-Zustand fliesst in Empfehlungen + WRG-I/O ein → ebenfalls Rebuild. Mit dem
            // Frostschutz kommt und geht der Fühler, der «FOL min» überwacht.
            if (e.PropertyName is nameof(WrgEnabled) or nameof(SelectedWrgTyp) or nameof(FrostschutzEnabled))
            {
                LastChangeTrigger = new ChangeTrigger(
                    e.PropertyName switch
                    {
                        nameof(WrgEnabled) => $"WRG {(WrgEnabled ? "aktiviert" : "deaktiviert")}",
                        nameof(FrostschutzEnabled) => $"Frostschutz {(FrostschutzEnabled ? "aktiviert" : "deaktiviert")}",
                        _ => $"WRG-Typ → {Utilities.ApparatUtilities.GetLabel(SelectedWrgTyp)}",
                    },
                    ChangeTriggerKind.RegeltechnikToggle);
                OnRegeltechnikStateChanged();
            }
        };
    }

    /// <summary>
    /// Builds a <see cref="ChangeTrigger"/> describing which Regeltechnik flag was toggled.
    /// </summary>
    private ChangeTrigger? ResolveRegeltechnikTrigger(string? propertyName)
    {
        string? label = propertyName switch
        {
            nameof(ReglNachtAuskuehlung)     => $"Nachtauskühlung {OnOff(ReglNachtAuskuehlung)}",
            nameof(ReglCo2Steuerung)         => $"CO₂-Steuerung {OnOff(ReglCo2Steuerung)}",
            nameof(ReglVav)                  => $"VAV {OnOff(ReglVav)}",
            nameof(ReglKvr)                  => $"KVR {OnOff(ReglKvr)}",
            nameof(ReglWrgSteuerung)         => $"WRG-Steuerung {OnOff(ReglWrgSteuerung)}",
            nameof(ReglFrostschutzSteuerung) => $"Frostschutzsteuerung {OnOff(ReglFrostschutzSteuerung)}",
            nameof(ReglBedarfsgefuehrt)      => $"Bedarfsgeführte Lüftung {OnOff(ReglBedarfsgefuehrt)}",
            nameof(ReglAnwesenheit)          => $"Anwesenheitserkennung {OnOff(ReglAnwesenheit)}",
            nameof(ReglBrandfall)            => $"Brandfallsteuerung {OnOff(ReglBrandfall)}",
            nameof(ReglFreigabeNachlauf)     => $"Freigabe/Nachlauf {OnOff(ReglFreigabeNachlauf)}",
            nameof(ReglBetriebsart)          => string.IsNullOrWhiteSpace(ReglBetriebsart)
                                                    ? "Betriebsart zurückgesetzt"
                                                    : $"Betriebsart → {ReglBetriebsart}",
            _ => null,
        };

        return label is not null
            ? new ChangeTrigger(label, ChangeTriggerKind.RegeltechnikToggle)
            : null;

        static string OnOff(bool value) => value ? "aktiviert" : "deaktiviert";
    }

    /// <summary>
    /// Builds a <see cref="ChangeTrigger"/> from a device-collection change event.
    /// </summary>
    private static ChangeTrigger? ResolveDeviceChangeTrigger(NotifyCollectionChangedEventArgs e)
    {
        var label = e.Action switch
        {
            NotifyCollectionChangedAction.Add when e.NewItems?[0] is DeviceViewModel dev
                => $"{(string.IsNullOrWhiteSpace(dev.Name) ? dev.Typ.ToString() : dev.Name)} hinzugefügt",
            NotifyCollectionChangedAction.Remove when e.OldItems?[0] is DeviceViewModel dev
                => $"{(string.IsNullOrWhiteSpace(dev.Name) ? dev.Typ.ToString() : dev.Name)} entfernt",
            _ => "Schema-Apparate geändert",
        };

        return new ChangeTrigger(label, ChangeTriggerKind.SchemaDeviceChange);
    }

    /// <summary>
    /// Baut die Regeltechnik-Zeilen aus der aktuellen Geräteliste neu auf.
    /// Nur Apparate mit einer relevanten Regelungsart werden aufgelistet.
    /// </summary>
    public void RebuildRegeltechnikRows()
    {
        // Bestehende PropertyChanged-Handler sauber abmelden
        foreach (var row in RegeltechnikRows)
            row.Device.PropertyChanged -= OnRegeltechnikDeviceChanged;

        RegeltechnikRows.Clear();

        foreach (var dev in Devices)
        {
            if (!IsRegelbareTyp(dev.Typ)) continue;

            var row = new RegeltechnikRowViewModel(dev);
            dev.PropertyChanged += OnRegeltechnikDeviceChanged;
            RegeltechnikRows.Add(row);
        }

        OnPropertyChanged(nameof(HatRegelbarApparate));
        OnPropertyChanged(nameof(HatKeineRegelbarApparate));
    }

    public void RebuildOperatingStageRows()
    {
        foreach (var row in OperatingStageRows)
            row.PropertyChanged -= OnOperatingStageRowChanged;

        OperatingStageRows.Clear();

        // Prefer the new FanSequenceDefinition (Stufen mode) as the primary source;
        // fall back to the legacy OperatingStagePrograms for backward compatibility.
        var fanSeq = DerivedControlConcept.FanSequence;
        if (fanSeq is { Mode: FanSequenceMode.Stufen, Stages.Count: > 0 })
        {
            foreach (var stage in fanSeq.Stages.OrderBy(s => s.StageNo))
            {
                var def = new OperatingStageDefinition
                {
                    StageNo            = stage.StageNo,
                    Label              = stage.Label,
                    LowerBound         = stage.LowerBound,
                    UpperBound         = stage.UpperBound,
                    SupplyAirflow_m3h  = stage.SupplyAirflow_m3h,
                    ExtractAirflow_m3h = stage.ExtractAirflow_m3h,
                };
                var row = OperatingStageRowViewModel.FromDefinition(def);
                row.PropertyChanged += OnOperatingStageRowChanged;
                OperatingStageRows.Add(row);
            }
        }
        else
        {
            var program = DerivedControlConcept.OperatingStagePrograms.FirstOrDefault();
            if (program is not null)
            {
                foreach (var stage in program.Stages.OrderBy(s => s.StageNo))
                {
                    var row = OperatingStageRowViewModel.FromDefinition(stage);
                    row.PropertyChanged += OnOperatingStageRowChanged;
                    OperatingStageRows.Add(row);
                }
            }
        }

        OnPropertyChanged(nameof(HatOperatingStageRows));
        OnPropertyChanged(nameof(HatKeineOperatingStageRows));
        SyncFanSequenceEditorFromModel();
    }

    public void RebuildSequenceEditorModules()
    {
        var previousSelection = SelectedSequenceModule;

        AvailableSequenceModules.Clear();

        if (DerivedControlConcept.FanSequence is not null || HatOperatingStageRows)
            AvailableSequenceModules.Add(SequenceModuleVentilator);

        if (WrgEnabled)
            AvailableSequenceModules.Add(SequenceModuleWrg);

        if (RegeltechnikRows.Any(r => r.Device.Typ == ApparatTyp.Lufterhitzer))
            AvailableSequenceModules.Add(SequenceModuleHeater);

        if (RegeltechnikRows.Any(r => r.Device.Typ == ApparatTyp.Luftkuehler))
            AvailableSequenceModules.Add(SequenceModuleCooler);

        if (RegeltechnikRows.Any(r => r.Device.Typ == ApparatTyp.Befeuchter))
            AvailableSequenceModules.Add(SequenceModuleHumidifier);

        // Der Frostgrenzwert der Sicherheitssequenz steht im Regelkreis «Frostschutz», sobald der
        // Frostschutz der Anlage eingeschaltet ist – auch ohne die Schalter der Regelfunktionen.
        // Der Editor ist darum immer erreichbar, wenn es die Sequenz gibt.
        if (ReglFrostschutzSteuerung || ReglBrandfall || ReglFreigabeNachlauf
            || DerivedControlConcept.SafetySequence is not null)
            AvailableSequenceModules.Add(SequenceModuleSafety);

        SelectedSequenceModule = AvailableSequenceModules.Contains(previousSelection)
            ? previousSelection
            : AvailableSequenceModules.FirstOrDefault() ?? "";

        OnPropertyChanged(nameof(HasSequenceModules));
        OnPropertyChanged(nameof(HasNoSequenceModules));
    }

    private void OnOperatingStageRowChanged(object? sender, PropertyChangedEventArgs e)
    {
        PersistOperatingStageRowsToControlConcept();
        RefreshCo2StufeDiagram();
    }

    private void PersistOperatingStageRowsToControlConcept()
    {
        _controlConceptUserValues ??= new ControlConceptDefinition
        {
            Setpoints = _derivedControlConcept.Setpoints,
            OperatingMode = _derivedControlConcept.OperatingMode,
            Safety = _derivedControlConcept.Safety,
            Functions = _derivedControlConcept.Functions
        };

        var updatedLegacyStages = OperatingStageRows
            .OrderBy(r => r.StageNo)
            .Select(r => r.ToDefinition())
            .ToList();

        // Keep the legacy OperatingStageProgramDefinition in sync for
        // backward compatibility (e.g. report generation that still reads it).
        var existingProgram = _derivedControlConcept.OperatingStagePrograms.FirstOrDefault();

        var updatedProgram = new OperatingStageProgramDefinition
        {
            Name        = existingProgram?.Name        ?? "CO2-Betriebsstufen",
            TriggerType = existingProgram?.TriggerType ?? StageTriggerType.Co2,
            TriggerUnit = existingProgram?.TriggerUnit ?? "ppm",
            Stages      = updatedLegacyStages,
        };

        _controlConceptUserValues.OperatingStagePrograms = new List<OperatingStageProgramDefinition> { updatedProgram };
        _derivedControlConcept.OperatingStagePrograms    = new List<OperatingStageProgramDefinition> { updatedProgram };

        // Also update the generalized FanSequenceDefinition so both models stay consistent.
        var existingSeq = _derivedControlConcept.FanSequence;
        var updatedFanStages = updatedLegacyStages
            .Select(s => new FanStageDefinition
            {
                StageNo            = s.StageNo,
                Label              = s.Label,
                LowerBound         = s.LowerBound,
                UpperBound         = s.UpperBound,
                SupplyAirflow_m3h  = s.SupplyAirflow_m3h,
                ExtractAirflow_m3h = s.ExtractAirflow_m3h,
            })
            .ToList();

        double maxSupply  = updatedFanStages.Count > 0 ? updatedFanStages.Max(s => s.SupplyAirflow_m3h)  : 0;
        double maxExtract = updatedFanStages.Count > 0 ? updatedFanStages.Max(s => s.ExtractAirflow_m3h) : 0;

        // Wer eine Luftmenge oder die Zahl der Stufen ändert, übernimmt die Stufen: Sie folgen
        // der Auslegungsluftmenge dann nicht mehr. Bezeichnung und Schaltgrenzen ändern daran nichts.
        var bisherigeStufen = existingSeq?.Stages.OrderBy(s => s.StageNo).ToList();
        bool luftmengenUnveraendert =
            bisherigeStufen is not null
            && bisherigeStufen.Count == updatedFanStages.Count
            && bisherigeStufen.Zip(updatedFanStages, (alt, neu) =>
                    alt.SupplyAirflow_m3h == neu.SupplyAirflow_m3h
                    && alt.ExtractAirflow_m3h == neu.ExtractAirflow_m3h)
                .All(gleich => gleich);

        var updatedFanSeq = new FanSequenceDefinition
        {
            InputType             = existingSeq?.InputType             ?? FanSequenceInputType.CO2,
            Mode                  = existingSeq?.Mode                  ?? FanSequenceMode.Stufen,
            DisplayName           = existingSeq?.DisplayName           ?? updatedProgram.Name,
            InputUnit             = existingSeq?.InputUnit             ?? updatedProgram.TriggerUnit,
            MinAirflowSupply_m3h  = existingSeq?.MinAirflowSupply_m3h  ?? 0,
            MaxAirflowSupply_m3h  = maxSupply,
            MinAirflowExtract_m3h = existingSeq?.MinAirflowExtract_m3h ?? 0,
            MaxAirflowExtract_m3h = maxExtract,
            LinearStart           = existingSeq?.LinearStart           ?? 0,
            LinearEnd             = existingSeq?.LinearEnd             ?? 0,
            PressureMinPa         = existingSeq?.PressureMinPa         ?? 0,
            PressureMaxPa         = existingSeq?.PressureMaxPa         ?? 0,
            Stages                = updatedFanStages,
            LuftmengenFolgenAuslegung = existingSeq?.LuftmengenFolgenAuslegung == true && luftmengenUnveraendert,
        };

        _controlConceptUserValues.FanSequence = updatedFanSeq;
        _derivedControlConcept.FanSequence    = updatedFanSeq;

        OnPropertyChanged(nameof(DerivedControlConcept));
    }
        
    private void OnRegeltechnikDeviceChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DeviceViewModel.RegelTyp))
        {
            if (sender is DeviceViewModel dev)
                LastChangeTrigger = new ChangeTrigger(
                    $"{dev.Name} Regelungsart → {dev.RegelTyp}",
                    ChangeTriggerKind.RegeltechnikToggle);
            OnRegeltechnikStateChanged();
        }
    }

    private static bool IsRegelbareTyp(ApparatTyp typ) =>
        typ is ApparatTyp.Ventilator or
               ApparatTyp.Lufterhitzer or
               ApparatTyp.Luftkuehler or
               ApparatTyp.Befeuchter or
               // Klappen: Antriebsart wählbar (stetig / auf-zu / antriebslos).
               ApparatTyp.Einstellklappe or
               ApparatTyp.Jalousieklappe or
               ApparatTyp.GliederklappeGleichlauf or
               ApparatTyp.GliederklappeGegenlauf or
               ApparatTyp.Brandschutzklappe or
               // Mischbox: Antriebe für Aussenluft- + Umluftklappe (ZUL resultierend).
               ApparatTyp.Mischbox;

    /// <summary>WPF-freie Projektion der Regeltechnik-Zeilen für die Text-Builder.</summary>
    private List<RegeltechnikRowData> ProjectRegeltechnikRows()
        => RegeltechnikRows
            .Select(r => new RegeltechnikRowData(r.Device.Typ, r.DisplayName, r.RegelTyp))
            .ToList();

    /// <summary>Schnappschuss der Regl*-Flags für die Text-Builder.</summary>
    private RegeltechnikFlags SnapshotRegeltechnikFlags()
        => new(
            ReglNachtAuskuehlung,
            ReglCo2Steuerung,
            ReglVav,
            ReglKvr,
            ReglWrgSteuerung,
            ReglFrostschutzSteuerung,
            ReglBedarfsgefuehrt,
            ReglAnwesenheit,
            ReglBrandfall,
            ReglFreigabeNachlauf);

    /// <summary>Kennung ohne ihre Ziffern: dieselbe, wenn nur die laufende Nummer eine andere ist.</summary>
    private static string OhneNummer(string kennung)
        => string.Concat(kennung.Where(c => !char.IsAsciiDigit(c)));

    /// <summary>
    /// Leitet aus den aktuellen Regeltechnik-Einstellungen eine I/O-Liste ab.
    /// </summary>
    public void UpdateIoList()
    {
        // Regelbare Apparate + Filter (Filter sind nicht regelbar, brauchen aber einen Feld-Δp-Wächter).
        // Filter durchnummerieren, damit die IO-Tags (z. B. „Filter 1-PD") bei mehreren Filtern eindeutig sind.
        var rows = RegeltechnikRows
            .Select(r => new IoListGenerator.IoDeviceRow(
                r.DisplayName, r.Device.Id, r.Device.Typ, r.RegelTyp,
                Antrieb: r.Device.GetParamActive(Services.Schema.VentilatorAntrieb.ParamKey),
                Ausloesung: r.Device.GetParamActive(Services.Schema.BskAusloesung.ParamKey)))
            .Concat(Devices.Where(d => d.Typ == ApparatTyp.Filter)
                .Select((d, i) => new IoListGenerator.IoDeviceRow($"Filter {i + 1}", d.Id, d.Typ, "")));

        var entries = IoListGenerator.Generate(
            rows,
            hasFrostschutz: ReglFrostschutzSteuerung,
            hasBrandfall: ReglBrandfall,
            hasFreigabeNachlauf: ReglFreigabeNachlauf,
            hasCo2Steuerung: ReglCo2Steuerung,
            hasAnwesenheit: ReglAnwesenheit,
            hasWrgSteuerung: WrgEnabled && ReglWrgSteuerung,
            wrgTyp: SelectedWrgTyp,
            hasFortluftBegrenzung: WrgFolMinWirksam,
            hatWasserErhitzer: Devices.Any(d => d.Typ == ApparatTyp.Lufterhitzer) && HeaterSeqKannEinfrieren);

        // Doppelte Mess-Fühler (Temperatur/Feuchte) im GLEICHEN Medium zu EINEM gemeinsamen Fühler
        // zusammenführen — z. B. der von Lufterhitzer UND Luftkühler erzeugte Zulufttemperaturfühler.
        // Aussen-/Raumfühler (andere Bezeichnung) und gerätespezifische Sensoren bleiben getrennt.
        entries = IoListGenerator.MergeDuplicateMeasurementSensors(
            entries, id => Devices.FirstOrDefault(d => d.Id == id)?.Medium);

        // Build ID lookup using the stable SourceKey (original generated tag) so that
        // overridden tags do not break ID preservation across re-generation cycles.
        // Zwei Einträge dürfen dieselbe Kennung tragen (etwa zwei von Hand erfasste): Der erste
        // gibt seine ID weiter, die Liste entsteht trotzdem.
        var existingIdsBySourceKey = new Dictionary<string, Guid>(StringComparer.Ordinal);

        // Die Kennung eines Filters trägt eine laufende Nummer («Filt-1-PD»). Fällt ein Filter weg
        // oder kommt einer dazu, rutscht sie zum nächsten Apparat. Darum zuerst nach dem Apparat
        // suchen: Sein Datenpunkt bleibt derselbe – samt Symbol und Anpassungen des Anwenders.
        var idsJeApparat = new Dictionary<(int Apparat, string Kennung), Guid>();
        var mehrdeutig = new HashSet<(int Apparat, string Kennung)>();
        var apparatJeKennung = new Dictionary<string, int?>(StringComparer.Ordinal);
        foreach (var vorhanden in IoList)
        {
            var kennung = vorhanden.SourceKey ?? vorhanden.Tag;
            existingIdsBySourceKey.TryAdd(kennung, vorhanden.Id);
            apparatJeKennung.TryAdd(kennung, vorhanden.SourceDeviceId);
            if (vorhanden.SourceDeviceId is int apparat
                && !idsJeApparat.TryAdd((apparat, OhneNummer(kennung)), vorhanden.Id))
                mehrdeutig.Add((apparat, OhneNummer(kennung)));
        }
        foreach (var schluessel in mehrdeutig)
            idsJeApparat.Remove(schluessel);

        IoList.Clear();
        foreach (var e in entries)
        {
            // Record the original generated tag as the stable SourceKey before any override.
            e.SourceKey = e.Tag;

            // Preserve existing entry ID so IoPoint links survive regeneration.
            if (e.SourceDeviceId is int eigener
                && idsJeApparat.Remove((eigener, OhneNummer(e.SourceKey)), out var beimApparat))
                e.Id = beimApparat; // derselbe Datenpunkt desselben Apparats
            else if (existingIdsBySourceKey.TryGetValue(e.SourceKey, out var existingId)
                     && !(e.SourceDeviceId is int neuer
                          && apparatJeKennung[e.SourceKey] is int bisheriger && neuer != bisheriger))
                e.Id = existingId; // die Kennung gehörte nicht einem anderen Apparat
            else if (_zurueckgeholteIoIds is not null
                     && _zurueckgeholteIoIds.TryGetValue(e.SourceKey, out var frueher))
                e.Id = frueher; // Apparat kommt durch «Rückgängig» zurück, samt seinen Anpassungen

            // Apply manual field-level override if one exists for this entry.
            if (_ioPointOverrides.TryGetValue(e.Id, out var ovr))
            {
                if (ovr.IsDeactivated)
                {
                    e.IsDeactivated = true;
                }
                else
                {
                    if (ovr.Tag != null)        e.Tag         = ovr.Tag;
                    if (ovr.Bezeichnung != null) e.Bezeichnung = ovr.Bezeichnung;
                    if (ovr.Einheit != null)     e.Einheit     = ovr.Einheit;
                    if (ovr.Bemerkung != null)   e.Bemerkung   = ovr.Bemerkung;
                    e.Origin = IoEntryOrigin.Overridden;
                }
            }

            // Rule 2: restore deactivated state if this entry was previously deactivated
            // via schema IoPoint deletion (tracked by original SourceKey).
            if (_deactivatedIoEntryTags.Contains(e.SourceKey))
                e.IsDeactivated = true;

            IoList.Add(e);
        }

        // Append manually added entries after generated ones.
        var nextNr = IoList.Count > 0 ? IoList.Max(e => e.Nr) + 1 : 1;
        foreach (var manual in _manualIoEntries)
        {
            manual.Nr = nextNr++;
            IoList.Add(manual);
        }

        // Synchronise schema IoPoints with the updated IoList (Rules 1 & 3).
        SyncIoListToIoPoints();

        // Kennwerte aktualisieren
        OnPropertyChanged(nameof(IoTotalCount));
        OnPropertyChanged(nameof(IoDiCount));
        OnPropertyChanged(nameof(IoDoCount));
        OnPropertyChanged(nameof(IoAiCount));
        OnPropertyChanged(nameof(IoAoCount));
        OnPropertyChanged(nameof(IoListeLeer));

        RebuildFilteredIoList();
    }

    /// <summary>
    /// Erstellt die gefilterte I/O-Liste aus den aktiven Filterkriterien.
    /// </summary>
    private void RebuildFilteredIoList()
    {
        var filtered = IoList.AsEnumerable();

        if (!ShowDeactivatedIoEntries)
            filtered = filtered.Where(e => !e.IsDeactivated);

        if (!string.IsNullOrWhiteSpace(IoFilterTyp))
            filtered = filtered.Where(e => e.IoTyp == IoFilterTyp);

        if (!string.IsNullOrWhiteSpace(IoFilterText))
        {
            var search = IoFilterText.Trim().ToLowerInvariant();
            filtered = filtered.Where(e =>
                e.Tag.ToLowerInvariant().Contains(search) ||
                e.Bezeichnung.ToLowerInvariant().Contains(search) ||
                e.Apparat.ToLowerInvariant().Contains(search));
        }

        FilteredIoList.Clear();
        foreach (var e in filtered)
            FilteredIoList.Add(e);

        OnPropertyChanged(nameof(FilteredIoListeLeer));
    }

    /// <summary>
    /// Erstellt strukturierte Funktionssequenzen aus den gewählten Optionen.
    /// </summary>
    public void UpdateFunktionsSequenzen()
    {
        FunktionsSequenzen = RegeltechnikSequenceBuilder.Build(
            ProjectRegeltechnikRows(),
            DerivedControlConcept.FanSequence,
            OperatingStageRows.Select(r => r.ToDefinition()).ToList(),
            SnapshotRegeltechnikFlags(),
            SequenzAngabenAktuell());
    }

    /// <summary>
    /// Angaben der Sequenz-Editoren für die Funktionssequenzen: dieselben Zeiten, Grenzwerte und
    /// Schutzaktionen, die auch in den Kapiteln des Funktionsbeschriebs stehen.
    /// </summary>
    private SequenzAngaben SequenzAngabenAktuell()
    {
        var cc = DerivedControlConcept;
        var sicherheit = cc.SafetySequence;

        return new SequenzAngaben(
            Freigabe: sicherheit?.FreigabeLogik ?? cc.OperatingMode.Startlogik,
            Vorlaufzeit_min: sicherheit is { VorlaufEnabled: true } ? sicherheit.Vorlaufzeit_min : null,
            Nachlaufzeit_min: sicherheit is { NachlaufEnabled: true } ? sicherheit.Nachlaufzeit_min : null,
            Frost: RegisterFrostschutzAktuell(),
            Ventil: FrostschutzLogik.VentilName(cc.HeaterSequence?.Medium ?? HeaterMedium.Wasser),
            BrandfallVentilatorenStop: sicherheit?.BrandfallVentilatorenStop ?? true,
            BrandfallKlappenSchliessen: sicherheit?.BrandfallKlappenSchliessen ?? true,
            BrandfallVerzoegerung_s: sicherheit?.BrandfallVerzoegerung_s ?? 0);
    }

    // ── Override management ───────────────────────────────────────────────────

    /// <summary>
    /// Records or updates a manual override for the <see cref="IoEntry"/> linked to
    /// <paramref name="point"/>. The override preserves the user's edits (Name → Tag,
    /// Unit → Einheit, SignalType) across re-generation cycles.
    /// Does nothing if <paramref name="point"/> has no <c>IoEntryReferenceId</c>.
    /// </summary>
    public void RecordIoPointOverride(IoPointViewModel point, IoPointEditViewModel editVm)
    {
        if (!point.IoEntryReferenceId.HasValue) return;

        var entryId = point.IoEntryReferenceId.Value;

        if (!_ioPointOverrides.TryGetValue(entryId, out var ovr))
        {
            ovr = new IoPointOverride { SourceId = entryId };
            _ioPointOverrides[entryId] = ovr;
        }

        // Capture the user-edited values; null fields mean "use generated value".
        ovr.Tag        = string.IsNullOrEmpty(editVm.Name) ? null : editVm.Name;
        ovr.Einheit    = string.IsNullOrEmpty(editVm.Unit) ? null : editVm.Unit;
        ovr.SignalType = string.IsNullOrEmpty(editVm.SignalType) ? null : editVm.SignalType;

        // Immediately reflect override status in the linked IoEntry so the IO list
        // shows the updated Origin without waiting for the next regeneration cycle.
        var entry = IoList.FirstOrDefault(e => e.Id == entryId);
        if (entry != null)
        {
            if (ovr.Tag != null)     entry.Tag     = ovr.Tag;
            if (ovr.Einheit != null) entry.Einheit = ovr.Einheit;
            entry.Origin = IoEntryOrigin.Overridden;
        }
    }

    /// <summary>
    /// Removes any existing override for the given <see cref="IoEntry"/> ID,
    /// restoring the generated values on the next re-generation cycle.
    /// </summary>
    public void RemoveIoPointOverride(Guid entryId)
    {
        _ioPointOverrides.Remove(entryId);
    }

    /// <summary>
    /// Records a field-level override directly from an <see cref="IoEntry"/> that was
    /// edited inline in the IO list DataGrid. Captures current Tag/Bezeichnung/Einheit/Bemerkung.
    /// </summary>
    public void RecordIoEntryFieldOverride(IoEntry entry)
    {
        if (!_ioPointOverrides.TryGetValue(entry.Id, out var ovr))
        {
            ovr = new IoPointOverride { SourceId = entry.Id };
            _ioPointOverrides[entry.Id] = ovr;
        }

        ovr.Tag = entry.Tag;
        ovr.Bezeichnung = entry.Bezeichnung;
        ovr.Einheit = entry.Einheit;
        ovr.Bemerkung = entry.Bemerkung;
        entry.Origin = IoEntryOrigin.Overridden;
    }

    /// <summary>
    /// Deactivates an IO entry via override, removing it from the active list.
    /// </summary>
    public void DeactivateIoEntry(IoEntry entry)
    {
        if (!_ioPointOverrides.TryGetValue(entry.Id, out var ovr))
        {
            ovr = new IoPointOverride { SourceId = entry.Id };
            _ioPointOverrides[entry.Id] = ovr;
        }
        ovr.IsDeactivated = true;

        if (entry.SourceKey != null)
            _deactivatedIoEntryTags.Add(entry.SourceKey);

        entry.IsDeactivated = true;
        RebuildFilteredIoList();
    }

    /// <summary>
    /// Reactivates a previously deactivated IO entry.
    /// </summary>
    public void ReactivateIoEntry(IoEntry entry)
    {
        if (_ioPointOverrides.TryGetValue(entry.Id, out var ovr))
            ovr.IsDeactivated = false;

        if (entry.SourceKey != null)
            _deactivatedIoEntryTags.Remove(entry.SourceKey);

        entry.IsDeactivated = false;
        RebuildFilteredIoList();
    }

    /// <summary>
    /// Removes all overrides for an IO entry, restoring generated values.
    /// </summary>
    public void ResetIoEntryOverride(IoEntry entry)
    {
        RemoveIoPointOverride(entry.Id);
        if (entry.SourceKey != null)
            _deactivatedIoEntryTags.Remove(entry.SourceKey);
        UpdateIoList();
    }

    /// <summary>
    /// Adds a manually created IO entry to the list.
    /// </summary>
    public void AddManualIoEntry(IoEntry entry)
    {
        entry.Origin = IoEntryOrigin.ManuallyAdded;
        entry.SourceDescription = "Manuell hinzugefügt";
        _manualIoEntries.Add(entry);
        UpdateIoList();
    }

    /// <summary>
    /// Removes a manually added IO entry by ID.
    /// </summary>
    public void RemoveManualIoEntry(Guid entryId)
    {
        _manualIoEntries.RemoveAll(e => e.Id == entryId);
        UpdateIoList();
    }

    /// <summary>
    /// Adds or replaces a <see cref="TextBlockOverride"/> for the given
    /// <see cref="FunctionTextBlock.SectionKey"/>.
    /// </summary>
    public void SetTextBlockOverride(TextBlockOverride ovr)
    {
        // Stale-Baseline = aktueller generierter Stand dieses Blocks. Der Override
        // gilt damit sofort als "aktuell" und veraltet erst, wenn sich die
        // Generierung später ändert.
        var generated = _lastGeneratedTextBlocks.FirstOrDefault(b => b.SectionKey == ovr.SectionKey);
        if (generated != null)
        {
            ovr.GeneratedContentBaseline = generated.Content;
            ovr.GeneratedHeadingBaseline = generated.Heading;
        }

        var existing = _textBlockOverrides.FirstOrDefault(o => o.SectionKey == ovr.SectionKey);
        if (existing != null)
            _textBlockOverrides.Remove(existing);
        _textBlockOverrides.Add(ovr);
    }

    /// <summary>
    /// Removes any existing <see cref="TextBlockOverride"/> for the given
    /// <see cref="FunctionTextBlock.SectionKey"/>.
    /// </summary>
    public void RemoveTextBlockOverride(string sectionKey)
    {
        var existing = _textBlockOverrides.FirstOrDefault(o => o.SectionKey == sectionKey);
        if (existing != null)
            _textBlockOverrides.Remove(existing);
    }

    /// <summary>
    /// Applies all current <see cref="TextBlockOverrides"/> to a list of generated
    /// <see cref="FunctionTextBlock"/> instances and returns the merged result.
    /// <para>
    /// Blocks whose <see cref="TextBlockOverride.IsDeactivated"/> flag is set are
    /// excluded; remaining blocks have their <see cref="FunctionTextBlock.Heading"/>
    /// and/or <see cref="FunctionTextBlock.Content"/> replaced by the override values
    /// and their <see cref="FunctionTextBlock.Origin"/> set to
    /// <see cref="FunctionTextBlockOrigin.Overridden"/>.
    /// Blocks without a matching override pass through unchanged.
    /// </para>
    /// </summary>
    /// <param name="generated">The text blocks as produced by the generator.</param>
    /// <returns>Merged list sorted by <see cref="FunctionTextBlock.SortOrder"/>.</returns>
    public List<FunctionTextBlock> MergeTextBlockOverrides(IEnumerable<FunctionTextBlock> generated)
    {
        var result = new List<FunctionTextBlock>();

        foreach (var block in generated)
        {
            var ovr = _textBlockOverrides.FirstOrDefault(o => o.SectionKey == block.SectionKey);
            if (ovr == null)
            {
                result.Add(block);
                continue;
            }

            if (ovr.IsDeactivated)
                continue;   // suppress this block entirely

            // Apply field overrides and mark origin
            var merged = new FunctionTextBlock
            {
                SortOrder  = block.SortOrder,
                SectionKey = block.SectionKey,
                SourceKey  = block.SourceKey,
                Heading    = ovr.Heading ?? block.Heading,
                Content    = ovr.Content ?? block.Content,
                Origin     = FunctionTextBlockOrigin.Overridden,
            };
            result.Add(merged);
        }

        result.Sort((a, b) => a.SortOrder.CompareTo(b.SortOrder));
        return result;
    }

    /// <summary>
    /// Baut das einheitliche Funktionsbeschrieb-Dokument neu auf: alle generierten
    /// Kapitel (<see cref="GenerateFunktionsbeschriebBlocks"/>) mit angewendeten
    /// Overrides — deaktivierte Kapitel bleiben sichtbar (ausgegraut, reaktivierbar) —
    /// plus die manuellen Kapitel. Aktive Kapitel erhalten fortlaufende Nummern.
    /// Wird am Ende von <see cref="RebuildDerivedControlConcept"/> und nach jedem
    /// Regeltechnik-Rebuild aufgerufen.
    /// </summary>
    public void RebuildFunctionBlocks()
    {
        var generated = GenerateFunktionsbeschriebBlocks();
        _lastGeneratedTextBlocks = generated;

        var vms = new List<FunctionBlockViewModel>();

        foreach (var block in generated)
        {
            var ovr = _textBlockOverrides.FirstOrDefault(o => o.SectionKey == block.SectionKey);
            var merged = new FunctionTextBlock
            {
                SortOrder  = block.SortOrder,
                SectionKey = block.SectionKey,
                SourceKey  = block.SourceKey,
                Heading    = ovr?.Heading ?? block.Heading,
                Content    = ovr?.Content ?? block.Content,
                Origin     = ovr is { Heading: null, Content: null } or null
                                 ? FunctionTextBlockOrigin.Generated
                                 : FunctionTextBlockOrigin.Overridden,
            };
            vms.Add(new FunctionBlockViewModel(this, merged, block, ovr));
        }

        foreach (var manual in _manualTextBlocks)
            vms.Add(new FunctionBlockViewModel(this, manual, generated: null, ovr: null));

        vms.Sort((a, b) => a.SortOrder.CompareTo(b.SortOrder));

        int nr = 0;
        foreach (var vm in vms)
            if (!vm.IsDeactivated)
                vm.ChapterNumber = ++nr;

        FunctionBlocks.Clear();
        foreach (var vm in vms)
            FunctionBlocks.Add(vm);
    }

    // ── Fan Sequence Editor helpers ───────────────────────────────────────────

    private static string FanInputTypeToDisplay(FanSequenceInputType t)
        => FanSequenceDisplay.InputTypeToDisplay(t);

    private static FanSequenceInputType DisplayToFanInputType(string s) => s switch
    {
        "Druck"       => FanSequenceInputType.Druck,
        "Präsenz"     => FanSequenceInputType.Praesenz,
        "Zeitprogramm" => FanSequenceInputType.Zeitprogramm,
        "Hand"        => FanSequenceInputType.Hand,
        _             => FanSequenceInputType.CO2,
    };

    private static string FanSequenceModeToDisplay(FanSequenceMode m)
        => FanSequenceDisplay.ModeToDisplay(m);

    private static FanSequenceMode DisplayToFanSequenceMode(string s) => s switch
    {
        "Stufenlos"    => FanSequenceMode.Stufenlos,
        "Konstantdruck" => FanSequenceMode.Konstantdruck,
        "KVR"          => FanSequenceMode.KVR,
        _              => FanSequenceMode.Stufen,
    };

    private void UpdateFanSequenceModeFlags()
    {
        OnPropertyChanged(nameof(IsCo2StufeMode));
        OnPropertyChanged(nameof(IsCo2StufenlosMode));
        OnPropertyChanged(nameof(IsDruckStufenlosMode));
        OnPropertyChanged(nameof(IsFanSequencePlaceholderMode));
    }

    private void SyncFanSequenceEditorFromModel()
    {
        var fanSeq = DerivedControlConcept.FanSequence;
        if (fanSeq is null) return;

        _syncingFanSequenceFromModel = true;
        try
        {
            SelectedFuehrungsgroesse = FanInputTypeToDisplay(fanSeq.InputType);
            SelectedSequenztyp       = FanSequenceModeToDisplay(fanSeq.Mode);
            int resolvedStageCount;
            if (fanSeq.Stages.Count > 0)
                resolvedStageCount = fanSeq.Stages.Count;
            else if (OperatingStageRows.Count > 0)
                resolvedStageCount = OperatingStageRows.Count;
            else
                resolvedStageCount = 4;
            FanStageCount    = resolvedStageCount;
            FanLinearStart   = fanSeq.LinearStart;
            FanLinearEnd     = fanSeq.LinearEnd;
            FanMinSupply     = fanSeq.MinAirflowSupply_m3h;
            FanMaxSupply     = fanSeq.MaxAirflowSupply_m3h;
            FanMinExtract    = fanSeq.MinAirflowExtract_m3h;
            FanMaxExtract    = fanSeq.MaxAirflowExtract_m3h;
        }
        finally
        {
            _syncingFanSequenceFromModel = false;
        }
        UpdateFanSequenceModeFlags();
        RefreshCo2StufeDiagram();
        RefreshStufenlosDiagram();
    }

    private void PersistFanSequenceSelectorToModel()
    {
        var existingSeq = _derivedControlConcept.FanSequence;
        if (existingSeq is null) return;

        existingSeq.InputType = DisplayToFanInputType(SelectedFuehrungsgroesse);
        existingSeq.Mode      = DisplayToFanSequenceMode(SelectedSequenztyp);
        existingSeq.InputUnit = existingSeq.InputType == FanSequenceInputType.Druck ? "Pa" : "ppm";

        _controlConceptUserValues ??= new ControlConceptDefinition
        {
            Setpoints    = _derivedControlConcept.Setpoints,
            OperatingMode = _derivedControlConcept.OperatingMode,
            Safety       = _derivedControlConcept.Safety,
            Functions    = _derivedControlConcept.Functions,
        };
        _controlConceptUserValues.FanSequence = existingSeq;
        OnPropertyChanged(nameof(DerivedControlConcept));
    }

    private void PersistFanSequenceLinearFieldsToModel()
    {
        var existingSeq = _derivedControlConcept.FanSequence;
        if (existingSeq is null) return;

        existingSeq.LinearStart           = FanLinearStart;
        existingSeq.LinearEnd             = FanLinearEnd;
        existingSeq.MinAirflowSupply_m3h  = FanMinSupply;
        existingSeq.MaxAirflowSupply_m3h  = FanMaxSupply;
        existingSeq.MinAirflowExtract_m3h = FanMinExtract;
        existingSeq.MaxAirflowExtract_m3h = FanMaxExtract;

        _controlConceptUserValues ??= new ControlConceptDefinition
        {
            Setpoints    = _derivedControlConcept.Setpoints,
            OperatingMode = _derivedControlConcept.OperatingMode,
            Safety       = _derivedControlConcept.Safety,
            Functions    = _derivedControlConcept.Functions,
        };
        _controlConceptUserValues.FanSequence = existingSeq;
        OnPropertyChanged(nameof(DerivedControlConcept));
    }

    private void RebuildStageRowsForCount(int newCount)
    {
        // Clamp between 1 (minimum one stage) and 12 (practical upper limit for manual entry).
        newCount = Math.Max(1, Math.Min(12, newCount));
        var currentCount = OperatingStageRows.Count;
        if (currentCount == newCount) return;

        foreach (var row in OperatingStageRows)
            row.PropertyChanged -= OnOperatingStageRowChanged;

        if (newCount > currentCount)
        {
            // Resubscribe existing rows
            foreach (var row in OperatingStageRows)
                row.PropertyChanged += OnOperatingStageRowChanged;

            // Append new rows
            for (int i = currentCount + 1; i <= newCount; i++)
            {
                var lastRow = OperatingStageRows.Count > 0 ? OperatingStageRows[OperatingStageRows.Count - 1] : null;
                var newRow = new OperatingStageRowViewModel
                {
                    StageNo            = i,
                    Label              = $"Stufe {i}",
                    LowerBound         = lastRow?.UpperBound ?? (i - 1) * 200.0,
                    UpperBound         = (lastRow?.UpperBound ?? (i - 1) * 200.0) + 200.0,
                    SupplyAirflow_m3h  = lastRow?.SupplyAirflow_m3h  ?? 0,
                    ExtractAirflow_m3h = lastRow?.ExtractAirflow_m3h ?? 0,
                };
                newRow.PropertyChanged += OnOperatingStageRowChanged;
                OperatingStageRows.Add(newRow);
            }
        }
        else
        {
            // Remove rows from the end
            while (OperatingStageRows.Count > newCount)
                OperatingStageRows.RemoveAt(OperatingStageRows.Count - 1);

            // Resubscribe remaining rows
            foreach (var row in OperatingStageRows)
                row.PropertyChanged += OnOperatingStageRowChanged;
        }

        // Reindex StageNo
        for (int i = 0; i < OperatingStageRows.Count; i++)
            OperatingStageRows[i].StageNo = i + 1;

        OnPropertyChanged(nameof(HatOperatingStageRows));
        OnPropertyChanged(nameof(HatKeineOperatingStageRows));
        PersistOperatingStageRowsToControlConcept();
        RefreshCo2StufeDiagram();
    }
}
