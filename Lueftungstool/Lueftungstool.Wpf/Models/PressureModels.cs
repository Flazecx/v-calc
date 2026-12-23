namespace Lueftungstool.Wpf.Models;

public sealed record PressurePoint(
    string Label,
    int? DeviceId,
    double SchemaX,
    double P_Pa,
    double dP_Pa,
    bool IsFan,
    bool IsActive
);
