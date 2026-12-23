using System.Collections.Generic;
using Lueftungstool.Core.Acoustics;
using Lueftungstool.Wpf.Models;

namespace Lueftungstool.Wpf.ViewModels.Reporting;

public enum SoundOrigin
{
    Global,
    Schema,
    Manual
}

public sealed record SoundReportSnapshot(
    IReadOnlyList<SoundMediumSnapshot> Media,
    SoundRoomSnapshot? Room = null
);

/// <summary>
/// Referenzraum-Ergebnis: Schalldruck L_p im Raum aus den Strängen, die im Raum münden
/// (Zuluft und Abluft), zusammen und je Strang.
/// Optional (null = nicht berechnet).
/// </summary>
public sealed record SoundRoomSnapshot(
    string StrangCode,          // Stränge, die im Raum münden, z. B. "Zuluft + Abluft"
    double Volume_m3,
    int OutletCount,
    double OutletDiameter_mm,
    double Distance_m,
    double DirectivityQ,
    double MeanAlpha,
    double AbsorptionArea_m2,
    double[] LpOctave,          // 8 Werte: 63..8000
    double Lp_A_dBA,
    double Grenzwert,
    string Status,              // "OK" | "Knapp" | "Überschritten" | ""
    double LpA_Zul_dBA = double.NegativeInfinity,   // Anteil des Zuluftstrangs; −∞ = keiner
    double LpA_Abl_dBA = double.NegativeInfinity,   // Anteil des Abluftstrangs; −∞ = keiner
    string AuslassHinweis = ""                      // je Strang: mit gekennzeichnetem Auslass gerechnet oder ohne
);

public sealed record SoundMediumSnapshot(
    string MediumCode,          // "AUL" | "ZUL" | "ABL" | "FOL"
    Medium Medium,
    double LA_End_dBA,
    IReadOnlyList<SoundStepSnapshot> Steps,
    IReadOnlyList<SoundBandSnapshot> Bands
);

public sealed record SoundStepSnapshot(
    int Pos,
    int DeviceId,
    string Name,
    string Typ,
    SoundOrigin Origin,
    bool IncludeSound,
    bool IsSource,
    bool IsDamper,
    int Count,
    double LA_In_dBA,
    double LA_Out_dBA
);

public sealed record SoundBandSnapshot(
    int Pos,
    int DeviceId,
    string Name,
    string Typ,
    SoundOrigin Origin,
    SoundRowKind Kind,      // Source => Lw, Damper => IL
    int Count,
    double[] Values         // 8 Werte: 63..8000
);