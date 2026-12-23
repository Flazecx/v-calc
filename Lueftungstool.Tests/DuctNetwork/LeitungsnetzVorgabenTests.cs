using System.IO;
using Lueftungstool.Core.DuctNetwork;
using Lueftungstool.Core.PressureLoss;
using Lueftungstool.Wpf.Persistence;
using Lueftungstool.Wpf.Services;
using Lueftungstool.Wpf.ViewModels;
using Lueftungstool.Wpf.ViewModels.Leitungsnetz;

namespace Lueftungstool.Tests.DuctNetwork;

/// <summary>
/// Rechenwerte für Formstücke und Leitungsnetz als eigene Vorgaben des Anwenders: ζ für Bogen
/// und T-Stück, Druckverlust je Auslass und die Grenze des Druckgefälles. Ohne eigene Werte
/// gelten die Startwerte des Programms; das Leitungsnetz und die ζ-Hilfe der
/// Druckverlusttabelle verwenden dieselben Zahlen. Alle Zahlen hier sind frei erfunden.
/// </summary>
[Collection(EigeneVorgabenCollection.Name)]
public class LeitungsnetzVorgabenTests : IDisposable
{
    private readonly string _file = Path.Combine(Path.GetTempPath(), $"vcalc-test-vorgaben-{Guid.NewGuid():N}.json");

    public LeitungsnetzVorgabenTests()
    {
        VorgabenStore.OverrideFilePath = _file;
        EigeneVorgaben.Zuruecksetzen();
    }

    public void Dispose()
    {
        EigeneVorgaben.Zuruecksetzen();
        VorgabenStore.OverrideFilePath = null;
        if (File.Exists(_file)) File.Delete(_file);
    }

    private static VorgabenDto Eigene(
        double? bogen = null, double? abzweig = null, double? durchgang = null,
        double? auslass = null, double? rMax = null) => new()
    {
        Leitungsnetz = new LeitungsnetzVorgabenDto
        {
            ZetaBogen90 = bogen,
            ZetaTAbzweig = abzweig,
            ZetaTDurchgang = durchgang,
            AuslassDp_Pa = auslass,
            RMax_PaProM = rMax,
        },
    };

    // ── Rechenvorgaben ───────────────────────────────────────────────────────

    [Fact]
    public void Optionen_OhneEigeneWerte_SindDieStartwerte()
    {
        var start = new DuctCalcOptions();
        var o = EigeneVorgaben.LeitungsnetzOptionen(450, 18);

        Assert.Equal(450, o.AltitudeM);
        Assert.Equal(18, o.AirTempC);
        Assert.Equal(start.ZetaBogen90, o.ZetaBogen90);
        Assert.Equal(start.ZetaTAbzweig, o.ZetaTAbzweig);
        Assert.Equal(start.ZetaTDurchgang, o.ZetaTDurchgang);
        Assert.Equal(start.AuslassDpPa, o.AuslassDpPa);
        Assert.Equal(start.MaxRPaPerM, o.MaxRPaPerM);
    }

    [Fact]
    public void Optionen_MitEigenenWerten_VerwendenDiese()
    {
        EigeneVorgaben.Anwenden(Eigene(bogen: 0.45, abzweig: 1.9, durchgang: 0.1, auslass: 55, rMax: 0.8));

        var o = EigeneVorgaben.LeitungsnetzOptionen(0, 20);

        Assert.Equal(0.45, o.ZetaBogen90);
        Assert.Equal(1.9, o.ZetaTAbzweig);
        Assert.Equal(0.1, o.ZetaTDurchgang);
        Assert.Equal(55, o.AuslassDpPa);
        Assert.Equal(0.8, o.MaxRPaPerM);
    }

    [Fact]
    public void Optionen_NullIstEinEigenerWert_AusserBeimDruckgefaelle()
    {
        // ζ = 0 und Auslass 0 Pa sind bewusste Angaben; ein Druckgefälle von 0 ergäbe keine Dimension
        EigeneVorgaben.Anwenden(Eigene(durchgang: 0, auslass: 0, rMax: 0));

        var o = EigeneVorgaben.LeitungsnetzOptionen(0, 20);

        Assert.Equal(0, o.ZetaTDurchgang);
        Assert.Equal(0, o.AuslassDpPa);
        Assert.Equal(new DuctCalcOptions().MaxRPaPerM, o.MaxRPaPerM);
    }

    [Theory]
    [InlineData(-1.0)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Optionen_UnbrauchbareWerte_FallenAufDenStartwertZurueck(double wert)
    {
        EigeneVorgaben.Anwenden(Eigene(bogen: wert, abzweig: wert, durchgang: wert, auslass: wert, rMax: wert));

        var start = new DuctCalcOptions();
        var o = EigeneVorgaben.LeitungsnetzOptionen(0, 20);

        Assert.Equal(start.ZetaBogen90, o.ZetaBogen90);
        Assert.Equal(start.ZetaTAbzweig, o.ZetaTAbzweig);
        Assert.Equal(start.ZetaTDurchgang, o.ZetaTDurchgang);
        Assert.Equal(start.AuslassDpPa, o.AuslassDpPa);
        Assert.True(o.MaxRPaPerM > 0 && double.IsFinite(o.MaxRPaPerM));
    }

    // ── Ablage ───────────────────────────────────────────────────────────────

    [Fact]
    public void Store_SaveAndLoad_KeepsTheValues()
    {
        VorgabenStore.Save(Eigene(bogen: 0.45, abzweig: 1.9, durchgang: 0, auslass: 55, rMax: 0.8));

        var l = VorgabenStore.Load().Leitungsnetz;

        Assert.Equal(0.45, l.ZetaBogen90);
        Assert.Equal(1.9, l.ZetaTAbzweig);
        Assert.Equal(0, l.ZetaTDurchgang);
        Assert.Equal(55, l.AuslassDp_Pa);
        Assert.Equal(0.8, l.RMax_PaProM);
    }

    [Fact]
    public void Store_FileFromBeforeTheSection_StillLoads()
    {
        File.WriteAllText(_file, """{ "FileType": "Vorgaben", "Wrg": { "UebrigeSysteme_Pct": 60 } }""");

        var dto = VorgabenStore.Load();

        Assert.NotNull(dto.Leitungsnetz);
        Assert.Null(dto.Leitungsnetz.ZetaBogen90);
        Assert.Equal(60, dto.Wrg.UebrigeSysteme_Pct);
    }

    [Fact]
    public void Store_SectionNull_StillLoads()
    {
        File.WriteAllText(_file, """{ "FileType": "Vorgaben", "Leitungsnetz": null }""");

        Assert.NotNull(VorgabenStore.Load().Leitungsnetz);
    }

    // ── Dialog ───────────────────────────────────────────────────────────────

    [Fact]
    public void Dialog_OhneEigeneWerte_ZeigtLeereFelderUndDieStartwerteDaneben()
    {
        var vm = new VorgabenViewModel();

        Assert.Equal("", vm.ZetaBogen90);
        Assert.Equal("", vm.ZetaTAbzweig);
        Assert.Equal("", vm.ZetaTDurchgang);
        Assert.Equal("", vm.AuslassDp);
        Assert.Equal("", vm.RMax);

        Assert.Contains("Startwert 0.3", vm.StartZetaBogen90);
        Assert.Contains("Startwert 1.5", vm.StartZetaTAbzweig);
        Assert.Contains("Startwert 0.3", vm.StartZetaTDurchgang);
        Assert.Contains("Startwert 30", vm.StartAuslassDp);
        Assert.Contains("[Pa]", vm.StartAuslassDp);
        Assert.Contains("Startwert 1", vm.StartRMax);
        Assert.Contains("[Pa/m]", vm.StartRMax);
    }

    [Fact]
    public void Dialog_Speichern_SetztDieWerteInKraft_AuchMitKomma()
    {
        var vm = new VorgabenViewModel
        {
            ZetaBogen90 = "0,45",
            ZetaTAbzweig = "1.9",
            ZetaTDurchgang = "0",
            AuslassDp = "55",
            RMax = "0,8",
        };

        vm.Speichern();

        var o = EigeneVorgaben.LeitungsnetzOptionen(0, 20);
        Assert.Equal(0.45, o.ZetaBogen90);
        Assert.Equal(1.9, o.ZetaTAbzweig);
        Assert.Equal(0, o.ZetaTDurchgang);
        Assert.Equal(55, o.AuslassDpPa);
        Assert.Equal(0.8, o.MaxRPaPerM);

        // Beim nächsten Öffnen stehen sie wieder in den Feldern
        var wieder = new VorgabenViewModel();
        Assert.Equal("0.45", wieder.ZetaBogen90);
        Assert.Equal("1.9", wieder.ZetaTAbzweig);
        Assert.Equal("0", wieder.ZetaTDurchgang);
        Assert.Equal("55", wieder.AuslassDp);
        Assert.Equal("0.8", wieder.RMax);
    }

    [Fact]
    public void Dialog_LeeresOderUnlesbaresFeld_HeisstStartwert()
    {
        var vm = new VorgabenViewModel { ZetaBogen90 = "", ZetaTAbzweig = "abc", AuslassDp = "-5", RMax = "0" };

        var l = vm.ToDto().Leitungsnetz;

        Assert.Null(l.ZetaBogen90);
        Assert.Null(l.ZetaTAbzweig);
        Assert.Null(l.AuslassDp_Pa);
        Assert.Null(l.RMax_PaProM);
    }

    // ── ζ-Hilfe und Leitungsnetz: dieselben Zahlen ───────────────────────────

    [Fact]
    public void ZetaHilfe_OhneEigeneWerte_SchlaegtDieStartwerteVor()
    {
        var hilfe = new ZetaHelperViewModel();

        Assert.Equal(ZetaStartwerte.Alle.Count, hilfe.Fittings.Count);
        Assert.Equal(ZetaStartwerte.RohrBogen90,
            hilfe.Fittings.Single(f => f.Name == ZetaStartwerte.NameRohrBogen90).ZetaPerPiece);
        Assert.Equal(ZetaStartwerte.TStueckAbzweig,
            hilfe.Fittings.Single(f => f.Name == ZetaStartwerte.NameTStueckAbzweig).ZetaPerPiece);
        Assert.Equal(ZetaStartwerte.TStueckDurchgang,
            hilfe.Fittings.Single(f => f.Name == ZetaStartwerte.NameTStueckDurchgang).ZetaPerPiece);
    }

    [Fact]
    public void ZetaHilfe_UndLeitungsnetz_RechnenMitDenselbenStartwerten()
    {
        var netz = new DuctCalcOptions();
        var hilfe = new ZetaHelperViewModel();

        Assert.Equal(netz.ZetaBogen90,
            hilfe.Fittings.Single(f => f.Name == ZetaStartwerte.NameRohrBogen90).ZetaPerPiece);
        Assert.Equal(netz.ZetaTAbzweig,
            hilfe.Fittings.Single(f => f.Name == ZetaStartwerte.NameTStueckAbzweig).ZetaPerPiece);
        Assert.Equal(netz.ZetaTDurchgang,
            hilfe.Fittings.Single(f => f.Name == ZetaStartwerte.NameTStueckDurchgang).ZetaPerPiece);
    }

    [Fact]
    public void ZetaHilfe_MitEigenenWerten_SchlaegtDieseVor()
    {
        EigeneVorgaben.Anwenden(Eigene(bogen: 0.45, abzweig: 1.9, durchgang: 0.1));

        var hilfe = new ZetaHelperViewModel();

        Assert.Equal(0.45, hilfe.Fittings.Single(f => f.Name == ZetaStartwerte.NameRohrBogen90).ZetaPerPiece);
        Assert.Equal(1.9, hilfe.Fittings.Single(f => f.Name == ZetaStartwerte.NameTStueckAbzweig).ZetaPerPiece);
        Assert.Equal(0.1, hilfe.Fittings.Single(f => f.Name == ZetaStartwerte.NameTStueckDurchgang).ZetaPerPiece);

        // die übrigen Formstücke bleiben bei ihren Startwerten
        Assert.Equal(ZetaStartwerte.RohrBogen90Eng,
            hilfe.Fittings.Single(f => f.Name == "Rohrbogen 90° (r/D = 1,0)").ZetaPerPiece);
    }

    [Fact]
    public void ZetaHilfe_SummeAusStueckzahlUndBeiwert()
    {
        var hilfe = new ZetaHelperViewModel();
        hilfe.Fittings.Single(f => f.Name == ZetaStartwerte.NameRohrBogen90).Count = 3;
        hilfe.Fittings.Single(f => f.Name == ZetaStartwerte.NameTStueckAbzweig).Count = 1;

        Assert.Equal(3 * ZetaStartwerte.RohrBogen90 + ZetaStartwerte.TStueckAbzweig, hilfe.TotalZeta, 9);
    }

    // ── Wirkung im Tab ───────────────────────────────────────────────────────

    /// <summary>Festpunkt → 10 m → Auslass (300 m³/h) auf der Zuluftseite.</summary>
    private static LeitungsnetzViewModel EinfachesNetz()
    {
        var vm = new LeitungsnetzViewModel(null, null)
        {
            CalcOptionsProvider = () => EigeneVorgaben.LeitungsnetzOptionen(0, 20),
        };
        var f = new DuctNode { X_m = 0, Y_m = 0, Kind = DuctNodeKind.Festpunkt };
        var a = new DuctNode { X_m = 10, Y_m = 0, Kind = DuctNodeKind.Auslass, Vdot_m3h = 300, Label = "Auslass" };
        vm.ZuluftNetz.Nodes.Add(f);
        vm.ZuluftNetz.Nodes.Add(a);
        vm.ZuluftNetz.Edges.Add(new DuctEdge { FromNodeId = f.Id, ToNodeId = a.Id });
        return vm;
    }

    [Fact]
    public void Tab_RechnetMitDemEigenenAuslassDruckverlust()
    {
        var vm = EinfachesNetz();
        vm.RunAnalyze();
        Assert.Equal(30.0, vm.TransferRowsZuluft.Last().DeviceDpPa, 6);

        EigeneVorgaben.Anwenden(Eigene(auslass: 55));
        vm.RunAnalyze();

        Assert.Equal(55.0, vm.TransferRowsZuluft.Last().DeviceDpPa, 6);
    }

    [Fact]
    public void Tab_EigenesDruckgefaelle_VergroessertDenVorschlag()
    {
        var vm = EinfachesNetz();
        vm.RunAnalyze();
        var vorher = vm.TransferRowsZuluft.First().DiameterM;

        EigeneVorgaben.Anwenden(Eigene(rMax: 0.05));
        vm.RunAnalyze();

        Assert.True(vm.TransferRowsZuluft.First().DiameterM > vorher);
    }
}
