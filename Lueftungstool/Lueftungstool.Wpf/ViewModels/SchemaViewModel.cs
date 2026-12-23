using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lueftungstool.Core.Parsing;
using Lueftungstool.Core.PressureLoss;
using Lueftungstool.Core.Psychrometrics;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Persistence;
using Lueftungstool.Wpf.Services.History;
using Lueftungstool.Wpf.Utilities;
using Lueftungstool.Wpf.Views;
using Microsoft.Win32;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Linq;

namespace Lueftungstool.Wpf.ViewModels;

public partial class SchemaViewModel : ObservableObject
{
    
    private record ParamChange(int DeviceId, string Key, string? OldValue, string? NewValue, bool Seasonal);

    private readonly Stack<List<ParamChange>> _undo = new();
    private readonly Stack<List<ParamChange>> _redo = new();

    // Sammeln von Changes pro Interaktion (ein Drag = ein Batch)
    private List<ParamChange>? _currentBatch;
    private bool _isApplyingUndoRedo = false;

    // Pluggable history service for IChange-based undo/redo (Hx drag edits etc.)
    private readonly IHistoryService _historyService;

    /// <summary>Undo-Befehl für den History-Dienst (Hx-Drag-Edits etc.).</summary>
    public IRelayCommand UndoCommand { get; }

    /// <summary>Redo-Befehl für den History-Dienst (Hx-Drag-Edits etc.).</summary>
    public IRelayCommand RedoCommand { get; }

    // Sichtbarkeit der Frostschutz-Zeile (wann macht Frostschutz überhaupt Sinn)
    public bool FrostUiVisible =>
        UseWinter && WrgEnabled &&
        SelectedWrgTyp == WrgTyp.Plattentauscher;

    // Ob das Frostschutz-Limit editierbar ist (nur wenn Frostschutz aktiv)

    /// <summary>Anzeigename eines Apparatetyps – eine einzige Quelle für Oberfläche, Bericht und Material.</summary>
    public static string ApparatTypLabel(ApparatTyp t) => Utilities.ApparatUtilities.GetLabel(t);

    private const double DEFAULT_FROSTLIMIT_C = 3.0; // Default, falls UI leer/ungültig



    // Froststatus der letzten Rechnung
    private bool _wrgFrostRisk;

    // Anzeige-Text für Legende (kann auch später ins Symbol)
    [ObservableProperty] private string wrgStatusText = "";


    public AirState? StartAussenluft { get; set; }
    public AirState? StartAbluft { get; set; }

    [ObservableProperty] private double anlagenhoehe_m = 0.0;

    // ═══════════════════════════════════════════════════════════════════════════
    // Volumenstrom-Pipeline (Phase 6/6b)
    // Primäre Quelle: SupplyVdot_m3h (ZUL) / ExtractVdot_m3h (ABL).
    // Legacy Volumenstrom_m3h nur als Fallback wenn getrennte Werte = 0.
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary>Legacy/Übergang: Einzelner Volumenstrom für beide Luftseiten. Nicht primäre Rechengrundlage.</summary>
    [ObservableProperty] private double volumenstrom_m3h = 0.0;

    /// <summary>Zuluft-Auslegungsvolumenstrom [m³/h] (fachlich: Zuluftseite).</summary>
    [ObservableProperty] private double supplyVdot_m3h = 0.0;

    /// <summary>Abluft-Auslegungsvolumenstrom [m³/h] (fachlich: Abluftseite).</summary>
    [ObservableProperty] private double extractVdot_m3h = 0.0;

    // Diagnose-Flag: wird in VdotForMedium gesetzt wenn Legacy-Fallback greift
    private bool _vdotFallbackActive;

    /// <summary>True wenn mindestens ein Gerät auf den Legacy-Fallback (Volumenstrom_m3h) zurückfällt
    /// weil SupplyVdot oder ExtractVdot nicht gesetzt sind.</summary>
    public bool HasVdotFallbackWarning => _vdotFallbackActive;

    /// <summary>Diagnosetext wenn Legacy-Fallback aktiv ist.</summary>
    public string VdotFallbackWarningText => _vdotFallbackActive
        ? "Getrennte ZUL/ABL-Volumenströme nicht vollständig gesetzt – Legacy-Fallback aktiv."
        : "";

    partial void OnVolumenstrom_m3hChanged(double value)
    {
        // Legacy-Pfad: DuctLoss synchronisieren wenn getrennte Werte nicht gesetzt.
        // Greift nur als Fallback; primäre Steuerung über SupplyVdot/ExtractVdot.
        if (SupplyVdot_m3h <= 0 && ExtractVdot_m3h <= 0)
        {
            DuctLoss.ApplyDefaultVdot(value, value);
        }
        else
        {
            // Teilzustand: nur eine Seite explizit gesetzt → Legacy füllt fehlende Seite
            if (SupplyVdot_m3h <= 0)
                DuctLoss.ApplySupplyVdot(value);
            if (ExtractVdot_m3h <= 0)
                DuctLoss.ApplyExtractVdot(value);
        }

        FuehreBetriebsstufenNach();
    }

    partial void OnSupplyVdot_m3hChanged(double value)
    {
        // Wirksamer Wert der Luftseite (ohne getrennten Wert gilt der Anlagenvolumenstrom)
        DuctLoss.ApplySupplyVdot(SupplySideVdot_m3h);
        FuehreBetriebsstufenNach();
    }

    partial void OnExtractVdot_m3hChanged(double value)
    {
        DuctLoss.ApplyExtractVdot(ExtractSideVdot_m3h);
        FuehreBetriebsstufenNach();
    }


    partial void OnAnlagenhoehe_mChanged(double value)
    {
        // Höhe beeinflusst p und damit ρ (und bei Auto auch ν) -> sofort nachführen
        DuctLoss.RecalcAll();
    }

    public ObservableCollection<DeviceViewModel> Devices { get; } = new();

    // Legende/Geräteliste (zeigt auch OFF-Geräte, damit man sie wieder aktivieren kann)
    public ICollectionView DevicesView { get; private set; } = null!;
    public ICollectionView DevicesCanvasView { get; }
    public DuctLossViewModel DuctLoss { get; } = new();
    public EnergyReportViewModel EnergyReport { get; private set; } = null!;


    public sealed class WrgTypItem
    {
        public WrgTyp Typ { get; }
        public string Label { get; }

        public WrgTypItem(WrgTyp typ, string label)
        {
            Typ = typ;
            Label = label;
        }
    }

    public ObservableCollection<WrgTypItem> WrgTypItems { get; } = new()
{
    new WrgTypItem(WrgTyp.Plattentauscher, ApparatUtilities.GetLabel(WrgTyp.Plattentauscher)),
    new WrgTypItem(WrgTyp.Rotationswaermetauscher, ApparatUtilities.GetLabel(WrgTyp.Rotationswaermetauscher)),
    new WrgTypItem(WrgTyp.KVS, ApparatUtilities.GetLabel(WrgTyp.KVS)),
};
    private int _nextId = 1;

    private void InitParamsFromDefaults(DeviceViewModel dev)
    {
        dev.Params.Clear();

        if (!APPARAT_FELDER.TryGetValue(dev.Typ, out var defs))
            return;

        foreach (var d in defs)
            dev.Params[d.Key] = d.DefaultValue ?? "";
    }

    // Dynamische Felder je Apparate-Typ (wie APPARAT_FELDER in Python)
    public static readonly Dictionary<ApparatTyp, List<FeldDef>> APPARAT_FELDER =
        new Dictionary<ApparatTyp, List<FeldDef>>
        {
            [ApparatTyp.Ventilator] = new List<FeldDef>
            {
                // Ein Wert für die Erwärmung der Luft und für die energetische Bewertung
                new FeldDef(
                    Services.Schema.VentilatorWirkungsgrad.ParamKey,
                    Services.Schema.VentilatorWirkungsgrad.Label,
                    FeldArt.Prozent,
                    Services.Schema.VentilatorWirkungsgrad.DefaultPercent.ToString("0", System.Globalization.CultureInfo.InvariantCulture)),

                // Erwärmung der Luft durch den Ventilator; der Druck dafür kommt aus dem
                // Druckverlust-Tab (Gesamtdruck der Luftseite).
                new FeldDef(
                    Services.Schema.VentilatorWaerme.ParamKey,
                    "Ventilatorwärme",
                    FeldArt.Auswahl,
                    Services.Schema.VentilatorWaerme.Default,
                    Services.Schema.VentilatorWaerme.Alle
                ),

                // Antriebsart bestimmt, ob das Drehzahlsignal auf einen Schrank-FU geht
                // oder als 0–10 V direkt an den integrierten EC-Antrieb (siehe IoListGenerator).
                new FeldDef(
                    Services.Schema.VentilatorAntrieb.ParamKey,
                    "Antriebsart",
                    FeldArt.Auswahl,
                    Services.Schema.VentilatorAntrieb.Default,
                    Services.Schema.VentilatorAntrieb.Alle
                ),
            },

            [ApparatTyp.Brandschutzklappe] = new List<FeldDef>
            {
                // Auslösequelle: zentral über die BMA/DDC oder Rauchmelder direkt an der Klappe.
                // Nur wirksam bei RegelTyp "Motorisch (Federrücklauf)".
                new FeldDef(
                    Services.Schema.BskAusloesung.ParamKey,
                    "Auslösung",
                    FeldArt.Auswahl,
                    Services.Schema.BskAusloesung.Default,
                    Services.Schema.BskAusloesung.Alle
                ),
            },

            [ApparatTyp.Lufterhitzer] = new List<FeldDef>
            {
                new FeldDef("dp_Pa", "Δp [Pa]", FeldArt.Zahl, "80"),
                new FeldDef("t_out", "T aus [°C]", FeldArt.Temperatur, "21"),
                new FeldDef("tw_vl", "Wasser VL [°C]", FeldArt.Temperatur, "40"),
                new FeldDef("tw_rl", "Wasser RL [°C]", FeldArt.Temperatur, "30"),
                // Eigenes Medium (z. B. Wasser-Glykol-Gemisch): leer = Wasser bei der mittleren Temperatur
                new FeldDef("cp_medium", "c_p Medium (leer = Wasser) [kJ/(kg·K)]", FeldArt.Zahl, ""),
                new FeldDef("rho_medium", "ρ Medium (leer = Wasser) [kg/m³]", FeldArt.Zahl, ""),
                new FeldDef("hydraulic_circuit", "Hydraulische Schaltung", FeldArt.Auswahl, null,
                    new[] { "", "Drosselschaltung", "Einspritzschaltung mit 2-Weg-Ventil", "Beimischschaltung", "Beimischschaltung mit fester Vormischung", "Umlenkschaltung", "Einspritzschaltung mit 3-Weg-Ventil" }),
            },

            [ApparatTyp.Luftkuehler] = new List<FeldDef>
            {
                new FeldDef("dp_Pa", "Δp [Pa]", FeldArt.Zahl, "80"),
                new FeldDef("t_surface", "Oberflächentemp. [°C]", FeldArt.Temperatur, "10"),
                new FeldDef("eps",       "Wirkungsgrad ε [%]",     FeldArt.Prozent, "70"),
                new FeldDef("tw_vl", "Wasser VL [°C]", FeldArt.Temperatur, "6"),
                new FeldDef("tw_rl", "Wasser RL [°C]", FeldArt.Temperatur, "12"),
                // Eigenes Medium (z. B. Wasser-Glykol-Gemisch): leer = Wasser bei der mittleren Temperatur
                new FeldDef("cp_medium", "c_p Medium (leer = Wasser) [kJ/(kg·K)]", FeldArt.Zahl, ""),
                new FeldDef("rho_medium", "ρ Medium (leer = Wasser) [kg/m³]", FeldArt.Zahl, ""),
                new FeldDef("hydraulic_circuit", "Hydraulische Schaltung", FeldArt.Auswahl, null,
                    new[] { "", "Drosselschaltung", "Einspritzschaltung mit 2-Weg-Ventil", "Beimischschaltung", "Beimischschaltung mit fester Vormischung", "Umlenkschaltung", "Einspritzschaltung mit 3-Weg-Ventil" }),
            },

            [ApparatTyp.Befeuchter] = new()
            {
                new FeldDef("dp_Pa", "Δp [Pa]", FeldArt.Zahl, "80"),

                // Bauart bestimmt Symbol UND adiabat/Dampf (siehe ApparatBauart.IsDampf).
                new FeldDef(
                    Services.Schema.ApparatBauart.ParamKey,
                    "Bauart",
                    FeldArt.Auswahl,
                    Services.Schema.ApparatBauart.BefeuchterDefault,
                    Services.Schema.ApparatBauart.BefeuchterBauarten
                ),

                // Adiabat (Luftwäscher / Matten): Ziel-r.F.
                new FeldDef("rh_target_pct", "r.F. Ziel [%]", FeldArt.Prozent, "90"),

                // Dampf
                new FeldDef("dx_gPerKg",  "Δx [g/kg]", FeldArt.Zahl, "1.0"),
                // Schlüssel bleibt aus Kompatibilität "hvap_kJkg"; gemeint ist die Dampfenthalpie.
                new FeldDef("hvap_kJkg",  "Dampfenthalpie h_D [kJ/kg]", FeldArt.Zahl, "2676"),
            },

            [ApparatTyp.Filter] = new List<FeldDef>
            {
                new FeldDef("dp_Pa", "Δp [Pa]", FeldArt.Zahl, "100"),
                new FeldDef(
                    Services.Schema.ApparatBauart.ParamKey,
                    "Bauart",
                    FeldArt.Auswahl,
                    Services.Schema.ApparatBauart.FilterDefault,
                    Services.Schema.ApparatBauart.FilterBauarten
                ),
                new FeldDef("klasse", "Filterklasse (laut Datenblatt)", FeldArt.Text, ""),
            },

            [ApparatTyp.Schalldaempfer] = new List<FeldDef>
            {
                new FeldDef("dp_Pa", "Δp [Pa]", FeldArt.Zahl, "30"),
            },

            [ApparatTyp.Tropfenabscheider] = new List<FeldDef>
            {
                new FeldDef("dp_Pa", "Δp [Pa]", FeldArt.Zahl, "20"),
            },

            [ApparatTyp.Leerteil] = new List<FeldDef>
            {
                new FeldDef("dp_Pa", "Δp [Pa]", FeldArt.Zahl, "0"),
            },

            [ApparatTyp.Geraet] = new List<FeldDef>
            {
                new FeldDef("dp_Pa", "Δp [Pa]", FeldArt.Zahl, "100"),
            },
            [ApparatTyp.Mischbox] = new List<FeldDef>
            {
                new FeldDef("dp_Pa", "Δp [Pa]", FeldArt.Zahl, "10"),
                new FeldDef("uml_pct", "Umluftanteil [%]", FeldArt.Prozent, "50"),
            },

            [ApparatTyp.UmluftAbgriff] = new List<FeldDef>
            {
                new FeldDef("dp_Pa", "Δp [Pa]", FeldArt.Zahl, "10"),
            },

            [ApparatTyp.Wetterschutzgitter] = new List<FeldDef>
            {
                // leer = der Volumenstrom, den die Anlage an dieser Stelle führt
                new FeldDef("vdot_m3h",          "Volumenstrom (leer = wie Anlage) [m³/h]", FeldArt.Zahl, ""),
                // Gerechnet wird A_frei = V̇ / w: w ist die Geschwindigkeit im freien Querschnitt
                new FeldDef("velocity_ms",        "Geschwindigkeit im freien Querschnitt [m/s]", FeldArt.Zahl, "2.5"),
                new FeldDef("free_area_factor",   "Freiflächen-Faktor φ [-]",  FeldArt.Zahl,    "0.55"),
                new FeldDef("shape",              "Form",                       FeldArt.Auswahl, "Rechteckig",
                    new[] { "Rechteckig", "Rund" }),
                new FeldDef("preferred_width_m",  "Vorzugsbreite [m]",         FeldArt.Zahl,    ""),
            },
        };

    [RelayCommand]
    private void Remove(DeviceViewModel device)
    {
        DeviceViewModel? partner = null;

        var isUmlDevice = device.Typ is ApparatTyp.UmluftAbgriff or ApparatTyp.Mischbox;
        if (isUmlDevice && !string.IsNullOrWhiteSpace(device.LinkId))
        {
            var otherTyp = device.Typ == ApparatTyp.UmluftAbgriff
                ? ApparatTyp.Mischbox
                : ApparatTyp.UmluftAbgriff;

            partner = Devices.FirstOrDefault(d =>
                d != device &&
                d.Typ == otherTyp &&
                d.LinkId == device.LinkId);
        }

        if (SelectedDevice == device) SelectedDevice = null;
        if (partner != null && SelectedDevice == partner) SelectedDevice = null;

        // Remove IO points attached to this device (and partner if any)
        RemoveIoPointsForDevice(device.Id);
        if (partner != null)
            RemoveIoPointsForDevice(partner.Id);

        Devices.Remove(device);
        if (partner != null)
            Devices.Remove(partner);
        RequestSnap();
        RequestRecalc();
        DevicesView?.Refresh();
    }


    public void ApplyDrag(DeviceViewModel device, double dx)
    {
        var lim = GetLimit(device.Medium);

        var minX = lim.XMin;
        var maxX = lim.XMax - device.Width;

        device.X = Math.Clamp(device.X + dx, minX, maxX);

        // immer auf die zulässige "Spur" (Mischbox: Mitte) snappen
        SnapDeviceToTrack(device);

        // Mischbox ist Master → internen Abgriff automatisch nachziehen
        if (device.Typ == ApparatTyp.Mischbox)
            SyncUmluftFromMischbox(device);

        RebuildUmluftLinks();
    }

    private static string F(AirState s) =>
    $"T={s.T_C:0.0}°C  rF={s.Rh_Percent:0}%\n" +
    $"x={s.X_gPerKg:0.0} g/kg  h={s.H_kJPerKg:0.0}";

    private static bool IsSeasonalParam(ApparatTyp typ, string key) =>
        ApparatUtilities.IsSeasonalParam(typ, key);


    private IDictionary<string, string> SeasonDict(DeviceViewModel d)
        => UseWinter ? d.ParamsWinter : d.ParamsSummer;


    // Saison-aware read: zuerst Season-Override, dann Base Params
    private string? P(DeviceViewModel d, string key)
    {
        if (IsSeasonalParam(d.Typ, key))
        {
            var sd = SeasonDict(d);
            if (sd.TryGetValue(key, out var vs) && !string.IsNullOrWhiteSpace(vs))
                return vs;
        }

        return d.Params.TryGetValue(key, out var v) ? v : null;
    }

    // Saison-aware write: saisonal wenn applicable, sonst Base Params
    private void SetParam(DeviceViewModel d, string key, string value, bool seasonalIfApplicable = true)
    {
        var seasonal = seasonalIfApplicable && IsSeasonalParam(d.Typ, key);

        // OldValue lesen (saisonal oder basis)
        string? old;
        if (seasonal)
        {
            var sd = SeasonDict(d);
            old = sd.TryGetValue(key, out var ov) ? ov : null;
        }
        else
        {
            old = d.Params.TryGetValue(key, out var ov) ? ov : null;
        }

        // Nur loggen, wenn sich wirklich was ändert
        if (!_isApplyingUndoRedo && _currentBatch != null && old != value)
            _currentBatch.Add(new ParamChange(d.Id, key, old, value, seasonal));


        // Schreiben
        if (seasonal)
            SeasonDict(d)[key] = value;
        else
            d.Params[key] = value;

        d.NotifyParamsChanged();
    }


    private static double DpOf(DeviceViewModel d)
    {
        if (!d.IncludePressure) return 0.0;
        return Parse.NonNegativeOrDefault(d.Params.TryGetValue("dp_Pa", out var s) ? s : null, 0.0);
    }

    public string WrgTitle => SelectedWrgTyp switch
    {
        WrgTyp.Plattentauscher => "WRG Platte",
        WrgTyp.Rotationswaermetauscher => "WRG Rotor",
        WrgTyp.KVS => "WRG KVS",
        _ => "WRG"
    };

    /// <summary>Bauart der WRG im Klartext, für Anzeigen ausserhalb der Auswahlliste.</summary>
    public string WrgTypBezeichnung => ApparatUtilities.GetLabel(SelectedWrgTyp);

    // Die Editoren bieten nur an, was es bei der gewählten Bauart gibt (dieselbe Regel wie im
    // Funktionsbeschrieb, siehe HeatRecoveryRule).
    public bool WrgHatBypassklappe => SelectedWrgTyp == WrgTyp.Plattentauscher;
    public bool WrgHatSpuelzone => SelectedWrgTyp == WrgTyp.Rotationswaermetauscher;
    public bool WrgKannFeuchteZurueckgewinnen => SelectedWrgTyp != WrgTyp.KVS;

    public bool WrgXEnabled =>
        WrgEnabled &&
        (SelectedWrgTyp == WrgTyp.Rotationswaermetauscher || SelectedWrgTyp == WrgTyp.Plattentauscher);

    [ObservableProperty] private DeviceViewModel? lastAddedDevice;

    /// <summary>Aktive Etappe im Schema-Reiter-Gerüst (0 = Erzeugen, 1 = Bearbeiten,
    /// 2 = Darstellung, 3 = Export). Neues Projekt startet auf „Erzeugen".</summary>
    [ObservableProperty] private int selectedSchemaStage;

    [ObservableProperty] private string wrgTextBottom = "";

    [ObservableProperty] private string legendAul = "—";
    [ObservableProperty] private string legendAbl = "—";
    [ObservableProperty] private string legendZul = "—";
    [ObservableProperty] private string legendFol = "—";
    [ObservableProperty] private string legendWrg = "—";
    [ObservableProperty] private bool useWinter;


    private static string FBlock(AirState s) =>
    $"T={s.T_C:0.0}°C  rF={s.Rh_Percent:0}%\n" +
    $"x={s.X_gPerKg:0.0} g/kg  h={s.H_kJPerKg:0.0}";

    public SchemaViewModel() : this(new HistoryService()) { }

    public SchemaViewModel(IHistoryService historyService)
    {
        _historyService = historyService;
        UndoCommand = new RelayCommand(_historyService.Undo, () => _historyService.CanUndo);
        RedoCommand = new RelayCommand(_historyService.Redo, () => _historyService.CanRedo);
        _historyService.HistoryChanged += (_, _) =>
        {
            UndoCommand.NotifyCanExecuteChanged();
            RedoCommand.NotifyCanExecuteChanged();
        };

        DuctLoss.GetAltitudeM = () => Anlagenhoehe_m;
        DuctLoss.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(DuctLossViewModel.DuctLossRevision))
            {
                // Jede Änderung im Druckverlust-Tab wirkt sofort auf den Ventilator im Schema
                var fanChanged = UpdateFanRequiredPressure();
                OnPropertyChanged(nameof(SelectedPressureProfile));

                // Der Ventilatordruck bestimmt die Erwärmung der Luft → Luftzustände neu rechnen.
                // Nicht während einer laufenden Rechnung: Die gleicht den Tab selbst zuerst ab.
                if (fanChanged && !_recalculating)
                    RequestRecalc();

                // Die energetische Bewertung rechnet mit dem Gesamtdruck: sofort nachführen.
                // (Während einer laufenden Rechnung übernimmt das deren Abschluss.)
                if (!_recalculating)
                    EnergyReport?.Recalc();
            }
        };

        // Initialize Energy Report (Feature 3)
        EnergyReport = new EnergyReportViewModel(
            getTotalSupplyPa: () => DuctLoss.TotalSupplyPa,
            getTotalExhaustPa: () => DuctLoss.TotalExhaustPa,
            // Jeder Ventilator fördert den Volumenstrom seiner Luftseite; eine Luftseite, die es
            // in der Anlagenart nicht gibt, fördert nichts.
            getVdotM3h: () => HasSupplyAir ? SupplySideVdot_m3h : 0.0,
            // Ohne WRG keine Rückwärmzahl – sonst würde eine Einsparung ausgewiesen, die es nicht gibt.
            getWrgEpsT: () => WrgEnabled ? WrgEpsT_Eingabe_Percent : 0,
            getWrgType: () => SelectedWrgTyp.ToString(),
            getAirDensityKgM3: () => Luftzustand.DensityKgM3,
            getExhaustVdotM3h: () => HasExhaustAir ? ExtractSideVdot_m3h : 0.0,
            hasSupplySide: () => HasSupplyAir,
            hasExhaustSide: () => HasExhaustAir,
            // Ein Gesamtwirkungsgrad je Ventilator: der Wert am Ventilator im Schema
            getEtaSupply: () => FanEfficiencyOfSide(supplySide: true).EtaPercent,
            getEtaExhaust: () => FanEfficiencyOfSide(supplySide: false).EtaPercent,
            getEtaSupplyOrigin: () => FanEfficiencyOrigin(supplySide: true),
            getEtaExhaustOrigin: () => FanEfficiencyOrigin(supplySide: false),
            // Umluft im Heizbetrieb strömt am Übertrager vorbei: zurückgewonnen wird aus der Aussenluft
            getUmluftAnteil: () => UmluftAnteilImHeizbetrieb,
            // Was die WRG an Ventilatorstrom kostet: ihr Druckverlust aus dem Druckverlust-Tab
            getWrgDpPa: () => DuctLoss.EffectiveWrgDpPa);

        if (string.IsNullOrWhiteSpace(SelectedPressureProfileName)
        || !PressureProfileChoices.Contains(SelectedPressureProfileName))
        {
            SelectedPressureProfileName = PressureProfileChoices[0];
        }

        DuctLoss.RecalcAll();
        Devices.CollectionChanged += Devices_CollectionChanged;
        foreach (var dev in Devices)
            dev.PropertyChanged += Device_PropertyChanged;
        DevicesView = CollectionViewSource.GetDefaultView(Devices);

        // Separater View für die Canvas-Darstellung:
        // - blendet saisonal deaktivierte Geräte aus
        // - blendet interne UML-Abgriffe aus (nur Mischbox sichtbar)
        DevicesCanvasView = new ListCollectionView(Devices);

        bool MediumVisible(DeviceViewModel d)
        {
            // Mischbox sitzt zwischen ABL und ZUL -> sichtbar sobald einer der beiden Stränge sichtbar ist
            if (d.Typ == ApparatTyp.Mischbox)
                return ShowAblDevices || ShowZulDevices;

            return d.Medium switch
            {
                Medium.Aussenluft => ShowAulDevices,
                Medium.Abluft => ShowAblDevices,
                Medium.Zuluft => ShowZulDevices,
                Medium.Fortluft => ShowFolDevices,
                _ => true
            };
        }


        DevicesView.Filter = obj =>
        {
            if (obj is not DeviceViewModel d) return false;

            // interne UML-Abgriffe nie als "Apparat" zeigen
            if (d.Typ == ApparatTyp.UmluftAbgriff) return false;

            return MediumVisible(d);
        };

        DevicesCanvasView.Filter = obj =>
        {
            if (obj is not DeviceViewModel d) return false;

            // interne UML-Abgriffe nie zeichnen
            if (d.Typ == ApparatTyp.UmluftAbgriff) return false;

            // Medium-Filter (aber Mischbox ist "zentral": sichtbar sobald ABL oder ZUL sichtbar ist)
            if (!MediumVisible(d)) return false;

            // Kein Saison-Filter im Schema: Geräte bleiben dauerhaft sichtbar.
            // Saison wirkt nur auf Berechnung/HX.
            return true;
        };


        UpdateWrgPlacement();
        InitRegeltechnik();
        InitIoPointsView();
        InitControlConcept();
    }

    public void BeginParamBatch()
    {
        if (_isApplyingUndoRedo) return;
        _currentBatch = new List<ParamChange>();
    }

    public void CommitParamBatch()
    {
        if (_isApplyingUndoRedo) return;
        if (_currentBatch == null) return;

        if (_currentBatch.Count > 0)
        {
            _undo.Push(_currentBatch);
            _redo.Clear();
        }

        _currentBatch = null;
    }

    public bool CanUndo => _undo.Count > 0;
    public bool CanRedo => _redo.Count > 0;

    public void Undo()
    {
        if (_undo.Count == 0) return;

        _isApplyingUndoRedo = true;
        try
        {
            var batch = _undo.Pop();
            ApplyBatch(batch, reverse: true);
            _redo.Push(batch);
        }
        finally
        {
            _isApplyingUndoRedo = false;
        }

        RequestRecalc();
    }

    public void Redo()
    {
        if (_redo.Count == 0) return;

        _isApplyingUndoRedo = true;
        try
        {
            var batch = _redo.Pop();
            ApplyBatch(batch, reverse: false);
            _undo.Push(batch);
        }
        finally
        {
            _isApplyingUndoRedo = false;
        }

        RequestRecalc();
    }

    private void ApplyBatch(List<ParamChange> batch, bool reverse)
    {
        foreach (var c in batch)
        {
            var dev = Devices.FirstOrDefault(d => d.Id == c.DeviceId);
            if (dev == null) continue;

            var value = reverse ? c.OldValue : c.NewValue;

            if (c.Seasonal && IsSeasonalParam(dev.Typ, c.Key))
            {
                var sd = SeasonDict(dev);
                if (string.IsNullOrWhiteSpace(value))
                    sd.Remove(c.Key);
                else
                    sd[c.Key] = value;
            }
            else
            {
                if (string.IsNullOrWhiteSpace(value))
                    dev.Params.Remove(c.Key);
                else
                    dev.Params[c.Key] = value;
            }

            dev.NotifyParamsChanged();
        }
    }

    public void ResetForNewProject(bool recalc = false)
    {
        _suppressRecalc = true;
        try
        {
            DuctLoss.ResetToDefault();
            Devices.Clear();
            SelectedDevice = null;
            SelectedSchemaStage = 0; // neues Projekt startet auf „Erzeugen"

            WrgEnabled = true;
            SelectedWrgTyp = WrgTyp.Plattentauscher;
            WrgEpsT_text = "75";
            WrgEpsX_text = "0";
            UseWinter = false;

            FrostschutzEnabled = true;
            FrostLimit_C_text = "3.0";

            UmluftIssuesText = "";
            _nextId = 1;

            RebuildUmluftLinks();
        }
        finally
        {
            _suppressRecalc = false;
        }
        // Schall (Global + Manuell) sauber auf Default zurücksetzen.
        // Wichtig: Nach dem Reset soll im Schall-Tab nichts aus dem alten Projekt "stehen bleiben".
        ResetSoundForNewProject(recalc: true);

        RequestSnap();

        if (recalc) RequestRecalc();
        DevicesView?.Refresh();
    }

    public bool WrgIsCrossed => SelectedWrgTyp == WrgTyp.Plattentauscher;

}
