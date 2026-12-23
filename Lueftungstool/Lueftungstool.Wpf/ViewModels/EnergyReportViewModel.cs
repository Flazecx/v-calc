using CommunityToolkit.Mvvm.ComponentModel;
using Lueftungstool.Core.Energy;
using Lueftungstool.Core.Parsing;
using Lueftungstool.Core.Psychrometrics;
using System;

namespace Lueftungstool.Wpf.ViewModels;

/// <summary>
/// ViewModel for the Energy Performance Report (Energetische Bewertung) tab.
/// Calculates annual energy savings from WRG, fan energy consumption,
/// the SFP value per fan, and the comparison of the WRG efficiency with a guide value.
/// Rechnet bei jeder Neuberechnung der Anlage und bei jeder Änderung im Druckverlust-Tab mit;
/// Dashboard, Wirtschaftlichkeit und Bericht lesen damit immer den aktuellen Stand.
/// </summary>
public partial class EnergyReportViewModel : ObservableObject
{
    private readonly Func<double> _getTotalSupplyPa;
    private readonly Func<double> _getTotalExhaustPa;
    /// <summary>Volumenstrom der Zuluftseite (0 = keine Zuluftseite).</summary>
    private readonly Func<double> _getVdotM3h;
    /// <summary>Volumenstrom der Abluftseite (0 = keine Abluftseite).</summary>
    private readonly Func<double> _getExhaustVdotM3h;
    private readonly Func<double> _getWrgEpsT;
    private readonly Func<string?> _getWrgType;
    /// <summary>Eigener Richtwert der Rückwärmzahl für eine WRG-Bauart in %; null = keiner hinterlegt.</summary>
    private readonly Func<string?, double?> _getWrgTarget;

    /// <summary>Luftdichte im Bezugszustand der Anlage (Anlagenhöhe, 20 °C).</summary>
    private readonly Func<double> _getAirDensityKgM3;
    private readonly Func<double> _getUmluftAnteil;
    /// <summary>Druckverlust der WRG je Luftseite in Pa (0 ohne WRG).</summary>
    private readonly Func<double> _getWrgDpPa;

    /// <summary>
    /// Startwert der Heizgradtage, solange kein eigener Wert des Standorts eingetragen ist.
    /// Ein runder Anhaltswert, keine Angabe für einen bestimmten Ort.
    /// </summary>
    public const double DefaultHeizgradtage = 3400;

    // Inputs
    [ObservableProperty] private double operatingHoursPerA = 6000;
    /// <summary>
    /// Heizgradtage des Standorts in Kd/a. Eingabe des Anwenders (aus den eigenen Klimadaten
    /// oder von Hand), wird mit dem Projekt gespeichert.
    /// </summary>
    [ObservableProperty] private double heizgradtage = DefaultHeizgradtage;

    // Results
    [ObservableProperty] private double heatingEnergySaved;
    [ObservableProperty] private double fanEnergy;
    /// <summary>Anlagenkennwert: Leistung beider Ventilatoren je grösserem Volumenstrom.</summary>
    [ObservableProperty] private double sfpValue;
    /// <summary>SFP-Wert des Zuluftventilators, z. B. "1'026 W/(m³/s)"; "–" ohne Ventilator.</summary>
    [ObservableProperty] private string sfpSupplyText = "–";
    /// <summary>SFP-Wert des Abluftventilators; "–" ohne Ventilator.</summary>
    [ObservableProperty] private string sfpExhaustText = "–";
    /// <summary>Anlage hat eine WRG mit Rückwärmzahl &gt; 0.</summary>
    [ObservableProperty] private bool wrgPresent;
    /// <summary>Rückwärmzahl erreicht den eigenen Richtwert für den WRG-Typ; ohne Richtwert false.</summary>
    [ObservableProperty] private bool wrgTargetMet;
    /// <summary>Für den WRG-Typ ist ein eigener Richtwert hinterlegt.</summary>
    [ObservableProperty] private bool wrgTargetDefined;
    [ObservableProperty] private string wrgTargetRemarkText = "";
    [ObservableProperty] private double wrgEfficiency;
    /// <summary>
    /// Rückwärmzahl, mit der die Einsparung gerechnet und der Richtwert verglichen wird: die
    /// eingegebene, begrenzt auf das, was die Luftmengen durch den Übertrager hergeben.
    /// </summary>
    [ObservableProperty] private double wrgEfficiencyUsed;
    /// <summary>
    /// Anteil des Ventilatorstroms in kWh/a, den der Druckverlust der WRG verursacht (beide
    /// Luftseiten). In <see cref="FanEnergy"/> enthalten; die Wirtschaftlichkeit zieht ihn von
    /// der Einsparung der WRG ab.
    /// </summary>
    [ObservableProperty] private double wrgFanEnergy;

    /// <summary>
    /// Womit gerechnet wurde: Volumenstrom und Gesamtdruck je Luftseite, z. B.
    /// «Zuluft 2000 m³/h bei 480 Pa · Abluft 1800 m³/h bei 350 Pa».
    /// </summary>
    [ObservableProperty] private string basisText = "";

    /// <summary>Erläuterung zum Richtwert der Rückwärmzahl.</summary>
    public string WrgTargetNote => EnergyCalc.WrgTargetNote;

    // ── Übernommene Werte ────────────────────────────────────────────────
    // Die Bewertung rechnet mit Werten aus anderen Programmteilen. Jeder zeigt seine Herkunft
    // und lässt sich durch einen eigenen Wert ersetzen (z. B. der Gesamtdruck aus dem
    // Datenblatt des Geräts, solange der Druckverlust-Tab noch leer ist). Ein eigener Wert
    // gilt nur für diese Bewertung; die anderen Programmteile rechnen unverändert weiter.

    /// <summary>Volumenstrom der Zuluftseite, übernommen aus der Anlage.</summary>
    public UebergabewertViewModel VdotZuluft { get; }

    /// <summary>Volumenstrom der Abluftseite, übernommen aus der Anlage.</summary>
    public UebergabewertViewModel VdotAbluft { get; }

    /// <summary>Gesamtdruck des Zuluftventilators, übernommen aus dem Druckverlust-Tab.</summary>
    public UebergabewertViewModel DruckZuluft { get; }

    /// <summary>Gesamtdruck des Abluftventilators, übernommen aus dem Druckverlust-Tab.</summary>
    public UebergabewertViewModel DruckAbluft { get; }

    /// <summary>
    /// Gesamtwirkungsgrad des Zuluftventilators (Ventilator × Motor × Antrieb), übernommen
    /// vom Ventilator im Schema – derselbe Wert, mit dem dort die Erwärmung der Luft rechnet.
    /// </summary>
    public UebergabewertViewModel EtaZuluft { get; }

    /// <summary>Gesamtwirkungsgrad des Abluftventilators, übernommen vom Ventilator im Schema.</summary>
    public UebergabewertViewModel EtaAbluft { get; }

    /// <summary>Rückwärmzahl, übernommen von der WRG im Schema.</summary>
    public UebergabewertViewModel Rueckwaermzahl { get; }

    /// <summary>Alle übernommenen Werte in der Reihenfolge der Anzeige.</summary>
    public IReadOnlyList<UebergabewertViewModel> Uebergabewerte { get; }

    /// <summary>
    /// Eigene Werte, die eine Übernahme ersetzen, als Text für Bericht und Projektprüfung, z. B.
    /// «Gesamtdruck Zuluft 450 Pa (Druckverlust-Tab: 380 Pa)»; leer, wenn alles übernommen wird.
    /// </summary>
    [ObservableProperty] private string eigeneWerteText = "";

    public EnergyReportViewModel(
        Func<double> getTotalSupplyPa,
        Func<double> getTotalExhaustPa,
        Func<double> getVdotM3h,
        Func<double> getWrgEpsT,
        Func<string?> getWrgType,
        Func<double>? getAirDensityKgM3 = null,
        Func<double>? getExhaustVdotM3h = null,
        Func<string?, double?>? getWrgTarget = null,
        Func<bool>? hasSupplySide = null,
        Func<bool>? hasExhaustSide = null,
        Func<double>? getEtaSupply = null,
        Func<double>? getEtaExhaust = null,
        Func<string>? getEtaSupplyOrigin = null,
        Func<string>? getEtaExhaustOrigin = null,
        Func<double>? getUmluftAnteil = null,
        Func<double>? getWrgDpPa = null)
    {
        _getTotalSupplyPa = getTotalSupplyPa;
        _getTotalExhaustPa = getTotalExhaustPa;
        _getVdotM3h = getVdotM3h;
        _getExhaustVdotM3h = getExhaustVdotM3h ?? getVdotM3h;
        _getWrgEpsT = getWrgEpsT;
        _getWrgType = getWrgType;
        _getWrgTarget = getWrgTarget ?? Services.EigeneVorgaben.WrgRichtwert;
        _getAirDensityKgM3 = getAirDensityKgM3 ?? (() => PlantAir.StandardDensityKgM3);
        _getUmluftAnteil = getUmluftAnteil ?? (() => 0.0);
        _getWrgDpPa = getWrgDpPa ?? (() => 0.0);

        VdotZuluft = new UebergabewertViewModel("Volumenstrom Zuluft", "m³/h", "Anlage", _getVdotM3h, hasSupplySide);
        VdotAbluft = new UebergabewertViewModel("Volumenstrom Abluft", "m³/h", "Anlage", _getExhaustVdotM3h, hasExhaustSide);
        DruckZuluft = new UebergabewertViewModel("Gesamtdruck Zuluft", "Pa", "Druckverlust-Tab", _getTotalSupplyPa, hasSupplySide);
        DruckAbluft = new UebergabewertViewModel("Gesamtdruck Abluft", "Pa", "Druckverlust-Tab", _getTotalExhaustPa, hasExhaustSide);
        // Ohne WRG gibt es keine Rückwärmzahl – ein eigener Wert würde eine Einsparung ausweisen, die es nicht gibt.
        Rueckwaermzahl = new UebergabewertViewModel("Rückwärmzahl", "%", "WRG im Schema", _getWrgEpsT,
            verfuegbar: () => _getWrgEpsT() > 0, nachkommastellen: 1, maximum: 100);
        // Ein Gesamtwirkungsgrad je Ventilator, eingetragen am Ventilator im Schema. Ohne Angabe
        // der Anlage gilt der Startwert.
        Func<double> etaStartwert = () => Services.Schema.VentilatorWirkungsgrad.DefaultPercent;
        EtaZuluft = new UebergabewertViewModel("Wirkungsgrad Zuluftventilator", "%",
            Services.Schema.VentilatorWirkungsgrad.HerkunftSchema, getEtaSupply ?? etaStartwert,
            hasSupplySide, nachkommastellen: 1, maximum: 100, herkunftQuelle: getEtaSupplyOrigin,
            nullErlaubt: false);   // ein Ventilator ohne Wirkungsgrad hätte «0 kWh/a»
        EtaAbluft = new UebergabewertViewModel("Wirkungsgrad Abluftventilator", "%",
            Services.Schema.VentilatorWirkungsgrad.HerkunftSchema, getEtaExhaust ?? etaStartwert,
            hasExhaustSide, nachkommastellen: 1, maximum: 100, herkunftQuelle: getEtaExhaustOrigin,
            nullErlaubt: false);   // ein Ventilator ohne Wirkungsgrad hätte «0 kWh/a»
        Uebergabewerte = new[] { VdotZuluft, DruckZuluft, EtaZuluft, VdotAbluft, DruckAbluft, EtaAbluft, Rueckwaermzahl };
        foreach (var u in Uebergabewerte)
            u.Geaendert += Recalc;

        PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(OperatingHoursPerA) or nameof(Heizgradtage))
                Recalc();
        };
    }

    /// <summary>
    /// Rechnet die Bewertung mit den aktuellen Werten der Anlage neu. Wird von der Anlage
    /// selbst aufgerufen (Neuberechnung, Druckverlust-Tab) und bei jeder Eingabe hier.
    /// </summary>
    public void Recalc()
    {
        // Übernommene Werte – oder der eigene Wert des Anwenders, wo er einen eingetragen hat.
        var vdotSupply = VdotZuluft.Wert;
        var vdotExhaust = VdotAbluft.Wert;
        var dpSupply = DruckZuluft.Wert;
        var dpExhaust = DruckAbluft.Wert;
        var epsT = Rueckwaermzahl.Wert;
        var wrgType = _getWrgType();

        var hdd = Math.Max(0.0, Heizgradtage);

        var report = EnergyCalc.BuildReport(
            new FanSide(vdotSupply, dpSupply, EtaZuluft.Wert),
            new FanSide(vdotExhaust, dpExhaust, EtaAbluft.Wert),
            epsT, wrgType, hdd, OperatingHoursPerA,
            densityKgM3: _getAirDensityKgM3(),
            wrgTargetPercent: _getWrgTarget(wrgType),
            // Umluft im Heizbetrieb strömt am Übertrager vorbei
            recirculatedShare: _getUmluftAnteil(),
            wrgDpPa: _getWrgDpPa());

        HeatingEnergySaved = report.HeatingEnergySaved_kWhPerA;
        FanEnergy = report.FanEnergy_kWhPerA;
        SfpValue = report.SfpValue_WPerM3s;
        SfpSupplyText = FormatSfp(report.SfpSupply_WPerM3s);
        SfpExhaustText = FormatSfp(report.SfpExhaust_WPerM3s);
        WrgPresent = report.WrgEfficiencyPercent > 0;
        WrgTargetMet = report.WrgTargetMet;
        WrgTargetDefined = report.WrgTargetPercent is > 0;
        WrgTargetRemarkText = report.WrgTargetRemark;
        WrgEfficiency = report.WrgEfficiencyPercent;
        WrgEfficiencyUsed = report.WrgEfficiencyUsedPercent;
        WrgFanEnergy = report.WrgFanEnergy_kWhPerA;
        BasisText = $"{FormatSide("Zuluft", vdotSupply, dpSupply)} · {FormatSide("Abluft", vdotExhaust, dpExhaust)}";

        // Die Quellen können sich geändert haben: Anzeige der übernommenen Werte nachführen.
        foreach (var u in Uebergabewerte)
            u.Aktualisieren();
        EigeneWerteText = string.Join(" · ", Uebergabewerte.Select(u => u.EigenerWertText).Where(t => t.Length > 0));
    }

    private static string FormatSide(string name, double vdotM3h, double dpPa)
        => vdotM3h > 0 && dpPa > 0 ? $"{name} {vdotM3h:N0} m³/h bei {dpPa:N0} Pa" : $"{name} –";

    private static string FormatSfp(double sfp)
        => sfp > 0 ? $"{sfp:N0} W/(m³/s)" : "–";

    public void ResetToDefault()
    {
        OperatingHoursPerA = 6000;
        Heizgradtage = DefaultHeizgradtage;
        foreach (var u in Uebergabewerte)
            u.SetzeEigenenWert(null);
        Recalc();
    }
}
