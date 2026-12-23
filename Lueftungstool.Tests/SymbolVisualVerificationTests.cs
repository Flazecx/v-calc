using System.IO;
using System.Windows;
using IxMilia.Dxf;
using IxMilia.Dxf.Entities;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services.Schema;

namespace Lueftungstool.Tests;

/// <summary>
/// Visual verification tests for the HVAC and WRG symbol families.
/// Generates a DXF "Prüfszene" (verification scene) containing all symbol
/// families arranged in a grid for manual inspection in any DXF viewer.
/// Also performs automated structural checks on the exported file.
/// </summary>
public class SymbolVisualVerificationTests
{
    private const double CanvasHeight = 400.0;
    private const string LayerDevices = "DEVICES";
    private const string LayerWrg = "WRG";
    private const string LayerLabels = "LABELS";
    private const string LayerGrid = "GRID";

    // Symbol cell dimensions for the verification grid
    private const double CellWidth = 80.0;
    private const double CellHeight = 70.0;
    private const double CellPadding = 10.0;
    private const double SymbolWidth = 60.0;
    private const double SymbolHeight = 50.0;
    private const double StartX = 20.0;
    private const double StartY = 40.0;

    // ── Symbols under verification ───────────────────────────────────────────

    private static readonly ApparatTyp[] ReferenceSymbols =
    [
        ApparatTyp.Ventilator,
        ApparatTyp.Lufterhitzer,
        ApparatTyp.Luftkuehler,
        ApparatTyp.Filter,
    ];

    private static readonly ApparatTyp[] KlappenSymbols =
    [
        ApparatTyp.Einstellklappe,
        ApparatTyp.Jalousieklappe,
        ApparatTyp.GliederklappeGleichlauf,
        ApparatTyp.GliederklappeGegenlauf,
        ApparatTyp.Brandschutzklappe,
    ];

    private static readonly WrgTyp[] WrgSymbols =
    [
        WrgTyp.Plattentauscher,
        WrgTyp.Rotationswaermetauscher,
        WrgTyp.KVS,
    ];

    // ══════════════════════════════════════════════════════════════════════════
    //  1. DXF Prüfszene generation + automated validation
    // ══════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Generates a complete verification DXF with all symbol families in a labeled grid.
    /// Validates that export succeeds and produces non-empty output.
    /// The file is written to the temp directory for manual inspection.
    /// </summary>
    [Fact]
    public void GenerateVerificationDxf_AllSymbolFamilies_ExportsSuccessfully()
    {
        var file = CreateVerificationDxf();

        // Write to temp for manual inspection
        var path = Path.Combine(Path.GetTempPath(), "v-calc_symbol_verification.dxf");
        using (var stream = File.Create(path))
        {
            file.Save(stream);
        }

        // Verify file was written
        Assert.True(File.Exists(path), $"DXF file was not created at {path}");
        Assert.True(new FileInfo(path).Length > 0, "DXF file is empty");

        // Readback: verify file can be parsed without corruption
        DxfFile readback;
        using (var stream = File.OpenRead(path))
        {
            readback = DxfFile.Load(stream);
        }

        Assert.NotNull(readback);
        Assert.True(readback.Entities.Count > 0, "Readback DXF has no entities");
    }

    /// <summary>
    /// Validates that every device symbol produces at least one DXF entity
    /// in the verification scene (no empty cells).
    /// </summary>
    [Fact]
    public void VerificationDxf_AllDeviceSymbols_ProduceEntities()
    {
        foreach (var typ in ReferenceSymbols.Concat(KlappenSymbols))
        {
            var file = new DxfFile();
            EnsureLayer(file, LayerDevices);
            var rect = new Rect(0, 0, SymbolWidth, SymbolHeight);
            AddDeviceSymbol(file, typ, rect);

            Assert.True(file.Entities.Count > 0,
                $"Device symbol {typ} produced no DXF entities.");
        }
    }

    /// <summary>
    /// Validates that every WRG symbol produces at least one DXF entity.
    /// </summary>
    [Fact]
    public void VerificationDxf_AllWrgSymbols_ProduceEntities()
    {
        foreach (var typ in WrgSymbols)
        {
            var file = new DxfFile();
            EnsureLayer(file, LayerWrg);
            var rect = new Rect(0, 0, SymbolWidth, SymbolHeight);
            AddWrgSymbol(file, typ, rect);

            Assert.True(file.Entities.Count > 0,
                $"WRG symbol {typ} produced no DXF entities.");
        }
    }

    /// <summary>
    /// Validates that all DXF entities in the verification scene have valid coordinates.
    /// </summary>
    [Fact]
    public void VerificationDxf_NoNaNCoordinatesInAnyEntity()
    {
        var file = CreateVerificationDxf();

        foreach (var entity in file.Entities)
        {
            switch (entity)
            {
                case DxfLine line:
                    AssertNoNaN(line.P1, entity.Layer);
                    AssertNoNaN(line.P2, entity.Layer);
                    break;
                case DxfArc arc:
                    AssertNoNaN(arc.Center, entity.Layer);
                    Assert.False(double.IsNaN(arc.Radius),
                        $"NaN radius in arc on layer {entity.Layer}");
                    break;
                case DxfCircle circle:
                    AssertNoNaN(circle.Center, entity.Layer);
                    Assert.False(double.IsNaN(circle.Radius),
                        $"NaN radius in circle on layer {entity.Layer}");
                    break;
                case DxfEllipse ellipse:
                    AssertNoNaN(ellipse.Center, entity.Layer);
                    break;
            }
        }
    }

    /// <summary>
    /// Verifies the expected minimum entity counts per layer to ensure no symbol family is missing.
    /// </summary>
    [Fact]
    public void VerificationDxf_HasExpectedLayerEntityCounts()
    {
        var file = CreateVerificationDxf();

        int deviceEntities = file.Entities.Count(e => e.Layer == LayerDevices);
        int wrgEntities = file.Entities.Count(e => e.Layer == LayerWrg);
        int labelEntities = file.Entities.Count(e => e.Layer == LayerLabels);

        // 4 reference + 5 Klappen = 9 device symbols, each with at least 1 entity
        Assert.True(deviceEntities >= 9,
            $"Expected ≥9 device entities, got {deviceEntities}");

        // 3 WRG symbols, each with at least 4 lines (box)
        Assert.True(wrgEntities >= 12,
            $"Expected ≥12 WRG entities, got {wrgEntities}");

        // Labels for all 12 symbols
        Assert.True(labelEntities >= 12,
            $"Expected ≥12 label entities, got {labelEntities}");
    }

    /// <summary>
    /// Verifies that the verification DXF round-trips through save/load without entity loss.
    /// </summary>
    [Fact]
    public void VerificationDxf_RoundTrip_PreservesEntityCount()
    {
        var original = CreateVerificationDxf();
        int originalCount = original.Entities.Count;

        using var ms = new MemoryStream();
        original.Save(ms);
        ms.Position = 0;

        var readback = DxfFile.Load(ms);
        Assert.Equal(originalCount, readback.Entities.Count);
    }

    // ══════════════════════════════════════════════════════════════════════════
    //  2. WPF rendering pipeline validation (simulated)
    // ══════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Validates that the shared WPF rendering pipeline (HvacSymbolGeometry +
    /// HvacSymbolRenderer) produces valid transformed primitives for all Klappen
    /// at typical schema cell dimensions.
    /// </summary>
    [Theory]
    [InlineData(ApparatTyp.Einstellklappe, 30, 54)]
    [InlineData(ApparatTyp.Jalousieklappe, 36, 54)]
    [InlineData(ApparatTyp.GliederklappeGleichlauf, 36, 54)]
    [InlineData(ApparatTyp.GliederklappeGegenlauf, 36, 54)]
    [InlineData(ApparatTyp.Brandschutzklappe, 34, 54)]
    public void WpfPipeline_Klappen_AtSchemaSize_ProducesValidGeometry(
        ApparatTyp typ, double width, double height)
    {
        var symbol = HvacSymbolGeometry.GetSymbol(typ);
        var rect = new Rect(0, 0, width, height);

        var lines = HvacSymbolRenderer.TransformLines(symbol, rect).ToList();
        var arcs = HvacSymbolRenderer.TransformArcs(symbol, rect).ToList();

        Assert.True(lines.Count + arcs.Count > 0,
            $"{typ}: no primitives at schema size {width}×{height}");

        foreach (var line in lines)
        {
            Assert.True(line.Start.X >= -0.5 && line.Start.X <= width + 0.5,
                $"{typ}: line start X={line.Start.X:F2} outside [{0},{width}]");
            Assert.True(line.End.X >= -0.5 && line.End.X <= width + 0.5,
                $"{typ}: line end X={line.End.X:F2} outside [{0},{width}]");
        }
    }

    /// <summary>
    /// Validates the WPF rendering pipeline for WRG symbols at the typical
    /// WRG block size (180×112 from SchemaLayout).
    /// </summary>
    [Theory]
    [InlineData(WrgTyp.Plattentauscher)]
    [InlineData(WrgTyp.Rotationswaermetauscher)]
    [InlineData(WrgTyp.KVS)]
    public void WpfPipeline_Wrg_AtWrgBlockSize_ProducesValidGeometry(WrgTyp typ)
    {
        var symbol = HvacSymbolGeometry.GetWrgSymbol(typ);
        // Typical WRG block dimensions
        var rect = new Rect(345, 44, 180, 112);

        var lines = HvacSymbolRenderer.TransformLines(symbol, rect).ToList();
        var arcs = HvacSymbolRenderer.TransformArcs(symbol, rect).ToList();

        Assert.True(lines.Count + arcs.Count > 0,
            $"WRG {typ}: no primitives at WRG block size");

        // All transformed coordinates must be within the target rect (with tolerance)
        foreach (var line in lines)
        {
            AssertPointInRect(line.Start, rect, $"WRG {typ} line start");
            AssertPointInRect(line.End, rect, $"WRG {typ} line end");
        }

        foreach (var arc in arcs)
        {
            AssertPointInRect(arc.Center, rect, $"WRG {typ} arc center");
            Assert.True(arc.RadiusX > 0, $"WRG {typ}: arc RadiusX ≤ 0");
            Assert.True(arc.RadiusY > 0, $"WRG {typ}: arc RadiusY ≤ 0");
        }
    }

    // ══════════════════════════════════════════════════════════════════════════
    //  3. Klappen distinguishability checks
    // ══════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Verifies that all 5 Klappen types are structurally distinct.
    /// Uses primitive counts + slope direction to distinguish types that
    /// share the same line/arc count (e.g. Gleichlauf vs Gegenlauf).
    /// </summary>
    [Fact]
    public void Klappen_AllFiveTypes_HaveDistinctGeometricSignatures()
    {
        var signatures = new Dictionary<ApparatTyp, string>();

        foreach (var typ in KlappenSymbols)
        {
            var symbol = HvacSymbolGeometry.GetSymbol(typ);

            // Build a signature that includes counts + slope signs
            var slopeSign = string.Join(",", symbol.Lines.Select(l =>
            {
                var slope = (l.End.Y - l.Start.Y) / (l.End.X - l.Start.X);
                return slope > 0.01 ? "+" : slope < -0.01 ? "-" : "0";
            }));

            var sig = $"L{symbol.Lines.Count}_A{symbol.Arcs.Count}_P{symbol.Polylines.Count}_S({slopeSign})";
            signatures[typ] = sig;
        }

        // Each type must have a unique geometric signature
        var uniqueSignatures = signatures.Values.Distinct().ToList();
        Assert.True(uniqueSignatures.Count == KlappenSymbols.Length,
            $"Expected {KlappenSymbols.Length} distinct Klappen signatures, got {uniqueSignatures.Count}. " +
            $"Signatures: {string.Join("; ", signatures.Select(kv => $"{kv.Key}={kv.Value}"))}");
    }

    /// <summary>
    /// Verifies that all 3 WRG types produce different DXF entity signatures.
    /// </summary>
    [Fact]
    public void Wrg_AllThreeTypes_HaveDistinctEntitySignatures()
    {
        var signatures = new Dictionary<WrgTyp, (int Lines, int Arcs)>();

        foreach (var typ in WrgSymbols)
        {
            var symbol = HvacSymbolGeometry.GetWrgSymbol(typ);
            signatures[typ] = (symbol.Lines.Count, symbol.Arcs.Count);
        }

        var uniqueSignatures = signatures.Values.Distinct().ToList();
        Assert.Equal(WrgSymbols.Length, uniqueSignatures.Count);
    }

    // ══════════════════════════════════════════════════════════════════════════
    //  DXF Scene Builder
    // ══════════════════════════════════════════════════════════════════════════

    private static DxfFile CreateVerificationDxf()
    {
        var file = new DxfFile();
        file.Header.Version = DxfAcadVersion.R2010;

        EnsureLayer(file, LayerDevices);
        EnsureLayer(file, LayerWrg);
        EnsureLayer(file, LayerLabels);
        EnsureLayer(file, LayerGrid);

        double y = StartY;

        // Row 1: Reference symbols (Ventilator, Heizer, Kühler, Filter)
        AddSymbolRow(file, "REFERENZ-SYMBOLE", y, ReferenceSymbols, isWrg: false);
        y += CellHeight + 30;

        // Row 2: Klappen family
        AddSymbolRow(file, "KLAPPEN-FAMILIE", y, KlappenSymbols, isWrg: false);
        y += CellHeight + 30;

        // Row 3: WRG family
        AddWrgRow(file, "WRG-FAMILIE", y);

        return file;
    }

    private static void AddSymbolRow(DxfFile file, string title, double y,
        ApparatTyp[] types, bool isWrg)
    {
        // Row title
        file.Entities.Add(new DxfText(
            new DxfPoint(StartX, FlipY(y - 12), 0), 5.0, title)
        { Layer = LayerLabels });

        for (int i = 0; i < types.Length; i++)
        {
            double x = StartX + i * CellWidth;
            var rect = new Rect(x + CellPadding, y, SymbolWidth, SymbolHeight);

            // Cell border (light grid)
            AddCellBorder(file, x, y, CellWidth, CellHeight);

            // Symbol
            AddDeviceSymbol(file, types[i], rect);

            // Label below
            file.Entities.Add(new DxfText(
                new DxfPoint(x + CellPadding, FlipY(y + CellHeight - 4), 0),
                3.0,
                types[i].ToString())
            { Layer = LayerLabels });
        }
    }

    private static void AddWrgRow(DxfFile file, string title, double y)
    {
        file.Entities.Add(new DxfText(
            new DxfPoint(StartX, FlipY(y - 12), 0), 5.0, title)
        { Layer = LayerLabels });

        for (int i = 0; i < WrgSymbols.Length; i++)
        {
            double x = StartX + i * CellWidth;
            var rect = new Rect(x + CellPadding, y, SymbolWidth, SymbolHeight);

            AddCellBorder(file, x, y, CellWidth, CellHeight);
            AddWrgSymbol(file, WrgSymbols[i], rect);

            file.Entities.Add(new DxfText(
                new DxfPoint(x + CellPadding, FlipY(y + CellHeight - 4), 0),
                3.0,
                WrgSymbols[i].ToString())
            { Layer = LayerLabels });
        }
    }

    private static void AddCellBorder(DxfFile file, double x, double y,
        double w, double h)
    {
        var y1 = FlipY(y);
        var y2 = FlipY(y + h);
        file.Entities.Add(new DxfLine(new DxfPoint(x, y1, 0), new DxfPoint(x + w, y1, 0)) { Layer = LayerGrid });
        file.Entities.Add(new DxfLine(new DxfPoint(x + w, y1, 0), new DxfPoint(x + w, y2, 0)) { Layer = LayerGrid });
        file.Entities.Add(new DxfLine(new DxfPoint(x + w, y2, 0), new DxfPoint(x, y2, 0)) { Layer = LayerGrid });
        file.Entities.Add(new DxfLine(new DxfPoint(x, y2, 0), new DxfPoint(x, y1, 0)) { Layer = LayerGrid });
    }

    // ── Symbol rendering (replicates DxfExportService logic) ─────────────────

    private static void AddDeviceSymbol(DxfFile file, ApparatTyp typ, Rect targetRect)
    {
        var symbol = HvacSymbolGeometry.GetSymbol(typ);
        RenderSymbolToFile(file, symbol, targetRect, LayerDevices);
    }

    private static void AddWrgSymbol(DxfFile file, WrgTyp typ, Rect targetRect)
    {
        var symbol = HvacSymbolGeometry.GetWrgSymbol(typ);
        RenderSymbolToFile(file, symbol, targetRect, LayerWrg);
    }

    private static void RenderSymbolToFile(DxfFile file, HvacSymbolData symbol,
        Rect targetRect, string layer)
    {
        foreach (var line in HvacSymbolRenderer.TransformLines(symbol, targetRect))
        {
            file.Entities.Add(new DxfLine(
                new DxfPoint(line.Start.X, FlipY(line.Start.Y), 0),
                new DxfPoint(line.End.X, FlipY(line.End.Y), 0))
            { Layer = layer });
        }

        foreach (var arc in HvacSymbolRenderer.TransformArcs(symbol, targetRect))
        {
            if (Math.Abs(arc.SweepAngleDeg - 360) < 0.01)
            {
                var rx = arc.RadiusX;
                var ry = arc.RadiusY;
                if (rx <= 0 || ry <= 0) continue;

                if (Math.Abs(rx - ry) < 0.5)
                {
                    file.Entities.Add(new DxfCircle(
                        new DxfPoint(arc.Center.X, FlipY(arc.Center.Y), 0), rx)
                    { Layer = layer });
                }
                else
                {
                    var majorAxis = rx >= ry
                        ? new DxfVector(rx, 0, 0)
                        : new DxfVector(0, ry, 0);
                    var ratio = rx >= ry ? ry / rx : rx / ry;
                    file.Entities.Add(new DxfEllipse(
                        new DxfPoint(arc.Center.X, FlipY(arc.Center.Y), 0),
                        majorAxis, ratio)
                    {
                        StartParameter = 0,
                        EndParameter = Math.PI * 2,
                        Layer = layer,
                    });
                }
            }
            else
            {
                var startAngle = -arc.StartAngleDeg;
                var endAngle = -(arc.StartAngleDeg + arc.SweepAngleDeg);
                if (endAngle < startAngle)
                    (startAngle, endAngle) = (endAngle, startAngle);

                file.Entities.Add(new DxfArc(
                    new DxfPoint(arc.Center.X, FlipY(arc.Center.Y), 0),
                    arc.RadiusX, startAngle, endAngle)
                { Layer = layer });
            }
        }

        foreach (var poly in HvacSymbolRenderer.TransformPolylines(symbol, targetRect))
        {
            if (poly.Points.Count < 2) continue;
            for (int i = 0; i < poly.Points.Count - 1; i++)
            {
                file.Entities.Add(new DxfLine(
                    new DxfPoint(poly.Points[i].X, FlipY(poly.Points[i].Y), 0),
                    new DxfPoint(poly.Points[i + 1].X, FlipY(poly.Points[i + 1].Y), 0))
                { Layer = layer });
            }
            if (poly.Closed)
            {
                int last = poly.Points.Count - 1;
                file.Entities.Add(new DxfLine(
                    new DxfPoint(poly.Points[last].X, FlipY(poly.Points[last].Y), 0),
                    new DxfPoint(poly.Points[0].X, FlipY(poly.Points[0].Y), 0))
                { Layer = layer });
            }
        }
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static double FlipY(double wpfY) => CanvasHeight - wpfY;

    private static void EnsureLayer(DxfFile file, string name)
    {
        if (file.Layers.All(l => l.Name != name))
            file.Layers.Add(new DxfLayer(name));
    }

    private static void AssertNoNaN(DxfPoint p, string context)
    {
        Assert.False(double.IsNaN(p.X), $"NaN X in entity on layer {context}");
        Assert.False(double.IsNaN(p.Y), $"NaN Y in entity on layer {context}");
    }

    private static void AssertPointInRect(Point p, Rect rect, string label)
    {
        const double tol = 1.0;
        var inflated = new Rect(
            rect.X - tol, rect.Y - tol,
            rect.Width + 2 * tol, rect.Height + 2 * tol);
        Assert.True(inflated.Contains(p),
            $"{label}: ({p.X:F2},{p.Y:F2}) outside rect " +
            $"[{rect.X:F0},{rect.Y:F0},{rect.Right:F0},{rect.Bottom:F0}]");
    }
}
