using Lueftungstool.Core.Psychrometrics;

namespace Lueftungstool.Core.Calculation;

public sealed record ChainCalculationResult(
    AirState OutletState,
    double SumLossPa,
    double SumFanPa,
    IReadOnlyList<DeviceStepResult> Steps,
    IReadOnlyDictionary<string, AirState>? TapStates = null
);
