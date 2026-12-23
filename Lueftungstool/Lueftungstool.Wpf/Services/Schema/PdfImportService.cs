using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Graphics;

namespace Lueftungstool.Wpf.Services.Schema;

/// <summary>
/// Importiert <b>Vektor</b>-PDF-Grundrisse (CAD-Export) als Hintergrund.
/// Extrahiert Linien (aus PDF-Pfaden) und Texte (aus Wörtern) in dasselbe
/// <see cref="ImportedFloorPlan"/> wie der DXF-Import, sodass der Wizard
/// quellunabhängig arbeitet.
///
/// Koordinaten bleiben in PDF-Punkten (1 pt = 1/72 Zoll, Y nach oben – gleiche Orientierung
/// wie DXF). Der reale Massstab ist im PDF nicht hinterlegt und wird im Wizard über die
/// Plan-Breite eingestellt (wie bei einheitenlosem DXF).
///
/// Eingescannte (Raster-)PDFs liefern keine Vektor-Geometrie – der Import bleibt dann leer.
/// </summary>
public sealed class PdfImportService : IFloorPlanImportService
{
    private const string PdfLayer = "PDF";

    // 1 pt = 1/72 Zoll = 25.4/72 mm (Papier-Massstab 1:1). Der Plan-Massstab kommt im Wizard dazu.
    private const double PointToMm = 25.4 / 72.0;

    // Bezier-Kurven werden für die Wand-Erkennung ignoriert (Wände sind gerade); nur explizite
    // Linien-Kommandos und Rechteck-Schliesskanten liefern Segmente.

    // Einfacher 1-Eintrag-Cache: PDF-Parsing ist teuer, der Wizard ruft Import/DetectUnits
    // nacheinander für dieselbe Datei.
    private static string? _cacheKey;
    private static ParsedPdf? _cache;

    public ImportedFloorPlan Import(string filePath)
    {
        var parsed = Parse(filePath);
        return new ImportedFloorPlan(
            parsed.Lines, parsed.Texts,
            parsed.WidthPt, parsed.HeightPt);
    }

    public DxfUnitInfo DetectUnits(string filePath)
        => new(PointToMm,
            "PDF-Vektorplan – Plan-Massstab über die Breite einstellen (1 pt ≈ 0.35 mm)",
            Recognized: false);

    // ── Parsing ──────────────────────────────────────────────────────────────

    private static ParsedPdf Parse(string filePath)
    {
        var key = CacheKey(filePath);
        if (key == _cacheKey && _cache != null)
            return _cache;

        var lines = new List<FloorPlanLine>();
        var texts = new List<FloorPlanText>();

        double minX = double.MaxValue, maxX = double.MinValue;
        double minY = double.MaxValue, maxY = double.MinValue;

        void Bounds(double x, double y)
        {
            if (x < minX) minX = x;
            if (x > maxX) maxX = x;
            if (y < minY) minY = y;
            if (y > maxY) maxY = y;
        }

        try
        {
            using var doc = PdfDocument.Open(filePath);
            if (doc.NumberOfPages >= 1)
            {
                // v1: erste Seite (Plan liegt meist auf Seite 1). Mehrseitig folgt mit dem
                // Multi-Geschoss-Import.
                var page = doc.GetPage(1);

                ExtractLines(page, lines, Bounds);
                ExtractTexts(page, texts, Bounds);
            }
        }
        catch (Exception ex)
        {
            Serilog.Log.Warning(ex, "PDF-Import fehlgeschlagen: {File}", filePath);
        }

        var width = maxX > minX ? maxX - minX : 0;
        var height = maxY > minY ? maxY - minY : 0;

        var parsed = new ParsedPdf(lines, texts, width, height);
        _cacheKey = key;
        _cache = parsed;
        return parsed;
    }

    private static void ExtractLines(Page page, List<FloorPlanLine> lines, Action<double, double> bounds)
    {
        IReadOnlyList<PdfPath> paths;
        try { paths = page.ExperimentalAccess.Paths; }
        catch { return; }

        foreach (var path in paths)
        {
            // Clipping-Pfade sind keine echte Plan-Geometrie.
            if (path.IsClipping) continue;

            foreach (var sub in path)
            {
                PdfPoint? start = null;
                PdfPoint? current = null;

                foreach (var cmd in sub.Commands)
                {
                    switch (cmd)
                    {
                        case PdfSubpath.Move move:
                            start = move.Location;
                            current = move.Location;
                            break;

                        case PdfSubpath.Line line:
                            AddSeg(lines, bounds, line.From, line.To);
                            current = line.To;
                            start ??= line.From;
                            break;

                        case PdfSubpath.Close:
                            if (start.HasValue && current.HasValue)
                                AddSeg(lines, bounds, current.Value, start.Value);
                            current = start;
                            break;

                        // Bezier-Kurven bewusst übersprungen (gekrümmte Möbel/Türschwenk → kein Wand-Segment).
                    }
                }
            }
        }
    }

    private static void AddSeg(List<FloorPlanLine> lines, Action<double, double> bounds, PdfPoint a, PdfPoint b)
    {
        // Null-Längen-Segmente (gleiche Punkte) überspringen.
        if (Math.Abs(a.X - b.X) < 1e-6 && Math.Abs(a.Y - b.Y) < 1e-6) return;

        lines.Add(new FloorPlanLine(a.X, a.Y, b.X, b.Y, PdfLayer));
        bounds(a.X, a.Y);
        bounds(b.X, b.Y);
    }

    private static void ExtractTexts(Page page, List<FloorPlanText> texts, Action<double, double> bounds)
    {
        IEnumerable<Word> words;
        try { words = page.GetWords(); }
        catch { return; }

        foreach (var word in words)
        {
            if (string.IsNullOrWhiteSpace(word.Text)) continue;

            var box = word.BoundingBox;
            var c = box.Centroid;
            var height = box.Height > 0 ? box.Height : 2.5; // pt; Fallback für entartete Boxen

            texts.Add(new FloorPlanText(c.X, c.Y, word.Text.Trim(), height, PdfLayer));
            bounds(c.X, c.Y);
        }
    }

    private static string CacheKey(string filePath)
    {
        try
        {
            var fi = new FileInfo(filePath);
            return $"{fi.FullName}|{fi.Length}|{fi.LastWriteTimeUtc.Ticks}";
        }
        catch
        {
            return filePath;
        }
    }

    private sealed record ParsedPdf(
        List<FloorPlanLine> Lines,
        List<FloorPlanText> Texts,
        double WidthPt,
        double HeightPt);
}
