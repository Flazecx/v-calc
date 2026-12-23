using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services.Regeltechnik;
using Row = Lueftungstool.Wpf.Services.Regeltechnik.MsrlRecommendationService.Row;

namespace Lueftungstool.Tests.Regeltechnik;

/// <summary>
/// Tests for <see cref="MsrlRecommendationService"/> — one positive and one
/// suppressed case per recommendation rule.
/// </summary>
public class MsrlRecommendationServiceTests
{
    private static IReadOnlyList<MsrlEmpfehlung> Build(
        IReadOnlyList<Row>? rows = null,
        bool wrgEnabled = false,
        bool frostschutz = false,
        bool wrgSteuerung = false,
        bool co2 = false,
        bool vav = false,
        bool brandfall = false,
        string? betriebsart = null)
        => MsrlRecommendationService.Build(
            rows ?? Array.Empty<Row>(),
            wrgEnabled, frostschutz, wrgSteuerung, co2, vav, brandfall, betriebsart);

    private static Row Fan(string name = "Zuluftventilator", bool hasRegelTyp = true)
        => new(ApparatTyp.Ventilator, name, hasRegelTyp);

    [Fact]
    public void EmptyState_NoRecommendations()
    {
        Assert.Empty(Build());
    }

    // ── Lufterhitzer ohne Frostschutz ─────────────────────────────────────────

    [Fact]
    public void HeaterWithoutFrostProtection_WarnsFrostschutz()
    {
        var result = Build(rows: new[] { new Row(ApparatTyp.Lufterhitzer, "LE", true) });

        var e = Assert.Single(result, r => r.Titel == "Frostschutz empfohlen");
        Assert.Equal(MsrlEmpfehlungTyp.Warnung, e.Typ);
    }

    [Fact]
    public void HeaterWithFrostProtection_NoFrostWarning()
    {
        var result = Build(
            rows: new[] { new Row(ApparatTyp.Lufterhitzer, "LE", true) },
            frostschutz: true);

        Assert.DoesNotContain(result, r => r.Titel == "Frostschutz empfohlen");
    }

    // ── WRG ohne WRG-Steuerung ────────────────────────────────────────────────

    [Fact]
    public void WrgWithoutControl_SuggestsWrgSteuerung()
    {
        var result = Build(wrgEnabled: true);

        var e = Assert.Single(result, r => r.Titel == "WRG-Steuerung aktivieren?");
        Assert.Equal(MsrlEmpfehlungTyp.Hinweis, e.Typ);
    }

    [Fact]
    public void WrgWithControl_NoSuggestion()
    {
        var result = Build(wrgEnabled: true, wrgSteuerung: true);

        Assert.DoesNotContain(result, r => r.Titel == "WRG-Steuerung aktivieren?");
    }

    // ── Apparate ohne Regelungsart ────────────────────────────────────────────

    [Fact]
    public void FanWithoutRegelTyp_WarnsAndNamesFan()
    {
        var result = Build(
            rows: new[] { Fan("ZUL-V1", hasRegelTyp: false) },
            betriebsart: "Dauerbetrieb");

        var e = Assert.Single(result, r => r.Titel == "Apparate ohne Regelungsart");
        Assert.Contains("ZUL-V1", e.Beschreibung);
        Assert.Equal(MsrlFixAction.StandardRegelTypenZuweisen, e.FixAction);
    }

    [Fact]
    public void HeaterWithoutRegelTyp_AlsoWarns()
    {
        var result = Build(
            rows: new[] { new Row(ApparatTyp.Lufterhitzer, "LE-1", false) },
            frostschutz: true,
            betriebsart: "Dauerbetrieb");

        var e = Assert.Single(result, r => r.Titel == "Apparate ohne Regelungsart");
        Assert.Contains("LE-1", e.Beschreibung);
    }

    [Fact]
    public void FanWithRegelTyp_NoWarning()
    {
        var result = Build(
            rows: new[] { Fan(hasRegelTyp: true) },
            betriebsart: "Dauerbetrieb");

        Assert.DoesNotContain(result, r => r.Titel == "Apparate ohne Regelungsart");
    }

    // ── CO₂ + VAV ─────────────────────────────────────────────────────────────

    [Fact]
    public void Co2WithoutVavWithFan_SuggestsVav()
    {
        var result = Build(
            rows: new[] { Fan() },
            co2: true,
            betriebsart: "Dauerbetrieb");

        Assert.Contains(result, r => r.Titel == "VAV für CO₂-Regelung?");
    }

    [Fact]
    public void Co2WithVav_NoSuggestion()
    {
        var result = Build(
            rows: new[] { Fan() },
            co2: true,
            vav: true,
            betriebsart: "Dauerbetrieb");

        Assert.DoesNotContain(result, r => r.Titel == "VAV für CO₂-Regelung?");
    }

    // ── Betriebsart fehlt ─────────────────────────────────────────────────────

    [Fact]
    public void RegulatedDevicesWithoutBetriebsart_Suggests()
    {
        var result = Build(rows: new[] { Fan(hasRegelTyp: true) });

        Assert.Contains(result, r => r.Titel == "Betriebsart wählen");
    }

    [Fact]
    public void BetriebsartSet_NoSuggestion()
    {
        var result = Build(rows: new[] { Fan(hasRegelTyp: true) }, betriebsart: "Zeitprogramm");

        Assert.DoesNotContain(result, r => r.Titel == "Betriebsart wählen");
    }

    // ── Brandfall bei ≥2 Ventilatoren ─────────────────────────────────────────

    [Fact]
    public void TwoFansWithoutBrandfall_Suggests()
    {
        var result = Build(
            rows: new[] { Fan("ZUL"), Fan("ABL") },
            betriebsart: "Dauerbetrieb");

        Assert.Contains(result, r => r.Titel == "Brandfallsteuerung?");
    }

    [Fact]
    public void SingleFanOrBrandfallActive_NoSuggestion()
    {
        var single = Build(rows: new[] { Fan() }, betriebsart: "Dauerbetrieb");
        Assert.DoesNotContain(single, r => r.Titel == "Brandfallsteuerung?");

        var withBrandfall = Build(
            rows: new[] { Fan("ZUL"), Fan("ABL") },
            brandfall: true,
            betriebsart: "Dauerbetrieb");
        Assert.DoesNotContain(withBrandfall, r => r.Titel == "Brandfallsteuerung?");
    }

    // ── Quick-Fix-Metadaten ───────────────────────────────────────────────────

    [Fact]
    public void AllRecommendations_CarryFixActionAndLabel()
    {
        // Zustand, der alle 6 Regeln gleichzeitig auslöst
        var result = Build(
            rows: new[]
            {
                new Row(ApparatTyp.Lufterhitzer, "LE", true),
                Fan("ZUL", hasRegelTyp: false),
                Fan("ABL", hasRegelTyp: true),
            },
            wrgEnabled: true,
            co2: true);

        Assert.Equal(6, result.Count);
        Assert.All(result, e =>
        {
            Assert.True(e.HasFix, $"'{e.Titel}' hat keinen Quick-Fix");
            Assert.False(string.IsNullOrWhiteSpace(e.FixLabel), $"'{e.Titel}' hat kein FixLabel");
        });
    }

    [Fact]
    public void FixLabel_IsNullWhenNoFixAction()
    {
        var e = new MsrlEmpfehlung(MsrlEmpfehlungTyp.Hinweis, "T", "B", MsrlFixAction.None, "ignoriert");
        Assert.False(e.HasFix);
        Assert.Null(e.FixLabel);
    }
}
