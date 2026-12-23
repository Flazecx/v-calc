using Lueftungstool.Core.DuctNetwork;
using Lueftungstool.Wpf.Factories;
using Lueftungstool.Wpf.Services.Leitungsnetz;
using Lueftungstool.Wpf.Services.Material;
using Lueftungstool.Wpf.ViewModels;
using Lueftungstool.Wpf.ViewModels.Leitungsnetz;
using Lueftungstool.Wpf.ViewModels.Reporting;
using System.Linq;

namespace Lueftungstool.Tests.DuctNetwork;

/// <summary>
/// Leitungsnetz Phase 6: DXF-Export der 1-Strich-Skizze, Kanal-Aufmass für den
/// Materialauszug und der PDF-Report-Block (Teilstrecken + Stränge).
/// </summary>
public class LeitungsnetzExportTests
{
    /// <summary>Kleines Netz: Festpunkt → 30 m → Auslass (300 m³/h) in beiden Medien.</summary>
    private static LeitungsnetzViewModel VmMitNetz()
    {
        var vm = new LeitungsnetzViewModel(null, null);
        vm.ActiveTool = LeitungsnetzTool.Festpunkt;
        vm.CanvasClick(0, 0);
        vm.ActiveTool = LeitungsnetzTool.Auslass;
        vm.CanvasClick(30, 0);
        vm.ActiveTool = LeitungsnetzTool.Auswahl;
        vm.CanvasClick(30, 0);
        vm.EditVdotText = "300";
        vm.ApplyNodeEditCommand.Execute(null);
        vm.ActiveTool = LeitungsnetzTool.Zeichnen;
        vm.CanvasClick(0, 0);
        vm.CanvasClick(30, 0);
        return vm;
    }

    // ── DXF ───────────────────────────────────────────────────────────────────

    [Fact]
    public void DxfExport_ErzeugtLayerLinienUndBeschriftung()
    {
        var vm = VmMitNetz();
        var dxf = LeitungsnetzDxfExporter.Build(vm.ZuluftNetz, vm.AbluftNetz);

        Assert.Contains(dxf.Layers, l => l.Name == LeitungsnetzDxfExporter.LayerZul);
        Assert.Contains(dxf.Layers, l => l.Name == LeitungsnetzDxfExporter.LayerAbl);

        var lines = dxf.Entities.OfType<IxMilia.Dxf.Entities.DxfLine>().ToList();
        var line = Assert.Single(lines);
        Assert.Equal(LeitungsnetzDxfExporter.LayerZul, line.Layer);
        Assert.Equal(30000, line.P2.X - line.P1.X, 1);   // 30 m → 30'000 mm

        var circles = dxf.Entities.OfType<IxMilia.Dxf.Entities.DxfCircle>().ToList();
        Assert.Equal(2, circles.Count); // Auslass + Festpunkt

        var texts = dxf.Entities.OfType<IxMilia.Dxf.Entities.DxfText>().ToList();
        Assert.Contains(texts, t => t.Value.Contains("300"));   // V̇-Beschriftung
    }

    // ── Aufmass / Material ────────────────────────────────────────────────────

    [Fact]
    public void BuildAufmass_GruppiertNachDurchmesser()
    {
        var vm = VmMitNetz();
        var (rohre, ausZul, ausAbl) = vm.BuildAufmass();

        var rohr = Assert.Single(rohre);
        Assert.Equal("ZUL", rohr.Medium);
        Assert.Equal(0.224, rohr.DiameterM, 3);   // Rohr-Vorschlag für 300 m³/h
        Assert.Equal(30, rohr.LengthM, 1);
        Assert.Equal(1, ausZul);
        Assert.Equal(0, ausAbl);
    }

    [Fact]
    public void BuildAufmass_EckigerKanal_BleibtEckig()
    {
        var vm = VmMitNetz();
        var kante = vm.ZuluftNetz.Edges.Single();
        kante.WidthM = 0.4;
        kante.HeightM = 0.25;
        vm.RunAnalyze();

        var (rohre, _, _) = vm.BuildAufmass();

        var kanal = Assert.Single(rohre);
        Assert.True(kanal.IstEckig);
        Assert.Equal(0.0, kanal.DiameterM, 6);       // kein erfundener Rund-Durchmesser
        Assert.Equal(0.4, kanal.WidthM, 6);
        Assert.Equal(0.25, kanal.HeightM, 6);
        Assert.Equal(30, kanal.LengthM, 1);

        var positions = new LeitungsnetzMaterialProvider(vm).GenerateMaterialPositions(
            new MaterialGenerationContext(new SchemaViewModel(), null, "Anlage 1"));
        Assert.Contains(positions, p => p.Designation.Contains("Rechteckkanal 400×250") && p.Unit == "m");
        Assert.DoesNotContain(positions, p => p.Designation.Contains("Wickelfalzrohr"));
    }

    [Fact]
    public void BuildAufmass_OhneVolumenstrom_ErfindetKeineDimension()
    {
        var vm = VmMitNetz();
        vm.ZuluftNetz.Nodes.Single(n => n.Kind == DuctNodeKind.Auslass).Vdot_m3h = 0;
        vm.RunAnalyze();

        var (rohre, _, _) = vm.BuildAufmass();

        var ohne = Assert.Single(rohre);
        Assert.True(ohne.OhneDimension);
        Assert.Equal(30, ohne.LengthM, 1);

        var positions = new LeitungsnetzMaterialProvider(vm).GenerateMaterialPositions(
            new MaterialGenerationContext(new SchemaViewModel(), null, "Anlage 1"));
        Assert.Contains(positions, p => p.Designation.Contains("ohne Dimension") && p.Unit == "m");
        Assert.DoesNotContain(positions, p => p.Designation.Contains("Ø"));
    }

    [Fact]
    public void BuildAufmass_RundUndEckig_GetrennteZeilen()
    {
        var vm = VmMitNetz();
        // zweiter Abschnitt hinter dem Auslass: eckig, zu einem weiteren Auslass
        var erster = vm.ZuluftNetz.Nodes.Single(n => n.Kind == DuctNodeKind.Auslass);
        var ende = new DuctNode
        {
            X_m = 40, Y_m = 0, Z_m = erster.Z_m,     // gleiche Montagehöhe, also 10 m Leitung
            Kind = DuctNodeKind.Auslass, Vdot_m3h = 200,
        };
        vm.ZuluftNetz.Nodes.Add(ende);
        vm.ZuluftNetz.Edges.Add(new DuctEdge
        {
            FromNodeId = erster.Id, ToNodeId = ende.Id, WidthM = 0.3, HeightM = 0.2,
        });
        vm.RunAnalyze();

        var (rohre, ausZul, _) = vm.BuildAufmass();

        Assert.Equal(2, rohre.Count);
        Assert.False(rohre[0].IstEckig);             // rund zuerst
        Assert.Equal(30, rohre[0].LengthM, 1);
        Assert.True(rohre[1].IstEckig);
        Assert.Equal(10, rohre[1].LengthM, 1);
        Assert.Equal(2, ausZul);
    }

    [Fact]
    public void MaterialProvider_LiefertRohrUndAuslassPositionen()
    {
        var vm = VmMitNetz();
        var provider = new LeitungsnetzMaterialProvider(vm);

        var positions = provider.GenerateMaterialPositions(
            new MaterialGenerationContext(new SchemaViewModel(), null, "Anlage 1"));

        Assert.Contains(positions, p =>
            p.Designation.Contains("Wickelfalzrohr Ø 224 mm") && p.Unit == "m"
            && System.Math.Abs(p.Quantity - 30) < 0.2);
        Assert.Contains(positions, p =>
            p.Designation.Contains("Luftauslass (Zuluft)") && p.Quantity == 1);
        Assert.DoesNotContain(positions, p => p.Designation.Contains("Bogen")); // gerade Strecke
    }

    // ── PDF-Block ─────────────────────────────────────────────────────────────

    [Fact]
    public void PdfBlock_RendertTeilstreckenUndMassgebendenStrang()
    {
        var anlage = MakeAnlage(VmMitNetz());
        var ctx = ReportContextFactory.CreateForAnlage(
            anlage, new AnlagenInfoViewModel { ProjektName = "Test" }, new RoomsViewModel());

        Assert.NotNull(ctx.Leitungsnetz);
        Assert.Single(ctx.Leitungsnetz!.Teilstrecken);
        Assert.True(ctx.Leitungsnetz.Teilstrecken[0].IsMassgebend);

        var doc = MigraDocReportComposer.Build(
            ctx,
            new[] { new ReportBlockSpec(ReportBlockId.Leitungsnetz, "Leitungsnetz") },
            includeToc: false);
        var text = Reporting.ReportTextCollector.CollectText(doc);

        Assert.Contains("Leitungsnetz (1-Strich)", text);
        Assert.Contains("massgebender Strang", text);
        Assert.Contains("Ø224", text);
        Assert.Contains("Teilstrecken", text);
    }

    [Fact]
    public void PdfBlock_OhneNetz_RendertHinweis()
    {
        var anlage = MakeAnlage(new LeitungsnetzViewModel(null, null));
        var ctx = ReportContextFactory.CreateForAnlage(
            anlage, new AnlagenInfoViewModel(), new RoomsViewModel());

        var doc = MigraDocReportComposer.Build(
            ctx,
            new[] { new ReportBlockSpec(ReportBlockId.Leitungsnetz, "Leitungsnetz") },
            includeToc: false);
        var text = Reporting.ReportTextCollector.CollectText(doc);

        Assert.Contains("Kein Leitungsnetz gezeichnet", text);
    }

    [Fact]
    public void Tab_NenntDieRechenwerte_UndZeigtEckigeDimensionen()
    {
        var vm = VmMitNetz();
        var kante = vm.ZuluftNetz.Edges.Single();
        kante.WidthM = 0.4;
        kante.HeightM = 0.25;
        vm.RunAnalyze();

        Assert.Contains("400×250 (fest)", vm.Teilstrecken.Single().DimensionText);

        // Womit gerechnet wurde, steht im Tab – keine versteckten Annahmen
        Assert.Contains("ζ Bogen 90° = 0.3", vm.AnnahmenText);
        Assert.Contains("Abzweig = 1.5", vm.AnnahmenText);
        Assert.Contains("Durchgang = 0.3", vm.AnnahmenText);
        Assert.Contains("30 Pa je Auslass", vm.AnnahmenText);
        Assert.Contains("1 Pa/m", vm.AnnahmenText);
        Assert.Contains("Eigene Vorgaben", vm.AnnahmenText);
    }

    [Fact]
    public void PdfBlock_NenntDieRechenwerte()
    {
        var anlage = MakeAnlage(VmMitNetz());
        var ctx = ReportContextFactory.CreateForAnlage(
            anlage, new AnlagenInfoViewModel { ProjektName = "Test" }, new RoomsViewModel());

        var doc = MigraDocReportComposer.Build(
            ctx,
            new[] { new ReportBlockSpec(ReportBlockId.Leitungsnetz, "Leitungsnetz") },
            includeToc: false);
        var text = Reporting.ReportTextCollector.CollectText(doc);

        Assert.Contains("T-Stück Abzweig = 1.5", text);
        Assert.Contains("30 Pa je Auslass", text);
    }

    private static AnlageContentVm MakeAnlage(LeitungsnetzViewModel leitungsnetz)
    {
        var anlage = new AnlageViewModel { Name = "Anlage 1" };
        var rooms = new RoomsViewModel();
        var factory = new AnlageModuleFactory(new AnlagenInfoViewModel());
        var (fd, maint, ibn) = factory.CreateModules();
        return new AnlageContentVm(
            anlage,
            new SystemSizingViewModel(rooms),
            new TemperaturenViewModel(),
            fd, maint, ibn,
            leitungsnetz: leitungsnetz);
    }
}
