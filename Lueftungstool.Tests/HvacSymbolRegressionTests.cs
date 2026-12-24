using IxMilia.Dxf;
using IxMilia.Dxf.Entities;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services.Schema;
using System.Windows;

namespace Lueftungstool.Tests;

/// <summary>
/// Regression tests for the HVAC symbol renderer and DXF export.
/// Purpose: detect silent geometry regressions before each new symbol wave.
/// Keeps checks lean and deterministic — no pixel diffing.
/// </summary>
public class HvacSymbolRegressionTests
{
    // ── Canonical symbol set (Issue 4) ────────────────────────────────────────

    /// <summary>All symbols that must be verified before each symbol wave.</summary>
    private static readonly ApparatTyp[] CanonicalSymbols =
    [
        ApparatTyp.Ventilator,
        ApparatTyp.Lufterhitzer,
        ApparatTyp.Luftkuehler,
        ApparatTyp.Filter,
        ApparatTyp.Schalldaempfer,
        ApparatTyp.Wetterschutzgitter,
        ApparatTyp.Regenhut,
        ApparatTyp.Mischbox,
        ApparatTyp.Tropfenabscheider,
        ApparatTyp.Geraet,
        ApparatTyp.Leerteil,
        ApparatTyp.Einstellklappe,
        ApparatTyp.Jalousieklappe,
        ApparatTyp.GliederklappeGleichlauf,
        ApparatTyp.GliederklappeGegenlauf,
        ApparatTyp.Brandschutzklappe,
    ];

    private static readonly WrgTyp[] AllWrgTypes =
    [
        WrgTyp.Plattentauscher,
        WrgTyp.Rotationswaermetauscher,
        WrgTyp.KVS,
    ];

    // Standard device rect matching the schema canvas device height
    private static readonly Rect StandardRect = new(10, 80, 70, 40);

    // ── 1. GetSymbol returns a non-null object for every canonical type ────────

    [Theory]
    [InlineData(ApparatTyp.Ventilator)]
    [InlineData(ApparatTyp.Lufterhitzer)]
    [InlineData(ApparatTyp.Luftkuehler)]
    [InlineData(ApparatTyp.Filter)]
    [InlineData(ApparatTyp.Schalldaempfer)]
    [InlineData(ApparatTyp.Wetterschutzgitter)]
    [InlineData(ApparatTyp.Regenhut)]
    [InlineData(ApparatTyp.Mischbox)]
    [InlineData(ApparatTyp.Tropfenabscheider)]
    [InlineData(ApparatTyp.Geraet)]
    [InlineData(ApparatTyp.Leerteil)]
    [InlineData(ApparatTyp.Einstellklappe)]
    [InlineData(ApparatTyp.Jalousieklappe)]
    [InlineData(ApparatTyp.GliederklappeGleichlauf)]
    [InlineData(ApparatTyp.GliederklappeGegenlauf)]
    [InlineData(ApparatTyp.Brandschutzklappe)]
    public void GetSymbol_CanonicalType_ReturnsSymbolData(ApparatTyp typ)
    {
        var symbol = HvacSymbolGeometry.GetSymbol(typ);
        Assert.NotNull(symbol);
    }

    // ── 2. Every canonical symbol has at least one primitive ─────────────────

    [Theory]
    [InlineData(ApparatTyp.Ventilator)]
    [InlineData(ApparatTyp.Lufterhitzer)]
    [InlineData(ApparatTyp.Luftkuehler)]
    [InlineData(ApparatTyp.Filter)]
    [InlineData(ApparatTyp.Schalldaempfer)]
    [InlineData(ApparatTyp.Wetterschutzgitter)]
    [InlineData(ApparatTyp.Regenhut)]
    [InlineData(ApparatTyp.Mischbox)]
    [InlineData(ApparatTyp.Tropfenabscheider)]
    [InlineData(ApparatTyp.Geraet)]
    [InlineData(ApparatTyp.Leerteil)]
    [InlineData(ApparatTyp.Einstellklappe)]
    [InlineData(ApparatTyp.Jalousieklappe)]
    [InlineData(ApparatTyp.GliederklappeGleichlauf)]
    [InlineData(ApparatTyp.GliederklappeGegenlauf)]
    [InlineData(ApparatTyp.Brandschutzklappe)]
    public void GetSymbol_CanonicalType_HasAtLeastOnePrimitive(ApparatTyp typ)
    {
        var symbol = HvacSymbolGeometry.GetSymbol(typ);
        var hasPrimitive = symbol.Lines.Count > 0
                        || symbol.Arcs.Count > 0
                        || symbol.Polylines.Count > 0;
        Assert.True(hasPrimitive, $"{typ} must have at least one primitive (line, arc, or polyline).");
    }

    // ── 3. Renderer produces no NaN coordinates ───────────────────────────────

    [Theory]
    [InlineData(ApparatTyp.Ventilator)]
    [InlineData(ApparatTyp.Lufterhitzer)]
    [InlineData(ApparatTyp.Luftkuehler)]
    [InlineData(ApparatTyp.Filter)]
    [InlineData(ApparatTyp.Schalldaempfer)]
    [InlineData(ApparatTyp.Wetterschutzgitter)]
    [InlineData(ApparatTyp.Regenhut)]
    [InlineData(ApparatTyp.Mischbox)]
    [InlineData(ApparatTyp.Tropfenabscheider)]
    [InlineData(ApparatTyp.Geraet)]
    [InlineData(ApparatTyp.Leerteil)]
    [InlineData(ApparatTyp.Einstellklappe)]
    [InlineData(ApparatTyp.Jalousieklappe)]
    [InlineData(ApparatTyp.GliederklappeGleichlauf)]
    [InlineData(ApparatTyp.GliederklappeGegenlauf)]
    [InlineData(ApparatTyp.Brandschutzklappe)]
    public void TransformLines_NoNaNCoordinates(ApparatTyp typ)
    {
        var symbol = HvacSymbolGeometry.GetSymbol(typ);
        foreach (var line in HvacSymbolRenderer.TransformLines(symbol, StandardRect))
        {
            Assert.False(double.IsNaN(line.Start.X), $"{typ}: line start X is NaN");
            Assert.False(double.IsNaN(line.Start.Y), $"{typ}: line start Y is NaN");
            Assert.False(double.IsNaN(line.End.X), $"{typ}: line end X is NaN");
            Assert.False(double.IsNaN(line.End.Y), $"{typ}: line end Y is NaN");
        }
    }

    [Theory]
    [InlineData(ApparatTyp.Ventilator)]
    [InlineData(ApparatTyp.Lufterhitzer)]
    [InlineData(ApparatTyp.Luftkuehler)]
    [InlineData(ApparatTyp.Filter)]
    [InlineData(ApparatTyp.Schalldaempfer)]
    [InlineData(ApparatTyp.Wetterschutzgitter)]
    [InlineData(ApparatTyp.Regenhut)]
    [InlineData(ApparatTyp.Mischbox)]
    [InlineData(ApparatTyp.Tropfenabscheider)]
    [InlineData(ApparatTyp.Geraet)]
    [InlineData(ApparatTyp.Leerteil)]
    [InlineData(ApparatTyp.Einstellklappe)]
    [InlineData(ApparatTyp.Jalousieklappe)]
    [InlineData(ApparatTyp.GliederklappeGleichlauf)]
    [InlineData(ApparatTyp.GliederklappeGegenlauf)]
    [InlineData(ApparatTyp.Brandschutzklappe)]
    public void TransformArcs_NoNaNCoordinates(ApparatTyp typ)
    {
        var symbol = HvacSymbolGeometry.GetSymbol(typ);
        foreach (var arc in HvacSymbolRenderer.TransformArcs(symbol, StandardRect))
        {
            Assert.False(double.IsNaN(arc.Center.X), $"{typ}: arc center X is NaN");
            Assert.False(double.IsNaN(arc.Center.Y), $"{typ}: arc center Y is NaN");
            Assert.False(double.IsNaN(arc.RadiusX), $"{typ}: arc RadiusX is NaN");
            Assert.False(double.IsNaN(arc.RadiusY), $"{typ}: arc RadiusY is NaN");
        }
    }

    [Theory]
    [InlineData(ApparatTyp.Ventilator)]
    [InlineData(ApparatTyp.Lufterhitzer)]
    [InlineData(ApparatTyp.Luftkuehler)]
    [InlineData(ApparatTyp.Filter)]
    [InlineData(ApparatTyp.Schalldaempfer)]
    [InlineData(ApparatTyp.Wetterschutzgitter)]
    [InlineData(ApparatTyp.Regenhut)]
    [InlineData(ApparatTyp.Mischbox)]
    [InlineData(ApparatTyp.Tropfenabscheider)]
    [InlineData(ApparatTyp.Geraet)]
    [InlineData(ApparatTyp.Leerteil)]
    [InlineData(ApparatTyp.Einstellklappe)]
    [InlineData(ApparatTyp.Jalousieklappe)]
    [InlineData(ApparatTyp.GliederklappeGleichlauf)]
    [InlineData(ApparatTyp.GliederklappeGegenlauf)]
    [InlineData(ApparatTyp.Brandschutzklappe)]
    public void TransformPolylines_NoNaNCoordinates(ApparatTyp typ)
    {
        var symbol = HvacSymbolGeometry.GetSymbol(typ);
        foreach (var poly in HvacSymbolRenderer.TransformPolylines(symbol, StandardRect))
        {
            for (int i = 0; i < poly.Points.Count; i++)
            {
                Assert.False(double.IsNaN(poly.Points[i].X), $"{typ}: polyline point[{i}].X is NaN");
                Assert.False(double.IsNaN(poly.Points[i].Y), $"{typ}: polyline point[{i}].Y is NaN");
            }
        }
    }

    // ── 4. Transformed primitives remain within (or on) the target rect ───────

    private const double RectTolerance = 0.5; // allow 0.5 px rounding tolerance

    [Theory]
    [InlineData(ApparatTyp.Ventilator)]
    [InlineData(ApparatTyp.Lufterhitzer)]
    [InlineData(ApparatTyp.Luftkuehler)]
    [InlineData(ApparatTyp.Filter)]
    [InlineData(ApparatTyp.Schalldaempfer)]
    [InlineData(ApparatTyp.Wetterschutzgitter)]
    [InlineData(ApparatTyp.Regenhut)]
    [InlineData(ApparatTyp.Mischbox)]
    [InlineData(ApparatTyp.Tropfenabscheider)]
    [InlineData(ApparatTyp.Geraet)]
    [InlineData(ApparatTyp.Leerteil)]
    [InlineData(ApparatTyp.Einstellklappe)]
    [InlineData(ApparatTyp.Jalousieklappe)]
    [InlineData(ApparatTyp.GliederklappeGleichlauf)]
    [InlineData(ApparatTyp.GliederklappeGegenlauf)]
    [InlineData(ApparatTyp.Brandschutzklappe)]
    public void TransformLines_StayWithinTargetRect(ApparatTyp typ)
    {
        var symbol = HvacSymbolGeometry.GetSymbol(typ);
        foreach (var line in HvacSymbolRenderer.TransformLines(symbol, StandardRect))
        {
            AssertPointWithinRect(line.Start, StandardRect, typ, "line start");
            AssertPointWithinRect(line.End, StandardRect, typ, "line end");
        }
    }

    [Theory]
    [InlineData(ApparatTyp.Ventilator)]
    [InlineData(ApparatTyp.Lufterhitzer)]
    [InlineData(ApparatTyp.Luftkuehler)]
    [InlineData(ApparatTyp.Filter)]
    [InlineData(ApparatTyp.Schalldaempfer)]
    [InlineData(ApparatTyp.Wetterschutzgitter)]
    [InlineData(ApparatTyp.Regenhut)]
    [InlineData(ApparatTyp.Mischbox)]
    [InlineData(ApparatTyp.Tropfenabscheider)]
    [InlineData(ApparatTyp.Geraet)]
    [InlineData(ApparatTyp.Leerteil)]
    [InlineData(ApparatTyp.Einstellklappe)]
    [InlineData(ApparatTyp.Jalousieklappe)]
    [InlineData(ApparatTyp.GliederklappeGleichlauf)]
    [InlineData(ApparatTyp.GliederklappeGegenlauf)]
    [InlineData(ApparatTyp.Brandschutzklappe)]
    public void TransformArcs_CenterStaysWithinTargetRect(ApparatTyp typ)
    {
        var symbol = HvacSymbolGeometry.GetSymbol(typ);
        foreach (var arc in HvacSymbolRenderer.TransformArcs(symbol, StandardRect))
        {
            AssertPointWithinRect(arc.Center, StandardRect, typ, "arc center");
        }
    }

    [Theory]
    [InlineData(ApparatTyp.Ventilator)]
    [InlineData(ApparatTyp.Lufterhitzer)]
    [InlineData(ApparatTyp.Luftkuehler)]
    [InlineData(ApparatTyp.Filter)]
    [InlineData(ApparatTyp.Schalldaempfer)]
    [InlineData(ApparatTyp.Wetterschutzgitter)]
    [InlineData(ApparatTyp.Regenhut)]
    [InlineData(ApparatTyp.Mischbox)]
    [InlineData(ApparatTyp.Tropfenabscheider)]
    [InlineData(ApparatTyp.Geraet)]
    [InlineData(ApparatTyp.Leerteil)]
    [InlineData(ApparatTyp.Einstellklappe)]
    [InlineData(ApparatTyp.Jalousieklappe)]
    [InlineData(ApparatTyp.GliederklappeGleichlauf)]
    [InlineData(ApparatTyp.GliederklappeGegenlauf)]
    [InlineData(ApparatTyp.Brandschutzklappe)]
    public void TransformPolylines_PointsStayWithinTargetRect(ApparatTyp typ)
    {
        var symbol = HvacSymbolGeometry.GetSymbol(typ);
        foreach (var poly in HvacSymbolRenderer.TransformPolylines(symbol, StandardRect))
        {
            for (int i = 0; i < poly.Points.Count; i++)
                AssertPointWithinRect(poly.Points[i], StandardRect, typ, $"polyline point[{i}]");
        }
    }

    // ── 5. Arc radii are positive ─────────────────────────────────────────────

    [Theory]
    [InlineData(ApparatTyp.Ventilator)]
    [InlineData(ApparatTyp.Lufterhitzer)]
    [InlineData(ApparatTyp.Luftkuehler)]
    [InlineData(ApparatTyp.Filter)]
    [InlineData(ApparatTyp.Schalldaempfer)]
    [InlineData(ApparatTyp.Wetterschutzgitter)]
    [InlineData(ApparatTyp.Regenhut)]
    [InlineData(ApparatTyp.Mischbox)]
    [InlineData(ApparatTyp.Tropfenabscheider)]
    [InlineData(ApparatTyp.Geraet)]
    [InlineData(ApparatTyp.Leerteil)]
    [InlineData(ApparatTyp.Einstellklappe)]
    [InlineData(ApparatTyp.Jalousieklappe)]
    [InlineData(ApparatTyp.GliederklappeGleichlauf)]
    [InlineData(ApparatTyp.GliederklappeGegenlauf)]
    [InlineData(ApparatTyp.Brandschutzklappe)]
    public void TransformArcs_RadiiArePositive(ApparatTyp typ)
    {
        var symbol = HvacSymbolGeometry.GetSymbol(typ);
        foreach (var arc in HvacSymbolRenderer.TransformArcs(symbol, StandardRect))
        {
            Assert.True(arc.RadiusX > 0, $"{typ}: arc RadiusX must be positive");
            Assert.True(arc.RadiusY > 0, $"{typ}: arc RadiusY must be positive");
        }
    }

    // ── 6. Full-circle arc (Ventilator) remains valid after transform ─────────

    [Fact]
    public void Ventilator_FullCircleArc_SweepAngleIs360()
    {
        var symbol = HvacSymbolGeometry.GetSymbol(ApparatTyp.Ventilator);
        var fullCircles = HvacSymbolRenderer.TransformArcs(symbol, StandardRect)
            .Where(a => Math.Abs(a.SweepAngleDeg - 360) < 0.01)
            .ToList();

        Assert.True(fullCircles.Count >= 1, "Ventilator must contain at least one full-circle arc (360°).");
    }

    [Fact]
    public void Ventilator_Circle_RadiusXEqualsRadiusY()
    {
        // Ventilator is SquareCentered + UniformOnly → scaleX == scaleY → circle stays circular.
        var symbol = HvacSymbolGeometry.GetSymbol(ApparatTyp.Ventilator);
        var squareRect = new Rect(0, 0, 60, 60);
        foreach (var arc in HvacSymbolRenderer.TransformArcs(symbol, squareRect))
        {
            if (Math.Abs(arc.SweepAngleDeg - 360) < 0.01)
                Assert.Equal(arc.RadiusX, arc.RadiusY, precision: 6);
        }
    }

    // ── 7. Polyline point counts are preserved after transform ────────────────

    [Fact]
    public void Filter_Polyline_PointCountPreserved()
    {
        var symbol = HvacSymbolGeometry.GetSymbol(ApparatTyp.Filter);
        var source = symbol.Polylines;
        var transformed = HvacSymbolRenderer.TransformPolylines(symbol, StandardRect).ToList();

        Assert.Equal(source.Count, transformed.Count);
        for (int i = 0; i < source.Count; i++)
            Assert.Equal(source[i].Points.Count, transformed[i].Points.Count);
    }

    [Fact]
    public void Tropfenabscheider_Polylines_PointCountsPreserved()
    {
        var symbol = HvacSymbolGeometry.GetSymbol(ApparatTyp.Tropfenabscheider);
        var source = symbol.Polylines;
        var transformed = HvacSymbolRenderer.TransformPolylines(symbol, StandardRect).ToList();

        Assert.Equal(source.Count, transformed.Count);
        for (int i = 0; i < source.Count; i++)
            Assert.Equal(source[i].Points.Count, transformed[i].Points.Count);
    }

    // ── 8. Inlet/outlet anchors stay within target rect ───────────────────────

    [Theory]
    [InlineData(ApparatTyp.Ventilator)]
    [InlineData(ApparatTyp.Lufterhitzer)]
    [InlineData(ApparatTyp.Luftkuehler)]
    [InlineData(ApparatTyp.Filter)]
    [InlineData(ApparatTyp.Schalldaempfer)]
    [InlineData(ApparatTyp.Wetterschutzgitter)]
    [InlineData(ApparatTyp.Regenhut)]
    [InlineData(ApparatTyp.Mischbox)]
    [InlineData(ApparatTyp.Tropfenabscheider)]
    [InlineData(ApparatTyp.Geraet)]
    [InlineData(ApparatTyp.Leerteil)]
    [InlineData(ApparatTyp.Einstellklappe)]
    [InlineData(ApparatTyp.Jalousieklappe)]
    [InlineData(ApparatTyp.GliederklappeGleichlauf)]
    [InlineData(ApparatTyp.GliederklappeGegenlauf)]
    [InlineData(ApparatTyp.Brandschutzklappe)]
    public void Anchors_StayWithinTargetRect(ApparatTyp typ)
    {
        var symbol = HvacSymbolGeometry.GetSymbol(typ);
        var inlet = HvacSymbolRenderer.TransformInletAnchor(symbol, StandardRect);
        var outlet = HvacSymbolRenderer.TransformOutletAnchor(symbol, StandardRect);

        AssertPointWithinRect(inlet, StandardRect, typ, "inlet anchor");
        AssertPointWithinRect(outlet, StandardRect, typ, "outlet anchor");
    }

    // ── 9. ViewBox dimensions are positive ───────────────────────────────────

    [Theory]
    [InlineData(ApparatTyp.Ventilator)]
    [InlineData(ApparatTyp.Lufterhitzer)]
    [InlineData(ApparatTyp.Luftkuehler)]
    [InlineData(ApparatTyp.Filter)]
    [InlineData(ApparatTyp.Schalldaempfer)]
    [InlineData(ApparatTyp.Wetterschutzgitter)]
    [InlineData(ApparatTyp.Regenhut)]
    [InlineData(ApparatTyp.Mischbox)]
    [InlineData(ApparatTyp.Tropfenabscheider)]
    [InlineData(ApparatTyp.Geraet)]
    [InlineData(ApparatTyp.Leerteil)]
    [InlineData(ApparatTyp.Einstellklappe)]
    [InlineData(ApparatTyp.Jalousieklappe)]
    [InlineData(ApparatTyp.GliederklappeGleichlauf)]
    [InlineData(ApparatTyp.GliederklappeGegenlauf)]
    [InlineData(ApparatTyp.Brandschutzklappe)]
    public void GetSymbol_ViewBoxIsPositive(ApparatTyp typ)
    {
        var symbol = HvacSymbolGeometry.GetSymbol(typ);
        Assert.True(symbol.ViewBoxWidth > 0, $"{typ}: ViewBoxWidth must be positive");
        Assert.True(symbol.ViewBoxHeight > 0, $"{typ}: ViewBoxHeight must be positive");
    }

    // ── 10. FillFactor is in valid range ─────────────────────────────────────

    [Theory]
    [InlineData(ApparatTyp.Ventilator)]
    [InlineData(ApparatTyp.Lufterhitzer)]
    [InlineData(ApparatTyp.Luftkuehler)]
    [InlineData(ApparatTyp.Filter)]
    [InlineData(ApparatTyp.Schalldaempfer)]
    [InlineData(ApparatTyp.Wetterschutzgitter)]
    [InlineData(ApparatTyp.Regenhut)]
    [InlineData(ApparatTyp.Mischbox)]
    [InlineData(ApparatTyp.Tropfenabscheider)]
    [InlineData(ApparatTyp.Geraet)]
    [InlineData(ApparatTyp.Leerteil)]
    [InlineData(ApparatTyp.Einstellklappe)]
    [InlineData(ApparatTyp.Jalousieklappe)]
    [InlineData(ApparatTyp.GliederklappeGleichlauf)]
    [InlineData(ApparatTyp.GliederklappeGegenlauf)]
    [InlineData(ApparatTyp.Brandschutzklappe)]
    public void GetSymbol_FillFactorInRange(ApparatTyp typ)
    {
        var symbol = HvacSymbolGeometry.GetSymbol(typ);
        Assert.InRange(symbol.FillFactor, 0.01, 1.0);
    }

    // ── 11. DXF export smoke: AddRenderedDeviceSymbol produces entities ───────
    //   Tests the shared rendering path (HvacSymbolRenderer → DxfFile).
    //   Does NOT write to disk.

    [Theory]
    [InlineData(ApparatTyp.Ventilator)]
    [InlineData(ApparatTyp.Lufterhitzer)]
    [InlineData(ApparatTyp.Luftkuehler)]
    [InlineData(ApparatTyp.Filter)]
    [InlineData(ApparatTyp.Schalldaempfer)]
    [InlineData(ApparatTyp.Wetterschutzgitter)]
    [InlineData(ApparatTyp.Regenhut)]
    [InlineData(ApparatTyp.Mischbox)]
    [InlineData(ApparatTyp.Tropfenabscheider)]
    [InlineData(ApparatTyp.Geraet)]
    [InlineData(ApparatTyp.Leerteil)]
    [InlineData(ApparatTyp.Einstellklappe)]
    [InlineData(ApparatTyp.Jalousieklappe)]
    [InlineData(ApparatTyp.GliederklappeGleichlauf)]
    [InlineData(ApparatTyp.GliederklappeGegenlauf)]
    [InlineData(ApparatTyp.Brandschutzklappe)]
    public void DxfRender_CanonicalSymbol_ProducesEntities(ApparatTyp typ)
    {
        var file = new DxfFile();
        file.Header.Version = DxfAcadVersion.R2010;

        AddRenderedDeviceSymbolToFile(file, typ, StandardRect);

        Assert.True(file.Entities.Count > 0,
            $"DXF render of {typ} produced no entities — symbol geometry may be empty or transform failed.");
    }

    [Theory]
    [InlineData(ApparatTyp.Ventilator)]
    [InlineData(ApparatTyp.Lufterhitzer)]
    [InlineData(ApparatTyp.Luftkuehler)]
    [InlineData(ApparatTyp.Filter)]
    [InlineData(ApparatTyp.Schalldaempfer)]
    [InlineData(ApparatTyp.Wetterschutzgitter)]
    [InlineData(ApparatTyp.Regenhut)]
    [InlineData(ApparatTyp.Mischbox)]
    [InlineData(ApparatTyp.Tropfenabscheider)]
    [InlineData(ApparatTyp.Geraet)]
    [InlineData(ApparatTyp.Leerteil)]
    [InlineData(ApparatTyp.Einstellklappe)]
    [InlineData(ApparatTyp.Jalousieklappe)]
    [InlineData(ApparatTyp.GliederklappeGleichlauf)]
    [InlineData(ApparatTyp.GliederklappeGegenlauf)]
    [InlineData(ApparatTyp.Brandschutzklappe)]
    public void DxfRender_CanonicalSymbol_DoesNotThrow(ApparatTyp typ)
    {
        var file = new DxfFile();
        var exception = Record.Exception(
            () => AddRenderedDeviceSymbolToFile(file, typ, StandardRect));
        Assert.Null(exception);
    }

    [Theory]
    [InlineData(ApparatTyp.Ventilator)]
    [InlineData(ApparatTyp.Lufterhitzer)]
    [InlineData(ApparatTyp.Luftkuehler)]
    [InlineData(ApparatTyp.Filter)]
    [InlineData(ApparatTyp.Schalldaempfer)]
    [InlineData(ApparatTyp.Wetterschutzgitter)]
    [InlineData(ApparatTyp.Regenhut)]
    [InlineData(ApparatTyp.Mischbox)]
    [InlineData(ApparatTyp.Tropfenabscheider)]
    [InlineData(ApparatTyp.Geraet)]
    [InlineData(ApparatTyp.Leerteil)]
    [InlineData(ApparatTyp.Einstellklappe)]
    [InlineData(ApparatTyp.Jalousieklappe)]
    [InlineData(ApparatTyp.GliederklappeGleichlauf)]
    [InlineData(ApparatTyp.GliederklappeGegenlauf)]
    [InlineData(ApparatTyp.Brandschutzklappe)]
    public void DxfRender_CanonicalSymbol_NoNaNInEntityCoordinates(ApparatTyp typ)
    {
        var file = new DxfFile();
        AddRenderedDeviceSymbolToFile(file, typ, StandardRect);

        foreach (var entity in file.Entities)
        {
            switch (entity)
            {
                case DxfLine dxfLine:
                    Assert.False(double.IsNaN(dxfLine.P1.X), $"{typ} DxfLine P1.X is NaN");
                    Assert.False(double.IsNaN(dxfLine.P1.Y), $"{typ} DxfLine P1.Y is NaN");
                    Assert.False(double.IsNaN(dxfLine.P2.X), $"{typ} DxfLine P2.X is NaN");
                    Assert.False(double.IsNaN(dxfLine.P2.Y), $"{typ} DxfLine P2.Y is NaN");
                    break;
                case DxfCircle dxfCircle:
                    Assert.False(double.IsNaN(dxfCircle.Center.X), $"{typ} DxfCircle center.X is NaN");
                    Assert.False(double.IsNaN(dxfCircle.Center.Y), $"{typ} DxfCircle center.Y is NaN");
                    Assert.False(double.IsNaN(dxfCircle.Radius), $"{typ} DxfCircle radius is NaN");
                    break;
            }
        }
    }

    // ── 12. Render produces stable entity count across repeated calls ─────────

    [Theory]
    [InlineData(ApparatTyp.Ventilator)]
    [InlineData(ApparatTyp.Lufterhitzer)]
    [InlineData(ApparatTyp.Luftkuehler)]
    [InlineData(ApparatTyp.Filter)]
    [InlineData(ApparatTyp.Schalldaempfer)]
    [InlineData(ApparatTyp.Wetterschutzgitter)]
    [InlineData(ApparatTyp.Regenhut)]
    [InlineData(ApparatTyp.Mischbox)]
    [InlineData(ApparatTyp.Tropfenabscheider)]
    [InlineData(ApparatTyp.Geraet)]
    [InlineData(ApparatTyp.Leerteil)]
    [InlineData(ApparatTyp.Einstellklappe)]
    [InlineData(ApparatTyp.Jalousieklappe)]
    [InlineData(ApparatTyp.GliederklappeGleichlauf)]
    [InlineData(ApparatTyp.GliederklappeGegenlauf)]
    [InlineData(ApparatTyp.Brandschutzklappe)]
    public void DxfRender_IsDeterministic(ApparatTyp typ)
    {
        var file1 = new DxfFile();
        AddRenderedDeviceSymbolToFile(file1, typ, StandardRect);

        var file2 = new DxfFile();
        AddRenderedDeviceSymbolToFile(file2, typ, StandardRect);

        Assert.Equal(file1.Entities.Count, file2.Entities.Count);
    }

    // ── 13. Ventilator circle is not undersized (radius >= min threshold) ─────

    [Fact]
    public void Ventilator_CircleRadius_IsAboveMinimumThreshold()
    {
        var symbol = HvacSymbolGeometry.GetSymbol(ApparatTyp.Ventilator);
        // With a 70×40 rect the Ventilator uses SquareCentered, so side = min(70,40)*0.96 = 38.4
        // Circle radius in normalized space = 0.42 → expected ≈ 38.4 * 0.42 ≈ 16 px
        const double minRadius = 5.0;
        foreach (var arc in HvacSymbolRenderer.TransformArcs(symbol, StandardRect))
        {
            if (Math.Abs(arc.SweepAngleDeg - 360) < 0.01)
            {
                Assert.True(arc.RadiusX >= minRadius,
                    $"Ventilator circle radius {arc.RadiusX:F2} is below minimum {minRadius}. Symbol may appear undersized.");
            }
        }
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    private static void AssertPointWithinRect(Point p, Rect rect, ApparatTyp typ, string label)
    {
        var inflated = new Rect(
            rect.X - RectTolerance,
            rect.Y - RectTolerance,
            rect.Width + 2 * RectTolerance,
            rect.Height + 2 * RectTolerance);

        Assert.True(inflated.Contains(p),
            $"{typ}: {label} ({p.X:F2}, {p.Y:F2}) is outside target rect " +
            $"[{rect.X:F2},{rect.Y:F2},{rect.Right:F2},{rect.Bottom:F2}] (tolerance ±{RectTolerance}).");
    }

    private static void AssertPointWithinRect(Point p, Rect rect, WrgTyp typ, string label)
    {
        var inflated = new Rect(
            rect.X - RectTolerance,
            rect.Y - RectTolerance,
            rect.Width + 2 * RectTolerance,
            rect.Height + 2 * RectTolerance);

        Assert.True(inflated.Contains(p),
            $"WRG {typ}: {label} ({p.X:F2}, {p.Y:F2}) is outside target rect " +
            $"[{rect.X:F2},{rect.Y:F2},{rect.Right:F2},{rect.Bottom:F2}] (tolerance ±{RectTolerance}).");
    }

    /// <summary>
    /// Replicates the DXF entity-generation logic from DxfExportService.AddRenderedDeviceSymbol
    /// without requiring a full SchemaViewModel. Used for export-level smoke tests.
    /// </summary>
    private static void AddRenderedDeviceSymbolToFile(DxfFile file, ApparatTyp typ, Rect targetRect)
    {
        var symbol = HvacSymbolGeometry.GetSymbol(typ);
        AddSymbolToFile(file, symbol, targetRect);
    }

    private static void AddWrgSymbolToFile(DxfFile file, WrgTyp typ, Rect targetRect)
    {
        var symbol = HvacSymbolGeometry.GetWrgSymbol(typ);
        AddSymbolToFile(file, symbol, targetRect);
    }

    private static void AddSymbolToFile(DxfFile file, HvacSymbolData symbol, Rect targetRect)
    {
        const double canvasHeight = 200.0;
        static double FlipY(double y) => canvasHeight - y;

        foreach (var line in HvacSymbolRenderer.TransformLines(symbol, targetRect))
        {
            file.Entities.Add(new DxfLine(
                new DxfPoint(line.Start.X, FlipY(line.Start.Y), 0),
                new DxfPoint(line.End.X, FlipY(line.End.Y), 0)));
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
                        new DxfPoint(arc.Center.X, FlipY(arc.Center.Y), 0), rx));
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
                    });
                }
            }
            else
            {
                file.Entities.Add(new DxfArc(
                    new DxfPoint(arc.Center.X, FlipY(arc.Center.Y), 0),
                    arc.RadiusX,
                    -arc.StartAngleDeg,
                    -(arc.StartAngleDeg + arc.SweepAngleDeg)));
            }
        }

        foreach (var poly in HvacSymbolRenderer.TransformPolylines(symbol, targetRect))
        {
            if (poly.Points.Count < 2) continue;
            for (int i = 0; i < poly.Points.Count - 1; i++)
            {
                file.Entities.Add(new DxfLine(
                    new DxfPoint(poly.Points[i].X, FlipY(poly.Points[i].Y), 0),
                    new DxfPoint(poly.Points[i + 1].X, FlipY(poly.Points[i + 1].Y), 0)));
            }

            if (poly.Closed)
            {
                int last = poly.Points.Count - 1;
                file.Entities.Add(new DxfLine(
                    new DxfPoint(poly.Points[last].X, FlipY(poly.Points[last].Y), 0),
                    new DxfPoint(poly.Points[0].X, FlipY(poly.Points[0].Y), 0)));
            }
        }
    }

    // ══════════════════════════════════════════════════════════════════════════
    //  WRG Symbol Regression Tests
    // ══════════════════════════════════════════════════════════════════════════

    [Theory]
    [InlineData(WrgTyp.Plattentauscher)]
    [InlineData(WrgTyp.Rotationswaermetauscher)]
    [InlineData(WrgTyp.KVS)]
    public void GetWrgSymbol_ReturnsSymbolData(WrgTyp typ)
    {
        var symbol = HvacSymbolGeometry.GetWrgSymbol(typ);
        Assert.NotNull(symbol);
    }

    [Theory]
    [InlineData(WrgTyp.Plattentauscher)]
    [InlineData(WrgTyp.Rotationswaermetauscher)]
    [InlineData(WrgTyp.KVS)]
    public void GetWrgSymbol_HasAtLeastOnePrimitive(WrgTyp typ)
    {
        var symbol = HvacSymbolGeometry.GetWrgSymbol(typ);
        var hasPrimitive = symbol.Lines.Count > 0
                        || symbol.Arcs.Count > 0
                        || symbol.Polylines.Count > 0;
        Assert.True(hasPrimitive, $"WRG {typ} must have at least one primitive.");
    }

    [Theory]
    [InlineData(WrgTyp.Plattentauscher)]
    [InlineData(WrgTyp.Rotationswaermetauscher)]
    [InlineData(WrgTyp.KVS)]
    public void WrgTransformLines_NoNaN(WrgTyp typ)
    {
        var symbol = HvacSymbolGeometry.GetWrgSymbol(typ);
        foreach (var line in HvacSymbolRenderer.TransformLines(symbol, StandardRect))
        {
            Assert.False(double.IsNaN(line.Start.X), $"WRG {typ}: line start X is NaN");
            Assert.False(double.IsNaN(line.Start.Y), $"WRG {typ}: line start Y is NaN");
            Assert.False(double.IsNaN(line.End.X), $"WRG {typ}: line end X is NaN");
            Assert.False(double.IsNaN(line.End.Y), $"WRG {typ}: line end Y is NaN");
        }
    }

    [Theory]
    [InlineData(WrgTyp.Plattentauscher)]
    [InlineData(WrgTyp.Rotationswaermetauscher)]
    [InlineData(WrgTyp.KVS)]
    public void WrgTransformArcs_NoNaN(WrgTyp typ)
    {
        var symbol = HvacSymbolGeometry.GetWrgSymbol(typ);
        foreach (var arc in HvacSymbolRenderer.TransformArcs(symbol, StandardRect))
        {
            Assert.False(double.IsNaN(arc.Center.X), $"WRG {typ}: arc center X is NaN");
            Assert.False(double.IsNaN(arc.Center.Y), $"WRG {typ}: arc center Y is NaN");
            Assert.False(double.IsNaN(arc.RadiusX), $"WRG {typ}: arc RadiusX is NaN");
            Assert.False(double.IsNaN(arc.RadiusY), $"WRG {typ}: arc RadiusY is NaN");
        }
    }

    [Theory]
    [InlineData(WrgTyp.Plattentauscher)]
    [InlineData(WrgTyp.Rotationswaermetauscher)]
    [InlineData(WrgTyp.KVS)]
    public void WrgTransformLines_StayWithinTargetRect(WrgTyp typ)
    {
        var symbol = HvacSymbolGeometry.GetWrgSymbol(typ);
        foreach (var line in HvacSymbolRenderer.TransformLines(symbol, StandardRect))
        {
            AssertPointWithinRect(line.Start, StandardRect, typ, "line start");
            AssertPointWithinRect(line.End, StandardRect, typ, "line end");
        }
    }

    [Theory]
    [InlineData(WrgTyp.Plattentauscher)]
    [InlineData(WrgTyp.Rotationswaermetauscher)]
    [InlineData(WrgTyp.KVS)]
    public void WrgTransformArcs_CenterStaysWithinTargetRect(WrgTyp typ)
    {
        var symbol = HvacSymbolGeometry.GetWrgSymbol(typ);
        foreach (var arc in HvacSymbolRenderer.TransformArcs(symbol, StandardRect))
        {
            AssertPointWithinRect(arc.Center, StandardRect, typ, "arc center");
        }
    }

    [Theory]
    [InlineData(WrgTyp.Plattentauscher)]
    [InlineData(WrgTyp.Rotationswaermetauscher)]
    [InlineData(WrgTyp.KVS)]
    public void WrgTransformArcs_RadiiArePositive(WrgTyp typ)
    {
        var symbol = HvacSymbolGeometry.GetWrgSymbol(typ);
        foreach (var arc in HvacSymbolRenderer.TransformArcs(symbol, StandardRect))
        {
            Assert.True(arc.RadiusX > 0, $"WRG {typ}: arc RadiusX must be positive");
            Assert.True(arc.RadiusY > 0, $"WRG {typ}: arc RadiusY must be positive");
        }
    }

    [Theory]
    [InlineData(WrgTyp.Plattentauscher)]
    [InlineData(WrgTyp.Rotationswaermetauscher)]
    [InlineData(WrgTyp.KVS)]
    public void GetWrgSymbol_ViewBoxIsPositive(WrgTyp typ)
    {
        var symbol = HvacSymbolGeometry.GetWrgSymbol(typ);
        Assert.True(symbol.ViewBoxWidth > 0, $"WRG {typ}: ViewBoxWidth must be positive");
        Assert.True(symbol.ViewBoxHeight > 0, $"WRG {typ}: ViewBoxHeight must be positive");
    }

    [Theory]
    [InlineData(WrgTyp.Plattentauscher)]
    [InlineData(WrgTyp.Rotationswaermetauscher)]
    [InlineData(WrgTyp.KVS)]
    public void GetWrgSymbol_FillFactorInRange(WrgTyp typ)
    {
        var symbol = HvacSymbolGeometry.GetWrgSymbol(typ);
        Assert.InRange(symbol.FillFactor, 0.01, 1.0);
    }

    [Theory]
    [InlineData(WrgTyp.Plattentauscher)]
    [InlineData(WrgTyp.Rotationswaermetauscher)]
    [InlineData(WrgTyp.KVS)]
    public void WrgDxfRender_ProducesEntities(WrgTyp typ)
    {
        var file = new DxfFile();
        file.Header.Version = DxfAcadVersion.R2010;
        AddWrgSymbolToFile(file, typ, StandardRect);
        Assert.True(file.Entities.Count > 0,
            $"DXF render of WRG {typ} produced no entities.");
    }

    [Theory]
    [InlineData(WrgTyp.Plattentauscher)]
    [InlineData(WrgTyp.Rotationswaermetauscher)]
    [InlineData(WrgTyp.KVS)]
    public void WrgDxfRender_DoesNotThrow(WrgTyp typ)
    {
        var file = new DxfFile();
        var exception = Record.Exception(() => AddWrgSymbolToFile(file, typ, StandardRect));
        Assert.Null(exception);
    }

    [Theory]
    [InlineData(WrgTyp.Plattentauscher)]
    [InlineData(WrgTyp.Rotationswaermetauscher)]
    [InlineData(WrgTyp.KVS)]
    public void WrgDxfRender_IsDeterministic(WrgTyp typ)
    {
        var file1 = new DxfFile();
        AddWrgSymbolToFile(file1, typ, StandardRect);
        var file2 = new DxfFile();
        AddWrgSymbolToFile(file2, typ, StandardRect);
        Assert.Equal(file1.Entities.Count, file2.Entities.Count);
    }

    // ── WRG structural invariants ────────────────────────────────────────────

    // WRG-Symbole aus HvacSchemaSymbols (Platte, Rotor, KVS): reine Linien-Geometrie,
    // keine Kreise.

    [Fact]
    public void WrgRotor_HasLineGeometry()
    {
        var symbol = HvacSymbolGeometry.GetWrgSymbol(WrgTyp.Rotationswaermetauscher);
        Assert.True(symbol.Lines.Count >= 4, $"Rotor expected ≥4 lines, got {symbol.Lines.Count}.");
    }

    [Fact]
    public void WrgKvs_HasLineGeometry()
    {
        var symbol = HvacSymbolGeometry.GetWrgSymbol(WrgTyp.KVS);
        Assert.True(symbol.Lines.Count >= 4, $"KVS expected ≥4 lines, got {symbol.Lines.Count}.");
    }

    [Fact]
    public void WrgPlatte_HasLineGeometry()
    {
        var symbol = HvacSymbolGeometry.GetWrgSymbol(WrgTyp.Plattentauscher);
        Assert.True(symbol.Lines.Count >= 6,
            $"WRG Platte expected ≥6 lines, got {symbol.Lines.Count}.");
    }

    // ── Klappen structural invariants ────────────────────────────────────────

    // Klappen aus HvacSchemaSymbols: Einstellklappe (1 Drehpunkt = 2 konzentrische Kreise),
    // Jalousie / Gleichlauf / Gegenlauf (je 2 Drehpunkte = 4 Kreise), Brandschutzklappe
    // (reine Linien-Geometrie). Kreise sind Voll-Arcs (360°).

    [Fact]
    public void Einstellklappe_HasSinglePivot()
    {
        var symbol = HvacSymbolGeometry.GetSymbol(ApparatTyp.Einstellklappe);
        Assert.True(symbol.Lines.Count >= 1, "Einstellklappe must have line geometry.");
        Assert.Equal(2, symbol.Arcs.Count); // ein Drehpunkt, doppelt (konzentrisch) gezeichnet
    }

    [Fact]
    public void Jalousieklappe_HasTwoPivots()
    {
        var symbol = HvacSymbolGeometry.GetSymbol(ApparatTyp.Jalousieklappe);
        Assert.True(symbol.Lines.Count >= 3, "Jalousieklappe must have line geometry.");
        Assert.Equal(4, symbol.Arcs.Count); // zwei Drehpunkte, je doppelt
    }

    [Fact]
    public void GliederklappeGleichlauf_HasTwoPivots()
    {
        var symbol = HvacSymbolGeometry.GetSymbol(ApparatTyp.GliederklappeGleichlauf);
        Assert.True(symbol.Lines.Count >= 2, "Gliederklappe must have line geometry.");
        Assert.Equal(4, symbol.Arcs.Count);
    }

    [Fact]
    public void GliederklappeGegenlauf_HasTwoPivots()
    {
        var symbol = HvacSymbolGeometry.GetSymbol(ApparatTyp.GliederklappeGegenlauf);
        Assert.True(symbol.Lines.Count >= 2, "Gliederklappe must have line geometry.");
        Assert.Equal(4, symbol.Arcs.Count);
    }

    [Fact]
    public void Brandschutzklappe_HasLineGeometry()
    {
        var symbol = HvacSymbolGeometry.GetSymbol(ApparatTyp.Brandschutzklappe);
        Assert.True(symbol.Lines.Count >= 1, "BSK must have line geometry.");
    }

    // ── Gleichlauf vs Gegenlauf bleiben unterscheidbar (eigene Blöcke R7/R9) ──

    [Fact]
    public void Gleichlauf_And_Gegenlauf_HaveDifferentGeometry()
    {
        var gl = HvacSymbolGeometry.GetSymbol(ApparatTyp.GliederklappeGleichlauf);
        var gg = HvacSymbolGeometry.GetSymbol(ApparatTyp.GliederklappeGegenlauf);

        // Unterschiedliche Bauarten → die Linien-Geometrie muss sich unterscheiden.
        var glLines = gl.Lines.Select(l => (l.Start, l.End)).ToList();
        var ggLines = gg.Lines.Select(l => (l.Start, l.End)).ToList();
        Assert.NotEqual(glLines, ggLines);
    }
}
