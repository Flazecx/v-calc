using Lueftungstool.Core.Domain;
using Lueftungstool.Wpf.Models;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Lueftungstool.Wpf.Services.Elektro;

/// <summary>Leichtgewichtige Apparate-Angabe für die Schrankgraph-Ableitung (WPF-frei).</summary>
/// <param name="SchemaX">X-Position im Schema-Tab — bestimmt die Reihenfolge im Board.</param>
/// <param name="Typ">Apparattyp; bestimmt das Symbol am Knoten.</param>
public sealed record SchrankGeraetInfo(
    int DeviceId,
    string Name,
    Medium Medium,
    double SchemaX,
    ApparatTyp Typ = ApparatTyp.Geraet);

/// <summary>Leichtgewichtige IO-Angabe für die Schrankgraph-Ableitung (WPF-frei).</summary>
/// <param name="DeviceId">Gerätebezug; <c>null</c> = anlagenweite Funktion.</param>
public sealed record SchrankIoInfo(
    Guid IoEntryId,
    string Tag,
    string Bezeichnung,
    IoSignalArt Signal,
    IoKategorie Kategorie,
    int? DeviceId,
    bool IstSchrankFunktion);

/// <summary>
/// Leitet aus IO-Liste und Apparateliste den Anschlussgraphen Schaltschrank ↔ Geräte ab.
/// Reine Funktion, testbar — gleiche Bauart wie <see cref="Regeltechnik.RegelkreisBuilder"/>.
/// </summary>
/// <remarks>
/// Der Graph wird bei jeder Regenerierung vollständig neu gebaut und nie persistiert;
/// gespeichert werden nur Nutzer-Korrekturoffsets. Siehe docs/SCHALTSCHRANK_KONZEPT.md.
/// </remarks>
public static class SchrankGraphBuilder
{
    /// <summary>Knoten-Id des Schaltschranks.</summary>
    public const string SchrankNodeId = "SCHRANK";

    /// <summary>Knoten-Id des Sammelknotens für anlagenweite Funktionen.</summary>
    public const string AnlagenweitNodeId = "ANLAGE";

    /// <summary>Knoten-Id eines Apparats — abgeleitet aus der stabilen Geräte-ID.</summary>
    public static string GeraetNodeId(int deviceId) => $"DEV{deviceId}";

    public static SchrankGraph Build(
        IReadOnlyList<SchrankIoInfo> ios,
        IReadOnlyList<SchrankGeraetInfo> geraete,
        string schrankLabel = "Schaltschrank")
    {
        var graph = new SchrankGraph();

        graph.Nodes.Add(new SchrankNode
        {
            Id = SchrankNodeId,
            Kind = SchrankNodeKind.Schrank,
            Label = string.IsNullOrWhiteSpace(schrankLabel) ? "Schaltschrank" : schrankLabel,
        });

        // Nur Apparate mit mindestens einem Anschluss bekommen einen Knoten — ein
        // Gerät ohne IO gehört nicht auf ein Elektro-Board.
        var idsMitIo = ios.Where(i => i.DeviceId.HasValue)
                          .Select(i => i.DeviceId!.Value)
                          .ToHashSet();

        // Prozessreihenfolge: erst Luftweg (AUL → ZUL → ABL → FOL, entspricht der
        // Deklarationsreihenfolge von Medium), dann X-Position im Schema, dann Id
        // als Tiebreaker. Damit liest sich das Board wie das Schema-Tab und das
        // Layout ist bei gleicher Eingabe reproduzierbar.
        var bekannt = geraete
            .Where(g => idsMitIo.Contains(g.DeviceId))
            .OrderBy(g => (int)g.Medium)
            .ThenBy(g => g.SchemaX)
            .ThenBy(g => g.DeviceId)
            .ToList();

        foreach (var g in bekannt)
        {
            graph.Nodes.Add(new SchrankNode
            {
                Id = GeraetNodeId(g.DeviceId),
                Kind = SchrankNodeKind.Geraet,
                Label = g.Name,
                DeviceId = g.DeviceId,
                Medium = g.Medium,
                Typ = g.Typ,
            });
        }

        if (ios.Any(i => !i.DeviceId.HasValue))
        {
            graph.Nodes.Add(new SchrankNode
            {
                Id = AnlagenweitNodeId,
                Kind = SchrankNodeKind.Anlagenweit,
                Label = "Anlagenweit",
            });
        }

        var bekannteIds = bekannt.Select(g => g.DeviceId).ToHashSet();

        foreach (var io in ios)
        {
            // Zeigt SourceDeviceId auf ein gelöschtes Gerät, bleibt die Kante als
            // Beleg erhalten, wandert aber nach Verwaist statt ins Bild.
            bool verwaist = io.DeviceId.HasValue && !bekannteIds.Contains(io.DeviceId.Value);

            var kante = new AnschlussKante
            {
                VonNodeId = SchrankNodeId,
                NachNodeId = io.DeviceId is { } id ? GeraetNodeId(id) : AnlagenweitNodeId,
                IoEntryId = io.IoEntryId,
                Tag = io.Tag,
                Bezeichnung = io.Bezeichnung,
                Signal = io.Signal,
                Kategorie = io.Kategorie,
                IstSchrankFunktion = io.IstSchrankFunktion,
            };

            if (verwaist) graph.Verwaist.Add(kante);
            else graph.Kanten.Add(kante);
        }

        return graph;
    }
}
