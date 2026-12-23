using Lueftungstool.Core.Domain;

namespace Lueftungstool.Core.Calculation;

public sealed record DeviceSpec(
    int Id,
    string Name,
    ApparatTyp Typ,
    Medium Medium,
    double X,
    double Width,
    bool IsActive,
    bool IncludePressure,
    string? LinkId,
    IReadOnlyDictionary<string, string> Params
);
