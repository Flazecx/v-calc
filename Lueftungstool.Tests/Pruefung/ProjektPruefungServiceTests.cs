using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Models.Pruefung;
using Lueftungstool.Wpf.Services.Pruefung;
using static Lueftungstool.Wpf.Services.Pruefung.ProjektPruefungService;

namespace Lueftungstool.Tests.Pruefung;

/// <summary>
/// Tests for <see cref="ProjektPruefungService"/> — one positive and one
/// suppressed case per check, severity mapping, and aggregate entries.
/// </summary>
public class ProjektPruefungServiceTests
{
    // ── Helpers ───────────────────────────────────────────────────────────────

    private static AnlagenPruefDaten Anlage(
        string id = "A1",
        string name = "Anlage 1",
        IReadOnlyList<KondensatEintrag>? kondensation = null,
        string soundStatus = "",
        double soundGrenzwert = 0,
        double soundLa = double.NegativeInfinity,
        IReadOnlyList<MsrlEmpfehlung>? msrl = null,
        string umluftIssues = "",
        bool vdotFallback = false,
        string vdotText = "",
        bool wrgFrost = false,
        string wrgStatus = "")
        => new(id, name,
            kondensation ?? Array.Empty<KondensatEintrag>(),
            soundStatus, soundGrenzwert, soundLa,
            msrl ?? Array.Empty<MsrlEmpfehlung>(),
            umluftIssues, vdotFallback, vdotText, wrgFrost, wrgStatus);

    private static ProjektPruefDaten Daten(
        IReadOnlyList<AnlagenPruefDaten>? anlagen = null,
        IReadOnlyList<RaumPruefDaten>? raeume = null,
        double balanceDelta = 0,
        bool balanceWarning = false,
        string tendenz = "",
        double transferImbalance = 0,
        bool transferWarning = false,
        string? sachbearbeiter = "SB",
        string? standort = "Ort")
        => new(
            anlagen ?? Array.Empty<AnlagenPruefDaten>(),
            raeume ?? Array.Empty<RaumPruefDaten>(),
            balanceDelta, balanceWarning, tendenz,
            transferImbalance, transferWarning,
            sachbearbeiter, standort);

    private static RaumPruefDaten Raum(string name = "Raum 1", string? nutzung = "Büro", double area = 25, int persons = 2)
        => new(name, nutzung, area, persons);

    // ── Leerzustand ───────────────────────────────────────────────────────────

    [Fact]
    public void CleanProject_NoFindings()
    {
        var result = Build(Daten(
            anlagen: new[] { Anlage() },
            raeume: new[] { Raum() }));

        Assert.Empty(result);
    }

    // ── 1) Kondensation ───────────────────────────────────────────────────────

    [Fact]
    public void Condensation_ProducesWarningPerDevice()
    {
        var result = Build(Daten(anlagen: new[]
        {
            Anlage(kondensation: new[]
            {
                new KondensatEintrag("LK-1", "⚠ Kondensation erwartet (Td=15.8°C, Ts=12.0°C)"),
                new KondensatEintrag("LK-2", "⚠ Kondensation möglich"),
            }),
        }));

        Assert.Equal(2, result.Count(e => e.Kategorie == PruefKategorie.Kondensation));
        var e1 = result.First(e => e.Titel.Contains("LK-1"));
        Assert.Equal(PruefSeverity.Warnung, e1.Severity);
        Assert.Equal("Anlage 1", e1.Quelle);
        Assert.Equal("A1", e1.AnlageId);
    }

    [Fact]
    public void Condensation_EmptyWarningText_Skipped()
    {
        var result = Build(Daten(anlagen: new[]
        {
            Anlage(kondensation: new[] { new KondensatEintrag("LK-1", "  ") }),
        }));

        Assert.DoesNotContain(result, e => e.Kategorie == PruefKategorie.Kondensation);
    }

    // ── 2) Schall ─────────────────────────────────────────────────────────────

    [Fact]
    public void Sound_Ueberschritten_IsFehler()
    {
        var result = Build(Daten(anlagen: new[]
        {
            Anlage(soundStatus: "Überschritten", soundGrenzwert: 35, soundLa: 38.2),
        }));

        var e = Assert.Single(result, x => x.Kategorie == PruefKategorie.Schall);
        Assert.Equal(PruefSeverity.Fehler, e.Severity);
        Assert.Contains("38.2", e.Meldung.Replace(',', '.'));
        Assert.Contains("35.0", e.Meldung.Replace(',', '.'));
    }

    [Fact]
    public void Sound_Knapp_IsWarnung()
    {
        var result = Build(Daten(anlagen: new[]
        {
            Anlage(soundStatus: "Knapp", soundGrenzwert: 35, soundLa: 33.5),
        }));

        var e = Assert.Single(result, x => x.Kategorie == PruefKategorie.Schall);
        Assert.Equal(PruefSeverity.Warnung, e.Severity);
    }

    [Theory]
    [InlineData("OK")]
    [InlineData("")]
    public void Sound_OkOrNoLimit_NoFinding(string status)
    {
        var result = Build(Daten(anlagen: new[] { Anlage(soundStatus: status) }));

        Assert.DoesNotContain(result, e => e.Kategorie == PruefKategorie.Schall);
    }

    // ── 3) MSRL ───────────────────────────────────────────────────────────────

    [Fact]
    public void Msrl_TypMapping_HinweisToInfo_WarnungToWarnung()
    {
        var result = Build(Daten(anlagen: new[]
        {
            Anlage(msrl: new[]
            {
                new MsrlEmpfehlung(MsrlEmpfehlungTyp.Warnung, "Frostschutz empfohlen", "…"),
                new MsrlEmpfehlung(MsrlEmpfehlungTyp.Hinweis, "Betriebsart wählen", "…"),
            }),
        }));

        Assert.Equal(PruefSeverity.Warnung,
            result.Single(e => e.Titel == "Frostschutz empfohlen").Severity);
        Assert.Equal(PruefSeverity.Info,
            result.Single(e => e.Titel == "Betriebsart wählen").Severity);
        Assert.All(result, e => Assert.Equal(PruefKategorie.Msrl, e.Kategorie));
    }

    // ── 5) Umluft ─────────────────────────────────────────────────────────────

    [Fact]
    public void Umluft_IssuesText_ProducesWarningWithoutPrefix()
    {
        var result = Build(Daten(anlagen: new[]
        {
            Anlage(umluftIssues: "⚠ Umluft-Hinweise:\n- UML1: erwartet 1×Abgriff + 1×Mischbox"),
        }));

        var e = Assert.Single(result, x => x.Kategorie == PruefKategorie.Umluft);
        Assert.Equal(PruefSeverity.Warnung, e.Severity);
        Assert.DoesNotContain("⚠ Umluft-Hinweise:", e.Meldung);
        Assert.Contains("UML1", e.Meldung);
    }

    [Fact]
    public void Umluft_EmptyText_NoFinding()
    {
        var result = Build(Daten(anlagen: new[] { Anlage(umluftIssues: "") }));

        Assert.DoesNotContain(result, e => e.Kategorie == PruefKategorie.Umluft);
    }

    // ── 6) Volumenstrom-Fallback ──────────────────────────────────────────────

    [Fact]
    public void VdotFallback_Active_ProducesWarning()
    {
        var result = Build(Daten(anlagen: new[]
        {
            Anlage(vdotFallback: true, vdotText: "Zuluft/Abluft fehlen — Fallback aktiv."),
        }));

        var e = Assert.Single(result, x => x.Kategorie == PruefKategorie.VolumenstromFallback);
        Assert.Equal(PruefSeverity.Warnung, e.Severity);
        Assert.Contains("Fallback", e.Meldung);
    }

    // ── 7) WRG-Frost ──────────────────────────────────────────────────────────

    [Fact]
    public void WrgFrost_Active_IsInfo()
    {
        var result = Build(Daten(anlagen: new[]
        {
            Anlage(wrgFrost: true, wrgStatus: "FROST-RISIKO · Bypass 35 %"),
        }));

        var e = Assert.Single(result, x => x.Kategorie == PruefKategorie.WrgFrost);
        Assert.Equal(PruefSeverity.Info, e.Severity);
        Assert.Contains("Bypass", e.Meldung);
    }

    // ── 4) Luftbilanz (Projekt-Ebene) ─────────────────────────────────────────

    [Fact]
    public void AirflowBalance_Warning_ProducesRaumbuchEntry()
    {
        var result = Build(Daten(
            balanceDelta: 120, balanceWarning: true, tendenz: "Überdruck"));

        var e = Assert.Single(result, x => x.Kategorie == PruefKategorie.Luftbilanz);
        Assert.Equal("Raumbuch", e.Quelle);
        Assert.Null(e.AnlageId);
        Assert.Contains("120", e.Meldung);
        Assert.Contains("Zuluft-Überschuss", e.Meldung);
    }

    [Fact]
    public void TransferChain_Imbalance_ProducesEntry()
    {
        var result = Build(Daten(transferImbalance: -45, transferWarning: true));

        var e = Assert.Single(result, x => x.Titel.Contains("Überström"));
        Assert.Contains("45", e.Meldung);
    }

    [Fact]
    public void BalancedProject_NoLuftbilanzFindings()
    {
        var result = Build(Daten(balanceDelta: 0.5, balanceWarning: false));

        Assert.DoesNotContain(result, e => e.Kategorie == PruefKategorie.Luftbilanz);
    }

    // ── 8) Datenqualität ──────────────────────────────────────────────────────

    [Fact]
    public void RoomsWithoutNutzung_AggregatedIntoOneEntry()
    {
        var result = Build(Daten(raeume: new[]
        {
            Raum("R1", nutzung: null),
            Raum("R2", nutzung: ""),
            Raum("R3"),
        }));

        var e = Assert.Single(result, x => x.Titel == "Räume ohne Nutzung");
        Assert.Equal(PruefSeverity.Info, e.Severity);
        Assert.Equal("Raumbuch", e.Quelle);
        Assert.Contains("2 Raum/Räume", e.Meldung);
        Assert.Contains("R1", e.Meldung);
        Assert.Contains("R2", e.Meldung);
    }

    [Fact]
    public void ManyRooms_NameListIsTruncated()
    {
        var raeume = Enumerable.Range(1, 8).Select(i => Raum($"R{i}", area: 0)).ToList();

        var result = Build(Daten(raeume: raeume));

        var e = Assert.Single(result, x => x.Titel == "Räume ohne Fläche");
        Assert.Contains("(+3)", e.Meldung);
    }

    [Fact]
    public void MissingProjectInfo_ListsMissingFields()
    {
        var result = Build(Daten(sachbearbeiter: null, standort: "  "));

        var e = Assert.Single(result, x => x.Titel == "Projektdaten unvollständig");
        Assert.Equal("Projekt", e.Quelle);
        Assert.Contains("Sachbearbeiter", e.Meldung);
        Assert.Contains("Standort", e.Meldung);
    }

    // ── Mehrere Anlagen ───────────────────────────────────────────────────────

    [Fact]
    public void MultipleAnlagen_EntriesKeepTheirSource()
    {
        var result = Build(Daten(anlagen: new[]
        {
            Anlage(id: "A1", name: "Zuluft EG", soundStatus: "Knapp", soundGrenzwert: 35, soundLa: 34),
            Anlage(id: "A2", name: "Abluft UG", vdotFallback: true),
        }));

        Assert.Equal("Zuluft EG", result.Single(e => e.Kategorie == PruefKategorie.Schall).Quelle);
        Assert.Equal("A2", result.Single(e => e.Kategorie == PruefKategorie.VolumenstromFallback).AnlageId);
    }

    // ── Bemessung nach RLQ-Stufe ohne hinterlegte Luftraten ───────

    [Fact]
    public void RoomsSizedByLevelWithoutRates_AreReportedAsError()
    {
        var result = Build(Daten(raeume: new[]
        {
            Raum("Büro 1") with { LuftratenFehlen = true },
            Raum("Büro 2"),
            Raum("Sitzungszimmer") with { LuftratenFehlen = true },
        }));

        var e = Assert.Single(result, x => x.Titel == "Luftraten für RLQ-Stufe fehlen");
        Assert.Equal(PruefSeverity.Fehler, e.Severity);
        Assert.Equal(PruefKategorie.Datenqualitaet, e.Kategorie);
        Assert.Contains("2 Raum/Räume", e.Meldung);
        Assert.Contains("Büro 1, Sitzungszimmer", e.Meldung);
        Assert.Contains("Eigene Vorgaben", e.Meldung);
        Assert.DoesNotContain("Büro 2", e.Meldung);
    }

    [Fact]
    public void RoomsWithRatesOrManualSizing_GiveNoSuchFinding()
    {
        var result = Build(Daten(raeume: new[] { Raum("Büro 1"), Raum("Büro 2") }));

        Assert.DoesNotContain(result, x => x.Titel == "Luftraten für RLQ-Stufe fehlen");
    }

    // ── Energiebewertung mit eigenen Werten ──────────────────────────────

    [Fact]
    public void Energie_OwnValues_AreListedAsInfo()
    {
        var result = Build(Daten(anlagen: new[]
        {
            Anlage() with { EnergieEigeneWerte = "Gesamtdruck Zuluft 450 Pa (Druckverlust-Tab: 380 Pa)" },
        }));

        var e = Assert.Single(result, x => x.Kategorie == PruefKategorie.Energie);
        Assert.Equal(PruefSeverity.Info, e.Severity);
        Assert.Contains("450 Pa", e.Meldung);
        Assert.Contains("380 Pa", e.Meldung);
    }

    [Fact]
    public void Energie_EverythingTakenOver_GivesNoEntry()
    {
        var result = Build(Daten(anlagen: new[] { Anlage() }));

        Assert.DoesNotContain(result, e => e.Kategorie == PruefKategorie.Energie);
    }

    // ── WRG bei ungleichen Luftmengen ────────────────────────────────────────

    [Fact]
    public void Wrg_UnequalAirFlows_AreListedAsInfo()
    {
        var result = Build(Daten(anlagen: new[]
        {
            Anlage() with { WrgBilanzText = "WRG mit ungleichen Luftmengen: 5000 m³/h Aussenluft und 4000 m³/h Fortluft" },
        }));

        var e = Assert.Single(result, x => x.Kategorie == PruefKategorie.WrgFrost);
        Assert.Equal(PruefSeverity.Info, e.Severity);
        Assert.Equal("WRG mit ungleichen Luftmengen", e.Titel);
        Assert.Contains("4000 m³/h Fortluft", e.Meldung);
    }

    [Fact]
    public void Wrg_UnreachableRecoveryRate_IsAWarning()
    {
        var result = Build(Daten(anlagen: new[]
        {
            Anlage() with { WrgBilanzText = "WRG: Die Rückwärmzahl 75 % ist nicht erreichbar", WrgEpsBegrenzt = true },
        }));

        var e = Assert.Single(result, x => x.Kategorie == PruefKategorie.WrgFrost);
        Assert.Equal(PruefSeverity.Warnung, e.Severity);
        Assert.Equal("WRG: Rückwärmzahl nicht erreichbar", e.Titel);
    }

    [Fact]
    public void Wrg_EqualAirFlows_GiveNoEntry()
    {
        var result = Build(Daten(anlagen: new[] { Anlage() }));

        Assert.DoesNotContain(result, e => e.Kategorie == PruefKategorie.WrgFrost);
    }
}
