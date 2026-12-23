using System.Linq;
using System.Text.Json;
using CoreMedium = Lueftungstool.Core.Domain.Medium;
using Lueftungstool.Core.DuctNetwork;
using Lueftungstool.Core.PressureLoss;
using Lueftungstool.Wpf.Persistence;
using Lueftungstool.Wpf.ViewModels;
using Lueftungstool.Wpf.ViewModels.Leitungsnetz;

namespace Lueftungstool.Tests.DuctNetwork;

/// <summary>
/// Übergabe Leitungsnetz → Druckverlust-Tab: der massgebende Strang wird auf Knopfdruck
/// als Zeilen eingetragen. Die Tabelle rechnet denselben Druckverlust wie das Netz, eine
/// erneute Übergabe ersetzt statt zu verdoppeln, und von selbst wird nie geschrieben.
/// </summary>
public class LeitungsnetzUebernahmeTests
{
    // ── Hilfen ───────────────────────────────────────────────────────────

    private static DuctNode Fest(double x, double y) =>
        new() { X_m = x, Y_m = y, Kind = DuctNodeKind.Festpunkt };

    private static DuctNode Punkt(double x, double y) =>
        new() { X_m = x, Y_m = y, Kind = DuctNodeKind.Punkt };

    private static DuctNode Auslass(double x, double y, double vdot, string? label = null) =>
        new() { X_m = x, Y_m = y, Kind = DuctNodeKind.Auslass, Vdot_m3h = vdot, Label = label };

    private static void Connect(DuctNetworkModel net, DuctNode a, DuctNode b,
        double? diameterM = null, double? widthM = null, double? heightM = null)
        => net.Edges.Add(new DuctEdge
        {
            FromNodeId = a.Id, ToNodeId = b.Id,
            DiameterM = diameterM, WidthM = widthM, HeightM = heightM,
        });

    /// <summary>
    /// Stamm 8 m vom Festpunkt, dann Abzweig: naher Auslass (4 m, 200 m³/h) und ferner
    /// Auslass über einen Bogen (12 m + 6 m, 300 m³/h). Der ferne Auslass ist massgebend.
    /// </summary>
    private static DuctNode FillBranchNet(DuctNetworkModel net, string farLabel = "Büro 2")
    {
        var f = Fest(0, 0);
        var t = Punkt(8, 0);
        var near = Auslass(8, 4, 200, "Büro 1");
        var corner = Punkt(20, 0);
        var far = Auslass(20, 6, 300, farLabel);
        net.Nodes.AddRange(new[] { f, t, near, corner, far });
        Connect(net, f, t);
        Connect(net, t, near);
        Connect(net, t, corner);
        Connect(net, corner, far);
        return far;
    }

    private static (DuctCalcResult calc, IReadOnlyList<DuctTransferRow> rows) Transfer(
        DuctNetworkModel net, DuctCalcOptions? options = null)
    {
        var calc = DuctNetworkCalculator.Calculate(net, DuctRouteGraph.Analyze(net), options);
        return (calc, DuctNetworkTransfer.BuildRows(net, calc, options));
    }

    /// <summary>Leitungsnetz-Tab mit angeschlossenem Druckverlust-Tab (wie in einer Anlage).</summary>
    private static (LeitungsnetzViewModel netz, DuctLossViewModel duct) Connected()
    {
        var duct = new DuctLossViewModel();
        var netz = new LeitungsnetzViewModel(null, null) { Druckverlust = duct };
        return (netz, duct);
    }

    private static double SumFromNetz(DuctLossViewModel duct, bool supply = true)
        => (supply ? duct.SupplySegments : duct.ExhaustSegments)
            .Where(r => r.IsFromLeitungsnetz)
            .Sum(r => r.DpTotalPa ?? 0);

    // ── Kern: Strang → Zeilen ────────────────────────────────────────────

    [Fact]
    public void Rows_EinfacherStrang_RohrUndAuslass()
    {
        var net = new DuctNetworkModel();
        var f = Fest(0, 0);
        var a = Auslass(10, 0, 300, "Drallauslass");
        net.Nodes.AddRange(new[] { f, a });
        Connect(net, f, a);

        var (_, rows) = Transfer(net);

        Assert.Equal(2, rows.Count);

        var rohr = rows[0];
        Assert.Equal(DuctItemType.Rohr, rohr.ItemType);
        Assert.Equal(0.224, rohr.DiameterM, 3);
        Assert.Equal(10.0, rohr.LengthM, 6);
        Assert.Equal(300.0, rohr.Vdot_m3h, 6);
        Assert.Equal(0.10, rohr.RoughnessMm, 6);
        Assert.Equal(0.0, rohr.ZetaSum, 6);
        Assert.StartsWith(DuctNetworkTransfer.LabelPrefix, rohr.Label);

        var auslass = rows[1];
        Assert.Equal(DuctItemType.Geraet, auslass.ItemType);
        Assert.Equal(30.0, auslass.DeviceDpPa, 6);
        Assert.Equal("Leitungsnetz · Drallauslass", auslass.Label);
    }

    [Fact]
    public void Rows_NurMassgebenderStrang_MitBogenUndAbzweigInDerBezeichnung()
    {
        var net = new DuctNetworkModel();
        FillBranchNet(net);

        var (calc, rows) = Transfer(net);

        var massgebend = calc.Straenge.Single(s => s.IsMassgebend);
        Assert.Equal("Büro 2", massgebend.AuslassLabel);

        // Stamm + Strecke zum fernen Auslass + Auslass; der nahe Abzweig gehört nicht dazu
        Assert.Equal(3, rows.Count);
        Assert.Equal(500.0, rows[0].Vdot_m3h, 6);
        Assert.Equal(300.0, rows[1].Vdot_m3h, 6);
        Assert.Equal(18.0, rows[1].LengthM, 6);
        // gerade durch das T-Stück, danach ein Bogen
        Assert.Equal(ZetaStartwerte.TStueckDurchgang + ZetaStartwerte.RohrBogen90, rows[1].ZetaSum, 6);
        Assert.Contains("1 Bogen", rows[1].Label);
        Assert.Contains("T-Durchgang", rows[1].Label);
        Assert.Equal("Leitungsnetz · Büro 2", rows[2].Label);
    }

    [Fact]
    public void Rows_AbzweigAlsMassgebenderStrang_HeisstTAbzweig()
    {
        // Stamm 5 m, dann geradeaus ein naher Auslass und seitlich ein langer Abzweig
        var net = new DuctNetworkModel();
        var f = Fest(0, 0);
        var t = Punkt(5, 0);
        var nah = Auslass(7, 0, 200, "Nah");
        var weit = Auslass(5, 40, 200, "Weit");
        net.Nodes.AddRange(new[] { f, t, nah, weit });
        Connect(net, f, t);
        Connect(net, t, nah);
        Connect(net, t, weit);

        var (calc, rows) = Transfer(net);

        Assert.Equal("Weit", calc.Straenge.Single(s => s.IsMassgebend).AuslassLabel);
        Assert.Equal(ZetaStartwerte.TStueckAbzweig, rows[1].ZetaSum, 6);
        Assert.Contains("T-Abzweig", rows[1].Label);
        Assert.DoesNotContain("Bogen", rows[1].Label);           // die Umlenkung ist das T-Stück
    }

    [Fact]
    public void Rows_AuslassInDerLeitung_BekommtSeineEigeneZeile()
    {
        // Hinter dem Auslass geht die Leitung als Stummel ohne Auslass weiter
        var net = new DuctNetworkModel();
        var f = Fest(0, 0);
        var a = Auslass(10, 0, 200, "Gitter");
        var ende = Punkt(14, 0);
        net.Nodes.AddRange(new[] { f, a, ende });
        Connect(net, f, a);
        Connect(net, a, ende);

        var (calc, rows) = Transfer(net);

        var strang = Assert.Single(calc.Straenge);
        Assert.Equal(30.0, strang.AuslassDpPa, 6);

        Assert.Equal(2, rows.Count);
        Assert.Equal(DuctItemType.Rohr, rows[0].ItemType);
        Assert.Equal(10.0, rows[0].LengthM, 6);
        Assert.Equal(DuctItemType.Geraet, rows[1].ItemType);
        Assert.Equal("Leitungsnetz · Gitter", rows[1].Label);
        Assert.Equal(30.0, rows[1].DeviceDpPa, 6);
        Assert.Equal(200.0, rows[1].Vdot_m3h, 6);
    }

    [Fact]
    public void Rows_Abluft_InStroemungsrichtungVomDurchlassZumFestpunkt()
    {
        var net = new DuctNetworkModel { Medium = CoreMedium.Abluft };
        FillBranchNet(net);

        var (_, rows) = Transfer(net);

        Assert.Equal(DuctItemType.Geraet, rows[0].ItemType);     // Durchlass zuerst
        Assert.Equal(300.0, rows[1].Vdot_m3h, 6);
        Assert.Equal(500.0, rows[2].Vdot_m3h, 6);                // Stamm zuletzt
    }

    [Fact]
    public void Rows_FestEckigeKante_WirdKanalzeile()
    {
        var net = new DuctNetworkModel();
        var f = Fest(0, 0);
        var a = Auslass(10, 0, 1200);
        net.Nodes.AddRange(new[] { f, a });
        Connect(net, f, a, widthM: 0.4, heightM: 0.25);

        var (_, rows) = Transfer(net);

        var kanal = rows[0];
        Assert.Equal(DuctItemType.Kanal, kanal.ItemType);
        Assert.Equal(0.4, kanal.WidthM, 6);
        Assert.Equal(0.25, kanal.HeightM, 6);
        Assert.Equal(0.0, kanal.DiameterM, 6);
        Assert.Equal(0.15, kanal.RoughnessMm, 6);
    }

    [Fact]
    public void Rows_MehrereFestpunkte_StrangMitDemGroesstenDruckverlust()
    {
        var net = new DuctNetworkModel();
        var f1 = Fest(0, 0);
        var a1 = Auslass(5, 0, 300, "kurz");
        var f2 = Fest(0, 50);
        var a2 = Auslass(40, 50, 300, "lang");
        net.Nodes.AddRange(new[] { f1, a1, f2, a2 });
        Connect(net, f1, a1);
        Connect(net, f2, a2);

        var (calc, rows) = Transfer(net);

        Assert.Equal(2, calc.Straenge.Count(s => s.IsMassgebend));   // je Festpunkt einer
        Assert.Equal(40.0, rows[0].LengthM, 6);
        Assert.Equal("Leitungsnetz · lang", rows[^1].Label);
    }

    [Fact]
    public void Rows_OhneStrang_Leer()
    {
        var net = new DuctNetworkModel();
        net.Nodes.Add(Auslass(10, 0, 300));          // kein Festpunkt, keine Leitung

        var (_, rows) = Transfer(net);

        Assert.Empty(rows);
    }

    // ── Tabelle rechnet dasselbe wie das Netz ────────────────────────────

    [Fact]
    public void Tabelle_RechnetDenselbenDruckverlustWieDasNetz()
    {
        var net = new DuctNetworkModel();
        FillBranchNet(net);
        var (calc, rows) = Transfer(net);

        var duct = new DuctLossViewModel();          // 0 m ü. M., 20 °C wie die Netz-Vorgabe
        duct.ApplyLeitungsnetz(isSupply: true, rows);

        Assert.True(calc.MaxDpPa > 30);
        Assert.Equal(calc.MaxDpPa, SumFromNetz(duct), 6);
        Assert.Equal(calc.MaxDpPa, duct.NetworkSupplyPa, 6);     // zählt zum Kanalnetz (Δp ext.)
        Assert.Equal(0.0, duct.DeviceSupplyPa, 6);
    }

    [Fact]
    public void Tabelle_RechnetDasselbe_AuchInDerHoeheUndBeiAndererTemperatur()
    {
        var (netz, duct) = Connected();
        duct.GetAltitudeM = () => 1500;
        duct.AirTempC = 12;
        netz.CalcOptionsProvider = () => new DuctCalcOptions { AltitudeM = 1500, AirTempC = 12 };
        FillBranchNet(netz.ZuluftNetz);
        netz.RunAnalyze();

        var seaLevel = Transfer(netz.ZuluftNetz).calc.MaxDpPa;
        netz.ErgebnisUebernehmenCommand.Execute(null);

        var inDerHoehe = SumFromNetz(duct);
        Assert.True(inDerHoehe < seaLevel);                      // dünnere Luft, kleinerer Druckverlust
        Assert.Contains($"{inDerHoehe:0} Pa", netz.UebernahmeText);
        Assert.False(duct.LeitungsnetzWeichtAbSupply);
    }

    // ── Knopf «Ergebnis übernehmen» ──────────────────────────────────────

    [Fact]
    public void Knopf_NurMitZielUndStrangBedienbar()
    {
        var ohneZiel = new LeitungsnetzViewModel(null, null);
        FillBranchNet(ohneZiel.ZuluftNetz);
        ohneZiel.RunAnalyze();
        Assert.False(ohneZiel.ErgebnisUebernehmenCommand.CanExecute(null));

        var (netz, _) = Connected();
        Assert.False(netz.ErgebnisUebernehmenCommand.CanExecute(null));    // noch kein Netz

        FillBranchNet(netz.ZuluftNetz);
        netz.RunAnalyze();
        Assert.True(netz.ErgebnisUebernehmenCommand.CanExecute(null));
    }

    [Fact]
    public void Uebernahme_TraegtZeilenEin_UndErsetztDieLeereVorgabezeile()
    {
        var (netz, duct) = Connected();
        FillBranchNet(netz.ZuluftNetz);
        netz.RunAnalyze();

        netz.ErgebnisUebernehmenCommand.Execute(null);

        Assert.Equal(3, duct.SupplySegments.Count);
        Assert.All(duct.SupplySegments, r => Assert.True(r.IsFromLeitungsnetz));
        Assert.All(duct.SupplySegments, r => Assert.False(r.AutoVdot));
        Assert.Equal(new[] { 1, 2, 3 }, duct.SupplySegments.Select(r => r.Nr));
        Assert.Equal("Wickelfalzrohr", duct.SupplySegments[0].Material);
        Assert.Contains("Zuluft 3 Zeilen", netz.UebernahmeText);

        // die Abluftseite bleibt unberührt
        Assert.Single(duct.ExhaustSegments);
        Assert.DoesNotContain(duct.ExhaustSegments, r => r.IsFromLeitungsnetz);
    }

    [Fact]
    public void Uebernahme_LaesstEineLuftseiteAus_DieEsInDerAnlageNichtGibt()
    {
        var (netz, duct) = Connected();
        FillBranchNet(netz.ZuluftNetz);
        FillBranchNet(netz.AbluftNetz);
        netz.RunAnalyze();
        duct.SetAirSides(hasSupply: false, hasExhaust: true);          // reine Abluftanlage

        netz.ErgebnisUebernehmenCommand.Execute(null);

        Assert.DoesNotContain(duct.SupplySegments, r => r.IsFromLeitungsnetz);
        Assert.Contains(duct.ExhaustSegments, r => r.IsFromLeitungsnetz);
        Assert.Contains("Zuluft nicht übernommen", netz.UebernahmeText);
        Assert.Contains("Abluft 3 Zeilen", netz.UebernahmeText);
    }

    [Fact]
    public void Knopf_NichtBedienbar_WennNurDieFehlendeLuftseiteEinNetzHat()
    {
        var (netz, duct) = Connected();
        FillBranchNet(netz.ZuluftNetz);
        netz.RunAnalyze();
        Assert.True(netz.ErgebnisUebernehmenCommand.CanExecute(null));

        duct.SetAirSides(hasSupply: false, hasExhaust: true);

        Assert.False(netz.ErgebnisUebernehmenCommand.CanExecute(null));
    }

    [Fact]
    public void Uebernahme_LaesstEigeneZeilenUndApparateStehen()
    {
        var (netz, duct) = Connected();
        duct.SyncSchemaDevices(
            supply: new[] { (deviceId: 1, name: "Filter", dpPa: 100.0) },
            exhaust: System.Array.Empty<(int, string, double)>());
        var eigene = duct.SupplySegments.Single(r => !r.IsAutoFromSchema);
        eigene.Label = "Hauptkanal bis Steigzone";
        eigene.WidthM = 0.6;
        eigene.HeightM = 0.4;
        eigene.LengthM = 15;
        eigene.VdotM3h = 500;

        FillBranchNet(netz.ZuluftNetz);
        netz.RunAnalyze();
        netz.ErgebnisUebernehmenCommand.Execute(null);

        Assert.Equal(5, duct.SupplySegments.Count);
        Assert.True(duct.SupplySegments[0].IsAutoFromSchema);
        Assert.Same(eigene, duct.SupplySegments[1]);
        Assert.Equal(15.0, eigene.LengthM, 6);
        Assert.All(duct.SupplySegments.Skip(2), r => Assert.True(r.IsFromLeitungsnetz));
        Assert.Equal(100.0, duct.DeviceSupplyPa, 6);
    }

    [Fact]
    public void Uebernahme_Wiederholt_ErsetztAnDerselbenStelle()
    {
        var (netz, duct) = Connected();
        FillBranchNet(netz.ZuluftNetz);
        netz.RunAnalyze();
        netz.ErgebnisUebernehmenCommand.Execute(null);

        // eigene Zeile hinter dem übernommenen Block
        duct.AddSupplyCommand.Execute(null);
        var eigene = duct.SupplySegments.Last();
        eigene.Label = "Wetterschutzgitter";
        eigene.ItemType = DuctItemType.Geraet;
        eigene.DeviceDpPa = 25;

        // Netz ändern: ferner Auslass braucht mehr Luft
        netz.ZuluftNetz.Nodes.Single(n => n.Label == "Büro 2").Vdot_m3h = 450;
        netz.RunAnalyze();
        netz.ErgebnisUebernehmenCommand.Execute(null);

        Assert.Equal(4, duct.SupplySegments.Count);              // 3 aus dem Netz + 1 eigene, nichts doppelt
        Assert.Same(eigene, duct.SupplySegments[3]);
        Assert.Equal(650.0, duct.SupplySegments[0].VdotM3h, 6);  // neuer Stamm-Volumenstrom

        // … und die Zeilen sind die des massgebenden Strangs der neuen Rechnung
        Assert.Equal(netz.TransferRowsZuluft[1].Vdot_m3h, duct.SupplySegments[1].VdotM3h, 6);
        Assert.Equal(netz.TransferRowsZuluft[2].Label, duct.SupplySegments[2].Label);
    }

    [Fact]
    public void Uebernahme_Abluft_GehtAufDieAbluftseite()
    {
        var (netz, duct) = Connected();
        FillBranchNet(netz.AbluftNetz);
        netz.RunAnalyze();

        netz.ErgebnisUebernehmenCommand.Execute(null);

        Assert.Equal(3, duct.ExhaustSegments.Count(r => r.IsFromLeitungsnetz));
        Assert.DoesNotContain(duct.SupplySegments, r => r.IsFromLeitungsnetz);
        Assert.Equal(DuctItemType.Geraet, duct.ExhaustSegments[0].ItemType);
        Assert.Contains("Abluft 3 Zeilen", netz.UebernahmeText);
    }

    // ── Keine Automatik, aber sichtbare Abweichung ───────────────────────

    [Fact]
    public void Netzaenderung_SchreibtNichtVonSelbst_MeldetAberDieAbweichung()
    {
        var (netz, duct) = Connected();
        FillBranchNet(netz.ZuluftNetz);
        netz.RunAnalyze();
        netz.ErgebnisUebernehmenCommand.Execute(null);

        var before = duct.TotalSupplyPa;
        Assert.False(duct.LeitungsnetzWeichtAbSupply);
        Assert.Contains("entspricht dem aktuellen Leitungsnetz", duct.LeitungsnetzHinweisSupply);

        netz.ZuluftNetz.Nodes.Single(n => n.Label == "Büro 2").Vdot_m3h = 450;
        netz.RunAnalyze();

        Assert.Equal(before, duct.TotalSupplyPa, 6);             // Tabelle unverändert
        Assert.True(duct.LeitungsnetzWeichtAbSupply);
        Assert.Contains("weicht vom aktuellen Leitungsnetz ab", duct.LeitungsnetzHinweisSupply);

        netz.ErgebnisUebernehmenCommand.Execute(null);

        Assert.False(duct.LeitungsnetzWeichtAbSupply);
        Assert.Equal(Transfer(netz.ZuluftNetz).calc.MaxDpPa, SumFromNetz(duct), 6);   // wieder Stand des Netzes
    }

    [Fact]
    public void VonHandGeaenderteZeile_WirdAlsAbweichungGemeldet()
    {
        var (netz, duct) = Connected();
        FillBranchNet(netz.ZuluftNetz);
        netz.RunAnalyze();
        netz.ErgebnisUebernehmenCommand.Execute(null);

        duct.SupplySegments[1].LengthM = 25;         // der Planer weiss es besser

        Assert.True(duct.LeitungsnetzWeichtAbSupply);
        Assert.False(duct.LeitungsnetzWeichtAbExhaust);
    }

    [Fact]
    public void NetzGeloescht_ZeilenBleiben_HinweisNenntDenFehlendenStrang()
    {
        var (netz, duct) = Connected();
        FillBranchNet(netz.ZuluftNetz);
        netz.RunAnalyze();
        netz.ErgebnisUebernehmenCommand.Execute(null);

        netz.ZuluftNetz.Nodes.Clear();
        netz.ZuluftNetz.Edges.Clear();
        netz.RunAnalyze();

        Assert.Equal(3, duct.SupplySegments.Count(r => r.IsFromLeitungsnetz));
        Assert.True(duct.LeitungsnetzWeichtAbSupply);
        Assert.Contains("keinen Strang mehr", duct.LeitungsnetzHinweisSupply);
        Assert.False(netz.ErgebnisUebernehmenCommand.CanExecute(null));
    }

    [Fact]
    public void OhneUebernahme_KeinHinweis()
    {
        var (netz, duct) = Connected();
        FillBranchNet(netz.ZuluftNetz);
        netz.RunAnalyze();

        Assert.Equal("", duct.LeitungsnetzHinweisSupply);
        Assert.False(duct.LeitungsnetzWeichtAbSupply);
        Assert.DoesNotContain(duct.SupplySegments, r => r.IsFromLeitungsnetz);
    }

    [Fact]
    public void LuftzustandDerAnlage_Geaendert_NetzRechnetNach()
    {
        var (netz, duct) = Connected();
        var altitude = 0.0;
        duct.GetAltitudeM = () => altitude;
        netz.CalcOptionsProvider = () => new DuctCalcOptions { AltitudeM = altitude, AirTempC = duct.AirTempC };
        FillBranchNet(netz.ZuluftNetz);
        netz.RunAnalyze();
        var summaryAmMeer = netz.SummaryText;

        altitude = 1800;
        duct.RecalcAll();                            // wie nach einer Änderung der Anlagenhöhe

        Assert.NotEqual(summaryAmMeer, netz.SummaryText);
    }

    // ── Speichern / Laden ────────────────────────────────────────────────

    [Fact]
    public void SpeichernUndLaden_BehaeltBezeichnungUndHerkunft()
    {
        var schema = new SchemaViewModel();
        var netz = new LeitungsnetzViewModel(null, null) { Druckverlust = schema.DuctLoss };
        FillBranchNet(netz.ZuluftNetz);
        netz.RunAnalyze();
        netz.ErgebnisUebernehmenCommand.Execute(null);

        schema.DuctLoss.AddSupplyCommand.Execute(null);
        schema.DuctLoss.SupplySegments.Last().Label = "Brandschutzklappe";

        var json = JsonSerializer.Serialize(schema.ToSchemaDto());
        var loaded = new SchemaViewModel();
        loaded.ApplySchemaDto(JsonSerializer.Deserialize<SchemaDto>(json)!);

        var rows = loaded.DuctLoss.SupplySegments.Where(r => !r.IsAutoFromSchema).ToList();
        Assert.Equal(4, rows.Count);
        Assert.Equal(3, rows.Count(r => r.IsFromLeitungsnetz));
        Assert.Equal("Leitungsnetz · Büro 2", rows[2].Label);
        Assert.Equal("Brandschutzklappe", rows[3].Label);
        Assert.False(rows[3].IsFromLeitungsnetz);
        Assert.Equal(schema.DuctLoss.NetworkSupplyPa, loaded.DuctLoss.NetworkSupplyPa, 6);
    }

    [Fact]
    public void AelteresProjekt_OhneBezeichnung_LaedtMitLeererBezeichnung()
    {
        const string json = """
            {"Nr":1,"VdotM3h":500,"ItemType":0,"WidthM":0.5,"HeightM":0.3,"DiameterM":0,
             "Material":"Lüftungskanal Blech","RoughnessMm":0.15,"LengthM":10,"ZetaSum":1,"DeviceDpPa":0}
            """;

        var dto = JsonSerializer.Deserialize<DuctSegmentDto>(json)!;

        Assert.Null(dto.Label);
        Assert.False(dto.IsFromLeitungsnetz);
        Assert.Equal(10.0, dto.LengthM, 6);
    }
}
