using System;
using System.Collections.Generic;
using System.Linq;
using IxMilia.Dxf;
using IxMilia.Dxf.Entities;

namespace Lueftungstool.Wpf.Services.Schema;

/// <summary>A line segment from the imported floor plan.</summary>
public sealed record FloorPlanLine(double X1, double Y1, double X2, double Y2, string Layer);

/// <summary>A text label from the imported floor plan.</summary>
public sealed record FloorPlanText(double X, double Y, string Content, double Height, string Layer);

/// <summary>
/// Result of importing a floor plan (DXF or PDF): pure geometry (lines, texts).
/// Räume werden nicht mehr automatisch erkannt – sie entstehen von Hand
/// (Polygon-Zeichnen mit Linien-Snap) oder über die KI-Raumerkennung (Vision).
/// </summary>
public sealed record ImportedFloorPlan(
    IReadOnlyList<FloorPlanLine> Lines,
    IReadOnlyList<FloorPlanText> Texts,
    double OriginalWidthMm,
    double OriginalHeightMm
);

/// <summary>Result of inspecting the DXF header for drawing units ($INSUNITS).</summary>
/// <param name="ScaleToMm">Factor to convert one DXF unit to millimetres.</param>
/// <param name="UnitName">Human-readable unit name (German).</param>
/// <param name="Recognized">True if the header carried a known unit; false if assumed.</param>
public sealed record DxfUnitInfo(double ScaleToMm, string UnitName, bool Recognized);

/// <summary>
/// Gemeinsame Schnittstelle für Grundriss-Importer (DXF und PDF). Liefert ein einheitliches
/// <see cref="ImportedFloorPlan"/> und die Einheiten-/Massstab-Annahme, sodass der
/// Import-Wizard quellunabhängig arbeitet.
/// </summary>
public interface IFloorPlanImportService
{
    ImportedFloorPlan Import(string filePath);
    DxfUnitInfo DetectUnits(string filePath);
}

/// <summary>Wählt anhand der Dateiendung den passenden Grundriss-Importer.</summary>
public static class FloorPlanImporters
{
    public static bool IsSupported(string filePath)
    {
        var ext = System.IO.Path.GetExtension(filePath)?.ToLowerInvariant();
        return ext is ".dxf" or ".pdf";
    }

    public static IFloorPlanImportService For(string filePath)
        => System.IO.Path.GetExtension(filePath)?.ToLowerInvariant() == ".pdf"
            ? new PdfImportService()
            : new DxfImportService();
}

/// <summary>
/// Imports architect DXF floor plans as background layers.
/// Extracts lines, polylines and text.
/// Coordinate system: DXF Y-up → WPF Y-down (same flip as DxfExportService).
/// </summary>
public sealed class DxfImportService : IFloorPlanImportService
{
    /// <summary>
    /// Inspect the DXF header ($INSUNITS) to determine the drawing unit and its
    /// millimetre scale factor. Falls back to millimetres when no unit is stored.
    /// </summary>
    public DxfUnitInfo DetectUnits(string filePath)
    {
        try
        {
            var dxfFile = DxfFile.Load(filePath);
            var insunits = (int)dxfFile.Header.DefaultDrawingUnits;
            return insunits switch
            {
                1 => new DxfUnitInfo(25.4, "Zoll", true),         // Inches
                2 => new DxfUnitInfo(304.8, "Fuss", true),        // Feet
                4 => new DxfUnitInfo(1.0, "Millimeter", true),    // Millimeters
                5 => new DxfUnitInfo(10.0, "Zentimeter", true),   // Centimeters
                6 => new DxfUnitInfo(1000.0, "Meter", true),      // Meters
                _ => new DxfUnitInfo(1.0, "Keine Einheit im DXF hinterlegt – Annahme Millimeter, bitte prüfen", false)
            };
        }
        catch
        {
            return new DxfUnitInfo(1.0, "Keine Einheit im DXF hinterlegt – Annahme Millimeter, bitte prüfen", false);
        }
    }

    /// <summary>
    /// Parse a DXF file and extract geometry relevant for a floor plan background.
    /// </summary>
    /// <param name="filePath">Path to the DXF file.</param>
    /// <returns>Imported floor plan with lines and texts.</returns>
    public ImportedFloorPlan Import(string filePath)
    {
        var dxfFile = DxfFile.Load(filePath);

        var lines = new List<FloorPlanLine>();
        var texts = new List<FloorPlanText>();

        // Track bounding box for width/height
        double minX = double.MaxValue, maxX = double.MinValue;
        double minY = double.MaxValue, maxY = double.MinValue;

        void UpdateBounds(double x, double y)
        {
            if (x < minX) minX = x;
            if (x > maxX) maxX = x;
            if (y < minY) minY = y;
            if (y > maxY) maxY = y;
        }

        foreach (var entity in dxfFile.Entities)
        {
            var layer = entity.Layer ?? "0";

            switch (entity)
            {
                case DxfLine line:
                    lines.Add(new FloorPlanLine(
                        line.P1.X, line.P1.Y,
                        line.P2.X, line.P2.Y,
                        layer));
                    UpdateBounds(line.P1.X, line.P1.Y);
                    UpdateBounds(line.P2.X, line.P2.Y);
                    break;

                case DxfLwPolyline lwPoly:
                    var lwPts = lwPoly.Vertices.Select(v => (v.X, v.Y)).ToList();
                    for (int i = 0; i < lwPts.Count - 1; i++)
                    {
                        lines.Add(new FloorPlanLine(
                            lwPts[i].X, lwPts[i].Y,
                            lwPts[i + 1].X, lwPts[i + 1].Y,
                            layer));
                        UpdateBounds(lwPts[i].X, lwPts[i].Y);
                    }
                    if (lwPts.Count > 0)
                        UpdateBounds(lwPts[^1].X, lwPts[^1].Y);

                    // Close if flagged
                    if (lwPoly.IsClosed && lwPts.Count >= 3)
                    {
                        lines.Add(new FloorPlanLine(
                            lwPts[^1].X, lwPts[^1].Y,
                            lwPts[0].X, lwPts[0].Y,
                            layer));
                    }
                    break;

                case DxfText text:
                    texts.Add(new FloorPlanText(
                        text.Location.X, text.Location.Y,
                        text.Value ?? "", text.TextHeight, layer));
                    UpdateBounds(text.Location.X, text.Location.Y);
                    break;

                case DxfMText mtext:
                    texts.Add(new FloorPlanText(
                        mtext.InsertionPoint.X, mtext.InsertionPoint.Y,
                        StripMTextFormatting(mtext.Text ?? ""), mtext.InitialTextHeight, layer));
                    UpdateBounds(mtext.InsertionPoint.X, mtext.InsertionPoint.Y);
                    break;

                // DxfInsert (Block-Referenzen) bewusst ignoriert: Einfügepunkte weit entfernter
                // Vorlagen-/Plankopf-Blöcke würden Massstab und Vorschau verfälschen; die
                // Plangrösse wird ausschliesslich aus Linien/Texten bestimmt.
            }
        }

        var width = maxX > minX ? maxX - minX : 0;
        var height = maxY > minY ? maxY - minY : 0;

        return new ImportedFloorPlan(lines, texts, width, height);
    }

    /// <summary>
    /// Strip basic MText formatting codes (e.g. \A1;, {\fArial|...; })
    /// </summary>
    private static string StripMTextFormatting(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;

        // Remove common formatting codes
        var result = text;
        // Remove \A alignment codes
        if (result.StartsWith("\\A"))
        {
            var idx = result.IndexOf(';');
            if (idx >= 0) result = result[(idx + 1)..];
        }
        // Remove curly brace font overrides
        result = result.Replace("{", "").Replace("}", "");
        // Remove \P (paragraph) markers
        result = result.Replace("\\P", "\n");
        return result.Trim();
    }
}
