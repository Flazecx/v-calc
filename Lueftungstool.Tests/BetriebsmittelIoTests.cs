using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services.Schema;
using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Tests;

/// <summary>
/// Tests für die betriebsmittelabhängige I/O-Ableitung: Ventilator-Antriebsart
/// (Frequenzumrichter gegen EC-Motor) und Auslösequelle der Brandschutzklappe.
/// Siehe docs/SCHALTSCHRANK_KONZEPT.md.
/// </summary>
public class BetriebsmittelIoTests
{
    private static List<IoEntry> Generate(params IoListGenerator.IoDeviceRow[] rows)
        => IoListGenerator.Generate(rows, false, false, false, false, false);

    private static IoListGenerator.IoDeviceRow Ventilator(string? antrieb, string regelTyp = "Drehzahlregelung")
        => new("Ventilator ZUL", 1, ApparatTyp.Ventilator, regelTyp, Antrieb: antrieb);

    private static IoListGenerator.IoDeviceRow Bsk(string? ausloesung, string regelTyp = "Motorisch (Federrücklauf)")
        => new("BSK 1", 2, ApparatTyp.Brandschutzklappe, regelTyp, Ausloesung: ausloesung);

    // ── Ventilator: FU gegen EC ──────────────────────────────────────────────

    [Fact]
    public void OhneAntriebsangabe_bleibt_es_beim_Frequenzumrichter()
    {
        // Bestandsprojekte haben keinen antrieb-Parameter — ihre I/O-Liste darf sich nicht ändern.
        var entries = Generate(Ventilator(antrieb: null));

        Assert.Contains(entries, e => e.IoPointTypeHint == IoPointType.FrequencyConverter);
        Assert.DoesNotContain(entries, e => e.IoPointTypeHint == IoPointType.EcDriveSetpoint);
    }

    [Fact]
    public void EcMotor_erzeugt_Drehzahlsollwert_statt_Frequenzumrichter()
    {
        var entries = Generate(Ventilator(VentilatorAntrieb.EcMotor));

        Assert.DoesNotContain(entries, e => e.IoPointTypeHint == IoPointType.FrequencyConverter);

        var yd = Assert.Single(entries.Where(e => e.IoPointTypeHint == IoPointType.EcDriveSetpoint));
        Assert.Equal("AO", yd.IoTyp);
        Assert.EndsWith("-YD", yd.Tag);
    }

    [Fact]
    public void EcMotor_Drehzahlsollwert_ist_Feld_IO_und_keine_Schrankfunktion()
    {
        // Genau das ist der sichtbare Unterschied im Schaltschrank-Board: beim FU sitzt
        // das Stellglied im Schrank, beim EC-Motor am Ventilator.
        Assert.False(IoPointViewModel.IsSchaltschrankFunktionType(IoPointType.EcDriveSetpoint));
        Assert.True(IoPointViewModel.IsSchaltschrankFunktionType(IoPointType.FrequencyConverter));

        var yd = Generate(Ventilator(VentilatorAntrieb.EcMotor))
            .Single(e => e.IoPointTypeHint == IoPointType.EcDriveSetpoint);
        Assert.Contains("Feld", yd.SourceDescription);
    }

    [Fact]
    public void Direktstart_erzeugt_weder_FU_noch_EC_Sollwert()
    {
        foreach (var antrieb in new string?[] { null, VentilatorAntrieb.Frequenzumrichter, VentilatorAntrieb.EcMotor })
        {
            var entries = Generate(Ventilator(antrieb, regelTyp: "Direktstart"));

            Assert.DoesNotContain(entries, e => e.IoPointTypeHint == IoPointType.FrequencyConverter);
            Assert.DoesNotContain(entries, e => e.IoPointTypeHint == IoPointType.EcDriveSetpoint);
        }
    }

    [Fact]
    public void Antriebsart_aendert_die_uebrigen_Ventilator_IOs_nicht()
    {
        var fu = Generate(Ventilator(VentilatorAntrieb.Frequenzumrichter));
        var ec = Generate(Ventilator(VentilatorAntrieb.EcMotor));

        Assert.Equal(fu.Count, ec.Count);

        static IEnumerable<string> Ohne(List<IoEntry> l) => l
            .Where(e => e.IoPointTypeHint is not (IoPointType.FrequencyConverter or IoPointType.EcDriveSetpoint))
            .Select(e => e.Tag);

        Assert.Equal(Ohne(fu), Ohne(ec));
    }

    [Fact]
    public void Vorschau_folgt_der_Antriebsart()
    {
        var fu = IoListGenerator.PreviewForRegelTyp(ApparatTyp.Ventilator, "Drehzahlregelung");
        var ec = IoListGenerator.PreviewForRegelTyp(
            ApparatTyp.Ventilator, "Drehzahlregelung", VentilatorAntrieb.EcMotor);

        Assert.Contains("Frequenzumrichter", fu);
        Assert.DoesNotContain("Frequenzumrichter", ec);
        Assert.Contains("EC-Motor", ec);
    }

    // ── Brandschutzklappe: Auslösequelle ─────────────────────────────────────

    [Fact]
    public void Zentrale_Ausloesung_erzeugt_keinen_Rauchmelder()
    {
        foreach (var ausloesung in new string?[] { null, BskAusloesung.ZentralBma })
        {
            var entries = Generate(Bsk(ausloesung));

            Assert.Equal(3, entries.Count);
            Assert.DoesNotContain(entries, e => e.IoPointTypeHint == IoPointType.SmokeDetector);
        }
    }

    [Fact]
    public void Lokaler_Rauchmelder_erzeugt_eigene_Meldung_an_der_Klappe()
    {
        var entries = Generate(Bsk(BskAusloesung.LokalRauchmelder));

        Assert.Equal(4, entries.Count);

        var rm = Assert.Single(entries.Where(e => e.IoPointTypeHint == IoPointType.SmokeDetector));
        Assert.Equal("DI", rm.IoTyp);
        Assert.EndsWith("-RM", rm.Tag);
        Assert.Equal(2, rm.SourceDeviceId);
        Assert.Contains("Feld", rm.SourceDescription);
    }

    [Fact]
    public void Schmelzlot_bleibt_ohne_IO_unabhaengig_von_der_Ausloesequelle()
    {
        foreach (var ausloesung in new string?[] { null, BskAusloesung.ZentralBma, BskAusloesung.LokalRauchmelder })
            Assert.Empty(Generate(Bsk(ausloesung, regelTyp: "Antriebslos (Schmelzlot)")));
    }

    [Fact]
    public void Vorschau_folgt_der_Ausloesequelle()
    {
        var zentral = IoListGenerator.PreviewForRegelTyp(
            ApparatTyp.Brandschutzklappe, "Motorisch (Federrücklauf)");
        var lokal = IoListGenerator.PreviewForRegelTyp(
            ApparatTyp.Brandschutzklappe, "Motorisch (Federrücklauf)",
            ausloesung: BskAusloesung.LokalRauchmelder);

        Assert.DoesNotContain("Rauchmelder", zentral);
        Assert.Contains("Rauchmelder", lokal);
    }

    // ── Kompatibilität ───────────────────────────────────────────────────────

    [Fact]
    public void Tupel_Ueberladung_verhaelt_sich_wie_die_Vorgaben()
    {
        var alt = IoListGenerator.Generate(
            new[] { ("Ventilator ZUL", 1, ApparatTyp.Ventilator, "Drehzahlregelung") },
            false, false, false, false, false);

        var neu = Generate(Ventilator(VentilatorAntrieb.Frequenzumrichter));

        Assert.Equal(alt.Select(e => e.Tag), neu.Select(e => e.Tag));
    }
}
