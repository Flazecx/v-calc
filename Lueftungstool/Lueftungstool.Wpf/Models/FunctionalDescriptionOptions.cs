using CommunityToolkit.Mvvm.ComponentModel;

namespace Lueftungstool.Wpf.Models;

public partial class FunctionalDescriptionOptions : ObservableObject
{
    // ── Allgemeine Anlagedaten ──

    [ObservableProperty]
    private string objekt = string.Empty;

    [ObservableProperty]
    private string anlagennummer = string.Empty;

    [ObservableProperty]
    private string anlagenbezeichnung = string.Empty;

    [ObservableProperty]
    private string standort = string.Empty;

    [ObservableProperty]
    private string anlagenzweck = string.Empty;

    // ── Apparate / Funktionen ──

    [ObservableProperty]
    private bool aussenluftklappeEnabled;

    [ObservableProperty]
    private bool fortluftklappeEnabled;

    [ObservableProperty]
    private bool filterZuluftEnabled;

    [ObservableProperty]
    private bool filterAbluftEnabled;

    [ObservableProperty]
    private bool zuluftventilatorEnabled;

    [ObservableProperty]
    private bool abluftventilatorEnabled;

    [ObservableProperty]
    private bool waermerueckgewinnungEnabled;

    [ObservableProperty]
    private bool lufterhitzerEnabled;

    [ObservableProperty]
    private bool luftkuehlerEnabled;

    [ObservableProperty]
    private bool befeuchterEnabled;

    [ObservableProperty]
    private bool entfeuchtungEnabled;

    [ObservableProperty]
    private bool vavRegelungEnabled;

    [ObservableProperty]
    private bool kvrEnabled;

    [ObservableProperty]
    private bool co2RegelungEnabled;

    [ObservableProperty]
    private bool temperaturKaskadenregelungEnabled;

    [ObservableProperty]
    private bool feuchteregelungEnabled;

    [ObservableProperty]
    private bool freeCoolingEnabled;

    [ObservableProperty]
    private bool frostschutzEnabled;

    [ObservableProperty]
    private bool brandfallfunktionEnabled;

    [ObservableProperty]
    private bool filterueberwachungEnabled;

    [ObservableProperty]
    private bool ventilatorStoerungEnabled;

    [ObservableProperty]
    private bool klappenstoerungEnabled;

    [ObservableProperty]
    private bool zeitprogrammEnabled;

    [ObservableProperty]
    private bool tasterbetriebEnabled;

    // ── WRG Details ──

    [ObservableProperty]
    private string wrgTyp = string.Empty;

    [ObservableProperty]
    private bool wrgFeuchterueckgewinnung;

    [ObservableProperty]
    private bool wrgSpuelzone;

    [ObservableProperty]
    private bool wrgDrehzahlregelung;

    // ── Luftkühler Details ──

    [ObservableProperty]
    private string kuehlartTyp = string.Empty;

    [ObservableProperty]
    private string kuehlmedium = string.Empty;

    [ObservableProperty]
    private string sollZulufttemperaturKuehlung = string.Empty;

    // ── Lufterhitzer Details ──

    [ObservableProperty]
    private string heizmedium = string.Empty;

    [ObservableProperty]
    private string sollZulufttemperaturHeizfall = string.Empty;

    // ── VAV Details ──

    [ObservableProperty]
    private bool vavReferenzraum;

    [ObservableProperty]
    private string vavCo2Grenzwert = string.Empty;

    [ObservableProperty]
    private string vavBetriebsstufen = string.Empty;

    // ── Frostschutz Details ──

    [ObservableProperty]
    private string frostschutzAusloesetemperatur = string.Empty;

    [ObservableProperty]
    private bool frostschutzVerriegelung;

    [ObservableProperty]
    private string frostschutzWiederanlaufbedingung = string.Empty;

    // ── Brandfall Details ──

    [ObservableProperty]
    private bool brandfallKlappenSchliessen;

    [ObservableProperty]
    private bool brandfallVentilatorenStoppen;

    [ObservableProperty]
    private bool brandfallRueckmeldungUeberwachen;
}
