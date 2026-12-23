using Lueftungstool.Core.Domain;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Lueftungstool.Wpf.Models;

/// <summary>Signalart eines Anschlusses (abgeleitet aus Richtung × Signaltyp).</summary>
public enum IoSignalArt
{
    /// <summary>Analoger Eingang.</summary>
    AI = 0,
    /// <summary>Analoger Ausgang.</summary>
    AO = 1,
    /// <summary>Digitaler Eingang.</summary>
    DI = 2,
    /// <summary>Digitaler Ausgang.</summary>
    DO = 3,
}

/// <summary>Rolle eines Knotens im Schaltschrank-Board (siehe docs/SCHALTSCHRANK_KONZEPT.md).</summary>
public enum SchrankNodeKind
{
    /// <summary>Der Schaltschrank selbst — Sammelpunkt aller Abgänge.</summary>
    Schrank = 0,

    /// <summary>Ein Apparat der Gerätekette mit mindestens einem Anschluss.</summary>
    Geraet = 1,

    /// <summary>
    /// Sammelknoten für Anschlüsse ohne Gerätebezug (Frostschutz, Brandfall,
    /// CO₂, Präsenz) — also <c>IoEntry.SourceDeviceId == null</c>.
    /// </summary>
    Anlagenweit = 2,
}

/// <summary>
/// Knoten des Schaltschrank-Boards. Position und Grösse sind <b>Layout-Ergebnis</b>
/// (<see cref="Services.Elektro.SchrankLayout"/>) und werden nicht persistiert —
/// gespeichert wird nur ein optionaler Korrektur-Offset des Nutzers.
/// </summary>
public sealed class SchrankNode
{
    /// <summary>Stabiler Schlüssel: <c>SCHRANK</c>, <c>DEV{DeviceId}</c> oder <c>ANLAGE</c>.</summary>
    public required string Id { get; init; }

    public SchrankNodeKind Kind { get; init; }

    public string Label { get; init; } = "";

    /// <summary>Stabile Geräte-ID; <c>null</c> bei Schrank- und Sammelknoten.</summary>
    public int? DeviceId { get; init; }

    /// <summary>Luftweg des Apparats; <c>null</c> bei Schrank- und Sammelknoten.</summary>
    public Medium? Medium { get; init; }

    /// <summary>
    /// Apparattyp für die Symboldarstellung (Symbol); <c>null</c> bei Schrank-
    /// und Sammelknoten, die kein Apparatesymbol haben.
    /// </summary>
    public ApparatTyp? Typ { get; init; }

    // ── Layout-Ergebnis ──
    public double X { get; set; }
    public double Y { get; set; }
    public double Width { get; set; }
    public double Height { get; set; }
}

/// <summary>
/// Ein Anschluss zwischen Schaltschrank und Knoten — entspricht genau einem
/// <see cref="IoEntry"/>. Kanten werden bei jeder Regenerierung neu abgeleitet
/// und niemals persistiert.
/// </summary>
public sealed class AnschlussKante
{
    /// <summary>Immer der Schaltschrank-Knoten.</summary>
    public required string VonNodeId { get; init; }

    public required string NachNodeId { get; init; }

    /// <summary>Rückverweis auf den logischen IO-Eintrag (<see cref="IoEntry.Id"/>).</summary>
    public Guid IoEntryId { get; init; }

    public string Tag { get; init; } = "";
    public string Bezeichnung { get; init; } = "";
    public IoSignalArt Signal { get; init; }
    public IoKategorie Kategorie { get; init; }

    /// <summary>
    /// Funktion, die baulich im Schrank sitzt (Freigabe, Störmeldung, FU, Schaltuhr)
    /// statt als Fühler/Stellantrieb im Feld. Steuert nur die Darstellung —
    /// die Verbindung zum Gerät besteht trotzdem.
    /// </summary>
    public bool IstSchrankFunktion { get; init; }

    // ── Reserviert für Stufe 4 (Kabelliste / Klemmenplan) ──
    // Bewusst hier vorgesehen, damit das Board später Editor statt nur Betrachter
    // werden kann, ohne das Modell umzubauen. Siehe docs/SCHALTSCHRANK_KONZEPT.md.

    /// <summary>Kabelbezeichnung — noch nicht befüllt (Stufe 4).</summary>
    public string? Kabel { get; set; }

    /// <summary>Klemmenbezeichnung — noch nicht befüllt (Stufe 4).</summary>
    public string? Klemme { get; set; }

    /// <summary>DDC-Kanal-/Busadresse — noch nicht befüllt (Stufe 4).</summary>
    public string? Adresse { get; set; }
}

/// <summary>
/// Vollständig abgeleiteter Anschlussgraph einer Anlage: ein Schaltschrank,
/// je ein Knoten pro Apparat mit mindestens einem Anschluss, optional ein
/// Sammelknoten für anlagenweite Funktionen.
/// </summary>
public sealed class SchrankGraph
{
    /// <summary>Alle Knoten inklusive Schaltschrank, in Layout-Reihenfolge.</summary>
    public List<SchrankNode> Nodes { get; } = new();

    /// <summary>Alle Anschlüsse, Reihenfolge folgt der Eingabeliste.</summary>
    public List<AnschlussKante> Kanten { get; } = new();

    /// <summary>
    /// Anschlüsse, deren <c>SourceDeviceId</c> auf kein vorhandenes Gerät zeigt.
    /// Normalerweise leer — ein nicht leerer Eintrag deutet auf verwaiste
    /// IO-Einträge nach Gerätelöschung hin und wird im UI als Hinweis gezeigt.
    /// </summary>
    public List<AnschlussKante> Verwaist { get; } = new();

    /// <summary>Der Schaltschrank-Knoten (immer vorhanden).</summary>
    public SchrankNode Schrank => Nodes.First(n => n.Kind == SchrankNodeKind.Schrank);

    /// <summary>Gesamtgrösse der Zeichenfläche; gesetzt vom Layout.</summary>
    public double CanvasWidth { get; set; }

    /// <summary>Gesamtgrösse der Zeichenfläche; gesetzt vom Layout.</summary>
    public double CanvasHeight { get; set; }

    /// <summary>Alle Anschlüsse, die auf den angegebenen Knoten führen.</summary>
    public IEnumerable<AnschlussKante> KantenNach(string nodeId)
        => Kanten.Where(k => k.NachNodeId == nodeId);

    /// <summary>
    /// Kurzfassung der Anschlüsse eines Knotens für das Bündel-Badge,
    /// z. B. <c>"3 AI · 2 DO"</c>. Reihenfolge fest AI, AO, DI, DO.
    /// Leerstring, wenn der Knoten keine Anschlüsse hat.
    /// </summary>
    public string SignalZusammenfassung(string nodeId)
    {
        var counts = KantenNach(nodeId)
            .GroupBy(k => k.Signal)
            .ToDictionary(g => g.Key, g => g.Count());

        var parts = new List<string>(4);
        foreach (var art in new[] { IoSignalArt.AI, IoSignalArt.AO, IoSignalArt.DI, IoSignalArt.DO })
            if (counts.TryGetValue(art, out int n)) parts.Add($"{n} {art}");

        return string.Join(" · ", parts);
    }
}
