using System;
using System.Collections.Generic;
using System.Linq;

namespace Lueftungstool.Core.DuctNetwork;

/// <summary>
/// Eine berechnete Teilstrecke: zusammenhängender Leitungsabschnitt mit konstantem
/// Volumenstrom, begrenzt von Festpunkt, Abzweig (T-Stück), Auslass oder
/// Dimensionswechsel.
/// Orientierung: <see cref="FromNodeId"/> liegt näher am Festpunkt.
/// </summary>
public sealed record Teilstrecke(
    string Id,
    string FromNodeId,
    string ToNodeId,
    IReadOnlyList<string> NodeIds,
    IReadOnlyList<string> EdgeIds,
    double LengthM,
    double Vdot_m3h,
    int AuslassCount,
    string? DimensionSignature,
    bool StartsAtFestpunkt);

/// <summary>Befund der Netz-Validierung (Code für Tests/Logik, Message fürs UI).</summary>
public sealed record DuctRouteIssue(string Code, string Message, string? NodeId = null);

/// <summary>Ergebnis der Netz-Analyse (alle zusammenhängenden Komponenten).</summary>
public sealed record DuctRouteResult(
    IReadOnlyList<Teilstrecke> Teilstrecken,
    IReadOnlyList<DuctRouteIssue> Issues)
{
    /// <summary>Summe der Auslass-Volumenströme aller berechneten Komponenten [m³/h].</summary>
    public double TotalVdot_m3h => Teilstrecken
        .Where(t => t.StartsAtFestpunkt)
        .Sum(t => t.Vdot_m3h);
}

/// <summary>
/// Analysiert ein 1-Strich-Leitungsnetz (<see cref="DuctNetworkModel"/>):
/// Validierung (Festpunkt vorhanden, keine Ringe, keine offenen Enden),
/// Volumenstrom-Kumulation von den Auslässen zum Festpunkt und
/// Teilstrecken-Segmentierung. Reine Geometrie/Topologie — die Druck-/
/// Dimensionierungs-Physik (Phase 3) setzt auf diesem Ergebnis auf.
/// </summary>
public static class DuctRouteGraph
{
    // ── Issue-Codes (stabil, für Tests und UI-Mapping) ──
    public const string IssueNoFestpunkt = "KEIN_FESTPUNKT";
    public const string IssueMultipleFestpunkte = "MEHRERE_FESTPUNKTE";
    public const string IssueCycle = "RING";
    public const string IssueOpenEnd = "OFFENES_ENDE";
    public const string IssueAuslassOhneVdot = "AUSLASS_OHNE_VDOT";
    public const string IssueDanglingEdge = "KANTE_OHNE_KNOTEN";

    public static DuctRouteResult Analyze(DuctNetworkModel network)
    {
        var issues = new List<DuctRouteIssue>();
        var teilstrecken = new List<Teilstrecke>();

        var nodesById = network.Nodes.ToDictionary(n => n.Id);

        // Adjazenz aufbauen; Kanten mit fehlenden Knoten als Befund aussortieren.
        var adjacency = network.Nodes.ToDictionary(n => n.Id, _ => new List<(DuctEdge Edge, string OtherId)>());
        foreach (var e in network.Edges)
        {
            if (!nodesById.ContainsKey(e.FromNodeId) || !nodesById.ContainsKey(e.ToNodeId))
            {
                issues.Add(new DuctRouteIssue(IssueDanglingEdge,
                    "Leitung verweist auf einen gelöschten Knoten und wird ignoriert."));
                continue;
            }
            adjacency[e.FromNodeId].Add((e, e.ToNodeId));
            adjacency[e.ToNodeId].Add((e, e.FromNodeId));
        }

        foreach (var n in network.Nodes)
        {
            if (n.Kind == DuctNodeKind.Auslass && n.Vdot_m3h <= 0)
                issues.Add(new DuctRouteIssue(IssueAuslassOhneVdot,
                    $"Auslass „{n.Label ?? n.Id}“ hat keinen Volumenstrom.", n.Id));
        }

        // Zusammenhängende Komponenten (nur Knoten mit mindestens einer Kante betrachten;
        // frei platzierte, noch unverbundene Auslässe sind kein Fehler, nur unfertig).
        var visited = new HashSet<string>();
        foreach (var start in network.Nodes)
        {
            if (visited.Contains(start.Id)) continue;
            if (adjacency[start.Id].Count == 0) { visited.Add(start.Id); continue; }

            var component = CollectComponent(start.Id, adjacency, visited);
            AnalyzeComponent(component, nodesById, adjacency, teilstrecken, issues);
        }

        return new DuctRouteResult(teilstrecken, issues);
    }

    private static List<string> CollectComponent(
        string startId,
        Dictionary<string, List<(DuctEdge Edge, string OtherId)>> adjacency,
        HashSet<string> visited)
    {
        var component = new List<string>();
        var queue = new Queue<string>();
        queue.Enqueue(startId);
        visited.Add(startId);

        while (queue.Count > 0)
        {
            var id = queue.Dequeue();
            component.Add(id);
            foreach (var (_, other) in adjacency[id])
            {
                if (visited.Add(other))
                    queue.Enqueue(other);
            }
        }
        return component;
    }

    private static void AnalyzeComponent(
        List<string> component,
        Dictionary<string, DuctNode> nodesById,
        Dictionary<string, List<(DuctEdge Edge, string OtherId)>> adjacency,
        List<Teilstrecke> teilstrecken,
        List<DuctRouteIssue> issues)
    {
        var roots = component
            .Where(id => nodesById[id].Kind == DuctNodeKind.Festpunkt)
            .ToList();

        if (roots.Count == 0)
        {
            issues.Add(new DuctRouteIssue(IssueNoFestpunkt,
                "Netzteil ohne Festpunkt (Steigzone/Geräteanschluss) — Kumulation nicht möglich.",
                component[0]));
            return;
        }
        if (roots.Count > 1)
        {
            issues.Add(new DuctRouteIssue(IssueMultipleFestpunkte,
                "Mehrere Festpunkte in einem zusammenhängenden Netz — es wird vom ersten aus gerechnet.",
                roots[1]));
        }

        // Ring-Erkennung: in einem Baum gilt Kanten = Knoten − 1.
        var edgeCount = component.Sum(id => adjacency[id].Count) / 2;
        if (edgeCount >= component.Count)
        {
            issues.Add(new DuctRouteIssue(IssueCycle,
                "Ring/Masche erkannt — unterstützt sind nur Baumnetze (v1).", component[0]));
            return;
        }

        var root = roots[0];

        // Baum vom Festpunkt aus orientieren (BFS-Elternkarte).
        var parent = new Dictionary<string, (string ParentId, DuctEdge Edge)>();
        var order = new List<string>();
        var queue = new Queue<string>();
        queue.Enqueue(root);
        var seen = new HashSet<string> { root };
        while (queue.Count > 0)
        {
            var id = queue.Dequeue();
            order.Add(id);
            foreach (var (edge, other) in adjacency[id])
            {
                if (!seen.Add(other)) continue;
                parent[other] = (id, edge);
                queue.Enqueue(other);
            }
        }

        var children = order.ToDictionary(id => id, _ => new List<string>());
        foreach (var kv in parent)
            children[kv.Value.ParentId].Add(kv.Key);

        // Offene Enden: Blatt, das weder Auslass noch Festpunkt ist.
        foreach (var id in order)
        {
            var node = nodesById[id];
            if (children[id].Count == 0 && node.Kind == DuctNodeKind.Punkt)
                issues.Add(new DuctRouteIssue(IssueOpenEnd,
                    "Offenes Leitungsende ohne Auslass.", id));
        }

        // V̇-Kumulation von den Blättern zur Wurzel (post-order über die BFS-Reihenfolge rückwärts).
        var cumVdot = new Dictionary<string, double>();
        var cumAuslaesse = new Dictionary<string, int>();
        for (int i = order.Count - 1; i >= 0; i--)
        {
            var id = order[i];
            var node = nodesById[id];
            double v = node.Kind == DuctNodeKind.Auslass ? Math.Max(0, node.Vdot_m3h) : 0;
            int a = node.Kind == DuctNodeKind.Auslass ? 1 : 0;
            foreach (var c in children[id]) { v += cumVdot[c]; a += cumAuslaesse[c]; }
            cumVdot[id] = v;
            cumAuslaesse[id] = a;
        }

        // Teilstrecken: vom Festpunkt aus laufen; Grenze an Abzweig (Kinder ≠ 1),
        // an fachlichen Knoten (Auslass) und bei Dimensionswechsel der Kanten.
        foreach (var startChild in children[root])
            WalkTeilstrecke(root, root, startChild, nodesById, parent, children, cumVdot, cumAuslaesse, teilstrecken);
    }

    private static void WalkTeilstrecke(
        string rootId,
        string fromId,
        string firstChild,
        Dictionary<string, DuctNode> nodesById,
        Dictionary<string, (string ParentId, DuctEdge Edge)> parent,
        Dictionary<string, List<string>> children,
        Dictionary<string, double> cumVdot,
        Dictionary<string, int> cumAuslaesse,
        List<Teilstrecke> teilstrecken)
    {
        var nodeIds = new List<string> { fromId };
        var edgeIds = new List<string>();
        double length = 0;
        string? dimSignature = null;
        bool first = true;

        var current = firstChild;
        while (true)
        {
            var (parentId, edge) = parent[current];

            // Dimensionswechsel innerhalb des Laufs → Teilstrecke hier beenden und neu beginnen.
            if (!first && edge.DimensionSignature != dimSignature)
            {
                Emit(rootId, nodeIds, edgeIds, length, cumVdot[current], cumAuslaesse[current],
                    dimSignature, nodesById, teilstrecken);
                nodeIds = new List<string> { parentId };
                edgeIds = new List<string>();
                length = 0;
            }

            dimSignature = edge.DimensionSignature;
            first = false;

            nodeIds.Add(current);
            edgeIds.Add(edge.Id);
            length += Distance(nodesById[parentId], nodesById[current]);

            var node = nodesById[current];
            var kids = children[current];

            // Grenzknoten: Abzweig, Auslass oder Blatt → Teilstrecke abschliessen.
            if (kids.Count != 1 || node.Kind != DuctNodeKind.Punkt)
            {
                Emit(rootId, nodeIds, edgeIds, length, cumVdot[current], cumAuslaesse[current],
                    dimSignature, nodesById, teilstrecken);

                foreach (var kid in kids)
                    WalkTeilstrecke(rootId, current, kid, nodesById, parent, children,
                        cumVdot, cumAuslaesse, teilstrecken);
                return;
            }

            current = kids[0];
        }
    }

    private static void Emit(
        string rootId,
        List<string> nodeIds, List<string> edgeIds, double length,
        double vdot, int auslaesse, string? dimSignature,
        Dictionary<string, DuctNode> nodesById,
        List<Teilstrecke> teilstrecken)
    {
        if (edgeIds.Count == 0) return;
        teilstrecken.Add(new Teilstrecke(
            Id: $"TS{teilstrecken.Count + 1}",
            FromNodeId: nodeIds[0],
            ToNodeId: nodeIds[^1],
            NodeIds: nodeIds.ToList(),
            EdgeIds: edgeIds.ToList(),
            LengthM: length,
            Vdot_m3h: vdot,
            AuslassCount: auslaesse,
            DimensionSignature: dimSignature,
            // Nur der Festpunkt, von dem aus gerechnet wird. Ein weiterer Festpunkt im selben
            // Netz ist ein gemeldeter Fehler – er darf Stränge und Luftmenge nicht aufteilen.
            StartsAtFestpunkt: nodeIds[0] == rootId));
    }

    /// <summary>Echte 3D-Länge zwischen zwei Knoten [m] (Z zählt mit — Versprünge!).</summary>
    private static double Distance(DuctNode a, DuctNode b)
    {
        var dx = a.X_m - b.X_m;
        var dy = a.Y_m - b.Y_m;
        var dz = a.Z_m - b.Z_m;
        return Math.Sqrt(dx * dx + dy * dy + dz * dz);
    }
}
