using Lueftungstool.Core.Domain;
using Lueftungstool.Core.PressureLoss;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Lueftungstool.Core.DuctNetwork;

/// <summary>
/// Eine Zeile für die Druckverlust-Tabelle, abgeleitet aus einer Teilstrecke des
/// Leitungsnetzes (Rohr/Kanal mit Länge und Σζ) oder aus dem Endauslass (Einzelverlust).
/// </summary>
public sealed record DuctTransferRow(
    DuctItemType ItemType,
    string Label,
    double Vdot_m3h,
    double DiameterM,
    double WidthM,
    double HeightM,
    double LengthM,
    double RoughnessMm,
    double ZetaSum,
    double DeviceDpPa);

/// <summary>
/// Übergabe Leitungsnetz → Druckverlust-Tabelle: der <b>massgebende Strang</b> des Netzes
/// als Zeilen. Die Tabelle rechnet diese Zeilen mit ihren eigenen Formeln nach; bei
/// gleichem Luftzustand ergibt sich derselbe Druckverlust wie im Leitungsnetz.
///
/// Die Übergabe ist eine reine Umformung ohne Nebenwirkung – ausgelöst wird sie bewusst
/// von Hand, das Leitungsnetz schreibt nie von selbst in die Tabelle.
/// </summary>
public static class DuctNetworkTransfer
{
    /// <summary>Kennzeichnung am Anfang der Bezeichnung jeder übergebenen Zeile.</summary>
    public const string LabelPrefix = "Leitungsnetz";

    /// <summary>
    /// Massgebender Strang des Netzes als Tabellenzeilen. Bei mehreren Festpunkten zählt
    /// der Strang mit dem grössten Druckverlust. Reihenfolge in Strömungsrichtung:
    /// Zuluft vom Festpunkt zum Auslass, Abluft vom Durchlass zum Festpunkt.
    /// Leer, wenn das Netz keinen durchgehenden Strang hat.
    /// </summary>
    public static IReadOnlyList<DuctTransferRow> BuildRows(
        DuctNetworkModel network,
        DuctCalcResult calc,
        DuctCalcOptions? options = null)
    {
        var opts = options ?? new DuctCalcOptions();

        var strang = calc.Straenge
            .Where(s => s.IsMassgebend)
            .OrderByDescending(s => s.DpPa)
            .FirstOrDefault();
        if (strang is null) return Array.Empty<DuctTransferRow>();

        var calcById = calc.Teilstrecken.ToDictionary(c => c.Teilstrecke.Id);
        var edgesById = network.Edges.ToDictionary(e => e.Id);

        var rows = new List<DuctTransferRow>();
        foreach (var tsId in strang.TeilstreckenIds)
        {
            if (!calcById.TryGetValue(tsId, out var c)) continue;
            var ts = c.Teilstrecke;

            // Rund: Vorschlag der Berechnung oder fester Durchmesser.
            // Eckig: nur bei fest eckig dimensionierter Kante (dann ist der Durchmesser 0).
            double width = 0, height = 0;
            if (c.DiameterM <= 0)
            {
                var edge = ts.EdgeIds.Count > 0 ? edgesById.GetValueOrDefault(ts.EdgeIds[0]) : null;
                width = edge?.WidthM ?? 0;
                height = edge?.HeightM ?? 0;
                if (width <= 0 || height <= 0) continue;     // keine Dimension → keine Zeile
            }
            var isRect = c.DiameterM <= 0;

            rows.Add(new DuctTransferRow(
                ItemType: isRect ? DuctItemType.Kanal : DuctItemType.Rohr,
                Label: BuildLabel(ts.Id, c),
                Vdot_m3h: ts.Vdot_m3h,
                DiameterM: isRect ? 0 : c.DiameterM,
                WidthM: width,
                HeightM: height,
                LengthM: ts.LengthM,
                RoughnessMm: isRect ? opts.RoughnessRectMm : opts.RoughnessRoundMm,
                ZetaSum: c.ZetaSum,
                DeviceDpPa: 0));

            if (c.DpAuslassPa > 0)
            {
                var name = string.IsNullOrWhiteSpace(strang.AuslassLabel)
                    ? "Auslass"
                    : strang.AuslassLabel!.Trim();
                rows.Add(new DuctTransferRow(
                    ItemType: DuctItemType.Geraet,
                    Label: $"{LabelPrefix} · {name}",
                    Vdot_m3h: ts.Vdot_m3h,
                    DiameterM: 0,
                    WidthM: 0,
                    HeightM: 0,
                    LengthM: 0,
                    RoughnessMm: 0,
                    ZetaSum: 0,
                    DeviceDpPa: c.DpAuslassPa));
            }
        }

        // Auslass mitten in der Leitung: Sein Druckverlust steckt in keiner Teilstrecke
        if (strang.AuslassDpPa > 0)
        {
            var auslass = network.Nodes.FirstOrDefault(n => n.Id == strang.AuslassNodeId);
            var name = string.IsNullOrWhiteSpace(strang.AuslassLabel) ? "Auslass" : strang.AuslassLabel!.Trim();
            rows.Add(new DuctTransferRow(
                ItemType: DuctItemType.Geraet,
                Label: $"{LabelPrefix} · {name}",
                Vdot_m3h: Math.Max(0.0, auslass?.Vdot_m3h ?? 0.0),
                DiameterM: 0,
                WidthM: 0,
                HeightM: 0,
                LengthM: 0,
                RoughnessMm: 0,
                ZetaSum: 0,
                DeviceDpPa: strang.AuslassDpPa));
        }

        if (network.Medium is Medium.Abluft or Medium.Fortluft)
            rows.Reverse();

        return rows;
    }

    /// <summary>Bezeichnung mit Herkunft und dem, was im Σζ der Zeile steckt.</summary>
    private static string BuildLabel(string teilstreckeId, TeilstreckeCalc c)
    {
        var parts = new List<string>();
        if (c.BogenCount > 0)
            parts.Add(c.BogenCount == 1 ? "1 Bogen" : $"{c.BogenCount} Bögen");

        // Das T-Stück am Streckenanfang: gerade durchströmt oder abzweigend
        if (c.TStueck == TStueckArt.Abzweig) parts.Add("T-Abzweig");
        else if (c.TStueck == TStueckArt.Durchgang) parts.Add("T-Durchgang");

        return parts.Count == 0
            ? $"{LabelPrefix} · {teilstreckeId}"
            : $"{LabelPrefix} · {teilstreckeId} ({string.Join(", ", parts)})";
    }
}
