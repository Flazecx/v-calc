using Lueftungstool.Core.Energy;
using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Tests;

/// <summary>
/// Übernommene Werte: Ein Programmteil rechnet mit einem Wert aus einem anderen, zeigt dessen
/// Herkunft und lässt ihn durch einen eigenen Wert ersetzen. Solange nichts ersetzt ist,
/// ändert sich an den Ergebnissen nichts.
/// </summary>
public class UebergabewertTests
{
    private static UebergabewertViewModel Druck(Func<double> quelle, Func<bool>? verfuegbar = null)
        => new("Gesamtdruck Zuluft", "Pa", "Druckverlust-Tab", quelle, verfuegbar);

    // ── Der einzelne Wert ────────────────────────────────────────────────────

    [Fact]
    public void AtStart_TheValueIsTakenOver_Unrounded()
    {
        var u = Druck(() => 380.4);

        Assert.True(u.Automatisch);
        Assert.False(u.IstEigenerWert);
        Assert.Equal(380.4, u.Wert);            // gerechnet wird ungerundet
        Assert.Equal(380.0, u.Eingabe);         // angezeigt wird gerundet
        Assert.Equal("aus Druckverlust-Tab", u.Herkunftstext);
        Assert.Null(u.EigenerWert);
        Assert.Equal("", u.EigenerWertText);
        Assert.Equal("Gesamtdruck Zuluft [Pa]:", u.Titel);
    }

    [Fact]
    public void TypedValue_WithDecimals_IsShownAsItIsUsed()
    {
        var u = Druck(() => 380);

        u.Eingabe = 12.5;

        // Im Feld steht die Zahl, mit der gerechnet wird – nicht eine gerundete
        Assert.Equal(12.5, u.Wert);
        Assert.Equal(12.5, u.Eingabe);

        // Wieder übernommen: gerundete Anzeige des Quellwerts wie zuvor
        u.Automatisch = true;
        Assert.Equal(380, u.Eingabe);
    }

    [Fact]
    public void TypedValue_ReplacesTheSource_AndSaysWhereTheSourceStands()
    {
        var u = Druck(() => 380);
        int geaendert = 0;
        u.Geaendert += () => geaendert++;

        u.Eingabe = 450;

        Assert.False(u.Automatisch);
        Assert.True(u.IstEigenerWert);
        Assert.Equal(450, u.Wert);
        Assert.Equal(450, u.EigenerWert);
        Assert.Equal("eigener Wert · Druckverlust-Tab: 380 Pa", u.Herkunftstext);
        Assert.Equal("Gesamtdruck Zuluft 450 Pa (Druckverlust-Tab: 380 Pa)", u.EigenerWertText);
        Assert.Equal(1, geaendert);
    }

    [Fact]
    public void TheSameNumberAsShown_IsNoInput()
    {
        var u = Druck(() => 380.4);
        int geaendert = 0;
        u.Geaendert += () => geaendert++;

        u.Eingabe = 380;                         // steht schon da

        Assert.True(u.Automatisch);
        Assert.Equal(380.4, u.Wert);
        Assert.Equal(0, geaendert);
    }

    [Fact]
    public void TickingTheBoxAgain_ReturnsToTheSource()
    {
        double quelle = 380;
        var u = Druck(() => quelle);
        u.Eingabe = 450;
        int geaendert = 0;
        u.Geaendert += () => geaendert++;

        u.Automatisch = true;
        quelle = 410;

        Assert.Equal(410, u.Wert);
        Assert.Equal("aus Druckverlust-Tab", u.Herkunftstext);
        Assert.Null(u.EigenerWert);
        Assert.Equal(1, geaendert);
    }

    [Fact]
    public void UntickingByHand_StartsAtTheShownSourceValue()
    {
        var u = Druck(() => 380.4);

        u.Automatisch = false;

        Assert.Equal(380, u.Wert);
        Assert.Equal(380, u.EigenerWert);
    }

    [Fact]
    public void OwnValue_DoesNotFollowTheSource()
    {
        double quelle = 380;
        var u = Druck(() => quelle);
        u.Eingabe = 450;

        quelle = 520;
        u.Aktualisieren();

        Assert.Equal(450, u.Wert);
        Assert.Contains("520 Pa", u.Herkunftstext);      // die Quelle bleibt sichtbar
    }

    [Fact]
    public void SourceChange_IsAnnounced_OnlyWhenTheDisplayChanges()
    {
        double quelle = 380;
        var u = Druck(() => quelle);
        u.Aktualisieren();
        var gemeldet = new List<string?>();
        u.PropertyChanged += (_, e) => gemeldet.Add(e.PropertyName);

        u.Aktualisieren();                                // nichts geändert
        Assert.Empty(gemeldet);

        quelle = 410;
        u.Aktualisieren();
        Assert.Contains(nameof(UebergabewertViewModel.Eingabe), gemeldet);
        Assert.Contains(nameof(UebergabewertViewModel.Wert), gemeldet);
    }

    [Fact]
    public void ValueThatDoesNotExistInThePlant_AlwaysFollowsTheSource()
    {
        bool vorhanden = true;
        var u = Druck(() => vorhanden ? 300 : 0, () => vorhanden);
        u.Eingabe = 450;

        vorhanden = false;                                // z. B. Wechsel auf «nur Zuluft»

        Assert.False(u.Verfuegbar);
        Assert.False(u.IstEigenerWert);
        Assert.Equal(0, u.Wert);
        Assert.Equal("in dieser Anlage nicht vorhanden", u.Herkunftstext);
        Assert.Equal("", u.EigenerWertText);
        Assert.Equal(450, u.EigenerWert);                 // bleibt gespeichert, wirkt aber nicht
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(-5.0)]
    [InlineData(double.PositiveInfinity)]
    public void InvalidInput_CountsAsZero(double eingabe)
    {
        var u = Druck(() => 380);

        u.Eingabe = eingabe;

        Assert.Equal(0, u.Wert);
    }

    [Fact]
    public void Percentage_CannotExceedItsMaximum()
    {
        var u = new UebergabewertViewModel("Rückwärmzahl", "%", "WRG im Schema", () => 75,
            nachkommastellen: 1, maximum: 100);

        u.Eingabe = 140;

        Assert.Equal(100, u.Wert);
    }

    [Fact]
    public void ProjectFile_RestoresOwnValue_OrTakeOver()
    {
        var u = Druck(() => 380);

        u.SetzeEigenenWert(450);
        Assert.False(u.Automatisch);
        Assert.Equal(450, u.Wert);

        u.SetzeEigenenWert(null);
        Assert.True(u.Automatisch);
        Assert.Equal(380, u.Wert);

        u.SetzeEigenenWert(double.NaN);                   // beschädigte Angabe → übernehmen
        Assert.True(u.Automatisch);
    }

    [Fact]
    public void Construction_DoesNotReadTheSource()
    {
        // Beim Aufbau der Anlage ist die Quelle unter Umständen noch nicht bereit.
        var u = Druck(() => throw new InvalidOperationException("noch nicht bereit"));

        Assert.True(u.Automatisch);
    }

    // ── Energiebewertung ─────────────────────────────────────────────────────

    private sealed class Quelle
    {
        public double DruckZuluft = 400, DruckAbluft = 350, VdotZuluft = 2000, VdotAbluft = 1800, EpsT = 75;
        public bool HatZuluft = true, HatAbluft = true;
    }

    private static EnergyReportViewModel Bewertung(Quelle q) => new(
        getTotalSupplyPa: () => q.DruckZuluft,
        getTotalExhaustPa: () => q.DruckAbluft,
        getVdotM3h: () => q.HatZuluft ? q.VdotZuluft : 0,
        getWrgEpsT: () => q.EpsT,
        getWrgType: () => "Plattentauscher",
        getExhaustVdotM3h: () => q.HatAbluft ? q.VdotAbluft : 0,
        getWrgTarget: _ => null,
        hasSupplySide: () => q.HatZuluft,
        hasExhaustSide: () => q.HatAbluft);

    [Fact]
    public void Energy_WithEverythingTakenOver_EqualsTheCoreWithThePlantValues()
    {
        var q = new Quelle();
        var er = Bewertung(q);
        er.Recalc();

        var kern = EnergyCalc.BuildReport(
            new FanSide(q.VdotZuluft, q.DruckZuluft, er.EtaZuluft.Wert),
            new FanSide(q.VdotAbluft, q.DruckAbluft, er.EtaAbluft.Wert),
            q.EpsT, "Plattentauscher", er.Heizgradtage, er.OperatingHoursPerA,
            densityKgM3: Lueftungstool.Core.Psychrometrics.PlantAir.StandardDensityKgM3);

        Assert.Equal(kern.FanEnergy_kWhPerA, er.FanEnergy);
        Assert.Equal(kern.HeatingEnergySaved_kWhPerA, er.HeatingEnergySaved);
        Assert.Equal(kern.SfpValue_WPerM3s, er.SfpValue);
        Assert.Equal("", er.EigeneWerteText);
        Assert.All(er.Uebergabewerte, u => Assert.True(u.Automatisch));
    }

    [Fact]
    public void Energy_OwnPressure_ChangesOnlyThisEvaluation_AndIsNamed()
    {
        var q = new Quelle();
        var er = Bewertung(q);
        er.Recalc();
        var vorher = er.FanEnergy;
        var anteilZuluft = EnergyCalc.FanPower_W(2000, 400, er.EtaZuluft.Wert) * er.OperatingHoursPerA / 1000.0;

        er.DruckZuluft.Eingabe = 800;                     // doppelter Druck auf der Zuluftseite

        Assert.Equal(vorher + anteilZuluft, er.FanEnergy, 6);
        Assert.Equal(400, q.DruckZuluft);                 // die Quelle bleibt unberührt
        Assert.Equal("Gesamtdruck Zuluft 800 Pa (Druckverlust-Tab: 400 Pa)", er.EigeneWerteText);
        Assert.Contains("800 Pa", er.BasisText);
    }

    [Fact]
    public void Energy_BackToTakeOver_RestoresThePlantResult()
    {
        var q = new Quelle();
        var er = Bewertung(q);
        er.Recalc();
        var vorher = (er.FanEnergy, er.SfpValue, er.HeatingEnergySaved);

        er.DruckZuluft.Eingabe = 800;
        er.VdotAbluft.Eingabe = 900;
        er.Rueckwaermzahl.Eingabe = 60;
        Assert.NotEqual(vorher, (er.FanEnergy, er.SfpValue, er.HeatingEnergySaved));

        foreach (var u in er.Uebergabewerte)
            u.Automatisch = true;

        Assert.Equal(vorher, (er.FanEnergy, er.SfpValue, er.HeatingEnergySaved));
        Assert.Equal("", er.EigeneWerteText);
    }

    [Fact]
    public void Energy_EmptyPressureTab_CanBeBridgedWithOwnPressure()
    {
        // Der Druckverlust-Tab ist noch leer; der Gesamtdruck stammt aus dem Datenblatt des Geräts.
        var q = new Quelle { DruckZuluft = 0, DruckAbluft = 0 };
        var er = Bewertung(q);
        er.Recalc();
        Assert.Equal("–", er.SfpSupplyText);

        er.DruckZuluft.Eingabe = 450;

        Assert.NotEqual("–", er.SfpSupplyText);
        Assert.True(er.FanEnergy > 0);
    }

    [Fact]
    public void Energy_OwnRecoveryEfficiency_ScalesTheSaving()
    {
        var q = new Quelle();
        var er = Bewertung(q);
        er.Recalc();
        var bei75 = er.HeatingEnergySaved;

        er.Rueckwaermzahl.Eingabe = 50;

        Assert.Equal(bei75 * 50 / 75, er.HeatingEnergySaved, 3);
        Assert.Equal(50, er.WrgEfficiency, 6);
        Assert.Contains("Rückwärmzahl 50.0 %".Replace(".", System.Globalization.CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator), er.EigeneWerteText);
    }

    [Fact]
    public void Energy_WithoutHeatRecovery_AnOwnEfficiencyHasNoEffect()
    {
        // Ohne WRG gibt es keine Rückwärmzahl – sonst stünde eine Einsparung im Bericht, die es nicht gibt.
        var q = new Quelle { EpsT = 0 };
        var er = Bewertung(q);
        er.Rueckwaermzahl.SetzeEigenenWert(70);
        er.Recalc();

        Assert.False(er.Rueckwaermzahl.Verfuegbar);
        Assert.Equal(0, er.HeatingEnergySaved);
        Assert.False(er.WrgPresent);
        Assert.Equal("", er.EigeneWerteText);
    }

    [Fact]
    public void Energy_SideThatDoesNotExist_CannotBeGivenAnOwnValue()
    {
        var q = new Quelle { HatAbluft = false, DruckAbluft = 0 };
        var er = Bewertung(q);
        er.VdotAbluft.SetzeEigenenWert(1500);
        er.DruckAbluft.SetzeEigenenWert(300);
        er.Recalc();

        Assert.False(er.VdotAbluft.Verfuegbar);
        Assert.False(er.DruckAbluft.Verfuegbar);
        Assert.Equal("–", er.SfpExhaustText);
        Assert.Equal("", er.EigeneWerteText);
        Assert.True(er.VdotZuluft.Verfuegbar);
    }

    [Fact]
    public void Energy_SourceChange_ShowsInTheFields()
    {
        var q = new Quelle();
        var er = Bewertung(q);
        er.Recalc();
        Assert.Equal(400, er.DruckZuluft.Eingabe);

        q.DruckZuluft = 520;
        er.Recalc();                                      // wie nach einer Änderung im Druckverlust-Tab

        Assert.Equal(520, er.DruckZuluft.Eingabe);
    }

    [Fact]
    public void Energy_Reset_TakesEverythingOverAgain()
    {
        var er = Bewertung(new Quelle());
        er.DruckZuluft.Eingabe = 800;

        er.ResetToDefault();

        Assert.All(er.Uebergabewerte, u => Assert.True(u.Automatisch));
        Assert.Equal("", er.EigeneWerteText);
    }
}
