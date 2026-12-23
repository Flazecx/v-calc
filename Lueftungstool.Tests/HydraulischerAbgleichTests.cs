using System;
using System.Linq;
using Lueftungstool.Core.PressureLoss;
using Lueftungstool.Tests.Reporting;
using Lueftungstool.Wpf.Factories;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.ViewModels;
using Lueftungstool.Wpf.ViewModels.Reporting;
using Psy = Lueftungstool.Core.Psychrometrics.Psychrometrics;

namespace Lueftungstool.Tests;

/// <summary>
/// Hydraulischer Abgleich: Stränge einer Luftseite liegen parallel. Im Gesamtdruck zählt der
/// ungünstigste, die Stränge folgen ihren Zeilen, wenn sich die Nummerierung verschiebt, und
/// die Drossel wird mit den Werten einer einzigen Zeile bemessen.
/// </summary>
public class HydraulischerAbgleichTests
{
    // ── Hilfen ───────────────────────────────────────────────────────────────

    /// <summary>Hauptkanal (Zeile 1), langer Abzweig (Zeile 2) und kurzer Abzweig (Zeile 3).</summary>
    private static DuctLossViewModel NetzMitZweiAbzweigen()
    {
        var duct = new DuctLossViewModel();

        var haupt = duct.SupplySegments[0];
        haupt.Label = "Hauptkanal";
        haupt.VdotM3h = 3000; haupt.WidthM = 0.6; haupt.HeightM = 0.4; haupt.LengthM = 20; haupt.ZetaSum = 1;

        duct.AddSupplyCommand.Execute(null);
        var lang = duct.SupplySegments[1];
        lang.Label = "Abzweig lang";
        lang.VdotM3h = 2000; lang.WidthM = 0.4; lang.HeightM = 0.3; lang.LengthM = 40; lang.ZetaSum = 4;

        duct.AddSupplyCommand.Execute(null);
        var kurz = duct.SupplySegments[2];
        kurz.Label = "Abzweig kurz";
        kurz.VdotM3h = 1000; kurz.WidthM = 0.3; kurz.HeightM = 0.2; kurz.LengthM = 5; kurz.ZetaSum = 1;

        duct.RecalcAll();
        return duct;
    }

    private static DuctSegmentViewModel Zeile(DuctLossViewModel duct, string label)
        => duct.SupplySegments.Single(r => r.Label == label);

    private static HydraulicStrangViewModel Strang(DuctLossViewModel duct, string name, string zeilen)
    {
        var strang = new HydraulicStrangViewModel { Name = name, SegmentNrsText = zeilen };
        duct.HydraulicBalancing.SupplyStraenge.Add(strang);
        return strang;
    }

    private static double Dp(DuctSegmentViewModel zeile) => zeile.DpTotalPa ?? 0.0;

    // ── Gesamtdruck ──────────────────────────────────────────────────────────

    [Fact]
    public void WithoutStrands_AllRowsAddUp()
    {
        var duct = NetzMitZweiAbzweigen();

        var summe = duct.SupplySegments.Sum(Dp);

        Assert.True(summe > 0);
        Assert.Equal(summe, duct.NetworkSupplyPa, 6);
        Assert.All(duct.SupplySegments, r => Assert.False(r.NichtImGesamtdruck));
        Assert.Equal("", duct.StrangHinweisSupply);
    }

    [Fact]
    public void ParallelStrands_OnlyTheWorstOneCountsInTheTotal()
    {
        var duct = NetzMitZweiAbzweigen();
        var haupt = Zeile(duct, "Hauptkanal");
        var lang = Zeile(duct, "Abzweig lang");
        var kurz = Zeile(duct, "Abzweig kurz");
        Assert.True(Dp(lang) > Dp(kurz));

        Strang(duct, "Nord", "2");
        Strang(duct, "Süd", "3");

        // Der Hauptkanal gehört zu keinem Strang: Er liegt vor beiden und zählt immer
        Assert.Equal(Dp(haupt) + Dp(lang), duct.NetworkSupplyPa, 6);
        Assert.Equal(duct.NetworkSupplyPa + duct.DeviceSupplyPa, duct.TotalSupplyPa, 6);

        Assert.False(haupt.NichtImGesamtdruck);
        Assert.False(lang.NichtImGesamtdruck);
        Assert.True(kurz.NichtImGesamtdruck);
        Assert.Null(kurz.CumSumPa);
        Assert.Equal(Dp(haupt) + Dp(lang), lang.CumSumPa!.Value, 6);

        Assert.Contains("«Nord»", duct.StrangHinweisSupply);
        Assert.Contains("Zeile 3", duct.StrangHinweisSupply);
    }

    [Fact]
    public void RowsSharedByAllStrands_CountOnce()
    {
        var duct = NetzMitZweiAbzweigen();
        var haupt = Zeile(duct, "Hauptkanal");
        var lang = Zeile(duct, "Abzweig lang");
        var kurz = Zeile(duct, "Abzweig kurz");

        // Beide Stränge nennen den gemeinsamen Hauptkanal
        var nord = Strang(duct, "Nord", "1, 2");
        var sued = Strang(duct, "Süd", "1, 3");

        Assert.Equal(Dp(haupt) + Dp(lang), nord.DpTotalPa, 6);
        Assert.Equal(Dp(haupt) + Dp(kurz), sued.DpTotalPa, 6);
        Assert.Equal(Dp(haupt) + Dp(lang), duct.NetworkSupplyPa, 6);
        Assert.False(haupt.NichtImGesamtdruck);
        Assert.True(kurz.NichtImGesamtdruck);
    }

    [Fact]
    public void ASingleStrand_ChangesNothing()
    {
        var duct = NetzMitZweiAbzweigen();
        var summe = duct.SupplySegments.Sum(Dp);

        var einziger = Strang(duct, "Nord", "2");

        Assert.Equal(summe, duct.NetworkSupplyPa, 6);
        Assert.True(einziger.IsMainStrang);
        Assert.False(einziger.NeedsThrottling);
        Assert.Equal("", duct.StrangHinweisSupply);
    }

    [Fact]
    public void RemovingTheStrands_RestoresTheSum()
    {
        var duct = NetzMitZweiAbzweigen();
        var summe = duct.SupplySegments.Sum(Dp);
        Strang(duct, "Nord", "2");
        Strang(duct, "Süd", "3");
        Assert.True(duct.NetworkSupplyPa < summe);

        duct.HydraulicBalancing.SupplyStraenge.Clear();

        Assert.Equal(summe, duct.NetworkSupplyPa, 6);
        Assert.All(duct.SupplySegments, r => Assert.False(r.NichtImGesamtdruck));
    }

    [Fact]
    public void ChangingAStrandText_RecalculatesTheTotal()
    {
        var duct = NetzMitZweiAbzweigen();
        var haupt = Zeile(duct, "Hauptkanal");
        var kurz = Zeile(duct, "Abzweig kurz");
        Strang(duct, "Nord", "2");
        var sued = Strang(duct, "Süd", "3");

        // Der lange Abzweig gehört nun zu keinem eigenen Strang mehr als «Nord» allein …
        sued.SegmentNrsText = "";

        // … und ein Strang ohne Teilstrecken ist kein paralleler Luftweg
        Assert.Equal(duct.SupplySegments.Sum(Dp), duct.NetworkSupplyPa, 6);
        Assert.False(kurz.NichtImGesamtdruck);
        Assert.True(Dp(haupt) > 0);
    }

    [Fact]
    public void TheExhaustSide_IsBalancedOnItsOwn()
    {
        var duct = NetzMitZweiAbzweigen();
        Strang(duct, "Nord", "2");
        Strang(duct, "Süd", "3");

        var abluft = duct.ExhaustSegments[0];
        abluft.VdotM3h = 3000; abluft.WidthM = 0.6; abluft.HeightM = 0.4; abluft.LengthM = 10;
        duct.RecalcAll();

        Assert.Equal(Dp(abluft), duct.NetworkExhaustPa, 6);
        Assert.False(abluft.NichtImGesamtdruck);
        Assert.Equal("", duct.StrangHinweisExhaust);
    }

    // ── Abgleich und Drossel ─────────────────────────────────────────────────

    [Fact]
    public void Balance_IsTheDifferenceToTheIndexStrand()
    {
        var duct = NetzMitZweiAbzweigen();
        var lang = Zeile(duct, "Abzweig lang");
        var kurz = Zeile(duct, "Abzweig kurz");

        var nord = Strang(duct, "Nord", "2");
        var sued = Strang(duct, "Süd", "3");

        Assert.True(nord.IsMainStrang);
        Assert.Equal(0.0, nord.DpBalancePa, 9);
        Assert.False(nord.NeedsThrottling);

        Assert.False(sued.IsMainStrang);
        Assert.Equal(Dp(lang) - Dp(kurz), sued.DpBalancePa, 6);
        Assert.True(sued.NeedsThrottling);
    }

    [Fact]
    public void Throttle_IsSizedWithTheValuesOfOneRow_TheStartOfTheBranch()
    {
        var duct = NetzMitZweiAbzweigen();
        var kurz = Zeile(duct, "Abzweig kurz");

        // Beide Stränge beginnen mit dem Hauptkanal (3000 m³/h); die Drossel sitzt im Abzweig
        Strang(duct, "Nord", "1, 2");
        var sued = Strang(duct, "Süd", "1, 3");

        Assert.Equal(kurz.Nr, sued.ThrottleRowNr);
        Assert.Equal("#3", sued.ThrottleRowText);

        var rho = duct.AirDensityKgM3;
        Assert.Equal(ThrottleCalc.RequiredKv(sued.DpBalancePa, 1000, rho), sued.RequiredKv, 9);
        Assert.Equal(ThrottleCalc.RequiredZeta(sued.DpBalancePa, kurz.PdynPa!.Value), sued.RequiredZeta, 9);
        Assert.Equal(
            ThrottleCalc.OrificeDiameterM(sued.DpBalancePa, 1000, rho, kurz.AreaM2!.Value) * 1000.0,
            sued.OrificeDiameterMm, 9);
    }

    [Fact]
    public void Throttle_WithoutADuctRowOfItsOwn_UsesTheSmallestFlowOfTheStrand()
    {
        var duct = NetzMitZweiAbzweigen();
        var haupt = Zeile(duct, "Hauptkanal");

        // «Kurz» besteht nur aus dem Hauptkanal, den auch der Indexstrang nennt
        Strang(duct, "Nord", "1, 2");
        var kurz = Strang(duct, "Kurz", "1");

        Assert.True(kurz.NeedsThrottling);
        Assert.Equal(haupt.Nr, kurz.ThrottleRowNr);
    }

    [Fact]
    public void AStrandWithoutRows_IsNeutral()
    {
        var duct = NetzMitZweiAbzweigen();
        Strang(duct, "Nord", "2");
        var leer = Strang(duct, "Neu", "");

        Assert.Equal(0.0, leer.DpTotalPa, 9);
        Assert.Equal(0.0, leer.DpBalancePa, 9);
        Assert.False(leer.NeedsThrottling);
        Assert.False(leer.IsMainStrang);
        Assert.Contains("keine Teilstrecken", leer.Hinweis, StringComparison.OrdinalIgnoreCase);

        // Ein leerer Strang macht die Zeilen der anderen nicht parallel
        Assert.Equal(duct.SupplySegments.Sum(Dp), duct.NetworkSupplyPa, 6);
    }

    // ── Eingabe der Zeilennummern ────────────────────────────────────────────

    [Theory]
    [InlineData("1,2,3", new[] { 1, 2, 3 })]
    [InlineData("1; 2  3", new[] { 1, 2, 3 })]
    [InlineData("1-3", new[] { 1, 2, 3 })]
    [InlineData("1 - 3", new[] { 1, 2, 3 })]
    [InlineData("1–3, 7", new[] { 1, 2, 3, 7 })]
    [InlineData("3, 1, 3", new[] { 3, 1 })]
    [InlineData("", new int[0])]
    public void RowNumbers_AreReadAsSingleNumbersAndRanges(string text, int[] erwartet)
    {
        var (nrs, unverstanden) = HydraulicBalancingViewModel.ParseNrs(text);

        Assert.Equal(erwartet, nrs);
        Assert.Empty(unverstanden);
    }

    [Theory]
    [InlineData("1, abc, 3", "abc")]
    [InlineData("5-2", "5-2")]
    [InlineData("0", "0")]
    [InlineData("-4", "-4")]
    [InlineData("1,5", null)]
    public void RowNumbers_ThatCannotBeRead_AreReported(string text, string? unverstandenErwartet)
    {
        var (_, unverstanden) = HydraulicBalancingViewModel.ParseNrs(text);

        if (unverstandenErwartet is null) Assert.Empty(unverstanden);
        else Assert.Equal(new[] { unverstandenErwartet }, unverstanden);
    }

    [Theory]
    [InlineData(new[] { 1, 2, 3 }, "1-3")]
    [InlineData(new[] { 1, 2 }, "1, 2")]
    [InlineData(new[] { 4, 6, 7, 8, 9, 12 }, "4, 6-9, 12")]
    [InlineData(new[] { 3, 1 }, "3, 1")]
    [InlineData(new int[0], "")]
    public void RowNumbers_AreWrittenWithRanges(int[] nrs, string erwartet)
        => Assert.Equal(erwartet, HydraulicBalancingViewModel.FormatNrs(nrs));

    [Fact]
    public void UnknownRowNumbers_AreNamedInTheHint()
    {
        var duct = NetzMitZweiAbzweigen();

        var strang = Strang(duct, "Nord", "2, 9, x");

        Assert.Contains("Zeile 9 gibt es nicht", strang.Hinweis);
        Assert.Contains("«x»", strang.Hinweis);
        Assert.Equal(Dp(Zeile(duct, "Abzweig lang")), strang.DpTotalPa, 6);
    }

    [Fact]
    public void AValidStrand_HasNoHint()
    {
        var duct = NetzMitZweiAbzweigen();

        Assert.Equal("", Strang(duct, "Nord", "1-3").Hinweis);
    }

    // ── Stränge folgen ihren Zeilen ──────────────────────────────────────────

    [Fact]
    public void Strands_FollowTheirRows_WhenDevicesOfThePlantAreAddedAbove()
    {
        var duct = NetzMitZweiAbzweigen();
        var lang = Zeile(duct, "Abzweig lang");
        var kurz = Zeile(duct, "Abzweig kurz");
        var nord = Strang(duct, "Nord", "2");
        var sued = Strang(duct, "Süd", "3");
        var vorher = duct.NetworkSupplyPa;

        // Zwei Apparate aus dem Schema kommen oben in die Tabelle: alle Zeilen rücken um zwei
        duct.SyncSchemaDevices(
            supply: new[] { (deviceId: 1, name: "Filter", dpPa: 100.0), (deviceId: 2, name: "Erhitzer", dpPa: 40.0) },
            exhaust: Array.Empty<(int, string, double)>());

        Assert.Equal(4, lang.Nr);
        Assert.Equal(5, kurz.Nr);
        Assert.Equal("4", nord.SegmentNrsText);
        Assert.Equal("5", sued.SegmentNrsText);
        Assert.Equal(Dp(lang), nord.DpTotalPa, 6);
        Assert.Equal(Dp(kurz), sued.DpTotalPa, 6);

        // Das Kanalnetz bleibt, die Apparate kommen im Gesamtdruck dazu
        Assert.Equal(vorher, duct.NetworkSupplyPa, 6);
        Assert.Equal(140.0, duct.DeviceSupplyPa, 6);
        Assert.True(kurz.NichtImGesamtdruck);
    }

    [Fact]
    public void Strands_FollowTheirRows_WhenADeviceOfThePlantDisappears()
    {
        var duct = NetzMitZweiAbzweigen();
        duct.SyncSchemaDevices(
            supply: new[] { (deviceId: 1, name: "Filter", dpPa: 100.0), (deviceId: 2, name: "Erhitzer", dpPa: 40.0) },
            exhaust: Array.Empty<(int, string, double)>());
        var nord = Strang(duct, "Nord", "4");
        var sued = Strang(duct, "Süd", "5");

        duct.SyncSchemaDevices(
            supply: new[] { (deviceId: 2, name: "Erhitzer", dpPa: 40.0) },
            exhaust: Array.Empty<(int, string, double)>());

        Assert.Equal("3", nord.SegmentNrsText);
        Assert.Equal("4", sued.SegmentNrsText);
        Assert.Equal(Dp(Zeile(duct, "Abzweig lang")), nord.DpTotalPa, 6);
    }

    [Fact]
    public void ARemovedRow_LeavesItsStrands_AndTheOthersMoveUp()
    {
        var duct = NetzMitZweiAbzweigen();
        var kurz = Zeile(duct, "Abzweig kurz");
        var nord = Strang(duct, "Nord", "1, 2");
        var sued = Strang(duct, "Süd", "1, 3");

        Assert.True(duct.TryRemoveRow(Zeile(duct, "Abzweig lang")));

        // «Abzweig kurz» ist jetzt Zeile 2; «Nord» behält nur den Hauptkanal
        Assert.Equal(2, kurz.Nr);
        Assert.Equal("1", nord.SegmentNrsText);
        Assert.Equal("1, 2", sued.SegmentNrsText);
        Assert.Equal(Dp(Zeile(duct, "Hauptkanal")) + Dp(kurz), sued.DpTotalPa, 6);
    }

    [Fact]
    public void RemovingTheLastRow_DoesNotLeaveItsNumberBehind()
    {
        var duct = NetzMitZweiAbzweigen();
        var sued = Strang(duct, "Süd", "2, 3");

        Assert.True(duct.TryRemoveRow(Zeile(duct, "Abzweig kurz")));
        Assert.Equal("2", sued.SegmentNrsText);

        // Eine später angefügte Zeile bekommt die Nummer 3 – sie gehört nicht zum Strang
        duct.AddSupplyCommand.Execute(null);
        Assert.Equal("2", sued.SegmentNrsText);
        Assert.Equal(Dp(Zeile(duct, "Abzweig lang")), sued.DpTotalPa, 6);
    }

    [Fact]
    public void AppendingARow_LeavesTheStrandsAlone()
    {
        var duct = NetzMitZweiAbzweigen();
        var nord = Strang(duct, "Nord", "1,2");

        duct.AddSupplyCommand.Execute(null);

        // Nichts verschiebt sich: Der eingegebene Text bleibt, wie er ist
        Assert.Equal("1,2", nord.SegmentNrsText);
    }

    [Fact]
    public void DevicesOfThePlant_BelongToEveryStrand_AndAreNotCountedInOne()
    {
        var duct = NetzMitZweiAbzweigen();
        duct.SyncSchemaDevices(
            supply: new[] { (deviceId: 1, name: "Filter", dpPa: 100.0) },
            exhaust: Array.Empty<(int, string, double)>());
        var lang = Zeile(duct, "Abzweig lang");

        // Zeile 1 ist der Filter aus dem Schema
        var nord = Strang(duct, "Nord", $"1, {lang.Nr}");
        Strang(duct, "Süd", $"{Zeile(duct, "Abzweig kurz").Nr}");

        Assert.Equal(Dp(lang), nord.DpTotalPa, 6);
        Assert.Contains("Apparat der Anlage", nord.Hinweis);

        // Der Filter zählt im Gesamtdruck, gleich welcher Strang massgebend ist
        Assert.Equal(100.0, duct.DeviceSupplyPa, 6);
        Assert.False(duct.SupplySegments.Single(r => r.IsAutoFromSchema).NichtImGesamtdruck);
    }

    // ── Speichern und Laden ──────────────────────────────────────────────────

    [Fact]
    public void SaveAndLoad_KeepTheStrandsOnTheirRows()
    {
        var vm = new SchemaViewModel();
        vm.WrgEnabled = false;
        Assert.True(vm.ApplyAnlagenArt(AnlagenArt.ZuUndAbluft));
        vm.Anlagenhoehe_m = 400;
        vm.Volumenstrom_m3h = 3000;
        vm.UseWinter = true;
        vm.StartAussenluft = Psy.StateFromTRh(-8, 80, 400);
        vm.StartAbluft = Psy.StateFromTRh(22, 40, 400);

        // Zwei Apparate im Schema: Ihre Zeilen stehen oben in der Tabelle und zählen in der
        // Nummerierung mit – gespeichert werden sie nicht, sie kommen aus dem Schema zurück.
        foreach (var (id, typ, dp) in new[] { (901, ApparatTyp.Filter, "100"), (902, ApparatTyp.Schalldaempfer, "30") })
        {
            var apparat = new DeviceViewModel(id, Medium.Zuluft, $"{typ} {id}", 900 + id, 0)
            {
                Typ = typ, Width = 40, Height = 40, IncludePressure = true, ActiveSummer = true, ActiveWinter = true,
            };
            apparat.Params["dp_Pa"] = dp;
            vm.Devices.Add(apparat);
        }
        vm.Recalculate();

        var duct = vm.DuctLoss;
        var apparate = duct.SupplySegments.Count(r => r.IsAutoFromSchema);
        Assert.True(apparate >= 2);

        var erste = duct.SupplySegments.First(r => !r.IsAutoFromSchema);
        erste.Label = "Hauptkanal";
        erste.VdotM3h = 3000; erste.WidthM = 0.6; erste.HeightM = 0.4; erste.LengthM = 20;
        duct.AddSupplyCommand.Execute(null);
        var lang = duct.SupplySegments[^1];
        lang.Label = "Abzweig lang";
        lang.VdotM3h = 2000; lang.WidthM = 0.4; lang.HeightM = 0.3; lang.LengthM = 40; lang.ZetaSum = 4;
        duct.AddSupplyCommand.Execute(null);
        var kurz = duct.SupplySegments[^1];
        kurz.Label = "Abzweig kurz";
        kurz.VdotM3h = 1000; kurz.WidthM = 0.3; kurz.HeightM = 0.2; kurz.LengthM = 5;

        duct.HydraulicBalancing.SupplyStraenge.Add(
            new HydraulicStrangViewModel { Name = "Nord", SegmentNrsText = $"{lang.Nr}" });
        duct.HydraulicBalancing.SupplyStraenge.Add(
            new HydraulicStrangViewModel { Name = "Süd", SegmentNrsText = $"{kurz.Nr}" });
        var netzVorher = duct.NetworkSupplyPa;
        Assert.True(kurz.NichtImGesamtdruck);

        // Höhe, Volumenstrom und Luftzustände gehören zur Anlage, nicht zum Schema: Die App
        // gibt sie nach dem Öffnen wieder hinein und rechnet dann die Anlage.
        var neu = new SchemaViewModel { Anlagenhoehe_m = 400, Volumenstrom_m3h = 3000 };
        neu.StartAussenluft = Psy.StateFromTRh(-8, 80, 400);
        neu.StartAbluft = Psy.StateFromTRh(22, 40, 400);
        neu.ApplySchemaDto(vm.ToSchemaDto());
        neu.Recalculate();

        var geladen = neu.DuctLoss;
        var nord = geladen.HydraulicBalancing.SupplyStraenge.Single(s => s.Name == "Nord");
        var sued = geladen.HydraulicBalancing.SupplyStraenge.Single(s => s.Name == "Süd");
        var langNeu = geladen.SupplySegments.Single(r => r.Label == "Abzweig lang");
        var kurzNeu = geladen.SupplySegments.Single(r => r.Label == "Abzweig kurz");

        Assert.Equal($"{langNeu.Nr}", nord.SegmentNrsText);
        Assert.Equal($"{kurzNeu.Nr}", sued.SegmentNrsText);
        Assert.Equal(Dp(langNeu), nord.DpTotalPa, 6);
        Assert.True(nord.IsMainStrang);
        Assert.True(kurzNeu.NichtImGesamtdruck);
        Assert.Equal(netzVorher, geladen.NetworkSupplyPa, 6);
        Assert.Equal(apparate, geladen.SupplySegments.Count(r => r.IsAutoFromSchema));
    }

    // ── Bericht ──────────────────────────────────────────────────────────────

    private static AnlageContentVm AnlageMitZweiAbzweigen()
    {
        var rooms = new RoomsViewModel();
        var (fd, maint, ibn) = new AnlageModuleFactory(new AnlagenInfoViewModel()).CreateModules();
        var anlage = new AnlageContentVm(
            new AnlageViewModel { Name = "Anlage 1" },
            new SystemSizingViewModel(rooms),
            new TemperaturenViewModel(),
            fd, maint, ibn);

        var duct = anlage.Schema.DuctLoss;
        var haupt = duct.SupplySegments.First(r => !r.IsAutoFromSchema);
        haupt.Label = "Hauptkanal";
        haupt.VdotM3h = 3000; haupt.WidthM = 0.6; haupt.HeightM = 0.4; haupt.LengthM = 20; haupt.ZetaSum = 1;
        duct.AddSupplyCommand.Execute(null);
        var lang = duct.SupplySegments[^1];
        lang.Label = "Abzweig lang";
        lang.VdotM3h = 2000; lang.WidthM = 0.4; lang.HeightM = 0.3; lang.LengthM = 40; lang.ZetaSum = 4;
        duct.AddSupplyCommand.Execute(null);
        var kurz = duct.SupplySegments[^1];
        kurz.Label = "Abzweig kurz";
        kurz.VdotM3h = 1000; kurz.WidthM = 0.3; kurz.HeightM = 0.2; kurz.LengthM = 5; kurz.ZetaSum = 1;
        duct.RecalcAll();
        return anlage;
    }

    private static string Bericht(AnlageContentVm anlage, ReportBlockId block)
    {
        var ctx = ReportContextFactory.CreateForAnlage(
            anlage, new AnlagenInfoViewModel { ProjektName = "Testprojekt" }, new RoomsViewModel());
        var doc = MigraDocReportComposer.Build(ctx, new[] { new ReportBlockSpec(block, block.ToString()) }, includeToc: false);
        return ReportTextCollector.CollectText(doc);
    }

    [Fact]
    public void Report_PressureTable_MarksTheRowsOfParallelStrands()
    {
        var anlage = AnlageMitZweiAbzweigen();
        var duct = anlage.Schema.DuctLoss;
        Strang(duct, "Nord", $"{Zeile(duct, "Abzweig lang").Nr}");
        Strang(duct, "Süd", $"{Zeile(duct, "Abzweig kurz").Nr}");

        var snap = ReportContextFactory.BuildDuctLossSnapshot(anlage.Schema);
        var kurz = snap.Supply.Single(r => r.Label == "Abzweig kurz");
        Assert.True(kurz.Parallel);
        Assert.Null(kurz.sumDp_Pa);
        Assert.False(snap.Supply.Single(r => r.Label == "Abzweig lang").Parallel);
        Assert.Equal(duct.NetworkSupplyPa, snap.NetworkSupplyPa, 9);
        Assert.Contains("«Nord»", snap.StrangHinweisSupply);
        Assert.Equal("", snap.StrangHinweisExhaust);

        // Der Vermerk steht unter der Tabelle – in beiden Kapiteln, die die Zeilen zeigen
        Assert.Contains("ungünstigste Strang «Nord»", Bericht(anlage, ReportBlockId.DuctLoss));
        Assert.Contains("ungünstigste Strang «Nord»", Bericht(anlage, ReportBlockId.Druckverlauf));
    }

    [Fact]
    public void Report_PressureTable_HasNoNoteWithoutParallelStrands()
    {
        var anlage = AnlageMitZweiAbzweigen();

        Assert.DoesNotContain("ungünstigste Strang", Bericht(anlage, ReportBlockId.DuctLoss));
    }

    [Fact]
    public void Report_Balancing_PrintsTheStrandsOfTheTab()
    {
        var anlage = AnlageMitZweiAbzweigen();
        var duct = anlage.Schema.DuctLoss;
        var kurz = Zeile(duct, "Abzweig kurz");
        var nord = Strang(duct, "Nord", $"{Zeile(duct, "Abzweig lang").Nr}");
        var sued = Strang(duct, "Süd", $"{kurz.Nr}, 99");

        var text = Bericht(anlage, ReportBlockId.HydraulischerAbgleich);

        Assert.Contains("Nord", text);
        Assert.Contains("Süd", text);
        Assert.Contains("Indexstrang", text);
        Assert.Contains($"{nord.DpTotalPa:0}", text);
        Assert.Contains($"{sued.DpBalancePa:0}", text);
        Assert.Contains($"#{kurz.Nr}", text);                       // Zeile, in der die Drossel sitzt
        Assert.Contains($"{sued.OrificeDiameterMm:0}", text);
        Assert.Contains("Zeile 99 gibt es nicht", text);            // unverwertbare Eingabe steht auch im Bericht
        Assert.DoesNotContain("Keine Stränge festgelegt", text);
    }

    [Fact]
    public void Report_Balancing_WithoutStrandsAndRoomLinks_SaysWhereToEnterThem()
    {
        var anlage = AnlageMitZweiAbzweigen();
        anlage.Schema.RoomLinks.Clear();
        anlage.Schema.RecalcHydraulicBalance();

        var text = Bericht(anlage, ReportBlockId.HydraulischerAbgleich);

        Assert.Contains("Keine Stränge festgelegt", text);
        Assert.Contains("Hydraulischer Abgleich", text);
    }

    [Fact]
    public void Report_Balancing_NamesTheRoomLinkTableForWhatItIs()
    {
        var anlage = AnlageMitZweiAbzweigen();
        anlage.Schema.RoomLinks.Clear();
        anlage.Schema.RoomLinks.Add(new RoomLinkViewModel("Büro") { Medium = Medium.Zuluft, X = 900, DisplayName = "Büro" });
        anlage.Schema.RecalcHydraulicBalance();

        var text = Bericht(anlage, ReportBlockId.HydraulischerAbgleich);

        Assert.Contains("Apparate je Raumanschluss", text);
        Assert.Contains("Das Kanalnetz ist darin nicht enthalten", text);
        Assert.Contains("Büro", text);
    }
}
