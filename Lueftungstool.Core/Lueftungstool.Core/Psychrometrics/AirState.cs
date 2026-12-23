namespace Lueftungstool.Core.Psychrometrics;

public readonly record struct AirState(
    double T_C,
    double Rh_Percent,
    double X_gPerKg,
    double H_kJPerKg,
    double P_hPa
);
