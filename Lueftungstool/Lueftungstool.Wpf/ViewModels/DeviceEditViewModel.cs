using CommunityToolkit.Mvvm.ComponentModel;
using Lueftungstool.Core.AirComponents;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services;
using Lueftungstool.Wpf.Utilities;
using System.Collections.ObjectModel;
using System.Globalization;

namespace Lueftungstool.Wpf.ViewModels;

public partial class DeviceEditViewModel : ObservableObject
{

    public sealed record ApparatTypChoice(ApparatTyp Typ, string Label);
    private readonly DeviceViewModel _device;
    private readonly Func<ApparatTyp, List<FeldDef>> _feldProvider;

    // Draft-Cache: pro Typ ein eigenes Key->Value Dictionary
    private readonly Dictionary<ApparatTyp, Dictionary<string, string>> _draftByTyp = new();

    private ApparatTyp _lastTyp;

    [ObservableProperty] private string name = "";
    [ObservableProperty] private ApparatTyp selectedTyp;

    [ObservableProperty] private bool hasEdits;
    private bool _suppressEditTracking;
    public ObservableCollection<SoundBandRowVm> OctaveBands { get; } = new();

    [ObservableProperty] private bool activeSummer;
    [ObservableProperty] private bool activeWinter;

    // Druckverlust: Default true, damit alte Projekte gleich bleiben
    [ObservableProperty] private bool includePressure = true;
    [ObservableProperty] private string dpPaText = "";
    private static bool AllowManualDp(ApparatTyp typ) => typ != ApparatTyp.Ventilator;

    // Steuert die Sichtbarkeit der Δp-Zeile im Dialog:
    public bool ShowDpInput => IncludePressure && AllowManualDp(SelectedTyp);

    partial void OnIncludePressureChanged(bool value)
    {
        OnPropertyChanged(nameof(ShowDpInput));
    }

    // Wetterschutzgitter: Berechnungsergebnis-Anzeige
    public bool IsWetterschutzgitter => SelectedTyp == ApparatTyp.Wetterschutzgitter;

    /// <summary>
    /// Auslegung des Wetterschutzgitters als Text; leer für andere Apparate.
    /// Ohne eigene Eingabe gilt der Volumenstrom, den die Anlage an dieser Stelle führt.
    /// </summary>
    public string WeatherHoodResultsText
    {
        get
        {
            if (SelectedTyp != ApparatTyp.Wetterschutzgitter)
                return string.Empty;

            string Feld(string key) => Fields.FirstOrDefault(f => f.Key == key)?.Value ?? "";

            double vdot;
            string herkunft;
            var vdotText = Feld("vdot_m3h");
            if (string.IsNullOrWhiteSpace(vdotText))
            {
                if (!(AnlagenVolumenstrom_m3h > 0))
                    return "Der Volumenstrom der Anlage ist noch nicht bekannt – bitte einen Volumenstrom eintragen.";
                vdot = AnlagenVolumenstrom_m3h;
                herkunft = "Volumenstrom der Anlage";
            }
            else
            {
                var eigener = Lueftungstool.Core.Parsing.Parse.DoubleOrNull(vdotText);
                if (eigener is not > 0)
                    return "Ungültige Eingabe: Volumenstrom";
                vdot = eigener.Value;
                herkunft = "eigene Eingabe";
            }

            var vel = Lueftungstool.Core.Parsing.Parse.DoubleOrNull(Feld("velocity_ms"));
            if (vel is not > 0)
                return "Ungültige Eingabe: Geschwindigkeit";
            var phi = Lueftungstool.Core.Parsing.Parse.DoubleOrNull(Feld("free_area_factor"));
            if (phi is not > 0 || phi > 1)
                return "Ungültige Eingabe: Freiflächen-Faktor (0 < φ ≤ 1)";

            var shape = Feld("shape") == "Rund" ? WeatherHoodShape.Round : WeatherHoodShape.Rectangular;
            double? preferredWidth = Lueftungstool.Core.Parsing.Parse.DoubleOrNull(Feld("preferred_width_m")) is double pw && pw > 0 ? pw : null;

            var result = WeatherHoodModel.Calculate(new WeatherHoodInput(vdot, vel.Value, phi.Value, shape, preferredWidth));

            if (!result.IsValid)
                return "Kein gültiges Ergebnis";

            var inv = CultureInfo.InvariantCulture;
            var lines = new System.Text.StringBuilder();
            lines.AppendLine(string.Format(inv, "V̇        = {0:0} m³/h  ({1})", vdot, herkunft));
            lines.AppendLine(string.Format(inv, "A_frei   = {0:F3} m²  (V̇ / w)", result.EffectiveAreaM2));
            lines.AppendLine(string.Format(inv, "A_brutto = {0:F3} m²  (A_frei / φ)", result.RealAreaM2));
            // Geschwindigkeit bezogen auf die ganze Gitterfläche – mit ihr wird ein Gitter meist beurteilt
            lines.AppendLine(string.Format(inv, "w_Anström = {0:F2} m/s  (bezogen auf A_brutto)", vel.Value * phi.Value));
            if (shape == WeatherHoodShape.Round)
                lines.Append(string.Format(inv, "d        = {0:F3} m", result.DiameterM));
            else
                lines.Append(string.Format(inv, "b = {0:F3} m  ×  h = {1:F3} m", result.WidthM, result.HeightM));

            if (herkunft == "eigene Eingabe" && AnlagenVolumenstrom_m3h > 0
                && Math.Abs(vdot - AnlagenVolumenstrom_m3h) > 0.01 * AnlagenVolumenstrom_m3h)
            {
                lines.AppendLine();
                lines.Append(string.Format(inv,
                    "⚠ Die Anlage führt an dieser Stelle {0:0} m³/h. Feld leeren, um diesen Wert zu übernehmen.",
                    AnlagenVolumenstrom_m3h));
            }

            return lines.ToString();
        }
    }

    /// <summary>
    /// Volumenstrom, den die Anlage am Ort des Apparats führt [m³/h] – setzt der Aufrufer aus dem
    /// Schema. 0 = nicht bekannt.
    /// </summary>
    public double AnlagenVolumenstrom_m3h { get; init; }

    // Schall: Default false (nur wenn Nutzer aktiviert)
    [ObservableProperty] private bool includeSound = false;

    // Gerät kann gleichzeitig Quelle und Dämpfer sein
    [ObservableProperty] private bool soundIsSource = false;
    [ObservableProperty] private bool soundIsDamper = false;
    // Anzahl identischer Quellen (z.B. 4 gleiche Auslässe)
    [ObservableProperty] private int soundCount = 1;
    partial void OnIncludeSoundChanged(bool value)
    {
        if (!value)
        {
            SoundIsSource = false;
            SoundIsDamper = false;
        }
    }

    partial void OnSoundCountChanged(int value)
    {
        if (value < 1) SoundCount = 1;
    }
    public sealed record SoundModeChoice(SchallBeitragTyp Value, string Label);
    public ObservableCollection<SoundModeChoice> SoundModeChoices { get; } = new();

    [ObservableProperty] private bool isTypeEditable = true;
    // (Optional) nur deine “üblichen” Typen
    public ObservableCollection<ApparatTypChoice> ApparatTypChoices { get; } = new();

    // ── Bauteilbibliothek ───────────────────────────────────────────
    /// <summary>Library entries available for the currently selected type.</summary>
    public ObservableCollection<ComponentLibraryEntry> LibraryEntries { get; } = new();

    [ObservableProperty] private ComponentLibraryEntry? selectedLibraryEntry;

    partial void OnSelectedLibraryEntryChanged(ComponentLibraryEntry? value)
    {
        if (value is null) return;
        ApplyLibraryEntry(value);
    }

    private void ApplyLibraryEntry(ComponentLibraryEntry entry)
    {
        _suppressEditTracking = true;
        try
        {
            foreach (var kv in entry.Params)
            {
                if (kv.Key == "dp_Pa")
                {
                    if (AllowManualDp(SelectedTyp))
                        DpPaText = kv.Value;
                    continue;
                }

                var row = Fields.FirstOrDefault(f => f.Key == kv.Key);
                if (row is not null)
                    row.Value = kv.Value;
            }
        }
        finally
        {
            _suppressEditTracking = false;
        }
        HasEdits = true;
    }

    private void ReloadLibraryEntries(ApparatTyp typ)
    {
        LibraryEntries.Clear();
        foreach (var entry in _library.GetEntries(typ))
            LibraryEntries.Add(entry);
        _suppressEditTracking = true;
        try
        {
            SelectedLibraryEntry = null;
        }
        finally
        {
            _suppressEditTracking = false;
        }
    }
    // ────────────────────────────────────────────────────────────────────────────

    public ObservableCollection<FieldRowVM> Fields { get; } = new();

    // ... Konstruktor oben ...
    private readonly bool _useWinter;

    private static Dictionary<string, string> BuildDraft(DeviceViewModel d, bool useWinter)
    {
        var dict = new Dictionary<string, string>(d.Params);

        // aktiven Saison-Override drüberlegen
        var sDict = useWinter ? d.ParamsWinter : d.ParamsSummer;
        if (sDict != null)
        {
            foreach (var kv in sDict)
                dict[kv.Key] = kv.Value;
        }

        return dict;
    }

    private readonly ComponentLibraryService _library;

    public DeviceEditViewModel(DeviceViewModel device,
                               Func<ApparatTyp, List<FeldDef>> feldProvider,
                               bool useWinter,
                               Func<DeviceViewModel, DeviceViewModel?>? findPartner = null, // NEU Parameter
                               ComponentLibraryService? library = null)
    {
        _device = device;
        _feldProvider = feldProvider;
        _useWinter = useWinter;
        _findPartner = findPartner; // NEU
        _library = library ?? ComponentLibraryService.Instance;

        BuildTypChoices();
        RestrictUmluftTypes();

        // Typ-Auswahl für Combobox aufbauen (sonst bleibt sie leer)
        BuildTypChoices();
        RestrictUmluftTypes();

        SelectedTyp = device.Typ;
        _lastTyp = SelectedTyp;

        Name = device.Name;
        ActiveSummer = device.ActiveSummer;
        ActiveWinter = device.ActiveWinter;

        IncludePressure = device.IncludePressure;
        DpPaText = device.Params.TryGetValue("dp_Pa", out var dp) ? dp : "";
        IncludeSound = device.IncludeSound;
        SoundIsSource = device.SoundIsSource;
        SoundIsDamper = device.SoundIsDamper;
        SoundCount = device.SoundCount;


        SoundModeChoices.Clear();
        SoundModeChoices.Add(new SoundModeChoice(SchallBeitragTyp.Erzeugung, "Erzeugung"));
        SoundModeChoices.Add(new SoundModeChoice(SchallBeitragTyp.Daempfung, "Dämpfung"));

        OctaveBands.Clear();
        foreach (var hz in new[] { 63, 125, 250, 500, 1000, 2000, 4000, 8000 })
            OctaveBands.Add(new SoundBandRowVm(device, hz));

        _draftByTyp[_lastTyp] = BuildDraft(device, useWinter);
        LoadFields(_lastTyp);
        ReloadLibraryEntries(_lastTyp);

        HasEdits = false;
    }

    private readonly Func<DeviceViewModel, DeviceViewModel?>? _findPartner;

    // NEU: Halte Partner synchron
    partial void OnActiveSummerChanged(bool value)
    {
        if (_findPartner == null) return;

        var partner = _findPartner(_device);
        if (partner != null)
        {
            partner.ActiveSummer = value;
        }
    }

    partial void OnActiveWinterChanged(bool value)
    {
        if (_findPartner == null) return;

        var partner = _findPartner(_device);
        if (partner != null)
        {
            partner.ActiveWinter = value;
        }
    }

    private void RestrictUmluftTypes()
    {
        // Nur zeigen/zulassen, wenn dieses Device bereits Umluft-Teil ist.
        var isUmlDevice = _device.Typ is ApparatTyp.Mischbox or ApparatTyp.UmluftAbgriff;

        if (!isUmlDevice)
        {
            RemoveChoice(ApparatTyp.Mischbox);
            RemoveChoice(ApparatTyp.UmluftAbgriff);
            return;
        }

        // Mischbox nur im Zuluft-Strang
        if (_device.Typ == ApparatTyp.Mischbox && _device.Medium != Medium.Zuluft)
            RemoveChoice(ApparatTyp.Mischbox);

        // Umluft-Abgriff nur im Abluft-Strang
        if (_device.Typ == ApparatTyp.UmluftAbgriff && _device.Medium != Medium.Abluft)
            RemoveChoice(ApparatTyp.UmluftAbgriff);
    }

    private void RemoveChoice(ApparatTyp typ)
    {
        var c = ApparatTypChoices.FirstOrDefault(x => x.Typ == typ);
        if (c != null)
            ApparatTypChoices.Remove(c);
    }

    private void BuildTypChoices()
    {
        ApparatTypChoices.Clear();

        // Standard-Geräte
        ApparatTypChoices.Add(new(ApparatTyp.Ventilator, "Ventilator"));
        ApparatTypChoices.Add(new(ApparatTyp.Lufterhitzer, "Lufterhitzer"));
        ApparatTypChoices.Add(new(ApparatTyp.Luftkuehler, "Luftkühler"));
        ApparatTypChoices.Add(new(ApparatTyp.Befeuchter, "Befeuchter"));
        ApparatTypChoices.Add(new(ApparatTyp.Filter, "Filter"));
        ApparatTypChoices.Add(new(ApparatTyp.Schalldaempfer, "Schalldämpfer"));
        ApparatTypChoices.Add(new(ApparatTyp.Tropfenabscheider, "Tropfenabscheider"));
        ApparatTypChoices.Add(new(ApparatTyp.Leerteil, "Leerteil"));
        ApparatTypChoices.Add(new(ApparatTyp.Geraet, "Gerät"));

        // Aussen- und Fortluft
        ApparatTypChoices.Add(new(ApparatTyp.Wetterschutzgitter, "Wetterschutzgitter"));
        ApparatTypChoices.Add(new(ApparatTyp.Regenhut, "Regenhut"));

        // Umluft-Typen nur anbieten, wenn das aktuelle Device bereits Teil der Umluft ist
        if (_device.Typ is ApparatTyp.Mischbox or ApparatTyp.UmluftAbgriff)
        {
            if (_device.Medium == Medium.Zuluft)
                ApparatTypChoices.Add(new(ApparatTyp.Mischbox, "Umluftklappe"));

            if (_device.Medium == Medium.Abluft)
                ApparatTypChoices.Add(new(ApparatTyp.UmluftAbgriff, "Umluft-Abgriff"));
        }
    }

    // Wird vom MVVM Toolkit automatisch aufgerufen, wenn SelectedTyp geändert wird
    partial void OnSelectedTypChanged(ApparatTyp value)
    {
        // 1) aktuellen Typ sichern (was der User gerade eingetippt hat)
        SaveDraft(_lastTyp);

        // 2) neue Typ-Felder laden (aus Draft, sonst Defaults)
        LoadFields(value);


        var oldDefault = DefaultNameFor(_lastTyp);
        var newDefault = DefaultNameFor(value);

        // Nur automatisch überschreiben, wenn der Name noch "Standard" ist
        if (string.IsNullOrWhiteSpace(Name) || Name == oldDefault)
            Name = newDefault;

        // Saison-Defaults auch im Dialog setzen (sonst überschreibt ApplyToDevice wieder)
        switch (value)
        {
            case ApparatTyp.Lufterhitzer:
                ActiveSummer = false;
                ActiveWinter = true;
                break;

            case ApparatTyp.Luftkuehler:
                ActiveSummer = true;
                ActiveWinter = false;
                break;

            default:
                ActiveSummer = true;
                ActiveWinter = true;
                break;
        }

        // 3) “letzten Typ” nachziehen
        _lastTyp = value;
        HasEdits = true; // <- Typwechsel gilt als Änderung
        OnPropertyChanged(nameof(ShowDpInput));
        OnPropertyChanged(nameof(IsWetterschutzgitter));
        OnPropertyChanged(nameof(WeatherHoodResultsText));

        if (!AllowManualDp(value))
        {
            // Ventilator: kein manuelles Δp
            DpPaText = "";
        }

        // Bibliotheks-Einträge für neuen Typ laden
        ReloadLibraryEntries(value);
    }
    private string DefaultNameFor(ApparatTyp typ)
    {
        var c = ApparatTypChoices.FirstOrDefault(x => x.Typ == typ);
        return c?.Label ?? typ.ToString();
    }


    private void SaveDraft(ApparatTyp typ)
    {
        if (!_draftByTyp.TryGetValue(typ, out var dict))
            dict = _draftByTyp[typ] = new Dictionary<string, string>();

        dict.Clear();

        foreach (var row in Fields)
            dict[row.Key] = row.Value?.Trim() ?? "";
        if (AllowManualDp(typ))
            dict["dp_Pa"] = DpPaText?.Trim() ?? "";
        else
            dict.Remove("dp_Pa");

    }

    private void LoadFields(ApparatTyp typ)
    {
        _suppressEditTracking = true;

        Fields.Clear();

        var defs = _feldProvider(typ);

        if (!_draftByTyp.TryGetValue(typ, out var dict))
            // Draft neu anlegen: Basis + aktive Saison-Overrides übernehmen
            dict = _draftByTyp[typ] = new Dictionary<string, string>(_device.Params);

        DpPaText = (AllowManualDp(typ) && dict.TryGetValue("dp_Pa", out var dp)) ? dp : "";


        // Die Jahreszeit, für die der Dialog geöffnet wurde – dieselbe, in die er beim
        // Übernehmen schreibt. Der Kontext des Apparats kann davon abweichen.
        var season = _useWinter ? _device.ParamsWinter : _device.ParamsSummer;

        if (season != null)
        {
            foreach (var kv in season)
                dict[kv.Key] = kv.Value;
        }

        foreach (var d in defs)
        {
            string v;
            if (dict.TryGetValue(d.Key, out var draftVal) && !string.IsNullOrWhiteSpace(draftVal))
                v = draftVal;
            else
                v = _device.GetParamActive(d.Key) ?? (d.DefaultValue ?? "");
            // Auswahlfelder: sicherstellen, dass Value niemals leer/nicht in Choices ist,
            // sonst wird SelectedItem im ComboBox-Template zu null.
            if (d.Art == FeldArt.Auswahl)
            {
                var choices = d.Choices ?? Array.Empty<string>();
                if (choices.Length > 0)
                {
                    if (string.IsNullOrWhiteSpace(v) || !choices.Contains(v))
                        v = d.DefaultValue ?? choices[0];
                }
                else
                {
                    v = v ?? "";
                }
            }
            // Δp wird separat (interaktiv) gerendert -> nicht doppelt in Fields anzeigen
            if (d.Key == "DeviceDpPa" || d.Key == "DpPa" || d.Key == "dp_Pa")
                continue;

            // oder falls du über Label gehst (nur als Fallback):
            if (d.Label != null && d.Label.Trim() == "Δp [Pa]")
                continue;
            var row = new FieldRowVM(d.Key, d.Label ?? d.Key, d.Art, v ?? "", d.Choices);

            // Änderungen am Feld => HasEdits = true
            row.PropertyChanged += (_, e) =>
            {
                if (_suppressEditTracking) return;
                if (e.PropertyName == nameof(FieldRowVM.Value))
                {
                    HasEdits = true;
                    OnPropertyChanged(nameof(WeatherHoodResultsText));
                }
            };

            Fields.Add(row);
        }

        _suppressEditTracking = false;
    }
    private static bool IsSeasonalParam(ApparatTyp typ, string key) =>
        ApparatUtilities.IsSeasonalParam(typ, key);


    public void ApplyToDevice()
    {
        // letzten Stand des aktuellen Typs sichern
        SaveDraft(SelectedTyp);

        _device.Name = Name;
        if (SelectedTyp == ApparatTyp.Mischbox && _device.Medium != Medium.Zuluft)
            SelectedTyp = ApparatTyp.Geraet; // oder Ventilator, oder return/throw

        var previousTyp = _device.Typ;
        _device.Typ = SelectedTyp;

        // Beim Typwechsel die Standard-Regelungsart nachziehen — aber nur, wenn
        // der Anwender keine bewusste Wahl getroffen hat (leer oder noch der
        // Standard des alten Typs).
        if (previousTyp != _device.Typ &&
            (string.IsNullOrWhiteSpace(_device.RegelTyp) ||
             _device.RegelTyp == RegelTypDefaults.For(previousTyp)))
        {
            _device.RegelTyp = RegelTypDefaults.For(_device.Typ) ?? "";
        }

        // Saison-Aktivierung übernehmen (Sommer/Winter)
        _device.ActiveSummer = ActiveSummer;
        _device.ActiveWinter = ActiveWinter;
        // Zusatzberechnungen
        _device.IncludePressure = IncludePressure;
        _device.IncludeSound = IncludeSound;
        _device.SoundIsSource = SoundIsSource;
        _device.SoundIsDamper = SoundIsDamper;
        _device.SoundCount = SoundCount;

        var keepSound = _device.Params
            .Where(kv => kv.Key.StartsWith("lw_") || kv.Key.StartsWith("il_")
                      || kv.Key.StartsWith("lwe_") || kv.Key == "sound_eigen" || kv.Key == "sound_auslass")
            .ToDictionary(kv => kv.Key, kv => kv.Value);

        var dpKeep = DpPaText?.Trim() ?? "";

        // Saison-Dict je nach Kontext (Sommer/Winter im Dialog)
        var seasonDict = _useWinter ? _device.ParamsWinter : _device.ParamsSummer;

        // Defs des Typs (für Defaults + „gültige Keys“)
        var defs = _feldProvider(_device.Typ);

        // Feldwerte aus UI
        var fieldByKey = Fields.ToDictionary(f => f.Key, f => (f.Value ?? "").Trim());

        // 1) Saisonale Werte gehören in die Werte der Jahreszeit, für die der Dialog geöffnet
        //    wurde – nicht in die Basis. Ein leeres Feld heisst: kein eigener Wert für diese
        //    Jahreszeit, es gilt die Basis.
        foreach (var row in Fields)
        {
            if (!IsSeasonalParam(_device.Typ, row.Key))
                continue;

            var v = (row.Value ?? "").Trim();

            if (string.IsNullOrWhiteSpace(v))
                seasonDict.Remove(row.Key);
            else
                seasonDict[row.Key] = v;
        }

        // 2) Basis-Params sauber neu aufbauen: Defaults + nicht-saisonale Werte.
        //    Die Basis eines saisonalen Werts bleibt, wie sie war: Sie ist der Rückfall für die
        //    andere Jahreszeit und darf sich nicht ändern, nur weil der Dialog bestätigt wurde.
        var alteBasis = new Dictionary<string, string>(_device.Params);
        _device.Params.Clear();

        foreach (var def in defs)
        {
            if (def.Key == "dp_Pa") // Δp wird separat geführt
                continue;

            var defaultVal = def.DefaultValue ?? "";

            if (IsSeasonalParam(_device.Typ, def.Key))
            {
                if (alteBasis.TryGetValue(def.Key, out var bisher) && !string.IsNullOrWhiteSpace(bisher))
                    _device.Params[def.Key] = bisher;
                else if (!string.IsNullOrWhiteSpace(defaultVal))
                    _device.Params[def.Key] = defaultVal;

                continue;
            }

            if (fieldByKey.TryGetValue(def.Key, out var v) && !string.IsNullOrWhiteSpace(v))
                _device.Params[def.Key] = v;
            else if (!string.IsNullOrWhiteSpace(defaultVal))
                _device.Params[def.Key] = defaultVal;
        }

        // Δp
        if (!string.IsNullOrWhiteSpace(dpKeep))
            _device.Params["dp_Pa"] = dpKeep;
        else
            _device.Params.Remove("dp_Pa");

        // Schall-Keys erhalten
        foreach (var kv in keepSound)
            _device.Params[kv.Key] = kv.Value;

        // Summary/Bindings aktualisieren
        _device.NotifyParamsChanged();

    }

}

public partial class FieldRowVM : ObservableObject
{
    public string Key { get; }
    public string Label { get; }
    public FeldArt Art { get; }
    public string[]? Choices { get; }   // NEU

    [ObservableProperty]
    private string? value;

    // WICHTIG: Das ist ein Constructor -> KEIN Rückgabetyp davor!
    public FieldRowVM(string key, string label, FeldArt art, string? value, string[]? choices = null)
    {
        Key = key;
        Label = label;
        Art = art;
        Choices = choices;
        this.value = value;
    }

}

