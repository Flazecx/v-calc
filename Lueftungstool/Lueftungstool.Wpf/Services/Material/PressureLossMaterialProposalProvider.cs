using Lueftungstool.Core.PressureLoss;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.ViewModels;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Lueftungstool.Wpf.Services.Material;

/// <summary>
/// Leitungen aus der Druckverlusttabelle für den Materialauszug: Länge je Material und
/// Dimension, dazu die Oberfläche (Umfang × Länge). Rechteckkanäle und Rohre zählen beide;
/// Gerätezeilen und Zeilen ohne Länge sind keine Leitungen. Formstücke stecken in der Tabelle
/// im Σζ und lassen sich daraus nicht zählen.
///
/// Note: These are PROPOSALS, not the single source of truth. Pressure-loss data
/// suggests material requirements, but the material domain is independent.
/// </summary>
public sealed class PressureLossMaterialProposalProvider : IMaterialPositionProvider
{
    /// <summary>Kennung der Summenzeile (steht im Materialauszug am Schluss ihrer Kategorie).</summary>
    public const string SummenReferenz = "aggregate_duct_area";

    public IReadOnlyList<MaterialPosition> GenerateMaterialPositions(MaterialGenerationContext context)
    {
        var positions = new List<MaterialPosition>();

        // Collect all duct segments (supply + exhaust). Eine Luftseite, die es in der
        // Anlagenart nicht gibt (nur Zuluft / nur Abluft), liefert kein Material.
        // Zeilen, die aus dem Leitungsnetz übernommen sind, zählt das Leitungsnetz-Aufmass
        // (dort steht das ganze Netz, hier nur der massgebende Strang) – sonst wären sie doppelt.
        var ductLoss = context.Schema.DuctLoss;
        var supplyRows = ductLoss.HasSupply
            ? ductLoss.SupplySegments.Where(s => !(context.ZuluftAusLeitungsnetz && s.IsFromLeitungsnetz))
            : Enumerable.Empty<DuctSegmentViewModel>();
        var exhaustRows = ductLoss.HasExhaust
            ? ductLoss.ExhaustSegments.Where(s => !(context.AbluftAusLeitungsnetz && s.IsFromLeitungsnetz))
            : Enumerable.Empty<DuctSegmentViewModel>();
        var leitungen = supplyRows
            .Concat(exhaustRows)
            .Where(s => s.ItemType != DuctItemType.Geraet && s.LengthM > 0)
            .Select(Leitung.Aus)
            .ToList();

        // Gruppe = Material und Dimension. Die Form bestimmt die Zeilenart (Kanal / Rohr), nicht
        // ein stehengebliebener Wert im Feld der anderen Form.
        var gruppen = leitungen
            .GroupBy(l => (l.Material, l.Rund, l.Dmm, l.Bmm, l.Hmm))
            .OrderBy(g => g.Key.Material, StringComparer.CurrentCulture)
            .ThenBy(g => g.First().OhneDimension)            // ohne Dimension zuletzt
            .ThenBy(g => !g.Key.Rund)                         // rund vor eckig
            .ThenBy(g => g.Key.Dmm).ThenBy(g => g.Key.Bmm).ThenBy(g => g.Key.Hmm);

        foreach (var grp in gruppen)
        {
            var erste = grp.First();
            var totalLength = grp.Sum(l => l.LengthM);
            var totalArea = grp.Sum(l => l.OberflaecheM2);

            var dimLabel = erste.OhneDimension ? null
                : grp.Key.Rund ? $"Ø {grp.Key.Dmm} mm"
                : $"{grp.Key.Bmm}×{grp.Key.Hmm} mm";

            positions.Add(new MaterialPosition
            {
                SourceType = MaterialSourceType.DerivedFromPressureLoss,
                SourceReference = erste.Label,       // erste Zeile der Gruppe als Herkunftsangabe
                Category = "Kanal",
                SubCategory = grp.Key.Material,
                Designation = dimLabel is null ? $"{grp.Key.Material} ohne Dimension" : $"{grp.Key.Material} {dimLabel}",
                Quantity = totalLength,
                Unit = "m",
                DimensionText = dimLabel,
                Remarks = totalArea > 0 ? $"Oberfläche: {Zahl(totalArea)} m²" : null,
                AnlageId = context.AnlageId
            });
        }

        // Summe der Oberflächen als eigene Position
        var totalDuctArea = leitungen.Sum(l => l.OberflaecheM2);
        if (totalDuctArea > 0)
        {
            positions.Add(new MaterialPosition
            {
                SourceType = MaterialSourceType.DerivedFromPressureLoss,
                SourceReference = SummenReferenz,
                Category = "Kanal",
                SubCategory = "Gesamt",
                Designation = "Oberfläche Luftleitungen gesamt",
                Quantity = totalDuctArea,
                Unit = "m²",
                Remarks = "Leitungen der Druckverlusttabelle, ohne Formstücke",
                AnlageId = context.AnlageId
            });
        }

        return positions;
    }

    /// <summary>
    /// Oberfläche einer Leitung [m²]: Umfang × Länge. Rohr π·d·L, Kanal 2·(b+h)·L; ohne
    /// vollständige Dimension 0.
    /// </summary>
    public static double OberflaecheM2(DuctItemType typ, double diameterM, double widthM, double heightM, double lengthM)
    {
        if (lengthM <= 0) return 0.0;
        return typ switch
        {
            DuctItemType.Rohr => diameterM > 0 ? Math.PI * diameterM * lengthM : 0.0,
            DuctItemType.Kanal => widthM > 0 && heightM > 0 ? 2.0 * (widthM + heightM) * lengthM : 0.0,
            _ => 0.0,
        };
    }

    private static string Zahl(double wert) => wert.ToString("0.00", CultureInfo.InvariantCulture);

    /// <summary>Eine Leitungszeile der Tabelle, auf ganze Millimeter gebracht.</summary>
    private sealed record Leitung(
        string Material, bool Rund, int Dmm, int Bmm, int Hmm,
        double LengthM, double OberflaecheM2, string? Label)
    {
        public bool OhneDimension => Rund ? Dmm <= 0 : Bmm <= 0 || Hmm <= 0;

        public static Leitung Aus(DuctSegmentViewModel s)
        {
            var rund = s.ItemType == DuctItemType.Rohr;
            return new Leitung(
                Material: string.IsNullOrWhiteSpace(s.Material) ? "Luftleitung" : s.Material.Trim(),
                Rund: rund,
                // Nur die Felder der eigenen Form zählen; die der anderen Form sind in der
                // Tabelle gesperrt und können einen alten Wert tragen.
                Dmm: rund ? Mm(s.DiameterM) : 0,
                Bmm: rund ? 0 : Mm(s.WidthM),
                Hmm: rund ? 0 : Mm(s.HeightM),
                LengthM: s.LengthM,
                OberflaecheM2: PressureLossMaterialProposalProvider.OberflaecheM2(
                    s.ItemType, s.DiameterM, s.WidthM, s.HeightM, s.LengthM),
                Label: s.Label);
        }

        private static int Mm(double meter) => meter > 0 ? (int)Math.Round(meter * 1000.0) : 0;
    }
}
