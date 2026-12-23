using System.IO;
using System.Linq;
using IxMilia.Dxf;
using IxMilia.Dxf.Entities;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services.Schema;
using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Tests;

/// <summary>
/// DXF-Export der Spuren: Linien werden um die Apparate unterbrochen (laufen nicht mehr
/// sichtbar durch die Symbole) und tragen die exakten Medienfarben (TrueColor).
/// </summary>
public class DxfTrackExportTests
{
    private static System.Collections.Generic.List<DxfLine> ExportTrackLines(SchemaViewModel vm)
    {
        var path = Path.Combine(Path.GetTempPath(), $"vcalc_tracks_{System.Guid.NewGuid():N}.dxf");
        try
        {
            new DxfExportService().Export(vm, path);
            var dxf = DxfFile.Load(path);
            return dxf.Entities.OfType<DxfLine>().Where(l => l.Layer == "TRACKS").ToList();
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void Tracks_AreBrokenAroundDevices()
    {
        var vm = new SchemaViewModel();
        vm.SelectedWrgTyp = WrgTyp.Plattentauscher;
        vm.WrgEnabled = true;
        vm.AddAulCommand.Execute(null);
        vm.AddAulCommand.Execute(null);

        var trackLines = ExportTrackLines(vm);

        // Zwei AUL-Geräte sitzen auf der oberen linken Spur (AUL = grün) → diese Spur muss
        // in mehrere Segmente unterbrochen sein.
        var aulSegments = trackLines.Where(l => l.Color24Bit == 0x006400).ToList();
        Assert.True(aulSegments.Count >= 2,
            $"AUL-Spur sollte um die Geräte unterbrochen sein, war aber {aulSegments.Count} Segment(e).");
    }

    [Fact]
    public void IoSensors_AreExportedOrange()
    {
        var vm = new SchemaViewModel();
        vm.GeraetX = 500;
        vm.GeraetWidth = 200;
        var dev = new DeviceViewModel(1, Medium.Zuluft, "ZUL", 600, 150)
        {
            Typ = ApparatTyp.Lufterhitzer, Width = 70, Height = 40,
        };
        vm.Devices.Add(dev);
        vm.AddIoPoint(dev.Id, IoPointType.TemperatureSensor, IoPlacement.AfterDevice);

        var path = Path.Combine(Path.GetTempPath(), $"vcalc_io_{System.Guid.NewGuid():N}.dxf");
        try
        {
            new DxfExportService().Export(vm, path);
            var dxf = DxfFile.Load(path);
            var ioEntities = dxf.Entities.Where(e => e.Layer == "IO_POINTS").ToList();
            Assert.NotEmpty(ioEntities);
            Assert.Contains(ioEntities, e => e.Color24Bit == 0xE8820C); // Fühler orange
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void IoSensorText_IsCenteredInBubble_NotTooHigh()
    {
        var vm = new SchemaViewModel();
        var dev = new DeviceViewModel(1, Medium.Zuluft, "ZUL", 600, 150)
        {
            Typ = ApparatTyp.Lufterhitzer, Width = 36, Height = 72,
        };
        vm.Devices.Add(dev);
        vm.AddIoPoint(dev.Id, IoPointType.TemperatureSensor, IoPlacement.AfterDevice);

        var path = Path.Combine(Path.GetTempPath(), $"vcalc_iotext_{System.Guid.NewGuid():N}.dxf");
        try
        {
            new DxfExportService().Export(vm, path);
            var dxf = DxfFile.Load(path);

            var bubble = dxf.Entities.OfType<DxfCircle>()
                .Where(c => c is not DxfArc && c.Layer == "IO_POINTS")
                .OrderByDescending(c => c.Radius).First();
            var txt = dxf.Entities.OfType<DxfText>().First(e => e.Value == "T");
            double textY = System.Math.Abs(txt.SecondAlignmentPoint.Y) > 0.0001
                ? txt.SecondAlignmentPoint.Y
                : txt.Location.Y;

            // Text liegt innerhalb der Blase (nicht oben drüber/„zu hoch").
            Assert.True(System.Math.Abs(textY - bubble.Center.Y) <= bubble.Radius,
                $"Text-Y {textY:0.##} ausserhalb der Blase (Mitte {bubble.Center.Y:0.##}, r {bubble.Radius:0.##}).");
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    private static System.Collections.Generic.List<double> DeviceLineXs(Medium medium, double y)
    {
        var vm = new SchemaViewModel();
        var dev = new DeviceViewModel(1, medium, "D", 600, y) { Typ = ApparatTyp.Ventilator, Width = 56, Height = 56 };
        vm.Devices.Add(dev);

        var path = Path.Combine(Path.GetTempPath(), $"vcalc_flip_{System.Guid.NewGuid():N}.dxf");
        try
        {
            new DxfExportService().Export(vm, path);
            var dxf = DxfFile.Load(path);
            return dxf.Entities.OfType<DxfLine>().Where(l => l.Layer == "DEVICES")
                .SelectMany(l => new[] { l.P1.X, l.P2.X })
                .Select(x => System.Math.Round(x, 2))
                .OrderBy(x => x).ToList();
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void FlowReversedDevice_IsMirrored_InDxf()
    {
        var zul = DeviceLineXs(Medium.Zuluft, 150);   // nicht gespiegelt
        var abl = DeviceLineXs(Medium.Abluft, 50);    // IsFlowReversed → gespiegelt

        Assert.NotEmpty(zul);
        const double cx = 600 + 56 / 2.0; // Symbol-Mitte (X=600, Breite=56)
        var mirroredZul = zul.Select(x => System.Math.Round(2 * cx - x, 2)).OrderBy(x => x).ToList();

        Assert.Equal(mirroredZul, abl);
        // Asymmetrisches Symbol (Ventilator-Dreieck) → Spiegelung ändert die X wirklich.
        Assert.NotEqual(zul, abl);
    }

    [Fact]
    public void DeviceLines_AreBlack()
    {
        var vm = new SchemaViewModel();
        var dev = new DeviceViewModel(1, Medium.Zuluft, "ZUL", 600, 150)
        {
            Typ = ApparatTyp.Lufterhitzer, Width = 36, Height = 72,
        };
        vm.Devices.Add(dev);

        var path = Path.Combine(Path.GetTempPath(), $"vcalc_devcol_{System.Guid.NewGuid():N}.dxf");
        try
        {
            new DxfExportService().Export(vm, path);
            var dxf = DxfFile.Load(path);
            var devLayer = dxf.Layers.Single(l => l.Name == "DEVICES");
            Assert.Equal(7, devLayer.Color.RawValue); // ACI 7 = schwarz/weiss
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    private static DxfFile ExportThenLoad(SchemaViewModel vm)
    {
        var path = Path.Combine(Path.GetTempPath(), $"vcalc_geraet_{System.Guid.NewGuid():N}.dxf");
        try
        {
            new DxfExportService().Export(vm, path);
            return DxfFile.Load(path);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void GeraetRahmen_IsExported_WhenVisible_AndNot_WhenHidden()
    {
        var vm = new SchemaViewModel();
        vm.GeraetRahmenVisible = true;
        vm.GeraetX = 100; vm.GeraetY = 20; vm.GeraetWidth = 400; vm.GeraetHeight = 160;

        var visible = ExportThenLoad(vm);
        Assert.Equal(4, visible.Entities.OfType<DxfLine>().Count(l => l.Layer == "GERAET"));

        vm.GeraetRahmenVisible = false;
        var hidden = ExportThenLoad(vm);
        Assert.DoesNotContain(hidden.Entities.OfType<DxfLine>(), l => l.Layer == "GERAET");
    }

    [Fact]
    public void Apparate_AreNumbered_PerMedium_SupplyBeforeExhaust()
    {
        var vm = new SchemaViewModel();
        vm.GeraetX = 100; vm.GeraetWidth = 400;
        vm.Devices.Add(new DeviceViewModel(1, Medium.Abluft, "ABL", 700, 50) { Typ = ApparatTyp.Ventilator, Width = 56, Height = 56 });
        vm.Devices.Add(new DeviceViewModel(2, Medium.Zuluft, "ZUL", 300, 150) { Typ = ApparatTyp.Lufterhitzer, Width = 36, Height = 72 });

        var texts = ExportThenLoad(vm).Entities.OfType<DxfText>().Select(t => t.Value).ToList();

        // Zuluft (Rang 1) → Nr 1, Abluft (Rang 2) → Nr 2 — unabhängig von der X-Position.
        Assert.Contains("1 LE", texts);
        Assert.Contains("2 Vent", texts);
    }

    [Fact]
    public void Legend_IsExported_WithHeading()
    {
        var vm = new SchemaViewModel();
        vm.GeraetX = 200; vm.GeraetWidth = 400;
        vm.Devices.Add(new DeviceViewModel(1, Medium.Zuluft, "ZUL", 300, 150) { Typ = ApparatTyp.Lufterhitzer, Width = 36, Height = 72 });

        var texts = ExportThenLoad(vm).Entities.OfType<DxfText>().Select(t => t.Value).ToList();

        Assert.Contains("Legende", texts);
        // Apparat-Label „1 LE" + Legenden-Zeile „1  LE …" → mindestens zwei Texte beginnen mit „1 ".
        Assert.True(texts.Count(v => v.StartsWith("1 ")) >= 2);
    }

    [Fact]
    public void Legend_MultiLineParams_AreSplitIntoSeparateRows()
    {
        var vm = new SchemaViewModel();
        vm.GeraetX = 300; vm.GeraetWidth = 400;
        vm.Devices.Add(new DeviceViewModel(1, Medium.Zuluft, "LK", 350, 150) { Typ = ApparatTyp.Luftkuehler, Width = 36, Height = 72 });

        var texts = ExportThenLoad(vm).Entities.OfType<DxfText>().Select(t => t.Value).ToList();

        // Mehrzeilige Kennwerte werden in eigene Zeilen aufgeteilt → kein Text mit eingebettetem \n.
        Assert.DoesNotContain(texts, v => v.Contains('\n'));
        // Eine der aufgeteilten Kennwert-Zeilen (Luftkühler „VL/RL …") ist als eigene Zeile da.
        Assert.Contains(texts, v => v.Contains("VL/RL"));
    }

    [Fact]
    public void Schriftfeld_IsExported_WhenMetaProvided_AndNotWithout()
    {
        var vm = new SchemaViewModel();
        var path = Path.Combine(Path.GetTempPath(), $"vcalc_sf_{System.Guid.NewGuid():N}.dxf");
        try
        {
            new DxfExportService().Export(vm, path,
                new SchemaDxfMeta("ProjX", "AnlageY", "Bern", "AF", "01.01.2026", null));
            var texts = DxfFile.Load(path).Entities.OfType<DxfText>().Select(t => t.Value).ToList();
            Assert.Contains(texts, v => v.Contains("ProjX"));
            Assert.Contains(texts, v => v.Contains("AnlageY"));
        }
        finally { if (File.Exists(path)) File.Delete(path); }

        var noMeta = ExportThenLoad(vm).Entities.OfType<DxfText>().Select(t => t.Value);
        Assert.DoesNotContain(noMeta, v => v.StartsWith("Projekt:"));
    }

    [Fact]
    public void SpurLabels_AreExported_WithMediumColors()
    {
        var vm = new SchemaViewModel { WrgEnabled = true };
        var aul = ExportThenLoad(vm).Entities.OfType<DxfText>().FirstOrDefault(t => t.Value == "AUL");
        Assert.NotNull(aul);
        Assert.Equal(0x006400, aul!.Color24Bit); // Aussenluft grün
    }

    [Fact]
    public void Zeichnungsrahmen_EnclosesAllEntities()
    {
        var vm = new SchemaViewModel();
        vm.Devices.Add(new DeviceViewModel(1, Medium.Zuluft, "ZUL", 600, 150) { Typ = ApparatTyp.Lufterhitzer, Width = 36, Height = 72 });

        var dxf = ExportThenLoad(vm);
        var frame = dxf.Entities.OfType<DxfLine>().Where(l => l.Layer == "RAHMEN").ToList();
        Assert.Equal(4, frame.Count);

        var fx = frame.SelectMany(l => new[] { l.P1.X, l.P2.X }).ToList();
        var fy = frame.SelectMany(l => new[] { l.P1.Y, l.P2.Y }).ToList();
        double minX = fx.Min(), maxX = fx.Max(), minY = fy.Min(), maxY = fy.Max();
        foreach (var l in dxf.Entities.OfType<DxfLine>().Where(l => l.Layer != "RAHMEN"))
        {
            Assert.InRange(l.P1.X, minX - 0.01, maxX + 0.01);
            Assert.InRange(l.P1.Y, minY - 0.01, maxY + 0.01);
        }
    }

    [Fact]
    public void Schaltschrank_IsExported_WithIoConnections()
    {
        var vm = new SchemaViewModel();
        var dev = new DeviceViewModel(1, Medium.Zuluft, "ZUL", 600, 150) { Typ = ApparatTyp.Lufterhitzer, Width = 36, Height = 72 };
        vm.Devices.Add(dev);
        vm.AddIoPoint(dev.Id, IoPointType.TemperatureSensor, IoPlacement.AfterDevice);

        var dxf = ExportThenLoad(vm);
        Assert.NotEmpty(dxf.Entities.Where(e => e.Layer == "SCHALTSCHRANK"));
        Assert.Contains(dxf.Entities.OfType<DxfText>(), t => t.Value.Contains("Schaltschrank"));
    }

    [Fact]
    public void DifferentialPressureSwitch_OnFan_ExportsSpanningBracket()
    {
        var vm = new SchemaViewModel();
        var fan = new DeviceViewModel(1, Medium.Zuluft, "Vent", 600, 150)
        {
            Typ = ApparatTyp.Ventilator, Width = 56, Height = 56,
        };
        vm.Devices.Add(fan);
        var dpw = vm.AddIoPoint(fan.Id, IoPointType.DifferentialPressureSwitch, IoPlacement.AfterDevice);
        Assert.True(dpw.IsSpanning);

        var dxf = ExportThenLoad(vm);
        var ioLines = dxf.Entities.OfType<DxfLine>().Where(l => l.Layer == "IO_POINTS").ToList();
        Assert.NotEmpty(ioLines);

        // Die ∏-Schenkel reichen links UND rechts über den Apparat hinaus (spannen um ihn herum).
        double minX = ioLines.Min(l => System.Math.Min(l.P1.X, l.P2.X));
        double maxX = ioLines.Max(l => System.Math.Max(l.P1.X, l.P2.X));
        Assert.True(minX < fan.X, $"Schenkel links vom Apparat (minX={minX}, fan.X={fan.X})");
        Assert.True(maxX > fan.X + fan.Width, $"Schenkel rechts vom Apparat (maxX={maxX})");
    }

    [Fact]
    public void SpanningDp_Box_StaysSquare_IndependentOfDeviceWidth()
    {
        // Schmaler vs. breiter Apparat, gleiche Höhe → der Kasten (Membran + „p") bleibt gleich gross
        // UND quadratisch (unverzerrt); nur die Schenkel spannen unterschiedlich weit.
        var narrow = HvacSchemaSymbols.DifferenzdruckwaechterSpannend(58, 64);
        var wide = HvacSchemaSymbols.DifferenzdruckwaechterSpannend(120, 64);

        static double BoxW(HvacSymbolData s) => s.Lines[0].End.X - s.Lines[0].Start.X; // Oberkante
        static double BoxH(HvacSymbolData s) => s.Lines[1].End.Y - s.Lines[1].Start.Y; // rechte Kante

        Assert.Equal(BoxW(narrow), BoxW(wide), 3);  // Kastenbreite unabhängig von der Apparatbreite
        Assert.Equal(BoxW(narrow), BoxH(narrow), 3); // quadratisch
        Assert.Equal(BoxW(wide), BoxH(wide), 3);

        // Schenkel reichen an die Footprint-Kanten (x=0 und x=w).
        Assert.Contains(wide.Lines, l => l.Start.X == 0 && l.End.X == 0);
        Assert.Contains(wide.Lines, l => l.Start.X == 120 && l.End.X == 120);
    }

    [Fact]
    public void Schaltschrank_FieldIoLine_DocksAtHeadEdge_WithJog_NotBottom()
    {
        var vm = new SchemaViewModel();
        // Lufterhitzer (kein Ventilator/Filter) → Δp-Wächter spreizt NICHT, sitzt rechts daneben.
        var le = new DeviceViewModel(1, Medium.Zuluft, "LE", 600, 150)
        {
            Typ = ApparatTyp.Lufterhitzer, Width = 70, Height = 40,
        };
        vm.Devices.Add(le);
        var dpw = vm.AddIoPoint(le.Id, IoPointType.DifferentialPressureSwitch, IoPlacement.AfterDevice);
        Assert.False(dpw.IsSpanning);

        var (cx, headY) = dpw.ConnectionAnchor();
        // Kopf (oberes Kästchen) liegt klar ÜBER der Footprint-Mitte.
        Assert.True(headY < dpw.CanvasTop + dpw.RenderHeight / 2.0);

        var dxf = ExportThenLoad(vm);
        var schLines = dxf.Entities.OfType<DxfLine>().Where(l => l.Layer == "SCHALTSCHRANK").ToList();

        // Senkrechte Anschlusslinie: oberes Ende auf Kopfhöhe (headY), nicht am unteren Strich.
        var vline = schLines.Single(l =>
            System.Math.Abs(l.P1.X - l.P2.X) < 0.5 &&
            System.Math.Abs((200 - System.Math.Max(l.P1.Y, l.P2.Y)) - headY) < 0.5);
        double runX = vline.P1.X;

        // Andocken an der Aussenkante → der senkrechte Teil liegt NEBEN dem Zentrum (Stiel), nicht darauf.
        Assert.True(System.Math.Abs(runX - cx) > 1.0,
            $"senkrechter Teil soll versetzt zum Zentrum liegen (runX={runX}, cx={cx}).");
        Assert.True((200 - System.Math.Max(vline.P1.Y, vline.P2.Y)) < dpw.CanvasTop + dpw.RenderHeight - 1,
            "Anschlusslinie darf nicht am unteren Strich beginnen.");

        // Kurzer waagrechter Stub am Kopf (edge → lead) auf Kopfhöhe.
        Assert.Contains(schLines, l =>
            System.Math.Abs(l.P1.Y - l.P2.Y) < 0.5 &&
            System.Math.Abs((200 - l.P1.Y) - headY) < 0.5 &&
            System.Math.Abs(l.P1.X - l.P2.X) > 0.5);
    }

    [Fact]
    public void Regelkreise_AreExported_WhenPresent()
    {
        var vm = new SchemaViewModel();
        vm.Regelkreise.Add(new RegelkreisViewModel { Key = "k", ReglerLeft = 600, ReglerTop = 10, Kuerzel = "TC" });
        vm.RegelkreisLinks.Add(new RegelkreisLink
        {
            Points = new System.Windows.Media.PointCollection
            {
                new System.Windows.Point(600, 10), new System.Windows.Point(600, 50),
            }
        });

        var dxf = ExportThenLoad(vm);
        Assert.NotEmpty(dxf.Entities.Where(e => e.Layer == "REGELUNG"));
    }

    [Fact]
    public void Schaltschrank_ListsGeneralFunctions_NotAsFieldIo()
    {
        var vm = new SchemaViewModel();
        var vent = new DeviceViewModel(1, Medium.Zuluft, "Vent", 600, 150)
        {
            Typ = ApparatTyp.Ventilator, Width = 56, Height = 56, RegelTyp = "Drehzahlregelung",
        };
        vm.Devices.Add(vent);
        vm.UpdateIoList();

        var dxf = ExportThenLoad(vm);
        // Allgemeine DDC-Funktion (Freigabe) steht als Text im Schaltschrank.
        Assert.Contains(dxf.Entities.OfType<DxfText>().Where(t => t.Layer == "SCHALTSCHRANK"),
            t => t.Value.Contains("Freigabe"));
    }

    [Fact]
    public void Wrg_IsExported_InBlack_NotRed()
    {
        var vm = new SchemaViewModel();
        vm.SelectedWrgTyp = WrgTyp.Plattentauscher;
        vm.WrgEnabled = true;
        vm.AddAulCommand.Execute(null);
        vm.AddAulCommand.Execute(null); // erzeugt WRG-Platzierung (WrgWidth > 0)

        var dxf = ExportThenLoad(vm);
        var wrg = dxf.Entities.Where(e => e.Layer == "WRG").ToList();
        Assert.NotEmpty(wrg);

        // WRG-Körper schwarz/ByLayer — KEINE rote Linie mehr (früher komplett ColorRed).
        Assert.DoesNotContain(wrg, e => e.Color.Index == 1);
        Assert.DoesNotContain(wrg.OfType<DxfLine>(), e => e.Color24Bit == 0xFF0000);
    }

    [Fact]
    public void DeviceLabel_IsCentered_UnderDevice()
    {
        var vm = new SchemaViewModel();
        var dev = new DeviceViewModel(1, Medium.Zuluft, "LE", 600, 150)
        {
            Typ = ApparatTyp.Lufterhitzer, Width = 70, Height = 40,
        };
        vm.Devices.Add(dev);

        var dxf = ExportThenLoad(vm);
        var lbl = dxf.Entities.OfType<DxfText>()
            .First(t => t.Layer == "LABELS" && t.Value.EndsWith("LE"));

        Assert.Equal(DxfHorizontalTextJustification.Center, lbl.HorizontalTextJustification);
        Assert.Equal(dev.X + dev.Width / 2.0, lbl.SecondAlignmentPoint.X, 1);
    }

    [Fact]
    public void Tracks_UsePlateMediumColors_AsTrueColor()
    {
        var vm = new SchemaViewModel();
        vm.SelectedWrgTyp = WrgTyp.Plattentauscher;
        vm.WrgEnabled = true;

        var trackLines = ExportTrackLines(vm);

        Assert.Contains(trackLines, l => l.Color24Bit == 0x006400); // AUL grün
        Assert.Contains(trackLines, l => l.Color24Bit == 0xFFB90F); // ABL gelb
        Assert.Contains(trackLines, l => l.Color24Bit == 0xEE0000); // ZUL rot
        Assert.Contains(trackLines, l => l.Color24Bit == 0x8B4513); // FOL braun
    }

    private static readonly (Medium Medium, int Rgb, string Kuerzel)[] Luftarten =
    {
        (Medium.Aussenluft, 0x006400, "AUL"),
        (Medium.Zuluft,     0xEE0000, "ZUL"),
        (Medium.Abluft,     0xFFB90F, "ABL"),
        (Medium.Fortluft,   0x8B4513, "FOL"),
    };

    /// <summary>
    /// Die Farbe einer Linie gehört zur Luftart, deren Apparate darauf sitzen. Massgebend ist
    /// die Lage der Apparate (<see cref="SchemaViewModel.GetLimit"/>): Bei Rotor und KVS liegt
    /// die Abluft unten rechts und die Fortluft unten links.
    /// </summary>
    [Theory]
    [InlineData(WrgTyp.Plattentauscher)]
    [InlineData(WrgTyp.Rotationswaermetauscher)]
    [InlineData(WrgTyp.KVS)]
    public void Tracks_TragenDieFarbeDerLuftart_DieDortLiegt(WrgTyp typ)
    {
        var vm = new SchemaViewModel();
        vm.SelectedWrgTyp = typ;
        vm.WrgEnabled = true;

        var trackLines = ExportTrackLines(vm);

        foreach (var (medium, rgb, kuerzel) in Luftarten)
        {
            var lage = vm.GetLimit(medium);
            var segmente = trackLines.Where(l => l.Color24Bit == rgb).ToList();
            Assert.True(segmente.Count > 0, $"{typ}: keine Linie in der Farbe von {kuerzel}.");

            foreach (var s in segmente)
            {
                // Höhe: DXF-Y = 200 − Schema-Y.
                Assert.True(System.Math.Abs((200 - s.P1.Y) - lage.YLine) < 0.01,
                    $"{typ}: Linie in der Farbe von {kuerzel} liegt auf Höhe {200 - s.P1.Y:0}, die Apparate auf {lage.YLine:0}.");

                // Seite: links oder rechts vom Wärmetauscher, wie die Apparate.
                double mitteSegment = (s.P1.X + s.P2.X) / 2.0;
                double mitteLage = (lage.XMin + lage.XMax) / 2.0;
                double mitteWrg = vm.WrgX + vm.WrgWidth / 2.0;
                Assert.True((mitteSegment < mitteWrg) == (mitteLage < mitteWrg),
                    $"{typ}: Linie in der Farbe von {kuerzel} liegt auf der falschen Seite des Wärmetauschers.");
            }
        }
    }

    [Theory]
    [InlineData(WrgTyp.Plattentauscher)]
    [InlineData(WrgTyp.Rotationswaermetauscher)]
    [InlineData(WrgTyp.KVS)]
    public void SpurLabels_StehenBeiDerLuftart_DieDortLiegt(WrgTyp typ)
    {
        var vm = new SchemaViewModel();
        vm.SelectedWrgTyp = typ;
        vm.WrgEnabled = true;

        var texte = ExportThenLoad(vm).Entities.OfType<DxfText>().Where(t => t.Layer == "LABELS").ToList();
        double mitteWrg = vm.WrgX + vm.WrgWidth / 2.0;

        foreach (var (medium, rgb, kuerzel) in Luftarten)
        {
            var lage = vm.GetLimit(medium);
            var text = Assert.Single(texte, t => t.Value == kuerzel);

            Assert.Equal(rgb, text.Color24Bit);

            // Das Kürzel steht knapp über seiner Linie (Schema-Y wenige Einheiten kleiner).
            double schemaY = 200 - text.Location.Y;
            Assert.InRange(lage.YLine - schemaY, 0, 12);

            double mitteLage = (lage.XMin + lage.XMax) / 2.0;
            Assert.True((text.Location.X < mitteWrg) == (mitteLage < mitteWrg),
                $"{typ}: Kürzel {kuerzel} steht auf der falschen Seite des Wärmetauschers.");
        }
    }
}
