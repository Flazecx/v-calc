using System.Collections.Generic;
using System.IO;
using System.Linq;
using IxMilia.Dxf;
using IxMilia.Dxf.Entities;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services.Schema;
using Lueftungstool.Wpf.ViewModels;
using Xunit;

namespace Lueftungstool.Tests;

/// <summary>
/// Korridor-Routing der Schaltschrank-Abgänge (Layer SCHALTSCHRANK): jeder Feld-IO läuft in einen
/// freien Korridor und dort senkrecht runter — KEIN Segment (auch kein waagrechtes) darf durch einen
/// Apparat oder den WRG-Block laufen. Geprüft wird der echte Schnitt (X im Apparat-Intervall UND
/// Y-Überlapp), was direkt „keine Linie durch einen Apparat" verifiziert.
/// </summary>
public class DxfSchaltschrankRoutingTests
{
    private const double CanvasHeight = 200.0; // = DxfExportService.CanvasHeight (FlipY)
    private const double Eps = 0.5;

    /// <summary>Baut die realistische Standard-Anlage wie der Offscreen-Harness (SymbolPoc).</summary>
    private static SchemaViewModel BuildRealisticVm()
    {
        var vm = new SchemaViewModel();
        vm.ApplyAnlageTemplate(new AnlageTemplateOptions
        {
            Wrg = WrgTyp.Plattentauscher,
            Heizen = true,
            Kuehlen = true,
            Befeuchten = true,
            Frostschutz = true,
            ReplaceExisting = true,
        });
        vm.UpdateIoList();
        vm.DisplayMode = SchemaDisplayMode.SchemaAndIo;
        vm.InitGeraetRahmenDefault(force: true);
        return vm;
    }

    private static List<DxfLine> ExportSchaltschrankLines(SchemaViewModel vm)
    {
        var path = Path.Combine(Path.GetTempPath(), $"vcalc_ss_{System.Guid.NewGuid():N}.dxf");
        try
        {
            new DxfExportService().Export(vm, path);
            var dxf = DxfFile.Load(path);
            return dxf.Entities.OfType<DxfLine>().Where(l => l.Layer == "SCHALTSCHRANK").ToList();
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    /// <summary>Apparate- (+ WRG-) Bounding-Boxen in WPF-/Schema-Koordinaten.</summary>
    private static List<(double X1, double Y1, double X2, double Y2)> ObstacleBoxes(SchemaViewModel vm)
    {
        var boxes = vm.Devices
            .Where(d => d.Typ != ApparatTyp.UmluftAbgriff)
            .Select(d => (d.X, d.Y, d.X + d.Width, d.Y + d.Height))
            .ToList();
        if (vm.WrgEnabled && vm.WrgWidth > 0)
            boxes.Add((vm.WrgX, vm.WrgY, vm.WrgX + vm.WrgWidth, vm.WrgY + vm.WrgHeight));
        return boxes;
    }

    [Fact]
    public void Schaltschrank_VerticalDrops_DoNotPassThroughAnyApparatus()
    {
        var vm = BuildRealisticVm();
        var lines = ExportSchaltschrankLines(vm);
        Assert.NotEmpty(lines);

        var boxes = ObstacleBoxes(vm);
        Assert.NotEmpty(boxes);

        // Senkrechte Segmente (X1≈X2). DXF-Y ist gespiegelt (FlipY) → zurück nach WPF-Y rechnen.
        var verticals = lines.Where(l => System.Math.Abs(l.P1.X - l.P2.X) < Eps).ToList();
        Assert.NotEmpty(verticals);

        foreach (var v in verticals)
        {
            double x = v.P1.X;
            double wy1 = CanvasHeight - v.P1.Y;
            double wy2 = CanvasHeight - v.P2.Y;
            double yLo = System.Math.Min(wy1, wy2);
            double yHi = System.Math.Max(wy1, wy2);

            foreach (var b in boxes)
            {
                bool xInside = x > b.X1 + Eps && x < b.X2 - Eps;
                bool yOverlap = yHi > b.Y1 + Eps && yLo < b.Y2 - Eps;
                Assert.False(xInside && yOverlap,
                    $"Senkrechter SCHALTSCHRANK-Abgang bei X={x:0.0} (Y {yLo:0.0}..{yHi:0.0}) " +
                    $"läuft durch Apparat [{b.X1:0.0}..{b.X2:0.0} × {b.Y1:0.0}..{b.Y2:0.0}].");
            }
        }
    }

    [Fact]
    public void Schaltschrank_HorizontalRuns_DoNotPassThroughAnyApparatus()
    {
        var vm = BuildRealisticVm();
        var lines = ExportSchaltschrankLines(vm);
        var boxes = ObstacleBoxes(vm);

        // Waagrechte Segmente (Y1≈Y2), ohne die Kasten-Ober-/Unterkanten (die liegen unter dem Band).
        var horizontals = lines.Where(l => System.Math.Abs(l.P1.Y - l.P2.Y) < Eps).ToList();

        foreach (var hLine in horizontals)
        {
            double wy = CanvasHeight - hLine.P1.Y;
            double xLo = System.Math.Min(hLine.P1.X, hLine.P2.X);
            double xHi = System.Math.Max(hLine.P1.X, hLine.P2.X);

            foreach (var b in boxes)
            {
                bool yInside = wy > b.Y1 + Eps && wy < b.Y2 - Eps;
                bool xOverlap = xHi > b.X1 + Eps && xLo < b.X2 - Eps;
                Assert.False(yInside && xOverlap,
                    $"Waagrechter SCHALTSCHRANK-Lauf bei Y={wy:0.0} (X {xLo:0.0}..{xHi:0.0}) " +
                    $"läuft durch Apparat [{b.X1:0.0}..{b.X2:0.0} × {b.Y1:0.0}..{b.Y2:0.0}].");
            }
        }
    }
}
