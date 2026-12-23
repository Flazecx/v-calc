using System;
using System.Linq;

namespace Lueftungstool.Wpf.ViewModels;

/// <summary>
/// Partial class providing computed <see cref="FanSequenceDiagramData"/> objects
/// consumed by <c>FanSequenceDiagramControl</c> in <c>SequenceEditorView</c>.
/// </summary>
public partial class SchemaViewModel
{
    // ── CO₂ + Stufen ──────────────────────────────────────────────────────

    /// <summary>
    /// Computed diagram data for the CO₂ step diagram.
    /// Returns <c>null</c> if no stage rows are configured.
    /// </summary>
    public FanSequenceDiagramData? Co2StufeDiagramData => BuildCo2StufeDiagram();

    private FanSequenceDiagramData? BuildCo2StufeDiagram()
    {
        var stages = OperatingStageRows.OrderBy(r => r.StageNo).ToList();
        if (stages.Count == 0) return null;

        double xMax = stages.Max(r => r.UpperBound);
        double yMax = stages.Max(r => r.SupplyAirflow_m3h);

        if (xMax <= 0) xMax = 1500;
        if (yMax <= 0) yMax = 500;

        double niceXMax = NiceDiagAxisMax(xMax, 5);
        double niceYMax = NiceDiagAxisMax(yMax, 5);

        var steps = stages
            .Select(s => new FanStepSegment
            {
                XFrom   = s.LowerBound,
                XTo     = s.UpperBound,
                Airflow = s.SupplyAirflow_m3h,
                Label   = string.IsNullOrWhiteSpace(s.Label)
                              ? $"Stufe {s.StageNo}"
                              : s.Label,
            })
            .ToArray();

        return new FanSequenceDiagramData
        {
            DiagramType = FanSequenceDiagramType.Steps,
            XMin        = 0,
            XMax        = niceXMax,
            YMin        = 0,
            YMax        = niceYMax,
            XAxisLabel  = "CO₂ [ppm]",
            YAxisLabel  = "V̇ [m³/h]",
            Steps       = steps,
        };
    }

    // ── CO₂ + Stufenlos ───────────────────────────────────────────────────

    /// <summary>
    /// Computed diagram data for the CO₂ piecewise-linear (Stufenlos) diagram.
    /// </summary>
    public FanSequenceDiagramData? Co2StufenlosDiagramData => BuildStufenlosDiagram("CO₂ [ppm]");

    // ── Druck + Stufenlos ─────────────────────────────────────────────────

    /// <summary>
    /// Computed diagram data for the Druck piecewise-linear (Stufenlos) diagram.
    /// Identical computation to CO₂ Stufenlos; only the X-axis label differs.
    /// </summary>
    public FanSequenceDiagramData? DruckStufenlosDiagramData => BuildStufenlosDiagram("Druck [Pa]");

    private FanSequenceDiagramData? BuildStufenlosDiagram(string xLabel)
    {
        double ls   = FanLinearStart;
        double le   = FanLinearEnd;
        double minY = FanMinSupply;
        double maxY = FanMaxSupply;

        // Sensible defaults when fields are not yet filled in
        if (le <= 0)  le = 1000;
        if (ls < 0)   ls = 0;
        if (ls >= le) le = ls + 100;
        if (maxY <= 0) maxY = 500;
        if (minY < 0)  minY = 0;
        if (minY > maxY) minY = maxY * 0.2;

        double xMax    = NiceDiagAxisMax(le * 1.15, 5);
        double niceYMax = NiceDiagAxisMax(maxY, 5);

        return new FanSequenceDiagramData
        {
            DiagramType  = FanSequenceDiagramType.Linear,
            XMin         = 0,
            XMax         = xMax,
            YMin         = 0,
            YMax         = niceYMax,
            XAxisLabel   = xLabel,
            YAxisLabel   = "V̇ [m³/h]",
            LinearStart  = ls,
            LinearEnd    = le,
            MinAirflow   = minY,
            MaxAirflow   = maxY,
        };
    }

    // ── Refresh helpers (called from Regeltechnik partial) ────────────────

    internal void RefreshCo2StufeDiagram()
    {
        OnPropertyChanged(nameof(Co2StufeDiagramData));
    }

    internal void RefreshStufenlosDiagram()
    {
        OnPropertyChanged(nameof(Co2StufenlosDiagramData));
        OnPropertyChanged(nameof(DruckStufenlosDiagramData));
    }

    // ── Nice-axis helpers ─────────────────────────────────────────────────

    private static double NiceDiagAxisMax(double rawMax, int tickCount)
    {
        if (rawMax <= 0) return 1;
        double step = DiagramMath.NiceNumber(rawMax / Math.Max(1, tickCount - 1));
        return Math.Ceiling(rawMax / step) * step;
    }
}
