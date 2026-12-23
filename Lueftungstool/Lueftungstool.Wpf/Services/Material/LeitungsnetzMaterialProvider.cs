using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.ViewModels.Leitungsnetz;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Lueftungstool.Wpf.Services.Material;

/// <summary>
/// Kanal-Aufmass aus dem Leitungsnetz-Tab für den Materialauszug (Phase 6):
/// Leitungslängen je Dimension und Medium (rund und eckig) mit Oberfläche, Bögen, T-Stücke und
/// Auslässe (Stück). Gezeichnete Leitungen, die nicht gerechnet werden konnten, erscheinen mit
/// ihrer Länge. Mengen ohne Preise (Aufmass-Charakter – keine Herstellerdaten).
/// </summary>
public sealed class LeitungsnetzMaterialProvider : IMaterialPositionProvider
{
    private readonly LeitungsnetzViewModel _leitungsnetz;

    public LeitungsnetzMaterialProvider(LeitungsnetzViewModel leitungsnetz)
        => _leitungsnetz = leitungsnetz;

    /// <summary>
    /// Welche Luftseiten das Leitungsnetz mit Leitungen belegt. Für diese Seiten zählen die aus
    /// dem Leitungsnetz übernommenen Zeilen der Druckverlusttabelle nicht noch einmal.
    /// </summary>
    public (bool Zuluft, bool Abluft) LiefertLeitungen()
    {
        var (rohre, _, _) = _leitungsnetz.BuildAufmass();
        return (rohre.Any(r => r.Medium == "ZUL" && r.LengthM > 0),
                rohre.Any(r => r.Medium == "ABL" && r.LengthM > 0));
    }

    public IReadOnlyList<MaterialPosition> GenerateMaterialPositions(MaterialGenerationContext context)
    {
        var result = new List<MaterialPosition>();
        var (rohre, ausZul, ausAbl) = _leitungsnetz.BuildAufmass();

        // Eine Luftseite, die es in der Anlagenart nicht gibt, liefert kein Material –
        // wie bei der Druckverlusttabelle.
        var ductLoss = context.Schema.DuctLoss;
        bool Vorhanden(string medium) => medium == "ZUL" ? ductLoss.HasSupply : ductLoss.HasExhaust;

        foreach (var r in rohre)
        {
            if (!Vorhanden(r.Medium)) continue;
            var seite = Seite(r.Medium);

            if (r.OhneDimension)
            {
                // Ohne Volumenstrom gibt es keinen Dimensionsvorschlag – Länge und Bögen trotzdem ausweisen
                result.Add(Position(
                    $"Luftleitung ohne Dimension ({seite})",
                    Math.Round(r.LengthM, 1), "m", null, r.Medium));
                if (r.BogenCount > 0)
                    result.Add(Position(
                        $"Bogen ohne Dimension ({seite})",
                        r.BogenCount, "Stk.", null, r.Medium, BogenBemerkung));
                continue;
            }

            var dim = r.IstEckig
                ? $"{r.WidthM * 1000:0}×{r.HeightM * 1000:0} mm"
                : $"Ø {r.DiameterM * 1000:0} mm";
            var oberflaeche = r.IstEckig
                ? 2.0 * (r.WidthM + r.HeightM) * r.LengthM
                : Math.PI * r.DiameterM * r.LengthM;

            result.Add(Position(
                $"{(r.IstEckig ? "Rechteckkanal" : "Wickelfalzrohr")} {dim} ({seite})",
                Math.Round(r.LengthM, 1), "m", dim, r.Medium,
                $"Oberfläche: {oberflaeche.ToString("0.00", CultureInfo.InvariantCulture)} m²"));

            if (r.BogenCount > 0)
                result.Add(Position(
                    $"Bogen {dim} ({seite})",
                    r.BogenCount, "Stk.", dim, r.Medium, BogenBemerkung));
        }

        foreach (var z in _leitungsnetz.BuildAufmassZusatz())
        {
            if (!Vorhanden(z.Medium)) continue;
            var seite = Seite(z.Medium);

            if (z.TStuecke > 0)
                result.Add(Position(
                    $"T-Stück ({seite})", z.TStuecke, "Stk.", null, z.Medium,
                    "Dimensionen gemäss Leitungsführung"));

            if (z.NichtBerechnetM >= 0.05)
                result.Add(Position(
                    $"Luftleitung nicht berechnet ({seite})",
                    Math.Round(z.NichtBerechnetM, 1), "m", null, z.Medium,
                    "Netzteil ohne Festpunkt oder mit Ring – siehe Hinweise im Leitungsnetz"));
        }

        if (ausZul > 0 && ductLoss.HasSupply)
            result.Add(Position("Luftauslass (Zuluft)", ausZul, "Stk.", null, "ZUL"));
        if (ausAbl > 0 && ductLoss.HasExhaust)
            result.Add(Position("Luftauslass (Abluft)", ausAbl, "Stk.", null, "ABL"));

        return result;
    }

    /// <summary>Jeder Richtungswechsel der Leitung zählt als ein Bogen, gleich welchen Winkels.</summary>
    private const string BogenBemerkung = "Winkel gemäss Leitungsführung";

    private static string Seite(string medium) => medium == "ZUL" ? "Zuluft" : "Abluft";

    private static MaterialPosition Position(
        string designation, double quantity, string unit, string? dimension, string medium,
        string? remarks = null) => new()
    {
        Id = Guid.NewGuid(),
        SourceType = MaterialSourceType.DerivedFromPressureLoss,
        SourceReference = "Leitungsnetz",
        Category = "Kanalnetz",
        SubCategory = "Leitungsnetz-Aufmass",
        Designation = designation,
        Quantity = quantity,
        Unit = unit,
        DimensionText = dimension,
        Medium = medium,
        Remarks = remarks,
    };
}
