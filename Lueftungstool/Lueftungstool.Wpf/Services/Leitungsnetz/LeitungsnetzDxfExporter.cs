using IxMilia.Dxf;
using IxMilia.Dxf.Entities;
using Lueftungstool.Core.DuctNetwork;
using System.Collections.Generic;
using System.Linq;

namespace Lueftungstool.Wpf.Services.Leitungsnetz;

/// <summary>
/// Exportiert das 1-Strich-Leitungsnetz als DXF: Leitungen als 3D-Linien
/// (Koordinaten in mm, Z = Montagehöhe), Auslässe als Kreis + Beschriftung,
/// Festpunkte als grösserer Kreis. Layer je Medium (ZUL rot, ABL gelb —
/// DXF-Farbindizes 1/2, konsistent zu den Schema-Farben).
/// </summary>
public static class LeitungsnetzDxfExporter
{
    public const string LayerZul = "LN-ZUL";
    public const string LayerAbl = "LN-ABL";
    public const string LayerAuslass = "LN-AUSLASS";
    public const string LayerFestpunkt = "LN-FESTPUNKT";
    public const string LayerText = "LN-TEXT";
    public const string LayerDurchbruch = "LN-DURCHBRUCH";

    private const double AuslassRadiusMm = 100;
    private const double FestpunktRadiusMm = 150;
    private const double TextHeightMm = 120;

    public static DxfFile Build(
        DuctNetworkModel zuluft,
        DuctNetworkModel abluft,
        IReadOnlyList<Durchbruch>? durchbrueche = null)
    {
        var dxf = new DxfFile();

        dxf.Layers.Add(new DxfLayer(LayerZul) { Color = DxfColor.FromIndex(1) });   // rot
        dxf.Layers.Add(new DxfLayer(LayerAbl) { Color = DxfColor.FromIndex(2) });   // gelb
        dxf.Layers.Add(new DxfLayer(LayerAuslass) { Color = DxfColor.FromIndex(5) });
        dxf.Layers.Add(new DxfLayer(LayerFestpunkt) { Color = DxfColor.FromIndex(8) });
        dxf.Layers.Add(new DxfLayer(LayerText) { Color = DxfColor.FromIndex(7) });
        dxf.Layers.Add(new DxfLayer(LayerDurchbruch) { Color = DxfColor.FromIndex(6) }); // magenta

        AddNetwork(dxf, zuluft, LayerZul);
        AddNetwork(dxf, abluft, LayerAbl);

        foreach (var db in durchbrueche ?? new List<Durchbruch>())
        {
            var center = new DxfPoint(db.X_m * 1000, db.Y_m * 1000, db.Z_m * 1000);
            // Ohne Dimension der Leitung ist die Grösse offen: nur die Lage beschriften
            if (db.OpeningDiameterM > 0)
                dxf.Entities.Add(new DxfCircle(center, db.OpeningDiameterM * 500)
                { Layer = LayerDurchbruch });
            var tPos = new DxfPoint(center.X + 200, center.Y + 200, center.Z);
            dxf.Entities.Add(new DxfText(
                tPos, TextHeightMm,
                db.OpeningDiameterM > 0
                    ? $"DB Ø{db.OpeningDiameterM * 1000:0} ({db.Medium})"
                    : $"DB Grösse offen ({db.Medium})")
            { Layer = LayerDurchbruch });
        }

        return dxf;
    }

    private static void AddNetwork(DxfFile dxf, DuctNetworkModel net, string lineLayer)
    {
        var nodesById = net.Nodes.ToDictionary(n => n.Id);

        foreach (var e in net.Edges)
        {
            if (!nodesById.TryGetValue(e.FromNodeId, out var a)
                || !nodesById.TryGetValue(e.ToNodeId, out var b)) continue;

            dxf.Entities.Add(new DxfLine(ToMm(a), ToMm(b)) { Layer = lineLayer });
        }

        foreach (var n in net.Nodes)
        {
            switch (n.Kind)
            {
                case DuctNodeKind.Auslass:
                    dxf.Entities.Add(new DxfCircle(ToMm(n), AuslassRadiusMm) { Layer = LayerAuslass });
                    AddLabel(dxf, n, $"{n.Label ?? "Auslass"} {n.Vdot_m3h:0} m³/h");
                    break;

                case DuctNodeKind.Festpunkt:
                    dxf.Entities.Add(new DxfCircle(ToMm(n), FestpunktRadiusMm) { Layer = LayerFestpunkt });
                    AddLabel(dxf, n, n.Label ?? "Festpunkt");
                    break;
            }
        }
    }

    private static void AddLabel(DxfFile dxf, DuctNode n, string text)
    {
        var pos = new DxfPoint(
            n.X_m * 1000 + AuslassRadiusMm * 1.5,
            n.Y_m * 1000 + AuslassRadiusMm * 1.5,
            n.Z_m * 1000);
        dxf.Entities.Add(new DxfText(pos, TextHeightMm, text) { Layer = LayerText });
    }

    private static DxfPoint ToMm(DuctNode n) => new(n.X_m * 1000, n.Y_m * 1000, n.Z_m * 1000);
}
