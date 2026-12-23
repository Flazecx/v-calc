using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lueftungstool.Core.Acoustics;
using System.Collections.ObjectModel;
using System.Linq;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Persistence;
using System;
using System.Collections.Generic;
using System.Windows;
using Lueftungstool.Wpf.Utilities;
using System.Windows.Threading;
using Lueftungstool.Wpf.ViewModels.Reporting;

namespace Lueftungstool.Wpf.ViewModels;


public partial class SchemaViewModel
{
    /// <summary>Alle Stränge in der Reihenfolge der Auswahlliste.</summary>
    private static readonly string[] AllSoundMedia = { "AUL", "FOL", "ZUL", "ABL" };

    /// <summary>Stränge der Anlage; bei «nur Zuluft» / «nur Abluft» nur die beiden vorhandenen.</summary>
    public ObservableCollection<string> SoundMedia { get; } = new(AllSoundMedia);

    private static Medium SoundMediumOf(string? code) => code switch
    {
        "AUL" => Medium.Aussenluft,
        "ZUL" => Medium.Zuluft,
        "ABL" => Medium.Abluft,
        "FOL" => Medium.Fortluft,
        _ => Medium.Aussenluft
    };

    /// <summary>
    /// Passt die Strangliste an die Anlagenart an. Die Auswahl wechselt zuerst auf einen
    /// vorhandenen Strang, erst danach fallen die anderen aus der Liste.
    /// </summary>
    private void RefreshSoundMedia()
    {
        var wanted = AllSoundMedia.Where(code => HasMedium(SoundMediumOf(code))).ToList();
        if (SoundMedia.SequenceEqual(wanted)) return;

        if (!wanted.Contains(SelectedSoundMedium))
            SelectedSoundMedium = wanted[0];

        for (int i = SoundMedia.Count - 1; i >= 0; i--)
        {
            if (!wanted.Contains(SoundMedia[i]))
                SoundMedia.RemoveAt(i);
        }

        for (int i = 0; i < wanted.Count; i++)
        {
            if (i >= SoundMedia.Count || SoundMedia[i] != wanted[i])
                SoundMedia.Insert(i, wanted[i]);
        }
    }

    private string _selectedSoundMedium = "AUL";
    public string SelectedSoundMedium
    {
        get => _selectedSoundMedium;
        set
        {
            // Leere Auswahl ignorieren (entsteht kurz, wenn ein Strang aus der Liste fällt)
            if (string.IsNullOrEmpty(value) || _selectedSoundMedium == value) return;
            _selectedSoundMedium = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(RefRoomStrangText));
            OnPropertyChanged(nameof(RefRoomAuslassText));
            RecalcSound();
            NotifySoundOrderChanged();
        }
    }

    // Dropdown für manuelle Zeilen (Quelle/Dämpfer)
    public sealed record SoundModeChoice(SchallBeitragTyp Value, string Label);
    public ObservableCollection<SoundModeChoice> SoundModeChoices { get; } = new()
{
    new(SchallBeitragTyp.Erzeugung, "Quelle"),
    new(SchallBeitragTyp.Daempfung, "Dämpfer")
};

    // UI-Grid: 1..2 Zeilen pro Apparat (Quelle / Dämpfer)
    public ObservableCollection<SoundRowVm> SoundRows { get; } = new();
    public ObservableCollection<SoundStepVm> SoundSteps { get; } = new();

    /// <summary>True when no sound rows exist — drives the empty-state overlay in SoundView.</summary>
    public bool HasNoSoundRows => SoundRows.Count == 0;

    [ObservableProperty] private SoundRowVm? selectedSoundRow;

    // Manuell erfasste Schall-Zeilen (sind NICHT im Schema sichtbar)
    public ObservableCollection<DeviceViewModel> ManualSoundDevices { get; } = new();
    private int _nextManualSoundId = -1;

    // "Gesamtgerät"-Schallquelle pro Medium (AUL/ZUL/ABL/FOL)
    // Wird in der Schall-Tabelle immer als erste Zeile angezeigt.
    // Hinweis: Diese Geräte sind NICHT Teil vom Schema (Devices), deshalb eigenes Handling.
    //
    // Die vier Zeilen sind voneinander unabhängig: ein Gerät strahlt an jedem Stutzen
    // eine andere Schallleistung ab (Aussen-/Abluft = Saugseite, Zu-/Fortluft = Druckseite
    // des jeweiligen Ventilators). Es gibt deshalb bewusst keinen Abgleich zwischen ihnen.
    public ObservableCollection<DeviceViewModel> GlobalSoundDevices { get; } = new();

    private const int GlobalSoundIdStart = -1000; // reservierter ID-Bereich für fixe globale Zeilen

    // IDs: -1000, -1001, ... (bis ca. -1099 reserviert)
    private const int GlobalSoundIdEndExclusive = -1100;

    private bool IsGlobalSoundDevice(DeviceViewModel d)
        => d.Id <= GlobalSoundIdStart && d.Id > GlobalSoundIdEndExclusive;

    private void EnsureGlobalSoundDevices()
    {

        if (GlobalSoundDevices.Count > 0) return;

        var defs = new (Medium medium, string label)[]
        {
        (Medium.Aussenluft, "Gerät (AUL)"),
        (Medium.Zuluft,    "Gerät (ZUL)"),
        (Medium.Abluft,    "Gerät (ABL)"),
        (Medium.Fortluft,  "Gerät (FOL)"),
        };

        var id = GlobalSoundIdStart;

        foreach (var (m, label) in defs)
        {
            var dev = new DeviceViewModel(id--, m, label, 0, 0)
            {
                Typ = ApparatTyp.Geraet,
                IncludeSound = true,

                SoundMode = SchallBeitragTyp.Erzeugung,
                SoundIsSource = true,
                SoundIsDamper = false,

                SoundCount = 1,
                ActiveSummer = true,
                ActiveWinter = true,
            };

            // Oktavband-Keys initialisieren (leer)
            foreach (var hz in SoundMath.OctaveHz)
            {
                dev.Params[$"lw_{hz}"] = "";
                dev.Params[$"il_{hz}"] = "";
                dev.Params[$"lwe_{hz}"] = "";
            }

            dev.PropertyChanged += Device_PropertyChanged;
            GlobalSoundDevices.Add(dev);
        }
    }

    private DispatcherTimer? _soundRecalcTimer;
    private bool _soundRecalcPending;

    private readonly Dictionary<Medium, string> _soundChainKey = new();
    private int _soundEditDepth = 0;
    private bool _soundRecalcDeferred = false;

    private void RequestSoundRecalcDebounced(int ms = 180)
    {
        if (_soundEditDepth > 0)
        {
            _soundRecalcDeferred = true;
            return;
        }
        // Ohne laufende Oberfläche (Tests, Auswertungen im Hintergrund) gibt es nichts zu
        // verzögern: sofort rechnen statt mit einer fehlenden Anwendung abzubrechen.
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null)
        {
            RecalcSound();
            return;
        }

        _soundRecalcTimer ??= new DispatcherTimer(DispatcherPriority.Background, dispatcher);
        _soundRecalcTimer.Interval = TimeSpan.FromMilliseconds(ms);

        _soundRecalcTimer.Stop();
        _soundRecalcTimer.Tick -= SoundRecalcTimer_Tick;
        _soundRecalcTimer.Tick += SoundRecalcTimer_Tick;

        _soundRecalcPending = true;
        _soundRecalcTimer.Start();
    }

    private void SoundRecalcTimer_Tick(object? sender, EventArgs e)
    {
        if (_soundRecalcTimer is null) return;
        _soundRecalcTimer.Stop();

        if (!_soundRecalcPending) return;
        _soundRecalcPending = false;

        RecalcSound();
    }

    private bool UpdateSoundChainKey(Medium medium)
    {
        var key = string.Join(",", GetSoundOrder(medium));

        if (!_soundChainKey.TryGetValue(medium, out var old) || old != key)
        {
            _soundChainKey[medium] = key;
            return true;
        }
        return false;
    }
    public void BeginSoundBandEdit()
    {
        _soundEditDepth++;
    }

    public void EndSoundBandEdit()
    {
        if (_soundEditDepth > 0) _soundEditDepth--;

        if (_soundEditDepth == 0 && _soundRecalcDeferred)
        {
            _soundRecalcDeferred = false;
            RequestSoundRecalcDebounced(); // oder RecalcSound(); wenn du sofort willst
        }
    }

    /// <summary>
    /// Wird beim "Neues Projekt" benötigt:
    /// - Manuelle Schallzeilen entfernen
    /// - Global-Geräte pro Medium auf Default setzen
    /// Damit bleiben keine alten Werte/Zeilen im Schall-Tab hängen.
    /// </summary>
    public void ResetSoundForNewProject(bool recalc = true)
    {
        // 1) Manuelle Zeilen komplett löschen + EventHandler sauber abhängen
        foreach (var d in ManualSoundDevices)
            d.PropertyChanged -= Device_PropertyChanged;

        ManualSoundDevices.Clear();
        _nextManualSoundId = -1;

        // 2) Global-Geräte sicherstellen und auf Default setzen
        EnsureGlobalSoundDevices();

        // Eigene Reihenfolgen gehören zum alten Projekt
        _soundCustomOrder.Clear();

        _suppressRecalc = true; // verhindert Recalc-Loops während wir Defaults setzen
        try
        {
            foreach (var g in GlobalSoundDevices)
            {
                g.IncludeSound = true;

                // Global standardmässig als Quelle führen
                g.SoundMode = SchallBeitragTyp.Erzeugung;
                g.SoundIsSource = true;
                g.SoundIsDamper = false;
                g.SoundCount = 1;

                // Oktavband-Keys auf leer
                foreach (var hz in SoundMath.OctaveHz)
                {
                    g.Params[$"lw_{hz}"] = "";
                    g.Params[$"il_{hz}"] = "";
                    g.Params[$"lwe_{hz}"] = "";
                }

                g.NotifyParamsChanged();
            }
        }
        finally
        {
            _suppressRecalc = false;
        }

        SelectedSoundRow = null;

        if (recalc)
            RecalcSound();

        NotifySoundOrderChanged();
    }

    // ── Reihenfolge der Schallkette ──────────────────────────────────────
    // Schall breitet sich vom Gerät weg aus. Die Vorgabe ordnet die Apparate eines
    // Strangs deshalb nach ihrem Abstand zum Gerät im Schema – nicht nach der
    // Luftrichtung und nicht einfach von links nach rechts.
    // Darüber kann je Strang eine eigene Reihenfolge gelegt werden. Sie ist von der
    // Zeichnung unabhängig und bleibt, bis sie auf die Vorgabe zurückgesetzt wird.

    /// <summary>
    /// Eigene Reihenfolge je Strang (Apparate- und Zusatzzeilen, ohne die fixe
    /// Gerätezeile). Kein Eintrag = Vorgabe aus dem Schema.
    /// </summary>
    private readonly Dictionary<Medium, List<int>> _soundCustomOrder = new();

    private static readonly (string Code, Medium Medium)[] SoundMediumCodes =
    {
        ("AUL", Medium.Aussenluft),
        ("ZUL", Medium.Zuluft),
        ("ABL", Medium.Abluft),
        ("FOL", Medium.Fortluft),
    };

    private Medium SelectedSoundMediumValue => SelectedSoundMedium switch
    {
        "AUL" => Medium.Aussenluft,
        "ZUL" => Medium.Zuluft,
        "ABL" => Medium.Abluft,
        "FOL" => Medium.Fortluft,
        _ => Medium.Aussenluft
    };

    /// <summary>
    /// Vorgabe-Reihenfolge eines Strangs: Schema-Apparate vom Gerät weg, danach die
    /// Zusatzzeilen in der Reihenfolge, in der sie angelegt wurden.
    /// </summary>
    private List<int> BuildDefaultSoundOrder(Medium medium)
    {
        var limit = GetLimit(medium);
        var unitOnRight = IsUnitRightOf(medium);

        var order = SoundChainOrder.ByDistanceFromUnit(
            Devices
                .Where(d => d.Medium == medium)
                .Select(d => new SoundChainOrder.Item(
                    d.Id,
                    unitOnRight ? limit.XMax - d.X : d.X - limit.XMin)));

        // Zusatzzeilen haben absteigende negative IDs (−1, −2, …) → älteste zuerst
        order.AddRange(
            ManualSoundDevices
                .Where(d => d.Medium == medium)
                .OrderByDescending(d => d.Id)
                .Select(d => d.Id));

        return order;
    }

    /// <summary>Wirksame Reihenfolge eines Strangs (ohne die fixe Gerätezeile).</summary>
    private List<int> GetSoundOrder(Medium medium)
    {
        _soundCustomOrder.TryGetValue(medium, out var custom);
        return SoundChainOrder.Merge(BuildDefaultSoundOrder(medium), custom);
    }

    /// <summary>
    /// Die Schallkette eines Strangs in Rechenreihenfolge: Gerätezeile zuerst, danach
    /// die Apparate und Zusatzzeilen in der wirksamen Reihenfolge. Einzige Stelle, an der
    /// die Kette aufgebaut wird – Tabelle, Strang-Übersicht und Bericht nutzen sie gemeinsam.
    /// </summary>
    private List<DeviceViewModel> BuildSoundChain(Medium medium)
    {
        var chain = new List<DeviceViewModel>();

        var global = GlobalSoundDevices.FirstOrDefault(d => d.Medium == medium);
        if (global != null)
            chain.Add(global);

        // Alle Apparate des Strangs aufführen (auch mit IncludeSound=false), damit
        // sie im Schall-Tab sichtbar und schaltbar bleiben.
        var byId = new Dictionary<int, DeviceViewModel>();
        foreach (var d in Devices.Where(d => d.Medium == medium))
            byId[d.Id] = d;
        foreach (var d in ManualSoundDevices.Where(d => d.Medium == medium))
            byId[d.Id] = d;

        foreach (var id in GetSoundOrder(medium))
        {
            if (byId.TryGetValue(id, out var dev))
                chain.Add(dev);
        }

        return chain;
    }

    /// <summary>True, wenn der gewählte Strang eine eigene Reihenfolge hat.</summary>
    public bool HasCustomSoundOrder => _soundCustomOrder.ContainsKey(SelectedSoundMediumValue);

    /// <summary>Sagt, woher die Reihenfolge des gewählten Strangs stammt.</summary>
    public string SoundOrderSourceText => HasCustomSoundOrder
        ? "Eigene Reihenfolge – unabhängig vom Schema"
        : "Reihenfolge aus dem Schema";

    /// <summary>
    /// Beschreibt den Schallweg des gewählten Strangs und was die Gerätezeile bedeutet.
    /// </summary>
    public string SoundPathText => SelectedSoundMediumValue switch
    {
        Medium.Aussenluft =>
            "Schallweg: Gerät → Aussenluftfassung (gegen die Luft). «Gerät (AUL)» = Schallleistung am Aussenluftstutzen, Saugseite.",
        Medium.Zuluft =>
            "Schallweg: Gerät → Raum (mit der Luft). «Gerät (ZUL)» = Schallleistung am Zuluftstutzen, Druckseite.",
        Medium.Abluft =>
            "Schallweg: Gerät → Raum (gegen die Luft). «Gerät (ABL)» = Schallleistung am Abluftstutzen, Saugseite.",
        _ =>
            "Schallweg: Gerät → Fortluftaustritt (mit der Luft). «Gerät (FOL)» = Schallleistung am Fortluftstutzen, Druckseite.",
    };

    private void NotifySoundOrderChanged()
    {
        OnPropertyChanged(nameof(HasCustomSoundOrder));
        OnPropertyChanged(nameof(SoundOrderSourceText));
        OnPropertyChanged(nameof(SoundPathText));
        MoveSoundRowUpCommand.NotifyCanExecuteChanged();
        MoveSoundRowDownCommand.NotifyCanExecuteChanged();
        ResetSoundOrderCommand.NotifyCanExecuteChanged();
    }

    private bool CanMoveSoundRow(int delta)
    {
        if (SelectedSoundRow?.Step?.Device is not DeviceViewModel dev) return false;
        if (IsGlobalSoundDevice(dev)) return false;
        return SoundChainOrder.Move(GetSoundOrder(dev.Medium), dev.Id, delta) != null;
    }

    private void MoveSoundRow(int delta)
    {
        if (SelectedSoundRow?.Step?.Device is not DeviceViewModel dev) return;
        if (IsGlobalSoundDevice(dev)) return;

        var medium = dev.Medium;
        var moved = SoundChainOrder.Move(GetSoundOrder(medium), dev.Id, delta);
        if (moved is null) return;

        // Entspricht das Ergebnis wieder der Vorgabe, gibt es nichts Eigenes zu merken.
        if (moved.SequenceEqual(BuildDefaultSoundOrder(medium)))
            _soundCustomOrder.Remove(medium);
        else
            _soundCustomOrder[medium] = moved;

        RecalcSound();
        NotifySoundOrderChanged();
    }

    private bool CanMoveSoundRowUp() => CanMoveSoundRow(-1);
    private bool CanMoveSoundRowDown() => CanMoveSoundRow(+1);

    /// <summary>Schiebt den gewählten Apparat in der Schallkette näher zum Gerät.</summary>
    [RelayCommand(CanExecute = nameof(CanMoveSoundRowUp))]
    private void MoveSoundRowUp() => MoveSoundRow(-1);

    /// <summary>Schiebt den gewählten Apparat in der Schallkette weiter vom Gerät weg.</summary>
    [RelayCommand(CanExecute = nameof(CanMoveSoundRowDown))]
    private void MoveSoundRowDown() => MoveSoundRow(+1);

    /// <summary>Verwirft die eigene Reihenfolge des gewählten Strangs.</summary>
    [RelayCommand(CanExecute = nameof(HasCustomSoundOrder))]
    private void ResetSoundOrder()
    {
        if (!_soundCustomOrder.Remove(SelectedSoundMediumValue)) return;

        RecalcSound();
        NotifySoundOrderChanged();
    }

    /// <summary>
    /// Entfernt Apparate, die es nicht mehr gibt, aus den eigenen Reihenfolgen. Sonst
    /// könnte eine später neu vergebene Id an der alten Stelle landen.
    /// </summary>
    private void PruneSoundOrder()
    {
        if (_soundCustomOrder.Count == 0) return;

        var changed = false;
        foreach (var medium in _soundCustomOrder.Keys.ToList())
        {
            var defaultOrder = BuildDefaultSoundOrder(medium);
            var alive = new HashSet<int>(defaultOrder);
            var list = _soundCustomOrder[medium];
            if (list.RemoveAll(id => !alive.Contains(id)) == 0)
                continue;

            changed = true;

            // Bleibt nichts Eigenes übrig, gilt wieder die Vorgabe.
            if (list.Count == 0 || SoundChainOrder.Merge(defaultOrder, list).SequenceEqual(defaultOrder))
                _soundCustomOrder.Remove(medium);
        }

        if (changed)
            NotifySoundOrderChanged();
    }

    private Dictionary<string, List<int>> BuildSoundOrderDto()
    {
        var dto = new Dictionary<string, List<int>>();
        foreach (var (code, medium) in SoundMediumCodes)
        {
            if (_soundCustomOrder.TryGetValue(medium, out var list) && list.Count > 0)
                dto[code] = list.ToList();
        }
        return dto;
    }

    /// <summary>
    /// Übernimmt die gespeicherten Reihenfolgen. Projekte aus der Zeit vor der eigenen
    /// Reihenfolge (<paramref name="dto"/> = null) führten Zusatzzeilen in umgekehrter
    /// Anlagereihenfolge; diese Anordnung bleibt erhalten, damit ihre Pegel gleich bleiben.
    /// </summary>
    private void ApplySoundOrderDto(Dictionary<string, List<int>>? dto)
    {
        _soundCustomOrder.Clear();

        foreach (var (code, medium) in SoundMediumCodes)
        {
            if (dto != null)
            {
                if (dto.TryGetValue(code, out var stored) && stored is { Count: > 0 })
                    _soundCustomOrder[medium] = stored.ToList();
                continue;
            }

            var manual = ManualSoundDevices.Where(d => d.Medium == medium).ToList();
            if (manual.Count < 2) continue;

            var order = BuildDefaultSoundOrder(medium);
            order.RemoveAll(id => id < 0);
            order.AddRange(manual.OrderBy(d => d.Id).Select(d => d.Id));
            _soundCustomOrder[medium] = order;
        }

        PruneSoundOrder();
        NotifySoundOrderChanged();
    }

    partial void OnSelectedSoundRowChanged(SoundRowVm? value)
    {
        RemoveManualSoundRowCommand.NotifyCanExecuteChanged();
        MoveSoundRowUpCommand.NotifyCanExecuteChanged();
        MoveSoundRowDownCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand]
    private void AddManualSoundRow()
    {
        Medium medium = SelectedSoundMedium switch
        {
            "AUL" => Medium.Aussenluft,
            "ZUL" => Medium.Zuluft,
            "ABL" => Medium.Abluft,
            "FOL" => Medium.Fortluft,
            _ => Medium.Aussenluft
        };

        var dev = new DeviceViewModel(_nextManualSoundId--, medium, $"Manuell {Math.Abs(_nextManualSoundId)}", 0, 0)
        {
            Typ = ApparatTyp.Geraet,

            // Wichtig: explizit setzen, damit die Oktav-Felder NICHT disabled sind
            IncludeSound = true,
            SoundMode = SchallBeitragTyp.Erzeugung,
            SoundIsSource = true,
            SoundIsDamper = false,
            SoundCount = 1
        };

        dev.PropertyChanged += Device_PropertyChanged;
        ManualSoundDevices.Add(dev);
        SelectedSoundRow = null;
        RecalcSound();
    }

    /// <summary>Bauteil-Vorlagen (Richtwerte) für den «Vorlage einfügen»-Knopf.</summary>
    public IReadOnlyList<SoundComponentPreset> SoundPresets => SoundComponentPresets.All;

    /// <summary>
    /// Fügt eine Bauteil-Vorlage als manuelle Schallzeile im aktuellen Strang ein.
    /// Die Werte sind Richtwerte und können danach in der Tabelle überschrieben werden.
    /// </summary>
    [RelayCommand]
    private void InsertSoundPreset(SoundComponentPreset? preset)
    {
        if (preset is null) return;

        Medium medium = SelectedSoundMedium switch
        {
            "AUL" => Medium.Aussenluft,
            "ZUL" => Medium.Zuluft,
            "ABL" => Medium.Abluft,
            "FOL" => Medium.Fortluft,
            _ => Medium.Aussenluft
        };

        var dev = new DeviceViewModel(_nextManualSoundId--, medium, preset.Name, 0, 0)
        {
            Typ = ApparatTyp.Geraet,
            IncludeSound = true,
            SoundMode = preset.Kind,
            SoundIsSource = preset.Kind == SchallBeitragTyp.Erzeugung,
            SoundIsDamper = preset.Kind == SchallBeitragTyp.Daempfung,
            SoundCount = 1
        };

        var prefix = preset.Kind == SchallBeitragTyp.Daempfung ? "il_" : "lw_";
        var hz = SoundMath.OctaveHz;
        for (int i = 0; i < hz.Length; i++)
        {
            var value = i < preset.Octaves.Length ? preset.Octaves[i] : 0.0;
            dev.Params[$"{prefix}{hz[i]}"] = value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        dev.PropertyChanged += Device_PropertyChanged;
        ManualSoundDevices.Add(dev);
        SelectedSoundRow = null;
        RecalcSound();
    }

    private bool CanRemoveManualSoundRow()
    {
        if (SelectedSoundRow?.IsManual != true) return false;
        if (SelectedSoundRow.Step?.Device is not DeviceViewModel d) return false;
        return !IsGlobalSoundDevice(d);
    }


    [RelayCommand(CanExecute = nameof(CanRemoveManualSoundRow))]
    private void RemoveManualSoundRow()
    {
        var row = SelectedSoundRow;
        if (row is null) return;
        if (!row.IsManual) return;

        // Guard: Step + Device müssen existieren
        if (row.Step?.Device is not DeviceViewModel dev)
            return;

        // Guard: Global-Gerät darf nicht gelöscht werden
        if (IsGlobalSoundDevice(dev))
            return;

        dev.PropertyChanged -= Device_PropertyChanged;
        ManualSoundDevices.Remove(dev);
        PruneSoundOrder();

        RecalcSound();
    }


    private double _soundResultLA = double.NegativeInfinity;
    public double SoundResultLA
    {
        get => _soundResultLA;
        private set { _soundResultLA = value; OnPropertyChanged(); OnPropertyChanged(nameof(SoundResultLAText)); }
    }

    public string SoundResultLAText => double.IsNegativeInfinity(SoundResultLA) ? "—" : $"{SoundResultLA:0.0} dB(A)";

    // ── Strang-Übersicht (alle 4 Medien gleichzeitig) ────────────────────

    private double _soundLaAul = double.NegativeInfinity;
    private double _soundLaZul = double.NegativeInfinity;
    private double _soundLaAbl = double.NegativeInfinity;
    private double _soundLaFol = double.NegativeInfinity;

    public string SoundLaAulText => FormatStrangPegel(_soundLaAul);
    public string SoundLaZulText => FormatStrangPegel(_soundLaZul);
    public string SoundLaAblText => FormatStrangPegel(_soundLaAbl);
    public string SoundLaFolText => FormatStrangPegel(_soundLaFol);

    private static string FormatStrangPegel(double la)
        => double.IsNegativeInfinity(la) ? "—" : $"{la:0.0}";

    // ── Grenzwert & Bewertung ────────────────────────────────────────────

    [ObservableProperty] private double soundGrenzwert = 0;

    // Der Grenzwert ist eine Eingabe des Anwenders und gilt für den Schalldruck im Raum
    // (L_p,A im Referenzraum aus Zuluft- und Abluftstrang). Die Schallleistung am Strangende
    // (L_w,A) ist eine andere Grösse – sie liegt je nach Raum 5 bis 15 dB höher – und wird
    // nicht gegen den Grenzwert gestellt. Verglichen wird im Rechenkern (SoundLimit).
    public string SoundGrenzwertStatus => SoundStatusText(SoundLimit.Evaluate(_refRoomLpA, SoundGrenzwert));

    public string SoundGrenzwertStatusColor => SoundStatusColor(SoundLimit.Evaluate(_refRoomLpA, SoundGrenzwert));

    private static string SoundStatusText(SoundLimitStatus status) => status switch
    {
        SoundLimitStatus.Ok => "OK",
        SoundLimitStatus.Tight => "Knapp",
        SoundLimitStatus.Exceeded => "Überschritten",
        _ => "",
    };

    private static string SoundStatusColor(SoundLimitStatus status) => status switch
    {
        SoundLimitStatus.Ok => "Success",
        SoundLimitStatus.Tight => "Warn",
        SoundLimitStatus.Exceeded => "Error",
        _ => "Neutral",
    };

    partial void OnSoundGrenzwertChanged(double value)
    {
        OnPropertyChanged(nameof(SoundGrenzwertStatus));
        OnPropertyChanged(nameof(SoundGrenzwertStatusColor));
        OnPropertyChanged(nameof(RefRoomStatus));
        OnPropertyChanged(nameof(RefRoomStatusColor));
    }

    // ── Referenzraum: Schalldruck Lp im Raum (Phase 2) ───────────────────
    // Wandelt die Schallleistung am Strangende (gewählter Strang) in den hörbaren
    // Schalldruck im Raum um: Mündungsreflexion + Aufteilung auf n Auslässe +
    // Raumdämpfung (Direkt-/Diffusfeld). Siehe Core RoomAcoustics. Nur gemeinfreie
    // Physik – Grenzwert bleibt Nutzereingabe (SoundGrenzwert).

    [ObservableProperty] private double refRoomVolume_m3 = 60;
    [ObservableProperty] private int refRoomOutletCount = 1;
    [ObservableProperty] private double refRoomOutletDiameter_mm = 160;
    [ObservableProperty] private double refRoomDistance_m = 2;
    [ObservableProperty] private double refRoomDirectivityQ = 2;
    [ObservableProperty] private double refRoomMeanAlpha = 0.15;

    public sealed record DirectivityChoice(double Value, string Label);
    public IReadOnlyList<DirectivityChoice> RefRoomDirectivityChoices { get; } = new[]
    {
        new DirectivityChoice(1, "1 – frei"),
        new DirectivityChoice(2, "2 – Wand/Decke"),
        new DirectivityChoice(4, "4 – Kante"),
        new DirectivityChoice(8, "8 – Ecke"),
    };

    /// <summary>
    /// Dieser Anlage zugewiesene Räume mit bekanntem Volumen – als Vorlage für den
    /// Referenzraum. Quelle: <see cref="AssignedRooms"/> (von der AnlageViewModel injiziert).
    /// </summary>
    public IReadOnlyList<RoomAssignmentViewModel> SoundReferenceRoomChoices
        => AssignedRooms?.Where(r => r.IsAssigned && r.Room.RoomVolume_m3 > 0).ToList()
           ?? (IReadOnlyList<RoomAssignmentViewModel>)Array.Empty<RoomAssignmentViewModel>();

    public bool HasSoundReferenceRoomChoices => SoundReferenceRoomChoices.Count > 0;

    /// <summary>
    /// Übernimmt das Volumen eines zugewiesenen Raums in den Referenzraum.
    /// Grenzwert und übrige Akustik-Parameter bleiben Nutzereingabe.
    /// </summary>
    [RelayCommand]
    private void ApplyReferenceRoomFromRoom(RoomAssignmentViewModel? room)
    {
        var r = room?.Room;
        if (r is null) return;
        if (r.RoomVolume_m3 > 0)
            RefRoomVolume_m3 = r.RoomVolume_m3; // Setter löst UpdateReferenceRoom aus
    }

    private double _refRoomLpA = double.NegativeInfinity;
    private double _refRoomLpAZul = double.NegativeInfinity;
    private double _refRoomLpAAbl = double.NegativeInfinity;
    private double[]? _refRoomLpOctave;

    /// <summary>A-bewerteter Schalldruck L_p,A im Referenzraum [dB(A)] aus Zuluft- und
    /// Abluftstrang zusammen; −∞ = kein Pegel. Gegen diesen Wert gilt der Grenzwert.
    /// Wird produktiv nur über <see cref="RefRoomLpAText"/> angezeigt; dient den
    /// Integrationstests als numerischer Zugriffspunkt.</summary>
    public double RefRoomLpA => _refRoomLpA;

    public string RefRoomLpAText =>
        double.IsNegativeInfinity(_refRoomLpA) ? "—" : $"{_refRoomLpA:0.0} dB(A)";

    /// <summary>Anteil des Zuluftstrangs am Schalldruck im Referenzraum [dB(A)]; −∞ = keiner.</summary>
    public double RefRoomLpA_Zul => _refRoomLpAZul;

    /// <summary>Anteil des Abluftstrangs am Schalldruck im Referenzraum [dB(A)]; −∞ = keiner.</summary>
    public double RefRoomLpA_Abl => _refRoomLpAAbl;

    /// <summary>
    /// Woraus sich der Schalldruck im Raum zusammensetzt. Im Raum münden Zuluft und Abluft;
    /// Aussenluft und Fortluft münden im Freien und zählen nicht dazu.
    /// </summary>
    public string RefRoomStrangText
    {
        get
        {
            var teile = new List<string>(2);
            if (HasMedium(Medium.Zuluft)) teile.Add($"Zuluft {FormatStrangPegel(_refRoomLpAZul)} dB(A)");
            if (HasMedium(Medium.Abluft)) teile.Add($"Abluft {FormatStrangPegel(_refRoomLpAAbl)} dB(A)");
            return "Im Raum: " + string.Join("  +  ", teile);
        }
    }

    /// <summary>
    /// Fehlt eine Eingabe des Referenzraums oder ist sie nicht möglich, wird kein Schalldruck
    /// gerechnet – und hier steht, woran es liegt. Leer = alle Eingaben gültig.
    /// </summary>
    public string RefRoomHinweis
    {
        get
        {
            var fehlt = new List<string>();
            if (!(RefRoomVolume_m3 > 0)) fehlt.Add("Volumen > 0 m³");
            if (RefRoomOutletCount < 1) fehlt.Add("mindestens 1 Auslass");
            if (!(RefRoomOutletDiameter_mm > 0)) fehlt.Add("Auslassdurchmesser > 0 mm");
            if (!(RefRoomDistance_m > 0)) fehlt.Add("Abstand > 0 m");
            if (!(RefRoomDirectivityQ > 0)) fehlt.Add("Richtwirkung Q > 0");
            if (!(RefRoomMeanAlpha > 0 && RefRoomMeanAlpha <= 1)) fehlt.Add("Absorption α zwischen 0 und 1");
            return fehlt.Count == 0
                ? ""
                : "Kein Schalldruck gerechnet – nötig: " + string.Join(", ", fehlt) + ".";
        }
    }

    /// <summary>Alle Eingaben des Referenzraums sind gültig.</summary>
    public bool RefRoomEingabenGueltig => RefRoomHinweis.Length == 0;

    public string RefRoomAbsorptionText =>
        $"A ≈ {RoomAcoustics.AbsorptionFromVolume(RefRoomVolume_m3, RefRoomMeanAlpha):0} m²";

    public string RefRoomLpOctaveText
    {
        get
        {
            if (_refRoomLpOctave == null) return "";
            var hz = new[] { "63", "125", "250", "500", "1k", "2k", "4k", "8k" };
            var parts = new List<string>(hz.Length);
            for (int i = 0; i < _refRoomLpOctave.Length && i < hz.Length; i++)
            {
                var v = _refRoomLpOctave[i];
                parts.Add(double.IsNegativeInfinity(v) ? $"{hz[i]}: —" : $"{hz[i]}: {v:0}");
            }
            return string.Join("    ", parts);
        }
    }

    public string RefRoomStatus => SoundStatusText(SoundLimit.Evaluate(_refRoomLpA, SoundGrenzwert));

    public string RefRoomStatusColor => SoundStatusColor(SoundLimit.Evaluate(_refRoomLpA, SoundGrenzwert));

    partial void OnRefRoomVolume_m3Changed(double value) => UpdateReferenceRoom();
    partial void OnRefRoomOutletCountChanged(int value) => UpdateReferenceRoom();
    partial void OnRefRoomOutletDiameter_mmChanged(double value) => UpdateReferenceRoom();
    partial void OnRefRoomDistance_mChanged(double value) => UpdateReferenceRoom();
    partial void OnRefRoomDirectivityQChanged(double value) => UpdateReferenceRoom();
    partial void OnRefRoomMeanAlphaChanged(double value) => UpdateReferenceRoom();

    /// <summary>
    /// Rechnet den Schalldruck Lp im Referenzraum aus den Endspektren der Stränge, die im
    /// Raum münden (Zuluft und Abluft), und addiert sie. Unabhängig davon, welcher Strang
    /// gerade in der Tabelle angezeigt wird. Aufgerufen am Ende von <see cref="RecalcSound"/> und bei
    /// jeder Referenzraum-Eingabe.
    /// </summary>
    private void UpdateReferenceRoom()
    {
        var raum = CalcRaumSchall();
        _refRoomLpOctave = raum.LpOctave;
        _refRoomLpA = raum.LpA;
        _refRoomLpAZul = raum.LpA_Zul;
        _refRoomLpAAbl = raum.LpA_Abl;

        OnPropertyChanged(nameof(RefRoomLpA));
        OnPropertyChanged(nameof(RefRoomLpAText));
        OnPropertyChanged(nameof(RefRoomStrangText));
        OnPropertyChanged(nameof(RefRoomAuslassText));
        OnPropertyChanged(nameof(RefRoomHinweis));
        OnPropertyChanged(nameof(SoundGrenzwertStatus));
        OnPropertyChanged(nameof(SoundGrenzwertStatusColor));
        OnPropertyChanged(nameof(RefRoomLpOctaveText));
        OnPropertyChanged(nameof(RefRoomAbsorptionText));
        OnPropertyChanged(nameof(RefRoomStatus));
        OnPropertyChanged(nameof(RefRoomStatusColor));
    }

    /// <summary>Schalldruck im Raum: Summe und Anteile der Stränge, die im Raum münden.</summary>
    private sealed record RaumSchall(double[]? LpOctave, double LpA, double LpA_Zul, double LpA_Abl, double AbsorptionArea_m2);

    private RaumSchall CalcRaumSchall()
    {
        const double Kein = double.NegativeInfinity;
        if (!RefRoomEingabenGueltig) return new RaumSchall(null, Kein, Kein, Kein, 0.0);

        EnsureGlobalSoundDevices();

        double[]? summe = null;
        double zul = Kein, abl = Kein, flaeche = 0.0;

        foreach (var medium in new[] { Medium.Zuluft, Medium.Abluft })
        {
            if (!HasMedium(medium)) continue;

            var chain = BuildSoundChain(medium);
            var auslass = AuslassDesStrangs(chain);

            ReferenceRoomResult imRaum;
            if (auslass is null)
            {
                // Kein Auslass gekennzeichnet: der ganze Strang zählt als Schall aus dem Kanal.
                imRaum = CalcReferenceRoom(SoundChain.Run(chain.Select(ToSoundComponent)).EndSpec);
            }
            else
            {
                // Schall aus dem Kanal: die Kette ohne das Geräusch des Auslasses (seine Dämpfung
                // wirkt weiter). Das Geräusch des Auslasses kommt als eigener Anteil dazu – für
                // einen Auslass, ohne Stückzahl der Zeile: es zählen die Auslässe des Raums.
                var kanal = SoundChain.Run(chain.Select(d => ReferenceEquals(d, auslass)
                    ? ToSoundComponent(d) with { SourceLw = null, EigenLw = null }
                    : ToSoundComponent(d))).EndSpec;
                imRaum = CalcReferenceRoom(kanal, AuslassGeraeusch(auslass));
            }

            flaeche = imRaum.AbsorptionArea_m2;

            if (medium == Medium.Zuluft) zul = imRaum.Lp_A_dBA; else abl = imRaum.Lp_A_dBA;
            summe = summe == null ? imRaum.LpOctave : SoundMath.AddSpectrum(summe, imRaum.LpOctave);
        }

        return summe == null
            ? new RaumSchall(null, Kein, Kein, Kein, flaeche)
            : new RaumSchall(summe, SoundMath.AWeightedTotal(summe), zul, abl, flaeche);
    }

    /// <summary>Das als Auslass gekennzeichnete Bauteil des Strangs, wenn es mitgerechnet wird.</summary>
    private static DeviceViewModel? AuslassDesStrangs(IEnumerable<DeviceViewModel> chain)
        => chain.FirstOrDefault(d => d.IncludeSound && d.SoundIstAuslass);

    /// <summary>
    /// Schallleistung, die ein einzelner Auslass selbst erzeugt, je Oktavband: Quelle und
    /// Eigengeräusch der Zeile, ohne Stückzahl. Ohne beides: kein Pegel.
    /// </summary>
    private static double[] AuslassGeraeusch(DeviceViewModel auslass)
    {
        var c = ToSoundComponent(auslass);
        var lw = SoundChain.Silence();
        if (c.SourceLw != null) lw = SoundMath.AddSpectrum(lw, c.SourceLw);
        if (c.EigenLw != null) lw = SoundMath.AddSpectrum(lw, c.EigenLw);
        return lw;
    }

    /// <summary>
    /// Wie der Schalldruck im Raum gerechnet wird – je Strang, der im Raum mündet: mit
    /// gekennzeichnetem Auslass oder ohne, und was dabei auffällt.
    /// </summary>
    public string RefRoomAuslassText
    {
        get
        {
            var zeilen = new List<string>(2);
            foreach (var (medium, name) in new[] { (Medium.Zuluft, "Zuluft"), (Medium.Abluft, "Abluft") })
            {
                if (!HasMedium(medium)) continue;

                var chain = BuildSoundChain(medium);
                var auslass = AuslassDesStrangs(chain);
                if (auslass is null)
                {
                    zeilen.Add($"{name}: kein Auslass gekennzeichnet – der ganze Strang zählt als Schall aus dem Kanal " +
                               "(Mündungsreflexion, Aufteilung auf die Auslässe).");
                    continue;
                }

                var bezeichnung = string.IsNullOrWhiteSpace(auslass.Name) ? auslass.BlockLabel : auslass.Name;
                var c = ToSoundComponent(auslass);
                if (c.SourceLw is null && c.EigenLw is null)
                {
                    zeilen.Add($"{name}: Auslass «{bezeichnung}» hat weder Quelle noch Eigengeräusch – " +
                               "die Kennzeichnung ändert nichts.");
                    continue;
                }

                var zeile = $"{name}: Auslass «{bezeichnung}» – sein Geräusch strahlt direkt in den Raum " +
                            "(je Auslass, ohne Mündungsreflexion).";
                if (!ReferenceEquals(chain.LastOrDefault(d => d.IncludeSound), auslass))
                    zeile += " Achtung: Er ist nicht das letzte Bauteil des Strangs.";
                if (auslass.SoundCount > 1)
                    zeile += $" Für den Raum zählen die {RefRoomOutletCount} Auslässe des Referenzraums, " +
                             $"nicht die Stückzahl {auslass.SoundCount} der Zeile.";
                zeilen.Add(zeile);
            }
            return string.Join(Environment.NewLine, zeilen);
        }
    }

    /// <summary>Schalldruck im Referenzraum aus dem Endspektrum eines Strangs; gerechnet im Rechenkern.</summary>
    private ReferenceRoomResult CalcReferenceRoom(double[] endSpec, double[]? auslassJeStueck = null) => RoomAcoustics.ReferenceRoom(
        endSpec, RefRoomVolume_m3, RefRoomMeanAlpha, RefRoomOutletCount,
        RefRoomOutletDiameter_mm / 1000.0, RefRoomDistance_m, RefRoomDirectivityQ, auslassJeStueck);

    private SoundRoomDto BuildSoundRoomDto() => new()
    {
        Volume_m3 = RefRoomVolume_m3,
        OutletCount = RefRoomOutletCount,
        OutletDiameter_mm = RefRoomOutletDiameter_mm,
        Distance_m = RefRoomDistance_m,
        DirectivityQ = RefRoomDirectivityQ,
        MeanAlpha = RefRoomMeanAlpha,
    };

    private void ApplySoundRoomDto(SoundRoomDto? dto)
    {
        if (dto == null) return;

        RefRoomVolume_m3 = dto.Volume_m3 <= 0 ? 60 : dto.Volume_m3;
        RefRoomOutletCount = dto.OutletCount <= 0 ? 1 : dto.OutletCount;
        RefRoomOutletDiameter_mm = dto.OutletDiameter_mm <= 0 ? 160 : dto.OutletDiameter_mm;
        RefRoomDistance_m = dto.Distance_m <= 0 ? 2 : dto.Distance_m;
        RefRoomDirectivityQ = dto.DirectivityQ <= 0 ? 2 : dto.DirectivityQ;
        RefRoomMeanAlpha = dto.MeanAlpha <= 0 ? 0.15 : dto.MeanAlpha;

        UpdateReferenceRoom();
    }

    private void UpdateStrangUebersicht()
    {
        var snapshot = BuildQuickStrangLevels();
        _soundLaAul = snapshot.aul;
        _soundLaZul = snapshot.zul;
        _soundLaAbl = snapshot.abl;
        _soundLaFol = snapshot.fol;

        OnPropertyChanged(nameof(SoundLaAulText));
        OnPropertyChanged(nameof(SoundLaZulText));
        OnPropertyChanged(nameof(SoundLaAblText));
        OnPropertyChanged(nameof(SoundLaFolText));
        OnPropertyChanged(nameof(SoundGrenzwertStatus));
        OnPropertyChanged(nameof(SoundGrenzwertStatusColor));
    }

    private (double aul, double zul, double abl, double fol) BuildQuickStrangLevels()
    {
        EnsureGlobalSoundDevices();
        return (
            CalcStrangEndpegel(Medium.Aussenluft),
            CalcStrangEndpegel(Medium.Zuluft),
            CalcStrangEndpegel(Medium.Abluft),
            CalcStrangEndpegel(Medium.Fortluft));
    }

    private double CalcStrangEndpegel(Medium medium)
        => SoundChain.Run(BuildSoundChain(medium).Select(ToSoundComponent)).EndLA_dBA;

    void RecalcSound()
    {
        if (SoundEditGate.IsEditing)
        {
            // Nicht neu aufbauen während der Benutzer in Oktavband-Inputs ist.
            // Danach (wenn Edit endet) läuft das Debounce ohnehin nochmals.
            RequestSoundRecalcDebounced();
            return;
        }

        // Auswahl merken (Device + RowKind), damit nach Recalc stabil bleibt
        var keepDeviceId = SelectedSoundRow?.Device.Id;
        var keepKind = SelectedSoundRow?.Kind;

        var medium = SelectedSoundMediumValue;

        EnsureGlobalSoundDevices();

        // Gerätezeile zuerst, danach Apparate und Zusatzzeilen in der wirksamen
        // Reihenfolge (Vorgabe: vom Gerät weg; siehe BuildSoundChain).
        var chain = BuildSoundChain(medium);

        // Wenn Struktur unverändert: Werte der bestehenden Steps in-place aktualisieren
        // (kein Clear/Add der Collections → kein Grid-Rebuild → kein sichtbares "Flackern").
        if (TryUpdateSoundInPlace(chain))
        {
            SoundResultLA = SoundSteps.LastOrDefault()?.LA_Out_dBA ?? double.NegativeInfinity;
            OnPropertyChanged(nameof(SoundResultLAText));
            // Auch bei reinen Wertänderungen: Strang-Übersicht und Grenzwert-Bewertung nachführen,
            // sonst zeigen sie den Stand vor der Eingabe.
            UpdateStrangUebersicht();
            UpdateReferenceRoom();
            return;
        }

        // Strukturänderung: vollständiger Rebuild
        SoundSteps.Clear();
        SoundRows.Clear();
        SoundResultLA = double.NegativeInfinity;

        // Die Kette rechnet der Rechenkern; am Anfang gibt es keinen Pegel.
        var rechnung = SoundChain.Run(chain.Select(ToSoundComponent));
        for (int i = 0; i < chain.Count; i++)
            SoundSteps.Add(new SoundStepVm(chain[i], rechnung.Steps[i]));

        // 1x UI-Zeilen bauen
        BuildSoundRows();

        // Endpegel = letztes Step-Resultat
        SoundResultLA = SoundSteps.LastOrDefault()?.LA_Out_dBA ?? double.NegativeInfinity;

        // Auswahl wiederherstellen (erst gleicher Device+Kind, sonst gleicher Device, sonst letzte Zeile)
        if (keepDeviceId != null)
        {
            SelectedSoundRow =
                SoundRows.FirstOrDefault(r => r.Device.Id == keepDeviceId && r.Kind == keepKind)
                ?? SoundRows.FirstOrDefault(r => r.Device.Id == keepDeviceId)
                ?? SoundRows.LastOrDefault();
        }
        else
        {
            SelectedSoundRow = SoundRows.LastOrDefault();
        }

        OnPropertyChanged(nameof(SoundResultLAText));
        OnPropertyChanged(nameof(HasNoSoundRows));
        UpdateStrangUebersicht();
        UpdateReferenceRoom();
    }

    /// <summary>
    /// Versucht, die SoundStepVm-Werte in-place zu aktualisieren (ohne Clear/Add der Collections).
    /// Gibt true zurück wenn die Zeilen-Struktur unverändert ist und in-place aktualisiert wurde.
    /// Gibt false zurück bei Strukturänderungen → dann muss RecalcSound() den vollen Rebuild machen.
    /// </summary>
    private bool TryUpdateSoundInPlace(List<DeviceViewModel> chain)
    {
        // Gleiche Anzahl Steps?
        if (SoundSteps.Count != chain.Count) return false;

        // Gleiche Geräte in gleicher Reihenfolge?
        for (int i = 0; i < chain.Count; i++)
            if (!ReferenceEquals(SoundSteps[i].Device, chain[i])) return false;

        // Gleiche Zeilen-Struktur (Quelle / Dämpfer / Eigengeräusch / IsManual)?
        var manualSet = ManualSoundDevices.Count == 0
            ? null
            : new HashSet<DeviceViewModel>(ManualSoundDevices);

        int rowIdx = 0;
        for (int i = 0; i < chain.Count; i++)
        {
            var dev = chain[i];
            var isManual = manualSet != null && manualSet.Contains(dev);
            var kinds = GetSoundRowKinds(dev, isManual);

            for (int k = 0; k < kinds.Count; k++)
            {
                if (rowIdx >= SoundRows.Count) return false;
                var row = SoundRows[rowIdx];
                if (!ReferenceEquals(row.Device, dev)) return false;
                if (row.Kind != kinds[k]) return false;
                if (row.IsPrimary != (k == 0)) return false;
                rowIdx++;
            }
        }
        if (rowIdx != SoundRows.Count) return false;

        // Struktur unverändert → Werte in-place neu berechnen und aktualisieren
        var rechnung = SoundChain.Run(chain.Select(ToSoundComponent));
        for (int i = 0; i < chain.Count; i++)
            SoundSteps[i].Update(rechnung.Steps[i]);

        return true;
    }

    private void BuildSoundRows()
    {
        SoundRows.Clear();
        var manualSet = ManualSoundDevices.Count == 0
            ? null
            : new HashSet<DeviceViewModel>(ManualSoundDevices);

        foreach (var step in SoundSteps)
        {
            var dev = step.Device;
            var isManual = manualSet != null && manualSet.Contains(dev);
            var kinds = GetSoundRowKinds(dev, isManual);

            for (int k = 0; k < kinds.Count; k++)
                SoundRows.Add(new SoundRowVm(step, kinds[k], isPrimary: k == 0, isManual: isManual));
        }
    }

    /// <summary>
    /// Liefert die UI-Zeilen-Arten eines Apparats in Anzeigereihenfolge (Index 0 = Primärzeile).
    /// Reihenfolge: Quelle/Dämpfer (Primär je nach Apparat), danach Eigengeräusch.
    /// Ist nichts aktiv, bleibt eine einzelne <see cref="SoundRowKind.None"/>-Zeile (für die Checkboxen).
    /// </summary>
    private static List<SoundRowKind> GetSoundRowKinds(DeviceViewModel dev, bool isManual)
    {
        var kinds = new List<SoundRowKind>();

        var src = dev.IncludeSound && dev.SoundIsSource;
        var damp = dev.IncludeSound && dev.SoundIsDamper;
        var eig = dev.IncludeSound && dev.SoundHasEigen;

        if (src && damp)
        {
            // UX: Primärzeile bei „typischen Dämpfern“ (Schalldämpfer) bleibt die IL-Zeile.
            var primary = PreferredPrimaryKind(dev, isManual);
            var secondary = primary == SoundRowKind.Damper ? SoundRowKind.Source : SoundRowKind.Damper;
            kinds.Add(primary);
            kinds.Add(secondary);
        }
        else if (src)
        {
            kinds.Add(SoundRowKind.Source);
        }
        else if (damp)
        {
            kinds.Add(SoundRowKind.Damper);
        }

        if (eig)
            kinds.Add(SoundRowKind.Eigen);

        if (kinds.Count == 0)
            kinds.Add(SoundRowKind.None);

        return kinds;
    }

    /// <summary>
    /// Liest die Schalldaten eines Apparats als reine Zahlen für den Rechenkern aus: je
    /// Beitragsart die acht Oktavbänder, oder null, wenn der Apparat diese Art nicht hat
    /// oder nicht mitgerechnet wird. Gerechnet wird in <see cref="SoundChain"/>
    /// (Reihenfolge Dämpfung → Quelle → Eigengeräusch; Quelle und Eigengeräusch mit Stückzahl).
    /// </summary>
    private static SoundComponent ToSoundComponent(DeviceViewModel dev) => new(
        InsertionLoss: dev.IncludeSound && dev.SoundIsDamper ? ReadOctave(dev, prefix: "il_") : null,
        SourceLw: dev.IncludeSound && dev.SoundIsSource ? ReadOctave(dev, prefix: "lw_") : null,
        EigenLw: dev.IncludeSound && dev.SoundHasEigen ? ReadOctave(dev, prefix: "lwe_") : null,
        Count: dev.SoundCount);

    private static SoundRowKind PreferredPrimaryKind(DeviceViewModel dev, bool isManual)
    {
        if (isManual)
            return SoundRowKind.Source;

        return dev.Typ switch
        {
            ApparatTyp.Schalldaempfer => SoundRowKind.Damper,
            _ => SoundRowKind.Source
        };
    }

    private static double[] ReadOctave(DeviceViewModel dev, string prefix)
    {
        // Reihenfolge: 63,125,250,500,1000,2000,4000,8000
        var hz = SoundMath.OctaveHz;
        var arr = new double[hz.Length];

        for (int i = 0; i < hz.Length; i++)
        {
            var key = $"{prefix}{hz[i]}";
            var s = dev.Params.TryGetValue(key, out var v) ? v : null;

            // Leer => kein Pegel / keine Dämpfung
            if (string.IsNullOrWhiteSpace(s))
            {
                arr[i] = prefix == "il_" ? 0.0 : double.NegativeInfinity;
                continue;
            }

            if (double.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var d)
             || double.TryParse(s, out d))
            {
                var isIl = prefix == "il_";
                arr[i] = SoundValueSanitizer.SanitizeBandValue(d, isIl);
            }
            else
            {
                arr[i] = prefix == "il_" ? 0.0 : double.NegativeInfinity;
            }
        }

        return arr;
    }
    public SoundReportSnapshot BuildSoundReportSnapshot()
    {
        EnsureGlobalSoundDevices();

        var mediaDefs = new (string code, Medium medium)[]
        {
        ("AUL", Medium.Aussenluft),
        ("ZUL", Medium.Zuluft),
        ("ABL", Medium.Abluft),
        ("FOL", Medium.Fortluft),
        };

        var manualSet = ManualSoundDevices.Count == 0
            ? null
            : new HashSet<DeviceViewModel>(ManualSoundDevices);

        var result = new List<SoundMediumSnapshot>();

        foreach (var (code, medium) in mediaDefs)
        {
            // Stränge, die es in dieser Anlagenart nicht gibt, erscheinen nicht im Bericht
            if (!HasMedium(medium)) continue;

            // Dieselbe Kette und dieselbe Rechnung wie im Schall-Tab
            var chain = BuildSoundChain(medium);
            var components = chain.Select(ToSoundComponent).ToList();
            var rechnung = SoundChain.Run(components);

            var steps = new List<SoundStepSnapshot>();
            var bands = new List<SoundBandSnapshot>();

            for (int k = 0; k < chain.Count; k++)
            {
                var dev = chain[k];
                var eingabe = components[k];
                var pos = k + 1;

                SoundOrigin origin =
                    IsGlobalSoundDevice(dev) ? SoundOrigin.Global :
                    (manualSet != null && manualSet.Contains(dev)) ? SoundOrigin.Manual :
                    SoundOrigin.Schema;

                // Band-Zeilen für den Bericht: die Eingabewerte für ein Stück (ohne Stückzahl),
                // die Stückzahl steht in einer eigenen Spalte.
                void AddBand(SoundRowKind kind, double[]? values)
                {
                    if (values == null) return;
                    bands.Add(new SoundBandSnapshot(
                        Pos: pos,
                        DeviceId: dev.Id,
                        Name: dev.BlockLabel,
                        Typ: dev.TypShort,
                        Origin: origin,
                        Kind: kind,
                        Count: dev.SoundCount,
                        Values: values.ToArray()
                    ));
                }

                AddBand(SoundRowKind.Damper, eingabe.InsertionLoss);
                AddBand(SoundRowKind.Source, eingabe.SourceLw);
                AddBand(SoundRowKind.Eigen, eingabe.EigenLw);

                steps.Add(new SoundStepSnapshot(
                    Pos: pos,
                    DeviceId: dev.Id,
                    Name: dev.BlockLabel,
                    Typ: dev.TypShort,
                    Origin: origin,
                    IncludeSound: dev.IncludeSound,
                    IsSource: dev.IncludeSound && dev.SoundIsSource,
                    IsDamper: dev.IncludeSound && dev.SoundIsDamper,
                    Count: dev.SoundCount,
                    LA_In_dBA: rechnung.Steps[k].LA_In_dBA,
                    LA_Out_dBA: rechnung.Steps[k].LA_Out_dBA
                ));
            }

            result.Add(new SoundMediumSnapshot(
                MediumCode: code,
                Medium: medium,
                LA_End_dBA: rechnung.EndLA_dBA,
                Steps: steps,
                Bands: bands
            ));
        }

        var room = BuildSoundRoomSnapshot();
        return new SoundReportSnapshot(result, room);
    }

    /// <summary>
    /// Baut den Referenzraum-Snapshot (Schalldruck L_p im Raum aus Zuluft- und Abluftstrang).
    /// Gibt null zurück, wenn kein Strang im Raum mündet oder eine Eingabe des Raums fehlt.
    /// </summary>
    private SoundRoomSnapshot? BuildSoundRoomSnapshot()
    {
        var raum = CalcRaumSchall();
        if (raum.LpOctave == null) return null;

        var a = raum.AbsorptionArea_m2;
        var lpOctave = raum.LpOctave;
        var lpA = raum.LpA;

        var straenge = new List<string>(2);
        if (HasMedium(Medium.Zuluft)) straenge.Add("Zuluft");
        if (HasMedium(Medium.Abluft)) straenge.Add("Abluft");
        var status = SoundStatusText(SoundLimit.Evaluate(lpA, SoundGrenzwert));

        return new SoundRoomSnapshot(
            StrangCode: string.Join(" + ", straenge),
            Volume_m3: RefRoomVolume_m3,
            OutletCount: RefRoomOutletCount,
            OutletDiameter_mm: RefRoomOutletDiameter_mm,
            Distance_m: RefRoomDistance_m,
            DirectivityQ: RefRoomDirectivityQ,
            MeanAlpha: RefRoomMeanAlpha,
            AbsorptionArea_m2: a,
            LpOctave: lpOctave,
            Lp_A_dBA: lpA,
            Grenzwert: SoundGrenzwert,
            Status: status,
            LpA_Zul_dBA: raum.LpA_Zul,
            LpA_Abl_dBA: raum.LpA_Abl,
            AuslassHinweis: RefRoomAuslassText
        );
    }
}
