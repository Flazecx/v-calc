using CommunityToolkit.Mvvm.ComponentModel;
using Lueftungstool.Wpf.Models;

namespace Lueftungstool.Wpf.ViewModels;

/// <summary>
/// Editable UI row wrapper for one <see cref="OperatingStageDefinition"/>.
/// This view model is intentionally UI-only and can be mapped back into the
/// persisted MSRL control concept after user edits.
/// </summary>
public partial class OperatingStageRowViewModel : ObservableObject
{
    [ObservableProperty] private int stageNo;
    [ObservableProperty] private string label = string.Empty;
    [ObservableProperty] private double lowerBound;
    [ObservableProperty] private double upperBound;
    [ObservableProperty] private double supplyAirflow_m3h;
    [ObservableProperty] private double extractAirflow_m3h;
    [ObservableProperty] private double? pressureSetpointPa;
    [ObservableProperty] private double? fanSpeedPercent;

    /// <summary>
    /// Width helper for simple bar rendering in WPF previews.
    /// Uses trigger span as visual length basis; negative spans are clamped.
    /// </summary>
    public double TriggerSpan => Math.Max(0, UpperBound - LowerBound);
    public double StageBarWidth => Math.Max(40, TriggerSpan * 0.18);

    public string StageRangeLabel => $"{LowerBound:0} – {UpperBound:0} ppm";

    private const double SharedChartScale = 0.20; // 1500 ppm ≈ 300 px

    public double StageChartLeft => Math.Max(0, LowerBound * SharedChartScale);

    public double StageChartWidth => Math.Max(24, TriggerSpan * SharedChartScale);
    public OperatingStageDefinition ToDefinition() => new()
    {
        StageNo = StageNo,
        Label = Label,
        LowerBound = LowerBound,
        UpperBound = UpperBound,
        SupplyAirflow_m3h = SupplyAirflow_m3h,
        ExtractAirflow_m3h = ExtractAirflow_m3h,
        PressureSetpointPa = PressureSetpointPa,
        FanSpeedPercent = FanSpeedPercent,
    };

    public static OperatingStageRowViewModel FromDefinition(OperatingStageDefinition definition)
        => new()
        {
            StageNo = definition.StageNo,
            Label = definition.Label,
            LowerBound = definition.LowerBound,
            UpperBound = definition.UpperBound,
            SupplyAirflow_m3h = definition.SupplyAirflow_m3h,
            ExtractAirflow_m3h = definition.ExtractAirflow_m3h,
            PressureSetpointPa = definition.PressureSetpointPa,
            FanSpeedPercent = definition.FanSpeedPercent,
        };
}
