using CommunityToolkit.Mvvm.ComponentModel;
using Lueftungstool.Wpf.Persistence;

namespace Lueftungstool.Wpf.Models;

/// <summary>
/// Represents a single selectable device (Apparat) for inclusion in a maintenance document.
/// Type-specific additional fields are shown/hidden based on <see cref="Typ"/>.
/// </summary>
public partial class MaintenanceDeviceSelection : ObservableObject
{
    // ── Herkunft und eigene Angaben ──

    /// <summary>
    /// Kennung des Apparats, unter der seine Angaben wiedergefunden werden, wenn die Liste neu
    /// aufgebaut wird. Leer bei einem von Hand angefügten.
    /// </summary>
    public string Schluessel { get; init; } = string.Empty;

    /// <summary>Hat ihn der Anwender mit «+ Apparat» angefügt?</summary>
    public bool VonHand => Schluessel.Length == 0;

    // Stand, mit dem der Apparat aus der Anlage kam
    private WartungsApparatDto _vorgabe = new();

    /// <summary>Hält den jetzigen Stand als Vorgabe fest; eigene Angaben sind, was davon abweicht.</summary>
    internal void MerkeVorgabe() => _vorgabe = Stand();

    private WartungsApparatDto Stand() => new()
    {
        Schluessel = VonHand ? null : Schluessel,
        Gewaehlt = IsSelected,
        Bezeichnung = Bezeichnung,
        Einbauort = Einbauort,
        Medium = Medium,
        Filterklasse = Filterklasse,
        VentilatorAntrieb = VentilatorAntrieb,
        WrgTypBezeichnung = WrgTypBezeichnung,
        HeizKuehlMedium = HeizKuehlMedium,
        BefeuchterTyp = BefeuchterTyp,
        BrandschutzRelevant = BrandschutzRelevant,
        HygieneRelevant = HygieneRelevant,
        Zugaenglichkeit = Zugaenglichkeit,
    };

    /// <summary>Die Angaben des Anwenders; <c>null</c>, wenn alles der Vorgabe entspricht.</summary>
    internal WartungsApparatDto? EigeneAngaben()
    {
        static T? Falls<T>(T? jetzt, T? vorgabe) => Equals(jetzt, vorgabe) ? default : jetzt;

        var s = Stand();
        var v = _vorgabe;
        var eigene = new WartungsApparatDto
        {
            Schluessel = s.Schluessel,
            Gewaehlt = Falls(s.Gewaehlt, v.Gewaehlt),
            Bezeichnung = Falls(s.Bezeichnung, v.Bezeichnung),
            Einbauort = Falls(s.Einbauort, v.Einbauort),
            Medium = Falls(s.Medium, v.Medium),
            Filterklasse = Falls(s.Filterklasse, v.Filterklasse),
            VentilatorAntrieb = Falls(s.VentilatorAntrieb, v.VentilatorAntrieb),
            WrgTypBezeichnung = Falls(s.WrgTypBezeichnung, v.WrgTypBezeichnung),
            HeizKuehlMedium = Falls(s.HeizKuehlMedium, v.HeizKuehlMedium),
            BefeuchterTyp = Falls(s.BefeuchterTyp, v.BefeuchterTyp),
            BrandschutzRelevant = Falls(s.BrandschutzRelevant, v.BrandschutzRelevant),
            HygieneRelevant = Falls(s.HygieneRelevant, v.HygieneRelevant),
            Zugaenglichkeit = Falls(s.Zugaenglichkeit, v.Zugaenglichkeit),
        };

        var ohneAngaben = eigene is
        {
            Gewaehlt: null, Bezeichnung: null, Einbauort: null, Medium: null, Filterklasse: null,
            VentilatorAntrieb: null, WrgTypBezeichnung: null, HeizKuehlMedium: null, BefeuchterTyp: null,
            BrandschutzRelevant: null, HygieneRelevant: null, Zugaenglichkeit: null,
        };
        return ohneAngaben && !VonHand ? null : eigene;
    }

    /// <summary>Trägt Angaben des Anwenders ein; was dort fehlt, bleibt.</summary>
    internal void Uebernehme(WartungsApparatDto a)
    {
        IsSelected = a.Gewaehlt ?? IsSelected;
        Bezeichnung = a.Bezeichnung ?? Bezeichnung;
        Einbauort = a.Einbauort ?? Einbauort;
        Medium = a.Medium ?? Medium;
        Filterklasse = a.Filterklasse ?? Filterklasse;
        VentilatorAntrieb = a.VentilatorAntrieb ?? VentilatorAntrieb;
        WrgTypBezeichnung = a.WrgTypBezeichnung ?? WrgTypBezeichnung;
        HeizKuehlMedium = a.HeizKuehlMedium ?? HeizKuehlMedium;
        BefeuchterTyp = a.BefeuchterTyp ?? BefeuchterTyp;
        BrandschutzRelevant = a.BrandschutzRelevant ?? BrandschutzRelevant;
        HygieneRelevant = a.HygieneRelevant ?? HygieneRelevant;
        Zugaenglichkeit = a.Zugaenglichkeit ?? Zugaenglichkeit;
    }

    // Ein von Hand angefügter Apparat heisst so, wie man ihn bezeichnet
    partial void OnBezeichnungChanged(string value)
    {
        if (VonHand && !string.IsNullOrWhiteSpace(value))
            Name = value;
    }

    partial void OnBrandschutzRelevantChanged(bool value) => OnPropertyChanged(nameof(TypLabel));
    partial void OnWrgTypBezeichnungChanged(string value) => OnPropertyChanged(nameof(TypLabel));

    // ── Core identification ──

    [ObservableProperty]
    private bool isSelected;

    [ObservableProperty]
    private ApparatTyp typ;

    [ObservableProperty]
    private string name = string.Empty;

    [ObservableProperty]
    private string bezeichnung = string.Empty;

    [ObservableProperty]
    private string einbauort = string.Empty;

    [ObservableProperty]
    private string medium = string.Empty;

    // ── Filter-specific ──

    [ObservableProperty]
    private string filterklasse = string.Empty;

    // ── Ventilator-specific ──

    [ObservableProperty]
    private string ventilatorAntrieb = string.Empty;

    // ── WRG-specific ──

    [ObservableProperty]
    private string wrgTypBezeichnung = string.Empty;

    // ── Heizung/Kühlung-specific ──

    [ObservableProperty]
    private string heizKuehlMedium = string.Empty;

    // ── Befeuchter-specific ──

    [ObservableProperty]
    private string befeuchterTyp = string.Empty;

    // ── Brandschutz / Hygiene ──

    [ObservableProperty]
    private bool brandschutzRelevant;

    [ObservableProperty]
    private bool hygieneRelevant;

    // ── Zugänglichkeit ──

    [ObservableProperty]
    private string zugaenglichkeit = string.Empty;

    // ── Derived UI helpers ──

    /// <summary>Human-readable label for the ApparatTyp.</summary>
    public string TypLabel => Typ switch
    {
        ApparatTyp.Ventilator      => "Ventilator",
        ApparatTyp.Lufterhitzer    => "Lufterhitzer",
        ApparatTyp.Luftkuehler     => "Luftkühler",
        ApparatTyp.Befeuchter      => "Befeuchter",
        ApparatTyp.Filter          => "Filter",
        ApparatTyp.Schalldaempfer  => "Schalldämpfer",
        ApparatTyp.Tropfenabscheider => "Tropfenabscheider",
        ApparatTyp.Leerteil        => "Leerteil",
        ApparatTyp.Geraet          => string.IsNullOrWhiteSpace(WrgTypBezeichnung) ? "Gerät" : WrgTypBezeichnung,
        ApparatTyp.Mischbox        => BrandschutzRelevant ? "Brandschutzklappe" : "Regelklappe / Umluftklappe",
        ApparatTyp.UmluftAbgriff   => "Umluftabgriff",
        _                          => Typ.ToString()
    };

    partial void OnTypChanged(ApparatTyp value)
    {
        OnPropertyChanged(nameof(TypLabel));
        OnPropertyChanged(nameof(ShowFilterFields));
        OnPropertyChanged(nameof(ShowVentilatorFields));
        OnPropertyChanged(nameof(ShowWrgFields));
        OnPropertyChanged(nameof(ShowHeizKuehlFields));
        OnPropertyChanged(nameof(ShowBefeuchterFields));
        OnPropertyChanged(nameof(ShowBrandschutzFields));
    }

    public bool ShowFilterFields      => Typ == ApparatTyp.Filter;
    public bool ShowVentilatorFields  => Typ == ApparatTyp.Ventilator;
    public bool ShowWrgFields         => Typ == ApparatTyp.Geraet; // WRG falls back to Geraet or is separate
    public bool ShowHeizKuehlFields   => Typ is ApparatTyp.Lufterhitzer or ApparatTyp.Luftkuehler;
    public bool ShowBefeuchterFields  => Typ == ApparatTyp.Befeuchter;
    public bool ShowBrandschutzFields => Typ == ApparatTyp.Mischbox;
}
