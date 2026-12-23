using Lueftungstool.Wpf.Models;

namespace Lueftungstool.Tests;

public class IoListGeneratorTests
{
    // ── IoEntry.Einheit ──────────────────────────────────────────────────────

    [Fact]
    public void IoEntry_Einheit_DefaultsToEmpty()
    {
        var entry = new IoEntry();
        Assert.Equal("", entry.Einheit);
    }

    [Fact]
    public void IoEntry_Einheit_CanBeSet()
    {
        var entry = new IoEntry { Einheit = "°C" };
        Assert.Equal("°C", entry.Einheit);
    }

    // ── WRG-I/O (Generate) ───────────────────────────────────────────────────

    private static List<IoEntry> GenerateWrg(bool hasWrgSteuerung, WrgTyp? wrgTyp) =>
        IoListGenerator.Generate(
            Enumerable.Empty<(string, int, ApparatTyp, string)>(),
            hasFrostschutz: false, hasBrandfall: false, hasFreigabeNachlauf: false,
            hasCo2Steuerung: false, hasAnwesenheit: false,
            hasWrgSteuerung: hasWrgSteuerung, wrgTyp: wrgTyp);

    [Fact]
    public void Generate_Ventilator_FieldIsDpAndRevision_GeneralGoesToCabinet()
    {
        var rows = new[]
        {
            ("Vent ZUL", 1, ApparatTyp.Ventilator, "Drehzahlregelung"),
            ("Filter 1", 2, ApparatTyp.Filter, ""),
        };
        var e = IoListGenerator.Generate(rows, hasFrostschutz: false, hasBrandfall: false,
            hasFreigabeNachlauf: false, hasCo2Steuerung: false, hasAnwesenheit: false);

        // Feld am Ventilator: Δp-Wächter + Revisionsschalter (mit explizitem Typ-Hint).
        Assert.Contains(e, x => x.Bezeichnung.Contains("Differenzdruckwächter Ventilator")
                                && x.IoPointTypeHint == IoPointType.DifferentialPressureSwitch);
        Assert.Contains(e, x => x.Bezeichnung.Contains("Revisionsschalter")
                                && x.IoPointTypeHint == IoPointType.RepairSwitch);

        // Allgemeine Funktionen weiterhin generiert (Schaltschrank), aber KEIN Staudruck-Sensor mehr.
        Assert.Contains(e, x => x.Bezeichnung.Contains("Freigabe Ventilator"));
        Assert.Contains(e, x => x.IoPointTypeHint == IoPointType.FrequencyConverter);
        Assert.DoesNotContain(e, x => x.Bezeichnung.Contains("Staudruck"));

        // Filter: Δp-Wächter.
        Assert.Contains(e, x => x.Bezeichnung.Contains("Differenzdruckwächter Filter")
                                && x.IoPointTypeHint == IoPointType.DifferentialPressureSwitch);
    }

    [Fact]
    public void IsSchaltschrankFunktion_ClassifiesGeneralFunctions()
    {
        Assert.True(Lueftungstool.Wpf.ViewModels.IoPointViewModel.IsSchaltschrankFunktionType(IoPointType.FanEnable));
        Assert.True(Lueftungstool.Wpf.ViewModels.IoPointViewModel.IsSchaltschrankFunktionType(IoPointType.FrequencyConverter));
        Assert.False(Lueftungstool.Wpf.ViewModels.IoPointViewModel.IsSchaltschrankFunktionType(IoPointType.DifferentialPressureSwitch));
        Assert.False(Lueftungstool.Wpf.ViewModels.IoPointViewModel.IsSchaltschrankFunktionType(IoPointType.RepairSwitch));
    }

    [Fact]
    public void Generate_WrgRotor_AddsDrehzahlUndRotationswaechter()
    {
        var entries = GenerateWrg(true, WrgTyp.Rotationswaermetauscher);

        Assert.Equal(3, entries.Count);
        Assert.All(entries, e => Assert.Equal("WRG", e.Apparat));

        var drehzahl = Assert.Single(entries, e => e.Tag == "A-WRG-YR");
        Assert.Equal("AO", drehzahl.IoTyp);

        Assert.Contains(entries, e => e.Tag == "B-WRG-SR" && e.Kategorie == IoKategorie.Stoerung);
    }

    [Fact]
    public void Generate_WrgPlattentauscher_AddsBypassUndVereisungsschutz()
    {
        var entries = GenerateWrg(true, WrgTyp.Plattentauscher);

        Assert.Equal(2, entries.Count);
        Assert.Contains(entries, e => e.Tag == "A-WRG-YB" && e.IoTyp == "AO");
        Assert.Contains(entries, e => e.Tag == "B-WRG-PD" && e.IoTyp == "DI");
    }

    [Fact]
    public void Generate_WrgKvs_AddsPumpeUndRegelventil()
    {
        var entries = GenerateWrg(true, WrgTyp.KVS);

        Assert.Equal(3, entries.Count);
        Assert.Contains(entries, e => e.Tag == "A-WRG-YP" && e.IoTyp == "DO");
        Assert.Contains(entries, e => e.Tag == "A-WRG-YV" && e.IoTyp == "AO");
        Assert.Contains(entries, e => e.Tag == "B-WRG-SP" && e.Kategorie == IoKategorie.Stoerung);
    }

    [Fact]
    public void Generate_WrgSteuerungInaktiv_KeineWrgEintraege()
    {
        Assert.Empty(GenerateWrg(false, WrgTyp.Rotationswaermetauscher));
        Assert.Empty(GenerateWrg(true, null));
    }

}
