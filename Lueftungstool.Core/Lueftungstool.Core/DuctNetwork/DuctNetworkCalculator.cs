using Lueftungstool.Core.PressureLoss;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Lueftungstool.Core.DuctNetwork;

/// <summary>
/// Berechnungs-Vorgaben für das Leitungsnetz. Die ζ-Werte sind eigene Startwerte aus
/// <see cref="ZetaStartwerte"/> – dieselben, die die ζ-Hilfe der Druckverlusttabelle vorschlägt
/// (keine Norm- und keine Herstellerdaten).
/// </summary>
public sealed record DuctCalcOptions
{
    public double AltitudeM { get; init; }
    public double AirTempC { get; init; } = 20.0;

    /// <summary>Rauheit runder Wickelfalzrohre [mm] (Vorschlags-Dimensionen sind rund).</summary>
    public double RoughnessRoundMm { get; init; } = 0.10;

    /// <summary>Rauheit eckiger Blechkanäle [mm] (bei fest eckig dimensionierten Kanten).</summary>
    public double RoughnessRectMm { get; init; } = 0.15;

    /// <summary>ζ-Startwert 90°-Bogen rund (r/d ≈ 1,5).</summary>
    public double ZetaBogen90 { get; init; } = ZetaStartwerte.RohrBogen90;

    /// <summary>ζ-Startwert T-Stück, abzweigender Ast (auf dessen Staudruck bezogen).</summary>
    public double ZetaTAbzweig { get; init; } = ZetaStartwerte.TStueckAbzweig;

    /// <summary>ζ-Startwert T-Stück, gerade durchgehender Ast (auf dessen Staudruck bezogen).</summary>
    public double ZetaTDurchgang { get; init; } = ZetaStartwerte.TStueckDurchgang;

    /// <summary>Pauschaler Enddruckverlust je Endauslass [Pa] (Richtwert, herstellerabhängig).</summary>
    public double AuslassDpPa { get; init; } = 30.0;

    /// <summary>Richtungswechsel ab diesem Winkel [°] zählt als Bogen.</summary>
    public double CornerAngleDeg { get; init; } = 30.0;

    /// <summary>
    /// R-Wert-Grenze [Pa/m] für den Dimensionsvorschlag: liegt die Reibung über
    /// dem Limit, wird auf die nächstgrössere Rohr-Dimension hochdimensioniert
    /// (wirkt nur auf nicht fest dimensionierte Strecken).
    /// </summary>
    public double MaxRPaPerM { get; init; } = 1.0;
}

/// <summary>Berechnete Teilstrecke: Dimension, Geschwindigkeit, Druckverluste.</summary>
public sealed record TeilstreckeCalc(
    Teilstrecke Teilstrecke,
    double DiameterM,
    double AreaM2,
    bool IsFixedDimension,
    double VelocityMps,
    double VelocityMaxMps,
    double R_PaPerM,
    double DpReibungPa,
    int BogenCount,
    double ZetaSum,
    double DpZetaPa,
    double DpAuslassPa,
    double DpTotalPa)
{
    public bool VelocityExceeded => VelocityMaxMps > 0 && VelocityMps > VelocityMaxMps;

    /// <summary>Wie die Strecke an einem T-Stück beginnt; darin steckt der Anteil am Σζ.</summary>
    public TStueckArt TStueck { get; init; } = TStueckArt.Keines;
}

/// <summary>Beginn einer Teilstrecke an einem T-Stück.</summary>
public enum TStueckArt
{
    /// <summary>Die Strecke beginnt nicht an einem T-Stück.</summary>
    Keines,
    /// <summary>Die Luft strömt gerade durch das T-Stück weiter.</summary>
    Durchgang,
    /// <summary>Die Luft biegt im T-Stück ab.</summary>
    Abzweig,
}

/// <summary>
/// Ein Strömungsweg vom Festpunkt zu einem Auslass. <see cref="AuslassDpPa"/> ist der
/// Druckverlust eines Auslasses, der mitten in der Leitung sitzt: Er gehört nur zu diesem
/// Strang und steckt deshalb in keiner Teilstrecke (bei einem Auslass am Leitungsende 0).
/// </summary>
public sealed record StrangResult(
    string RootNodeId,
    string AuslassNodeId,
    string? AuslassLabel,
    IReadOnlyList<string> TeilstreckenIds,
    double DpPa,
    bool IsMassgebend,
    double AbgleichDpPa,
    double AuslassDpPa = 0);

/// <summary>Gesamtergebnis der Netz-Berechnung.</summary>
public sealed record DuctCalcResult(
    IReadOnlyList<TeilstreckeCalc> Teilstrecken,
    IReadOnlyList<StrangResult> Straenge,
    double MaxDpPa);

/// <summary>
/// Physik über dem <see cref="DuctRouteGraph"/>-Ergebnis:
/// Dimensionsvorschlag je Teilstrecke (Reihe der Wickelfalzrohre nach v_max-Richtwert; feste
/// Kanten-Dimensionen werden respektiert), Reibungs- und Einzelwiderstands-Δp
/// (Bögen aus der Geometrie, T-Stück am Strecken-Anfang als Durchgang oder Abzweig, Auslass pauschal),
/// Strang-Δp je Auslass, <b>massgebender Strang</b> je Festpunkt und Abgleich-Δp
/// für alle übrigen Stränge.
/// </summary>
public static class DuctNetworkCalculator
{
    public static DuctCalcResult Calculate(
        DuctNetworkModel network,
        DuctRouteResult route,
        DuctCalcOptions? options = null)
    {
        var opts = options ?? new DuctCalcOptions();

        var rho = DuctPressureLoss.AirDensityKgPerM3(opts.AltitudeM, opts.AirTempC);
        var nuM2s = DuctPressureLoss.KinematicViscosityMm2s(opts.AltitudeM, opts.AirTempC) * 1e-6;

        var nodesById = network.Nodes.ToDictionary(n => n.Id);
        var edgesById = network.Edges.ToDictionary(e => e.Id);

        // Knotengrad (für T-Abzweig-Erkennung und Endauslass-Prüfung).
        var degree = network.Nodes.ToDictionary(n => n.Id, _ => 0);
        foreach (var e in network.Edges)
        {
            if (degree.ContainsKey(e.FromNodeId)) degree[e.FromNodeId]++;
            if (degree.ContainsKey(e.ToNodeId)) degree[e.ToNodeId]++;
        }

        // Die Teilstrecke, die an einem Knoten ankommt (Baum: höchstens eine)
        var zulauf = new Dictionary<string, Teilstrecke>();
        foreach (var ts in route.Teilstrecken)
            zulauf.TryAdd(ts.ToNodeId, ts);

        var calcs = new List<TeilstreckeCalc>();
        foreach (var ts in route.Teilstrecken)
            calcs.Add(CalcTeilstrecke(ts, nodesById, edgesById, degree, zulauf, rho, nuM2s, opts));

        var straenge = BuildStraenge(calcs, nodesById, degree, opts);
        var maxDp = straenge.Count > 0 ? straenge.Max(s => s.DpPa) : 0;

        return new DuctCalcResult(calcs, straenge, maxDp);
    }

    private static TeilstreckeCalc CalcTeilstrecke(
        Teilstrecke ts,
        Dictionary<string, DuctNode> nodesById,
        Dictionary<string, DuctEdge> edgesById,
        Dictionary<string, int> degree,
        Dictionary<string, Teilstrecke> zulauf,
        double rho,
        double nuM2s,
        DuctCalcOptions opts)
    {
        var vMax = DuctPressureLoss.VelocityMaxMps(ts.Vdot_m3h);

        // Dimension: feste Kanten-Dimension respektieren, sonst runder Vorschlag nach v_max.
        double area, dh, diameter, roughness;
        bool isFixed = false;
        var firstEdge = ts.EdgeIds.Count > 0 && edgesById.TryGetValue(ts.EdgeIds[0], out var fe)
            ? fe : null;

        if (firstEdge?.DiameterM is { } dFix && dFix > 0)
        {
            isFixed = true;
            diameter = dFix;
            area = Math.PI * dFix * dFix / 4.0;
            dh = dFix;
            roughness = opts.RoughnessRoundMm;
        }
        else if (firstEdge is { WidthM: { } w and > 0, HeightM: { } h and > 0 })
        {
            isFixed = true;
            area = w * h;
            dh = 4.0 * area / (2.0 * w + 2.0 * h);
            diameter = 0; // eckig
            roughness = opts.RoughnessRectMm;
        }
        else
        {
            var proposal = ts.Vdot_m3h > 0 && vMax > 0
                ? DuctSizing.SuggestCircular(ts.Vdot_m3h, vMax)
                : null;
            diameter = proposal?.DiameterM ?? 0;
            area = proposal?.ActualAreaM2 ?? 0;
            dh = diameter;
            roughness = opts.RoughnessRoundMm;

            // Redimensionierung: liegt R über dem Grenzwert, nächstgrössere
            // Rohr-Dimension nehmen, bis die Grenze eingehalten ist oder die Reihe endet.
            while (diameter > 0
                   && ComputeR(ts.Vdot_m3h, area, dh, roughness, rho, nuM2s) > opts.MaxRPaPerM)
            {
                var nextMm = DuctSizing.StandardDiametersMm
                    .FirstOrDefault(mm => mm / 1000.0 > diameter + 1e-9);
                if (nextMm == 0) break;
                diameter = nextMm / 1000.0;
                area = Math.PI * diameter * diameter / 4.0;
                dh = diameter;
            }
        }

        // Einzelwiderstände: Bögen aus der Geometrie und das T-Stück am Strecken-Anfang.
        var bogen = CountBends(ts.NodeIds, nodesById, opts.CornerAngleDeg);

        // Richtungswechsel am Anfang der Strecke gegenüber der Strecke, die dort ankommt
        // (null: keine ankommende Strecke – Festpunkt – oder Richtung nicht bestimmbar).
        var knick = AnfangsWinkelDeg(ts, zulauf, nodesById);
        // Abzweig: drei oder mehr Leitungen an einem Knoten – am Festpunkt schon zwei, denn dort
        // kommt die Luft von aussen (Steigzone, Gerät) und teilt sich auf.
        var startsAtJunction = degree.TryGetValue(ts.FromNodeId, out var dFrom)
                               && (dFrom >= 3 || (ts.StartsAtFestpunkt && dFrom >= 2));

        var tStueck = TStueckArt.Keines;
        if (startsAtJunction)
        {
            // Gerade weiter: Durchgang. Abbiegend oder ohne ankommende Strecke: Abzweig.
            tStueck = knick is { } gerade && gerade <= opts.CornerAngleDeg
                ? TStueckArt.Durchgang
                : TStueckArt.Abzweig;
        }
        else if (knick is { } winkel && winkel > opts.CornerAngleDeg)
        {
            // Knick an einer Streckengrenze ohne Abzweig (Auslass in der Leitung,
            // Dimensionswechsel): zählt als Bogen dieser Strecke.
            bogen++;
        }

        var zeta = bogen * opts.ZetaBogen90 + tStueck switch
        {
            TStueckArt.Abzweig => opts.ZetaTAbzweig,
            TStueckArt.Durchgang => opts.ZetaTDurchgang,
            _ => 0.0,
        };

        // Die Rechnung der Strecke steht an einer Stelle im Rechenkern (wie die Druckverlust-Tabelle)
        var strecke = DuctPressureLoss.CalcSegment(
            ts.Vdot_m3h, area, dh, ts.LengthM, zeta, roughness, rho, nuM2s);
        var velocity = strecke.VelocityMps;
        var rPaPerM = strecke.R_PaPerM;
        var dpReibung = strecke.DpReibungPa;
        var dpZeta = strecke.DpEinzelPa;

        // Endauslass: pauschaler Richtwert (nur echtes Leitungsende).
        var toNode = nodesById.GetValueOrDefault(ts.ToNodeId);
        var dpAuslass = toNode?.Kind == DuctNodeKind.Auslass
                        && degree.GetValueOrDefault(ts.ToNodeId) == 1
            ? opts.AuslassDpPa : 0;

        return new TeilstreckeCalc(
            Teilstrecke: ts,
            DiameterM: diameter,
            AreaM2: area,
            IsFixedDimension: isFixed,
            VelocityMps: velocity,
            VelocityMaxMps: vMax,
            R_PaPerM: rPaPerM,
            DpReibungPa: dpReibung,
            BogenCount: bogen,
            ZetaSum: zeta,
            DpZetaPa: dpZeta,
            DpAuslassPa: dpAuslass,
            DpTotalPa: dpReibung + dpZeta + dpAuslass)
        {
            TStueck = tStueck,
        };
    }

    /// <summary>Reibungs-R [Pa/m] für einen Kandidaten-Querschnitt.</summary>
    private static double ComputeR(
        double vdotM3h, double areaM2, double dhM, double roughnessMm, double rho, double nuM2s)
        => DuctPressureLoss.CalcSegment(vdotM3h, areaM2, dhM, 0, 0, roughnessMm, rho, nuM2s).R_PaPerM;

    /// <summary>Richtungswechsel entlang des Teilstrecken-Pfads (3D — Versprünge zählen).</summary>
    private static int CountBends(
        IReadOnlyList<string> nodeIds,
        Dictionary<string, DuctNode> nodesById,
        double cornerAngleDeg)
    {
        int bends = 0;
        for (int i = 1; i < nodeIds.Count - 1; i++)
        {
            if (!nodesById.TryGetValue(nodeIds[i - 1], out var a)
                || !nodesById.TryGetValue(nodeIds[i], out var b)
                || !nodesById.TryGetValue(nodeIds[i + 1], out var c)) continue;

            if (WinkelDeg(a, b, c) is { } angle && angle > cornerAngleDeg) bends++;
        }
        return bends;
    }

    /// <summary>
    /// Richtungswechsel im Punkt <paramref name="b"/> auf dem Weg a → b → c in Grad
    /// (0 = gerade weiter); null, wenn eine der beiden Strecken keine Länge hat.
    /// </summary>
    private static double? WinkelDeg(DuctNode a, DuctNode b, DuctNode c)
    {
        var v1 = (X: b.X_m - a.X_m, Y: b.Y_m - a.Y_m, Z: b.Z_m - a.Z_m);
        var v2 = (X: c.X_m - b.X_m, Y: c.Y_m - b.Y_m, Z: c.Z_m - b.Z_m);
        var l1 = Math.Sqrt(v1.X * v1.X + v1.Y * v1.Y + v1.Z * v1.Z);
        var l2 = Math.Sqrt(v2.X * v2.X + v2.Y * v2.Y + v2.Z * v2.Z);
        if (l1 < 1e-9 || l2 < 1e-9) return null;

        var cos = (v1.X * v2.X + v1.Y * v2.Y + v1.Z * v2.Z) / (l1 * l2);
        return Math.Acos(Math.Clamp(cos, -1, 1)) * 180.0 / Math.PI;
    }

    /// <summary>
    /// Richtungswechsel am Anfang einer Teilstrecke: zwischen dem letzten Stück der Strecke,
    /// die an ihrem Anfangsknoten ankommt, und ihrem eigenen ersten Stück. null ohne
    /// ankommende Strecke (die Teilstrecke beginnt am Festpunkt).
    /// </summary>
    private static double? AnfangsWinkelDeg(
        Teilstrecke ts,
        Dictionary<string, Teilstrecke> zulauf,
        Dictionary<string, DuctNode> nodesById)
    {
        if (ts.NodeIds.Count < 2) return null;
        if (!zulauf.TryGetValue(ts.FromNodeId, out var vorher) || vorher.NodeIds.Count < 2) return null;

        if (!nodesById.TryGetValue(vorher.NodeIds[^2], out var a)
            || !nodesById.TryGetValue(ts.NodeIds[0], out var b)
            || !nodesById.TryGetValue(ts.NodeIds[1], out var c)) return null;

        return WinkelDeg(a, b, c);
    }

    /// <summary>
    /// Stränge (Festpunkt → Auslass) aus den Teilstrecken verketten; massgebender Strang und
    /// Abgleich-Δp je Festpunkt (Komponente) bestimmen. Jeder Auslass bekommt seinen Strang –
    /// auch einer, hinter dem die Leitung weitergeht.
    /// </summary>
    private static List<StrangResult> BuildStraenge(
        List<TeilstreckeCalc> calcs,
        Dictionary<string, DuctNode> nodesById,
        Dictionary<string, int> degree,
        DuctCalcOptions opts)
    {
        // Jede Teilstrecke endet an einem eindeutigen Knoten (Baum) → Index über ToNodeId.
        var byToNode = calcs.ToDictionary(c => c.Teilstrecke.ToNodeId);

        var raw = new List<(string Root, string Auslass, string? Label, List<string> Ids, double Dp, double DpAuslass)>();

        foreach (var leaf in calcs.Where(c =>
                     nodesById.GetValueOrDefault(c.Teilstrecke.ToNodeId)?.Kind == DuctNodeKind.Auslass))
        {
            // Am Leitungsende steckt der Auslass in der letzten Teilstrecke. Sitzt er mitten in
            // der Leitung, strömt die Luft der dahinterliegenden Auslässe an ihm vorbei: Sein
            // Druckverlust gehört dann nur zu seinem eigenen Strang.
            var inDerLeitung = degree.GetValueOrDefault(leaf.Teilstrecke.ToNodeId) > 1;
            var dpAuslass = inDerLeitung ? Math.Max(0.0, opts.AuslassDpPa) : 0.0;

            var ids = new List<string>();
            double dp = dpAuslass;
            var current = leaf;
            string root;
            while (true)
            {
                ids.Add(current.Teilstrecke.Id);
                dp += current.DpTotalPa;
                if (current.Teilstrecke.StartsAtFestpunkt)
                {
                    root = current.Teilstrecke.FromNodeId;
                    break;
                }
                if (!byToNode.TryGetValue(current.Teilstrecke.FromNodeId, out var parent))
                {
                    root = current.Teilstrecke.FromNodeId; // defensiv (sollte im Baum nicht passieren)
                    break;
                }
                current = parent;
            }
            ids.Reverse();

            var auslassNode = nodesById.GetValueOrDefault(leaf.Teilstrecke.ToNodeId);
            raw.Add((root, leaf.Teilstrecke.ToNodeId, auslassNode?.Label, ids, dp, dpAuslass));
        }

        // Abgleich je Festpunkt-Komponente (nicht über getrennte Netze hinweg drosseln).
        var results = new List<StrangResult>();
        foreach (var group in raw.GroupBy(s => s.Root))
        {
            var max = group.Max(s => s.Dp);
            bool massgebendVergeben = false;

            // Bei gleichem Druckverlust ist der Strang bis zum Leitungsende massgebend
            foreach (var s in group.OrderByDescending(x => x.Dp).ThenBy(x => x.DpAuslass > 0))
            {
                var istMassgebend = !massgebendVergeben && Math.Abs(s.Dp - max) < 1e-9;
                massgebendVergeben |= istMassgebend;
                results.Add(new StrangResult(
                    RootNodeId: s.Root,
                    AuslassNodeId: s.Auslass,
                    AuslassLabel: s.Label,
                    TeilstreckenIds: s.Ids,
                    DpPa: s.Dp,
                    IsMassgebend: istMassgebend,
                    AbgleichDpPa: Math.Max(0, max - s.Dp),
                    AuslassDpPa: s.DpAuslass));
            }
        }
        return results;
    }
}
