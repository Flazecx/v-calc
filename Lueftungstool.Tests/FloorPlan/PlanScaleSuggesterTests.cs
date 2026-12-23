using Lueftungstool.Core.FloorPlan;
using System.Collections.Generic;

namespace Lueftungstool.Tests.FloorPlan;

/// <summary>
/// Massstab-Auto-Vorschlag aus dem Plankopf (Generalprobe-Befund 2026-07):
/// Reale Plan-PDFs werden oft verkleinert exportiert — der beschriftete Massstab
/// („1:50") plus Blattformat („105/59.4" cm) gegen die tatsächliche PDF-Grösse
/// ergibt den effektiven Massstab (dort: 1:500), den kein Nutzer erraten würde.
/// </summary>
public class PlanScaleSuggesterTests
{
    private const double PointToMm = 25.4 / 72.0;

    private static TextLabel2D T(string content) => new(0, 0, content, 2.5, "PDF");

    [Fact]
    public void RealerPruefungsplan_ErkenntVerkleinertesBlatt_EffektivEinsZuFuenfhundert()
    {
        // Exakter Fall der Abschlussprüfungs-Pläne: Plankopf sagt 1:50 auf
        // 105/59.4-cm-Blatt, das PDF ist aber nur 298×168 pt (= 105×59 mm) gross.
        var texts = new List<TextLabel2D>
        {
            T("Massstab:"), T("1:50"), T("Format:"), T("105/59.4"), T("Lüftung"),
        };

        var s = PlanScaleSuggester.Suggest(texts, 298, 168, PointToMm);

        Assert.NotNull(s);
        Assert.Equal(50, s!.NominalScale);
        Assert.InRange(s.ReductionFactor, 9.5, 10.5);            // Blatt 10× verkleinert
        Assert.InRange(s.UnitScaleToMm, 165, 190);               // ≈ 0.353 × 50 × 10
        Assert.Contains("1:50", s.Explanation);
        Assert.Contains("effektiv", s.Explanation);
    }

    [Fact]
    public void BlattInOriginalgroesse_NimmtNominalenMassstab()
    {
        // A3 quer (420×297 mm) in Originalgrösse: 1190×842 pt, Plankopf 1:100, Format 42/29.7.
        var texts = new List<TextLabel2D> { T("1:100"), T("42/29.7") };

        var s = PlanScaleSuggester.Suggest(texts, 1190, 842, PointToMm);

        Assert.NotNull(s);
        Assert.Equal(100, s!.NominalScale);
        Assert.InRange(s.ReductionFactor, 0.95, 1.05);
        Assert.InRange(s.UnitScaleToMm, 33, 38); // ≈ 0.353 × 100
        Assert.Contains("Originalgrösse", s.Explanation);
    }

    [Fact]
    public void OhneFormatangabe_NimmtNominalenMassstab()
    {
        var texts = new List<TextLabel2D> { T("Massstab 1:200") };

        var s = PlanScaleSuggester.Suggest(texts, 1190, 842, PointToMm);

        Assert.NotNull(s);
        Assert.Equal(200, s!.NominalScale);
        Assert.Equal(1.0, s.ReductionFactor, 3);
    }

    [Fact]
    public void OhneMassstabImPlankopf_KeinVorschlag()
    {
        var texts = new List<TextLabel2D> { T("Grundriss"), T("2. OG"), T("105/59.4") };

        Assert.Null(PlanScaleSuggester.Suggest(texts, 298, 168, PointToMm));
    }

    [Fact]
    public void UnplausiblesFormat_WirdIgnoriert()
    {
        // Format passt nicht zum Seitenverhältnis des Plans → Reduktion bleibt 1.
        var texts = new List<TextLabel2D> { T("1:50"), T("100/10") };

        var s = PlanScaleSuggester.Suggest(texts, 298, 168, PointToMm);

        Assert.NotNull(s);
        Assert.Equal(1.0, s!.ReductionFactor, 3);
    }

    [Fact]
    public void DatumWirdNichtAlsMassstabGelesen()
    {
        // "10:15" (Uhrzeit) beginnt nicht mit "1:" ... aber "1:1"-Falle: Datum "1.7.2026"
        // enthält kein "1:N"-Muster; Verhältnis "21:9" ebenfalls nicht ab 1.
        var texts = new List<TextLabel2D> { T("10:15"), T("1.7.2026") };

        Assert.Null(PlanScaleSuggester.Suggest(texts, 298, 168, PointToMm));
    }
}
