using Lueftungstool.Core.Loads;
using Lueftungstool.Core.Parsing;
using Lueftungstool.Wpf.Persistence;

namespace Lueftungstool.Tests;

/// <summary>
/// Wärme- und Feuchteabgabe einer Person aus der Wärmebilanz, und die daraus gerechneten
/// Startwerte der Personendaten. Die Erwartungswerte sind von Hand nachgerechnet.
/// </summary>
public class PersonHeatBalanceTests
{
    // 24 °C, 50 % r. F.: Dampfteildruck rund 1490 Pa

    [Fact]
    public void Balance_SensiblePlusLatent_IsTheMetabolicRate()
    {
        foreach (var met in new[] { 0.8, 1.0, 1.2, 1.5, 2.0, 3.0 })
        {
            var p = PersonHeatBalance.Calculate(met, 24, 50);

            Assert.Equal(p.Metabolisch_W, p.Sensibel_W + p.Latent_W, 9);
            Assert.Equal(met * 58.15 * 1.8, p.Metabolisch_W, 9);
        }
    }

    [Fact]
    public void AtRest_OneMet_NoSweat_OnlyDiffusionAndBreathing()
    {
        // M = 58.15 W/m²; Diffusion 3.05e-3·(5733 − 406.5 − 1490) ≈ 11.7; Atmung 1.7e-5·58.15·4377 ≈ 4.3
        // latent ≈ 16.0 W/m² · 1.8 m² ≈ 28.9 W; sensibel ≈ 104.7 − 28.9 ≈ 75.8 W
        var p = PersonHeatBalance.Calculate(1.0, 24, 50);

        Assert.InRange(p.Latent_W, 28.3, 29.5);
        Assert.InRange(p.Sensibel_W, 75.2, 76.4);
        // 28.9 W · 3600 s/h / 2422 J/g ≈ 43 g/h
        Assert.InRange(p.Feuchte_gh, 42.0, 44.0);
    }

    [Fact]
    public void OfficeWork_HandCalculation()
    {
        // 1.2 met: M = 69.78 W/m²; Diffusion ≈ 11.45, Schweiss 0.42·11.63 ≈ 4.88, Atmung ≈ 5.19
        // latent ≈ 21.5 W/m² ≈ 38.7 W; sensibel ≈ 125.6 − 38.7 ≈ 86.9 W; Feuchte ≈ 57.5 g/h
        var p = PersonHeatBalance.Calculate(1.2, 24, 50);

        Assert.InRange(p.Metabolisch_W, 125.5, 125.7);
        Assert.InRange(p.Sensibel_W, 86.3, 87.5);
        Assert.InRange(p.Feuchte_gh, 56.5, 58.5);
    }

    [Fact]
    public void MoreActivity_MoreOfEverything_AndALargerLatentShare()
    {
        var ruhig = PersonHeatBalance.Calculate(1.0, 24, 50);
        var arbeit = PersonHeatBalance.Calculate(2.0, 24, 50);

        Assert.True(arbeit.Sensibel_W > ruhig.Sensibel_W);
        Assert.True(arbeit.Feuchte_gh > ruhig.Feuchte_gh);
        Assert.True(arbeit.Latent_W / arbeit.Metabolisch_W > ruhig.Latent_W / ruhig.Metabolisch_W);
    }

    [Fact]
    public void HumidAir_TakesLessMoisture_SoMoreHeatIsSensible()
    {
        var trocken = PersonHeatBalance.Calculate(1.2, 24, 30);
        var feucht = PersonHeatBalance.Calculate(1.2, 24, 70);

        Assert.True(feucht.Feuchte_gh < trocken.Feuchte_gh);
        Assert.True(feucht.Sensibel_W > trocken.Sensibel_W);
        Assert.Equal(trocken.Metabolisch_W, feucht.Metabolisch_W, 9);
    }

    [Fact]
    public void BodySurface_ScalesEverything()
    {
        var a = PersonHeatBalance.Calculate(1.2, 24, 50, bodyAreaM2: 1.8);
        var b = PersonHeatBalance.Calculate(1.2, 24, 50, bodyAreaM2: 2.0);

        Assert.Equal(a.Sensibel_W / 1.8, b.Sensibel_W / 2.0, 9);
        Assert.Equal(a.Feuchte_gh / 1.8, b.Feuchte_gh / 2.0, 9);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-1.0)]
    [InlineData(double.NaN)]
    public void NoActivity_GivesNothing(double met)
    {
        var p = PersonHeatBalance.Calculate(met, 24, 50);

        Assert.Equal(new PersonHeatBalance.Result(0, 0, 0, 0), p);
    }

    [Fact]
    public void NothingEverGetsNegative()
    {
        // Sehr warme, gesättigte Luft: Diffusion und Atmung können nichts mehr abführen
        var p = PersonHeatBalance.Calculate(1.0, 40, 100);

        Assert.True(p.Latent_W >= 0);
        Assert.True(p.Sensibel_W >= 0);
        Assert.True(p.Feuchte_gh >= 0);
    }

    // ── Startwerte der Personendaten ─────────────────────────────────────────

    [Fact]
    public void StartValues_KeepTheEstablishedActivityNames()
    {
        // Räume verweisen über den Namen der Aktivität auf die Personendaten
        var set = DefaultPersonendaten.Build();

        Assert.Equal("Standard", set.Name);
        Assert.Equal(
            new[] { "Sitzend, ruhig", "Leichte Büroarbeit", "Stehend, leicht", "Mittlere Arbeit" },
            set.Rows.Select(r => r.Aktivitaet));
    }

    [Fact]
    public void StartValues_AreCalculated_NotTyped()
    {
        var set = DefaultPersonendaten.Build();

        foreach (var (row, stufe) in set.Rows.Zip(DefaultPersonendaten.Stufen))
        {
            var p = PersonHeatBalance.Calculate(stufe.Met,
                DefaultPersonendaten.RaumTemp_C, DefaultPersonendaten.RaumFeuchte_Pct, DefaultPersonendaten.Koerperoberflaeche_m2);

            Assert.Equal(p.Metabolisch_W, Parse.DoubleOrNull(row.Metabolisch_W)!.Value, 0);
            Assert.InRange(Parse.DoubleOrNull(row.WaermelastSens_W)!.Value, p.Sensibel_W - 1.0, p.Sensibel_W + 1.0);
            Assert.InRange(Parse.DoubleOrNull(row.Feuchtelast_gh)!.Value, p.Feuchte_gh - 0.5, p.Feuchte_gh + 0.5);
            Assert.Contains($"{stufe.Met:0.0} met".Replace(',', '.'), row.Bemerkung);
        }
    }

    [Fact]
    public void StartValues_EachRowAddsUp()
    {
        // Sensible plus latente Abgabe ergibt den Stoffwechsel (latent aus der Feuchte: rund 0.673 Wh/g)
        foreach (var row in DefaultPersonendaten.Build().Rows)
        {
            double sens = Parse.DoubleOrNull(row.WaermelastSens_W)!.Value;
            double feuchte = Parse.DoubleOrNull(row.Feuchtelast_gh)!.Value;
            double metabolisch = Parse.DoubleOrNull(row.Metabolisch_W)!.Value;

            Assert.InRange(sens + feuchte * 2422.0 / 3600.0, metabolisch - 1.0, metabolisch + 1.0);
        }
    }

    [Fact]
    public void StartValues_RiseWithTheActivity()
    {
        var rows = DefaultPersonendaten.Build().Rows;

        for (var i = 1; i < rows.Count; i++)
        {
            Assert.True(Parse.DoubleOrNull(rows[i].WaermelastSens_W) > Parse.DoubleOrNull(rows[i - 1].WaermelastSens_W));
            Assert.True(Parse.DoubleOrNull(rows[i].Feuchtelast_gh) > Parse.DoubleOrNull(rows[i - 1].Feuchtelast_gh));
            Assert.True(Parse.DoubleOrNull(rows[i].Metabolisch_W) > Parse.DoubleOrNull(rows[i - 1].Metabolisch_W));
        }
    }

    // ── Personenwerte im Nutzungskatalog ─────────────────────────────────────

    [Fact]
    public void UsageCatalogue_PersonValues_ComeFromTheSameCalculation()
    {
        // Büro rechnet mit derselben Aktivitätsstufe wie «Leichte Büroarbeit» der Personendaten
        var buero = DefaultNutzungsKatalog.Build().Rows.Single(r => r.Nutzung == "Büro");
        var arbeit = DefaultPersonendaten.Build().Rows.Single(r => r.Aktivitaet == "Leichte Büroarbeit");

        Assert.Equal(arbeit.WaermelastSens_W, buero.PhiP_Wp);
        Assert.Equal(arbeit.Feuchtelast_gh, buero.GP_ghp);
    }

    [Theory]
    [InlineData("Sitzungszimmer", 1.2)]
    [InlineData("Labor", 1.5)]
    [InlineData("Küche", 2.0)]
    public void UsageCatalogue_PersonValues_FollowTheActivityLevel(string nutzung, double met)
    {
        var row = DefaultNutzungsKatalog.Build().Rows.Single(r => r.Nutzung == nutzung);
        var p = PersonHeatBalance.Calculate(met,
            DefaultPersonendaten.RaumTemp_C, DefaultPersonendaten.RaumFeuchte_Pct, DefaultPersonendaten.Koerperoberflaeche_m2);

        Assert.InRange(Parse.DoubleOrNull(row.PhiP_Wp)!.Value, p.Sensibel_W - 1.0, p.Sensibel_W + 1.0);
        Assert.InRange(Parse.DoubleOrNull(row.GP_ghp)!.Value, p.Feuchte_gh - 0.5, p.Feuchte_gh + 0.5);
    }

    [Theory]
    [InlineData("WC/Sanitär")]
    [InlineData("Verkehrsfläche")]
    [InlineData("Serverraum")]
    public void UsageCatalogue_RoomsWithoutPermanentOccupancy_CarryNoPersonValues(string nutzung)
    {
        var row = DefaultNutzungsKatalog.Build().Rows.Single(r => r.Nutzung == nutzung);

        Assert.Equal("0", row.PhiP_Wp);
        Assert.Equal("0", row.GP_ghp);
    }

    [Fact]
    public void UsageCatalogue_OtherColumns_AreUntouched()
    {
        var buero = DefaultNutzungsKatalog.Build().Rows.Single(r => r.Nutzung == "Büro");

        Assert.Equal("30", buero.VdotProPerson_m3h);
        Assert.Equal("4", buero.VdotProFlaeche_m3hm2);
        Assert.Equal("35", buero.Lh_dB);
        Assert.Equal("5", buero.PhiInt_Wm2);
        Assert.Equal("6", buero.DeltaT_SupIda_K);
    }
}
