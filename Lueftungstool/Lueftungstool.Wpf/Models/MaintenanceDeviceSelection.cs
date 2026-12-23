using CommunityToolkit.Mvvm.ComponentModel;

namespace Lueftungstool.Wpf.Models;

/// <summary>
/// Represents a single selectable device (Apparat) for inclusion in a maintenance document.
/// Type-specific additional fields are shown/hidden based on <see cref="Typ"/>.
/// </summary>
public partial class MaintenanceDeviceSelection : ObservableObject
{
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
        ApparatTyp.Geraet          => "Gerät",
        ApparatTyp.Mischbox        => "Regelklappe / Umluftklappe",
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
