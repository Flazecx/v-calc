using System.Collections.Generic;
using Lueftungstool.Wpf.Models;

namespace Lueftungstool.Wpf.Config;

public static class SchemaLayout
{
    // Allgemeine Geometrie
    /// <summary>
    /// Standardbreite eines Gerätes in Pixel (falls nicht für Typ überschritten).
    /// </summary>
    public const double DefaultDeviceWidth = 54;

    /// <summary>
    /// Standardhöhe eines Gerätes in Pixel.
    /// </summary>
    public const double DefaultDeviceHeight = 54;

    // Abstände
    public const double DeviceGap = 12;   // Abstand zwischen Apparaten
    public const double WrgGap = 12;      // Sicherheitsabstand zur WRG-Zone

    // Slot-Maße pro Typ — an die Seitenverhältnisse der Schema-Symbole angepasst,
    // damit die Symbole die Slots füllen (kein Schweben/Verzerren). Aspekte:
    // Register/Filter/Tropfen/Leerteil/BSK ≈1:2, Klappen/Wetterschutz ≈1:4,
    // Ventilator/Mischbox 1:1, Befeuchter ≈ quadratisch.
    public static readonly IReadOnlyDictionary<ApparatTyp, double> DeviceWidths =
        new Dictionary<ApparatTyp, double>
        {
            { ApparatTyp.Ventilator, 56 },
            { ApparatTyp.Lufterhitzer, 36 },
            { ApparatTyp.Luftkuehler, 36 },
            { ApparatTyp.Befeuchter, 58 },
            { ApparatTyp.Filter, 36 },
            { ApparatTyp.Schalldaempfer, 18 },
            { ApparatTyp.Tropfenabscheider, 30 },
            { ApparatTyp.Wetterschutzgitter, 18 },
            { ApparatTyp.Regenhut, 36 },
            { ApparatTyp.Mischbox, 52 },
            { ApparatTyp.Geraet, 90 },
            { ApparatTyp.Leerteil, 30 },
            { ApparatTyp.Einstellklappe, 16 },
            { ApparatTyp.Jalousieklappe, 16 },
            { ApparatTyp.GliederklappeGleichlauf, 16 },
            { ApparatTyp.GliederklappeGegenlauf, 16 },
            { ApparatTyp.Brandschutzklappe, 30 },
        };

    // Unterschiedliche Höhen pro Typ (falls nicht definiert: DefaultDeviceHeight)
    public static readonly IReadOnlyDictionary<ApparatTyp, double> DeviceHeights =
        new Dictionary<ApparatTyp, double>
        {
            { ApparatTyp.Ventilator, 56 },
            { ApparatTyp.Lufterhitzer, 72 },
            { ApparatTyp.Luftkuehler, 72 },
            { ApparatTyp.Befeuchter, 62 },
            { ApparatTyp.Schalldaempfer, 72 },
            { ApparatTyp.Filter, 72 },
            { ApparatTyp.Tropfenabscheider, 60 },
            { ApparatTyp.Wetterschutzgitter, 64 },
            { ApparatTyp.Regenhut, 72 },
            { ApparatTyp.Mischbox, 52 },
            { ApparatTyp.Leerteil, 60 },
            { ApparatTyp.Einstellklappe, 64 },
            { ApparatTyp.Jalousieklappe, 64 },
            { ApparatTyp.GliederklappeGleichlauf, 64 },
            { ApparatTyp.GliederklappeGegenlauf, 64 },
            { ApparatTyp.Brandschutzklappe, 60 },
        };

    public static double GetDeviceWidth(ApparatTyp typ)
        => DeviceWidths.TryGetValue(typ, out var w) ? w : DefaultDeviceWidth;

    public static double GetDeviceHeight(ApparatTyp typ)
        => DeviceHeights.TryGetValue(typ, out var h) ? h : DefaultDeviceHeight;
}
