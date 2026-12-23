using CommunityToolkit.Mvvm.ComponentModel;
using Lueftungstool.Core.Parsing;
using Lueftungstool.Wpf.Models;
using System;

namespace Lueftungstool.Wpf.ViewModels;

public partial class SchemaViewModel
{
    [ObservableProperty] private bool wrgEnabled = true;
    [ObservableProperty] private WrgTyp selectedWrgTyp = WrgTyp.Plattentauscher;

    [ObservableProperty] private string wrgEpsT_text = "75";
    [ObservableProperty] private string wrgEpsX_text = "0";
    [ObservableProperty] private bool frostschutzEnabled = true;
    [ObservableProperty] private string frostLimit_C_text = "3.0";

    partial void OnFrostLimit_C_textChanged(string value)
    {
        OnPropertyChanged(nameof(FrostLimit_C));
        OnPropertyChanged(nameof(WrgFrostgrenzeText));
        RequestRecalc(); // vorerst direkt; später debouncen
    }
    partial void OnFrostschutzEnabledChanged(bool value)
    {
        OnPropertyChanged(nameof(FrostLimitUiEnabled));
        OnPropertyChanged(nameof(WrgFolMinWirksam));
        OnPropertyChanged(nameof(WrgFrostgrenzeText));
        OnPropertyChanged(nameof(WrgFrostActive));
        RequestRecalc();
    }


    partial void OnWrgEnabledChanged(bool value)
    {
        OnPropertyChanged(nameof(WrgXEnabled));
        OnPropertyChanged(nameof(FrostUiVisible));
        OnPropertyChanged(nameof(FrostLimitUiEnabled));
        OnPropertyChanged(nameof(WrgFolMinWirksam));
        OnPropertyChanged(nameof(WrgFrostActive));
        OnPropertyChanged(nameof(ShowBalancedTracksNoWrg));
        OnPropertyChanged(nameof(ShowBalancedTracksWrg));

        RequestSnap();
        RequestRecalc();
    }

    public bool WrgFrostActive =>
    WrgEnabled
    && UseWinter
    && FrostschutzEnabled
    && _wrgFrostRisk
    && SelectedWrgTyp == WrgTyp.Plattentauscher;

    public double FrostLimit_C =>
        Math.Clamp(Parse.DoubleOrDefault(FrostLimit_C_text, DEFAULT_FROSTLIMIT_C), -20.0, 10.0);
    public bool FrostLimitUiEnabled => FrostUiVisible && FrostschutzEnabled;

    /// <summary>
    /// Die Auslegung begrenzt die Fortlufttemperatur nach der Wärmerückgewinnung auf «FOL min»:
    /// beim Plattentauscher mit eingeschaltetem Frostschutz. Derselbe Wert steht dann als
    /// Frostgrenze der Wärmerückgewinnung im Funktionsbeschrieb und im Regelkreis – unabhängig
    /// davon, ob gerade der Winter- oder der Sommerfall gerechnet wird.
    /// </summary>
    public bool WrgFolMinWirksam =>
        WrgEnabled && FrostschutzEnabled && SelectedWrgTyp == WrgTyp.Plattentauscher;

    /// <summary>Was im Editor der Wärmerückgewinnung zur Frostgrenze steht (nur Anzeige).</summary>
    public string WrgFrostgrenzeText
    {
        get
        {
            if (!FrostschutzEnabled)
                return "aus – Schalter «Frostschutz» im Schema";
            if (SelectedWrgTyp != WrgTyp.Plattentauscher)
                return "ohne Grenzwert – «FOL min» wirkt beim Plattenwärmetauscher";
            return FrostLimit_C.ToString("0.0", System.Globalization.CultureInfo.CurrentCulture)
                   + " °C – «FOL min» im Schema";
        }
    }
    partial void OnSelectedWrgTypChanged(WrgTyp value)
    {
        OnPropertyChanged(nameof(WrgTitle));
        OnPropertyChanged(nameof(WrgTypBezeichnung));
        OnPropertyChanged(nameof(WrgHatBypassklappe));
        OnPropertyChanged(nameof(WrgHatSpuelzone));
        OnPropertyChanged(nameof(WrgKannFeuchteZurueckgewinnen));
        OnPropertyChanged(nameof(WrgXEnabled));
        OnPropertyChanged(nameof(FrostUiVisible));
        OnPropertyChanged(nameof(FrostLimitUiEnabled));
        OnPropertyChanged(nameof(WrgFolMinWirksam));
        OnPropertyChanged(nameof(WrgFrostgrenzeText));
        OnPropertyChanged(nameof(WrgFrostActive));
        OnPropertyChanged(nameof(WrgIsCrossed));

        RequestSnap();    // statt SnapAllDevicesToTracks();
        RequestRecalc();  // falls du hier rechnen willst (oder MainVM debounced)
    }
    partial void OnUseWinterChanged(bool value)
    {
        OnPropertyChanged(nameof(FrostUiVisible));
        OnPropertyChanged(nameof(FrostLimitUiEnabled));
        OnPropertyChanged(nameof(WrgFrostActive));

        foreach (var d in Devices)
            d.UseWinterContext = UseWinter;

        // Canvas-Filter (Saison) + UML-Connector-Linien aktualisieren
        DevicesCanvasView.Refresh();
        RebuildUmluftLinks();

        // Saisonwechsel braucht zuerst neue Startzustände aus Temperaturen (macht MainViewModel.RunRecalc).
    }
    /// <summary>
    /// Die eingetragene Rückwärmzahl [%], auf 0…100 begrenzt. Keine Eingabe = 0: Ein leeres Feld
    /// rechnet ohne Wärmerückgewinnung, im Schema wie in der energetischen Bewertung.
    /// </summary>
    internal double WrgEpsT_Eingabe_Percent => Lueftungstool.Core.Parsing.Parse.PercentOrDefault(WrgEpsT_text, 0.0);

    /// <summary>Im Feld steht keine Zahl.</summary>
    internal bool WrgEpsT_Fehlt => Lueftungstool.Core.Parsing.Parse.DoubleOrNull(WrgEpsT_text) is null;

    partial void OnWrgEpsT_textChanged(string value) => RequestRecalc();
    partial void OnWrgEpsX_textChanged(string value) => RequestRecalc();


}
