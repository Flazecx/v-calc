using CommunityToolkit.Mvvm.ComponentModel;
using Lueftungstool.Core.Energy;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Lueftungstool.Wpf.ViewModels;

/// <summary>Eine Ergebniszeile der Wirtschaftlichkeit (eine Anlage).</summary>
public sealed class WirtschaftlichkeitRowVm
{
    public string AnlageName { get; init; } = "";
    public double StromkostenChfPerA { get; init; }
    public double EinsparungChfPerA { get; init; }
    /// <summary>Stromkosten für den Druckverlust der WRG (in den Stromkosten enthalten).</summary>
    public double WrgStromkostenChfPerA { get; init; }
    public double LccChf { get; init; }
}

/// <summary>
/// ViewModel des Tabs „Wirtschaftlichkeit" (projektweit). Aggregiert die Energiekennzahlen aller
/// Anlagen (<see cref="EnergyReportViewModel"/>) und rechnet mit nutzerseitigen Preisen über
/// <see cref="LccCalc"/> die Kosten/Einsparung/Amortisation/LCC.
/// </summary>
public partial class WirtschaftlichkeitViewModel : ObservableObject
{
    private readonly Func<IReadOnlyList<AnlageContentVm>> _anlagenProvider;

    public WirtschaftlichkeitViewModel(Func<IReadOnlyList<AnlageContentVm>> anlagenProvider)
    {
        _anlagenProvider = anlagenProvider;
        Recalculate();
    }

    // ── Eingaben (editierbar, Defaults bewusst konservativ; keine Normdaten) ──
    // Startwerte eines neuen Projekts – frei gewählte Annahmen, die der Anwender durch seine ersetzt
    public const double StartStrompreisChfPerKwh = 0.25;
    public const double StartWaermepreisChfPerKwh = 0.12;
    public const int StartBetrachtungszeitraumJahre = 15;

    /// <summary>Setzt die Eingaben auf die Startwerte eines neuen Projekts (keine Mehrinvestition).</summary>
    public void SetzeStartwerte()
    {
        StrompreisChfPerKwh = StartStrompreisChfPerKwh;
        WaermepreisChfPerKwh = StartWaermepreisChfPerKwh;
        BetrachtungszeitraumJahre = StartBetrachtungszeitraumJahre;
        WrgMehrinvestitionChf = 0;
    }

    [ObservableProperty] private double strompreisChfPerKwh = StartStrompreisChfPerKwh;
    [ObservableProperty] private double waermepreisChfPerKwh = StartWaermepreisChfPerKwh;
    [ObservableProperty] private int betrachtungszeitraumJahre = StartBetrachtungszeitraumJahre;
    [ObservableProperty] private double wrgMehrinvestitionChf;

    partial void OnStrompreisChfPerKwhChanged(double value) => Recalculate();
    partial void OnWaermepreisChfPerKwhChanged(double value) => Recalculate();
    partial void OnBetrachtungszeitraumJahreChanged(int value) => Recalculate();
    partial void OnWrgMehrinvestitionChfChanged(double value) => Recalculate();

    // ── Ergebnisse ──
    public ObservableCollection<WirtschaftlichkeitRowVm> Rows { get; } = new();

    [ObservableProperty] private double totalStromkostenChfPerA;
    [ObservableProperty] private double totalEinsparungChfPerA;
    /// <summary>Stromkosten, die der Druckverlust der WRG an den Ventilatoren verursacht.</summary>
    [ObservableProperty] private double totalWrgStromkostenChfPerA;
    /// <summary>WRG-Einsparung abzüglich ihrer Stromkosten; daraus rechnet die Amortisation.</summary>
    [ObservableProperty] private double totalNettonutzenChfPerA;
    [ObservableProperty] private double totalLccChf;
    [ObservableProperty] private double? amortisationJahre;

    public bool HatKeineAnlagen => Rows.Count == 0;

    public void Recalculate()
    {
        Rows.Clear();

        double totalFan = 0, totalSaved = 0, totalWrgFan = 0;

        foreach (var tab in _anlagenProvider())
        {
            var er = tab.Anlage.Schema.EnergyReport;
            double fan = er.FanEnergy;
            double saved = er.HeatingEnergySaved;
            totalFan += fan;
            totalSaved += saved;
            // Ventilatorstrom für den Druckverlust der WRG (Teil von fan)
            double wrgFan = er.WrgFanEnergy;
            totalWrgFan += wrgFan;

            var r = LccCalc.Compute(fan, saved, StrompreisChfPerKwh, WaermepreisChfPerKwh,
                wrgMehrinvestitionChf: 0, betrachtungszeitraumJahre: BetrachtungszeitraumJahre,
                wrgFanEnergyKWhPerA: wrgFan);

            Rows.Add(new WirtschaftlichkeitRowVm
            {
                AnlageName = tab.Anlage.Name,
                StromkostenChfPerA = r.VentilatorStromkostenChfPerA,
                EinsparungChfPerA = r.WrgEinsparungChfPerA,
                WrgStromkostenChfPerA = r.WrgStromkostenChfPerA,
                LccChf = r.LccSummeChf,
            });
        }

        // Projekt-Gesamtwerte inkl. WRG-Mehrinvestition + projektweiter Amortisation.
        var total = LccCalc.Compute(totalFan, totalSaved, StrompreisChfPerKwh, WaermepreisChfPerKwh,
            WrgMehrinvestitionChf, BetrachtungszeitraumJahre, totalWrgFan);

        TotalStromkostenChfPerA = total.VentilatorStromkostenChfPerA;
        TotalEinsparungChfPerA = total.WrgEinsparungChfPerA;
        TotalWrgStromkostenChfPerA = total.WrgStromkostenChfPerA;
        TotalNettonutzenChfPerA = total.NettonutzenChfPerA;
        TotalLccChf = total.LccSummeChf;
        AmortisationJahre = total.AmortisationJahre;

        OnPropertyChanged(nameof(HatKeineAnlagen));
    }
}
