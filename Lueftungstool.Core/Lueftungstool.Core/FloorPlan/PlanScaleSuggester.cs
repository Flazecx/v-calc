using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Lueftungstool.Core.FloorPlan;

/// <summary>Ergebnis des Massstab-Auto-Vorschlags aus dem Plankopf.</summary>
/// <param name="UnitScaleToMm">Vorgeschlagener Faktor Zeichnungseinheit → reale mm.</param>
/// <param name="NominalScale">Beschrifteter Massstab (z. B. 50 aus „1:50").</param>
/// <param name="ReductionFactor">Verkleinerungsfaktor des Blatts beim Export (1 = Originalgrösse).</param>
/// <param name="Explanation">Menschlesbare Begründung für die Wizard-Anzeige.</param>
public sealed record PlanScaleSuggestion(
    double UnitScaleToMm,
    int NominalScale,
    double ReductionFactor,
    string Explanation);

/// <summary>
/// Schlägt den effektiven Plan-Massstab aus den Plankopf-Texten vor.
/// <para>
/// Generalprobe-Befund (2026-07): Reale Plan-PDFs werden oft verkleinert exportiert
/// (z. B. 105-cm-Blatt → 105-mm-PDF = Faktor 10). Der beschriftete Massstab („1:50")
/// stimmt dann nicht mit dem effektiven PDF-Massstab (1:500) überein — ohne Hilfe
/// sind alle Flächen um den quadrierten Faktor falsch. Der Plankopf enthält aber
/// beides: den Massstab („Massstab: 1:50") und das Blattformat in cm („105/59.4"),
/// aus dem sich der Verkleinerungsfaktor gegen die tatsächliche Papiergrösse ergibt.
/// </para>
/// </summary>
public static class PlanScaleSuggester
{
    /// <param name="texts">Alle Textlabels des Plans (inkl. Plankopf).</param>
    /// <param name="planWidthUnits">Ausdehnung der Plan-Geometrie in Zeichnungseinheiten (Breite).</param>
    /// <param name="planHeightUnits">Ausdehnung der Plan-Geometrie in Zeichnungseinheiten (Höhe).</param>
    /// <param name="unitToMmOnPaper">mm auf dem Papier je Zeichnungseinheit (PDF: 25.4/72).</param>
    /// <returns>Vorschlag oder <c>null</c>, wenn kein Massstab im Plankopf gefunden wurde.</returns>
    public static PlanScaleSuggestion? Suggest(
        IReadOnlyList<TextLabel2D> texts,
        double planWidthUnits,
        double planHeightUnits,
        double unitToMmOnPaper)
    {
        if (texts.Count == 0 || unitToMmOnPaper <= 0 || planWidthUnits <= 0 || planHeightUnits <= 0)
            return null;

        // 1) Beschrifteter Massstab „1:N" im Plankopf.
        int? nominal = null;
        foreach (var t in texts)
        {
            var m = Regex.Match(t.Content, @"\b1\s*:\s*(\d{1,4})\b");
            if (m.Success
                && int.TryParse(m.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var n)
                && n is >= 1 and <= 2000)
            {
                nominal = n;
                break;
            }
        }
        if (nominal is null) return null;

        // 2) Blattformat „B/H" in cm (Schweizer Plankopf-Konvention, z. B. „105/59.4")
        //    → Verkleinerungsfaktor gegenüber der tatsächlichen Papiergrösse des Exports.
        var paperWmm = planWidthUnits * unitToMmOnPaper;
        var paperHmm = planHeightUnits * unitToMmOnPaper;
        var (pw, ph) = paperWmm >= paperHmm ? (paperWmm, paperHmm) : (paperHmm, paperWmm);

        double reduction = 1.0;
        foreach (var t in texts)
        {
            var m = Regex.Match(t.Content.Trim(), @"^(\d{2,3}(?:[.,]\d+)?)\s*/\s*(\d{2,3}(?:[.,]\d+)?)$");
            if (!m.Success) continue;

            var fw = ParseInv(m.Groups[1].Value) * 10.0; // cm → mm
            var fh = ParseInv(m.Groups[2].Value) * 10.0;
            var (sw, sh) = fw >= fh ? (fw, fh) : (fh, fw);

            var rw = sw / pw;
            var rh = sh / ph;

            // Plausibilität: Verkleinerung 1×..25×, Seitenverhältnisse müssen zusammenpassen.
            if (rw is < 0.4 or > 25) continue;
            if (Math.Abs(rw - rh) / rw > 0.15) continue;

            reduction = (rw + rh) / 2.0;
            break;
        }

        var unitScaleToMm = unitToMmOnPaper * nominal.Value * reduction;
        var effectiveScale = nominal.Value * reduction;

        var explanation = Math.Abs(reduction - 1.0) > 0.05
            ? $"Plankopf: Massstab 1:{nominal}, Blatt {reduction:0.#}× verkleinert exportiert → effektiv ≈ 1:{effectiveScale:0}"
            : $"Plankopf: Massstab 1:{nominal} (Blatt in Originalgrösse)";

        return new PlanScaleSuggestion(unitScaleToMm, nominal.Value, reduction, explanation);
    }

    private static double ParseInv(string s)
        => double.Parse(s.Replace(',', '.'), CultureInfo.InvariantCulture);
}
