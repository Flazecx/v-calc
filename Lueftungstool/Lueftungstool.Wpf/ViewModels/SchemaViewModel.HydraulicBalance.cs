using CommunityToolkit.Mvvm.ComponentModel;
using System.Collections.ObjectModel;
using System.Linq;

namespace Lueftungstool.Wpf.ViewModels;

public partial class SchemaViewModel
{
    // ── Hydraulischer Abgleich (luftseitig, "light") ──────────────────────

    /// <summary>Breite der Marke eines Raumanschlusses im Schema.</summary>
    internal const double RoomLinkWidth = 46.0;
    private const double PressureTolerancePa = 0.01;

    /// <summary>
    /// Results per room outlet (ZUL + ABL), recalculated after layout or recalc changes.
    /// </summary>
    public ObservableCollection<HydraulicBranchResult> HydraulicBranches { get; } = new();

    /// <summary>
    /// Recalculate hydraulic balancing for all RoomLinks.
    /// Called after Recalculate() and after RoomLink drag completed.
    /// Reads only from existing Devices and RoomLinks – no side effects on schema state.
    /// </summary>
    public void RecalcHydraulicBalance()
    {
        HydraulicBranches.Clear();

        RecalcBalanceForMedium(Medium.Zuluft);
        RecalcBalanceForMedium(Medium.Abluft);
    }

    private void RecalcBalanceForMedium(Medium medium)
    {
        var links = RoomLinks
            .Where(l => l.Medium == medium)
            .OrderBy(l => l.X)
            .ToList();

        if (links.Count == 0) return;

        // Je Raumanschluss zählen die Apparate, durch die die Luft dieses Raums strömt: jene
        // zwischen Anschluss und Gerät. Zuluft kommt vom Gerät zum Anschluss, Abluft geht vom
        // Anschluss zum Gerät – in beiden Fällen dieselbe Strecke. Auf welcher Seite das Gerät
        // liegt, sagt die Zeichnung (auch bei «nur Zuluft» / «nur Abluft»).
        var unitRight = IsUnitRightOf(medium);
        var deviceChain = Devices
            .Where(d => d.Medium == medium && d.Typ != ApparatTyp.Ventilator && d.IncludePressure)
            .OrderBy(d => d.X)
            .ToList();

        double maxDp = double.MinValue;

        foreach (var link in links)
        {
            // Apparate zwischen diesem Anschluss und dem Gerät
            var linkCentre = link.X + RoomLinkWidth / 2.0;
            var dpSum = deviceChain
                .Where(d => unitRight ? d.X >= linkCentre : d.X + d.Width <= linkCentre)
                .Sum(d => DpOf(d));

            var result = new HydraulicBranchResult
            {
                RoomName    = link.DisplayName,
                Medium      = medium,
                DpStrang_Pa = dpSum,
            };

            HydraulicBranches.Add(result);

            if (dpSum > maxDp)
                maxDp = dpSum;
        }

        // Second pass: set DpVentil and IsCritical
        foreach (var b in HydraulicBranches.Where(b => b.Medium == medium))
        {
            b.DpVentil_Pa = maxDp - b.DpStrang_Pa;
            b.IsCritical  = b.DpStrang_Pa >= maxDp - PressureTolerancePa; // floating point tolerance
        }
    }
}
