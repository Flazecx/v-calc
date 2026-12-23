using CommunityToolkit.Mvvm.ComponentModel;
using Lueftungstool.Wpf.ViewModels.Pruefung;
using System.Collections.Generic;
using System.Linq;

namespace Lueftungstool.Wpf.ViewModels;

/// <summary>
/// Zeigt eine kompakte Übersicht des aktuellen Projekts.
/// </summary>
public partial class DashboardViewModel : ObservableObject
{
    /// <summary>
    /// Zentrale Projektprüfung — liefert dem Cockpit die klickbaren Befunde (Sprung zur Quelle)
    /// und die Vollständigkeits-Checkliste. Wird vom MainViewModel nach Konstruktion gesetzt.
    /// </summary>
    public ProjektPruefungViewModel? Pruefung { get; set; }

    // ── Projekt-Kurzstatus ──
    [ObservableProperty] private int totalRooms;
    [ObservableProperty] private double totalArea_m2;
    [ObservableProperty] private int totalPersons;
    [ObservableProperty] private double totalVdot_m3h;
    [ObservableProperty] private double totalSupplyAirflow_m3h;
    [ObservableProperty] private double totalExtractAirflow_m3h;
    [ObservableProperty] private double airflowBalanceDelta_m3h;
    [ObservableProperty] private bool hasAirflowBalanceWarning;
    [ObservableProperty] private string pressureTendencyLabel = "Neutral";
    [ObservableProperty] private double transferChainImbalance_m3h;
    [ObservableProperty] private bool hasTransferChainImbalance;
    [ObservableProperty] private int totalAnlagen;
    [ObservableProperty] private string? projectPath;
    [ObservableProperty] private string? sachbearbeiter;
    [ObservableProperty] private string? anlagenStandort;
    [ObservableProperty] private string? klimaStation;

    // ── Technische KPIs über alle Anlagen ──
    // Druckverluste verschiedener Anlagen lassen sich nicht addieren (jede hat ihre eigenen
    // Ventilatoren): gezeigt wird der höchste Wert und zu welcher Anlage er gehört.
    [ObservableProperty] private double maxSupplyPressureLoss_Pa;
    [ObservableProperty] private double maxExhaustPressureLoss_Pa;
    [ObservableProperty] private string supplyPressureLabel = "Δp Zuluft";
    [ObservableProperty] private string exhaustPressureLabel = "Δp Abluft";
    [ObservableProperty] private double totalHeatingEnergySaved_kWh;
    [ObservableProperty] private double totalFanEnergy_kWh;
    /// <summary>
    /// Mittlere Rückwärmzahl der Anlagen mit WRG, gewichtet mit dem Zuluft-Volumenstrom – die
    /// grosse Anlage zählt mehr als die kleine.
    /// </summary>
    [ObservableProperty] private double avgWrgEfficiency_Pct;
    [ObservableProperty] private string wrgLabel = "Rückwärmzahl";
    [ObservableProperty] private bool hasWrg;

    /// <summary>
    /// Aktualisiert das Dashboard aus dem aktuellen Projektzustand.
    /// </summary>
    public void Update(
        IReadOnlyList<RoomRowViewModel> rooms,
        string? projectPath,
        string? sachbearbeiter,
        string? standort,
        string? klimaStation,
        IReadOnlyList<AnlageContentVm> anlagen)
    {
        ProjectPath = projectPath;
        Sachbearbeiter = sachbearbeiter;
        AnlagenStandort = standort;
        KlimaStation = klimaStation;
        TotalAnlagen = anlagen.Count;

        TotalRooms = rooms.Count;
        TotalArea_m2 = rooms.Sum(r => r.Area_m2);
        TotalPersons = rooms.Sum(r => r.Persons);
        // Use the authoritative aggregate value (VdotRequired_m3h = Qv_m3h) so this total
        // matches AnlageViewModel.TotalVdot_m3h and RoomsViewModel.TotalVdot_m3h exactly.
        TotalVdot_m3h = rooms.Sum(r => r.VdotRequired_m3h);
        TotalSupplyAirflow_m3h = rooms.Sum(r => r.SupplyAirflow_m3h);
        TotalExtractAirflow_m3h = rooms.Sum(r => r.ExtractAirflowToSystem_m3h);
        AirflowBalanceDelta_m3h = TotalSupplyAirflow_m3h - TotalExtractAirflow_m3h;
        HasAirflowBalanceWarning = System.Math.Abs(AirflowBalanceDelta_m3h) > 1.0;
        PressureTendencyLabel = AirflowBalanceDelta_m3h switch
        {
            > 1.0  => $"Überdruck (ΔV̇ = +{AirflowBalanceDelta_m3h:0} m³/h)",
            < -1.0 => $"Unterdruck (ΔV̇ = {AirflowBalanceDelta_m3h:0} m³/h)",
            _      => "Neutral"
        };
        var totalOut = rooms.Sum(r => r.TransferOutAirflow_m3h);
        var totalIn  = rooms.Sum(r => r.TransferInAirflow_m3h);
        TransferChainImbalance_m3h = totalOut - totalIn;
        HasTransferChainImbalance = System.Math.Abs(TransferChainImbalance_m3h) > 1.0;

        // ── Technische KPIs aus den Anlagen aggregieren ──
        UpdateTechnicalKpis(anlagen);

        // Hinweis: Befunde + Checkliste kommen jetzt aus der zentralen Prüf-Engine
        // (Pruefung), nicht mehr aus einer eigenen Warnungsliste. Das Cockpit wird beim
        // Aktivieren des Dashboard-Tabs via ProjektContentVm.Pruefung.Refresh() aktualisiert.
    }

    private void UpdateTechnicalKpis(IReadOnlyList<AnlageContentVm> anlagen)
    {
        double supplyPa = 0, exhaustPa = 0, heatSaved = 0, fanE = 0;
        string supplyName = "", exhaustName = "";
        double wrgSum = 0, wrgGewichtet = 0, wrgVdot = 0;
        int wrgCount = 0;

        foreach (var a in anlagen)
        {
            var ductLoss = a.Schema.DuctLoss;
            if (ductLoss.TotalSupplyPa > supplyPa) { supplyPa = ductLoss.TotalSupplyPa; supplyName = a.Anlage.Name; }
            if (ductLoss.TotalExhaustPa > exhaustPa) { exhaustPa = ductLoss.TotalExhaustPa; exhaustName = a.Anlage.Name; }

            var energy = a.Schema.EnergyReport;
            heatSaved += energy.HeatingEnergySaved;
            fanE += energy.FanEnergy;

            if (a.Schema.WrgEnabled)
            {
                var eps = energy.WrgEfficiencyUsed;
                var vdot = System.Math.Max(0.0, energy.VdotZuluft.Wert);
                wrgSum += eps;
                wrgGewichtet += eps * vdot;
                wrgVdot += vdot;
                wrgCount++;
            }
        }

        var mehrere = anlagen.Count > 1;
        MaxSupplyPressureLoss_Pa = supplyPa;
        MaxExhaustPressureLoss_Pa = exhaustPa;
        SupplyPressureLabel = HoechsterWertLabel("Δp Zuluft", mehrere, supplyPa, supplyName);
        ExhaustPressureLabel = HoechsterWertLabel("Δp Abluft", mehrere, exhaustPa, exhaustName);
        TotalHeatingEnergySaved_kWh = heatSaved;
        TotalFanEnergy_kWh = fanE;
        HasWrg = wrgCount > 0;
        // Ohne bekannte Luftmengen bleibt das einfache Mittel
        AvgWrgEfficiency_Pct = wrgVdot > 0 ? wrgGewichtet / wrgVdot : (wrgCount > 0 ? wrgSum / wrgCount : 0);
        WrgLabel = wrgCount > 1 ? "Ø Rückwärmzahl (nach Luftmenge)" : "Rückwärmzahl";
    }

    private static string HoechsterWertLabel(string name, bool mehrereAnlagen, double wert, string anlage)
        => mehrereAnlagen && wert > 0 && !string.IsNullOrWhiteSpace(anlage)
            ? $"{name} · höchster Wert ({anlage})"
            : name;
}
