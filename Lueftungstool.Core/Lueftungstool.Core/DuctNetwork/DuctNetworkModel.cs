using Lueftungstool.Core.Domain;
using System;
using System.Collections.Generic;

namespace Lueftungstool.Core.DuctNetwork;

/// <summary>
/// Rolle eines Knotens im 1-Strich-Leitungsnetz (siehe docs/LEITUNGSNETZ_KONZEPT.md).
/// </summary>
public enum DuctNodeKind
{
    /// <summary>Geometrie-/Knickpunkt ohne fachliche Bedeutung.</summary>
    Punkt = 0,

    /// <summary>Luftauslass/-einlass (Blattknoten mit Volumenstrom, raumgebunden).</summary>
    Auslass = 1,

    /// <summary>
    /// Festpunkt = Netz-Anfang: Steigzone oder Geräteanschluss.
    /// Jede zusammenhängende Netzkomponente braucht genau einen Festpunkt,
    /// von dem aus kumuliert wird.
    /// </summary>
    Festpunkt = 2,
}

/// <summary>
/// Knoten des Leitungsnetzes. Koordinaten in <b>realen Metern</b> (Umrechnung aus
/// Plan-Einheiten passiert im UI über den Massstab) und von Anfang an <b>3D</b>:
/// Z = Montagehöhe [m]; die 2D-Ansicht ignoriert Z, der spätere 3D-Viewer nicht.
/// </summary>
public sealed class DuctNode
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N");

    public double X_m { get; set; }
    public double Y_m { get; set; }
    public double Z_m { get; set; }

    public DuctNodeKind Kind { get; set; } = DuctNodeKind.Punkt;

    /// <summary>Raumbuch-Referenz (nur Auslass; für Raum-V̇-Verteilung und Cleanup).</summary>
    public string? RoomId { get; set; }

    /// <summary>Auslegungs-Volumenstrom dieses Auslasses [m³/h] (nur Kind == Auslass).</summary>
    public double Vdot_m3h { get; set; }

    /// <summary>Freies Label (z. B. „Drallauslass", „Steigzone S1", „Monoblock ZUL").</summary>
    public string? Label { get; set; }
}

/// <summary>
/// Kante (Leitungsstück) zwischen zwei Knoten. Optional fest dimensioniert —
/// ein Dimensionswechsel begrenzt später eine Teilstrecke.
/// </summary>
public sealed class DuctEdge
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N");

    public string FromNodeId { get; set; } = "";
    public string ToNodeId { get; set; } = "";

    /// <summary>Feste Dimension rund: Durchmesser [m]; null = Vorschlag der Berechnung.</summary>
    public double? DiameterM { get; set; }

    /// <summary>Feste Dimension eckig: Breite [m]; null = Vorschlag der Berechnung.</summary>
    public double? WidthM { get; set; }

    /// <summary>Feste Dimension eckig: Höhe [m]; null = Vorschlag der Berechnung.</summary>
    public double? HeightM { get; set; }

    /// <summary>Signatur der festen Dimension (für Teilstrecken-Grenzen); null = frei.</summary>
    public string? DimensionSignature =>
        DiameterM is { } d ? FormattableString.Invariant($"Ø{d:0.000}")
        : WidthM is { } w && HeightM is { } h ? FormattableString.Invariant($"{w:0.000}x{h:0.000}")
        : null;
}

/// <summary>
/// Ein 1-Strich-Leitungsnetz einer Anlage für <b>ein</b> Medium (ZUL oder ABL getrennt;
/// Entscheid 2026-07-03: Netz pro Anlage, Farben wie im Schema).
/// </summary>
public sealed class DuctNetworkModel
{
    public Medium Medium { get; set; } = Medium.Zuluft;

    public List<DuctNode> Nodes { get; } = new();
    public List<DuctEdge> Edges { get; } = new();
}
