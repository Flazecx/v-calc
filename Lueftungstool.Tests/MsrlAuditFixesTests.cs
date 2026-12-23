using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Persistence;
using Lueftungstool.Wpf.Services;
using Lueftungstool.Wpf.Services.Regeltechnik;
using Lueftungstool.Wpf.ViewModels;
using System.Collections.Generic;
using System.Linq;

namespace Lueftungstool.Tests;

/// <summary>
/// MSRL-Audit-Fixes (2026-07-03): Druckregelung erzeugt jetzt den Messfühler,
/// Luftkühler-Witterungsführung den Aussenfühler, Filteralarm folgt dem
/// Geräte-Inventar, Druckregelung erzeugt einen PC-Regelkreis im Overlay.
/// </summary>
public class MsrlAuditFixesTests
{
    private static (string, int, ApparatTyp, string) Fan(string regelTyp)
        => ("Ventilator Zuluft", 1, ApparatTyp.Ventilator, regelTyp);

    private static List<IoEntry> Generate(params (string, int, ApparatTyp, string)[] rows)
        => IoListGenerator.Generate(rows, false, false, false, false, false);

    // ── Fix 1: Druckregelung braucht die Messgrösse (AI) ─────────────────────

    [Theory]
    [InlineData("Druckregelung Staudruck", "Kanaldruckfühler (Staudruck)")]
    [InlineData("Druckregelung Düsenmessung", "Volumenstrommessung (Einlaufdüse)")]
    [InlineData("Druckregelung Aussendruckfühler", "Referenzdruckfühler aussen")]
    public void Druckregelung_ErzeugtMessfuehler(string regelTyp, string erwarteterFuehler)
    {
        var entries = Generate(Fan(regelTyp));

        var fuehler = Assert.Single(entries, e => e.Bezeichnung == erwarteterFuehler);
        Assert.Equal("AI", fuehler.IoTyp);
        Assert.Equal(IoKategorie.Sensor, fuehler.Kategorie);
        Assert.Contains(entries, e => e.Bezeichnung == "Frequenzumrichter"); // FU weiterhin da
    }

    [Theory]
    [InlineData("Drehzahlregelung")]
    [InlineData("Direktstart")]
    public void OhneDruckregelung_KeinDruckfuehler(string regelTyp)
    {
        var entries = Generate(Fan(regelTyp));

        Assert.DoesNotContain(entries, e =>
            e.Signal == IoSignalTyp.Analog && e.Richtung == IoRichtung.Eingang);
    }

    // ── Fix 2: Luftkühler Witterungsführung → Aussenfühler ───────────────────

    [Fact]
    public void LuftkuehlerWitterungsgefuehrt_ErzeugtAussenfuehler()
    {
        var entries = Generate(("Luftkühler", 1, ApparatTyp.Luftkuehler, "Witterungsgeführte Regelung"));

        var tea = Assert.Single(entries, e => e.Bezeichnung == "Aussentemperaturfühler");
        Assert.Equal("AI", tea.IoTyp);

        // Preview spiegelt den Generator.
        var preview = IoListGenerator.PreviewForRegelTyp(
            ApparatTyp.Luftkuehler, "Witterungsgeführte Regelung");
        Assert.Contains("Aussentemperaturfühler", preview);
    }

    [Fact]
    public void Preview_Druckregelung_EnthaeltMessfuehler()
    {
        var preview = IoListGenerator.PreviewForRegelTyp(
            ApparatTyp.Ventilator, "Druckregelung Staudruck");
        Assert.Contains("Kanaldruckfühler", preview);
    }

    // ── Fix 3: Filteralarm folgt dem Geräte-Inventar ─────────────────────────

    [Fact]
    public void FilteralarmEnabled_NurMitFilterImSchema()
    {
        var ohneFilter = new SchemaViewModel();
        ohneFilter.ApplySchemaDto(new SchemaDto
        {
            Devices = new List<DeviceDto>
            {
                new DeviceDto { Id = 1, Typ = ApparatTyp.Ventilator, Medium = Medium.Zuluft, Name = "V" },
            },
        });
        Assert.False(SchemaToControlConceptMapper.Map(ohneFilter).Safety.FilteralarmEnabled);

        var mitFilter = new SchemaViewModel();
        mitFilter.ApplySchemaDto(new SchemaDto
        {
            Devices = new List<DeviceDto>
            {
                new DeviceDto { Id = 1, Typ = ApparatTyp.Ventilator, Medium = Medium.Zuluft, Name = "V" },
                new DeviceDto { Id = 2, Typ = ApparatTyp.Filter, Medium = Medium.Zuluft, Name = "Filter ZUL" },
            },
        });
        Assert.True(SchemaToControlConceptMapper.Map(mitFilter).Safety.FilteralarmEnabled);
    }

    // ── Fix 6: Druckregelung erzeugt PC-Regelkreis ───────────────────────────

    [Fact]
    public void Druckregelung_ErzeugtDruckRegelkreis()
    {
        var cc = new ControlConceptDefinition
        {
            Functions = new FunctionConfig { DruckregelungEnabled = true },
        };
        var fans = new[] { new ApparatInfo(1, ApparatTyp.Ventilator, "Ventilator ZUL") };

        var kreise = RegelkreisBuilder.Build(cc, fans);

        var pc = Assert.Single(kreise, k => k.Key == "Volumenstrom");
        Assert.Equal("PC", pc.ReglerKuerzel);
        Assert.Equal("Pa", pc.SollwertEinheit);
        Assert.Contains("Druck", pc.Label);
        Assert.NotNull(pc.Messgroesse);
        Assert.Contains("druck", pc.Messgroesse!.Label, System.StringComparison.OrdinalIgnoreCase);
    }

    // ── Klappen: Antriebsart Stetig / Auf-Zu / Antriebslos ───────────────────

    [Theory]
    [InlineData(ApparatTyp.Einstellklappe)]
    [InlineData(ApparatTyp.Jalousieklappe)]
    [InlineData(ApparatTyp.GliederklappeGleichlauf)]
    [InlineData(ApparatTyp.GliederklappeGegenlauf)]
    public void KlappeStetig_ErzeugtAnalogenAntrieb(ApparatTyp typ)
    {
        var entries = Generate(("Klappe AUL", 1, typ, "Stetig (0–10 V)"));

        var antrieb = Assert.Single(entries);
        Assert.Equal("AO", antrieb.IoTyp);
        Assert.Equal("Klappenantrieb stetig", antrieb.Bezeichnung);
        Assert.Equal(IoPointType.DamperActuator, antrieb.IoPointTypeHint);
    }

    [Fact]
    public void KlappeAufZu_ErzeugtAntriebUndEndschalter()
    {
        var entries = Generate(("Klappe FOL", 1, ApparatTyp.Jalousieklappe, "Auf/Zu"));

        Assert.Equal(2, entries.Count);
        Assert.Contains(entries, e => e.IoTyp == "DO" && e.Bezeichnung == "Klappenantrieb Auf/Zu");
        Assert.Contains(entries, e => e.IoTyp == "DI" && e.Bezeichnung == "Endschalter Klappe AUF");
    }

    [Fact]
    public void KlappeAntriebslos_ErzeugtKeineIo()
    {
        var entries = Generate(("Abgleichklappe", 1, ApparatTyp.Einstellklappe, "Antriebslos"));
        Assert.Empty(entries);

        var preview = IoListGenerator.PreviewForRegelTyp(ApparatTyp.Einstellklappe, "Antriebslos");
        Assert.Contains("Keine I/O", preview);
    }

    [Fact]
    public void BrandschutzklappeMotorisch_ErzeugtAnsteuerungUndBeideEndlagen()
    {
        var entries = Generate(("BSK 1", 1, ApparatTyp.Brandschutzklappe, "Motorisch (Federrücklauf)"));

        Assert.Equal(3, entries.Count);
        Assert.Contains(entries, e => e.IoTyp == "DO" && e.Bezeichnung == "Ansteuerung Brandschutzklappe");
        Assert.Contains(entries, e => e.IoTyp == "DI" && e.Bezeichnung == "Endlage AUF"
            && e.IoPointTypeHint == IoPointType.FireDamperFeedback);
        Assert.Contains(entries, e => e.IoTyp == "DI" && e.Bezeichnung == "Endlage ZU");
    }

    [Fact]
    public void BrandschutzklappeSchmelzlot_ErzeugtKeineIo()
    {
        var entries = Generate(("BSK 2", 1, ApparatTyp.Brandschutzklappe, "Antriebslos (Schmelzlot)"));
        Assert.Empty(entries);
    }

    // ── Mischbox: Antriebe für Aussenluft + Umluft (Zuluft resultierend) ─────

    [Fact]
    public void MischboxStetig_ErzeugtBeideKlappenantriebe()
    {
        var entries = Generate(("Mischbox", 1, ApparatTyp.Mischbox, "Stetig (0–10 V)"));

        Assert.Equal(2, entries.Count);
        Assert.Contains(entries, e =>
            e.IoTyp == "AO" && e.Bezeichnung == "Klappenantrieb Aussenluft");
        var uml = Assert.Single(entries, e => e.Bezeichnung == "Klappenantrieb Umluft");
        Assert.Equal("AO", uml.IoTyp);
        Assert.Contains("resultierend", uml.Bemerkung); // ZUL ergibt sich aus der Mischung
        Assert.All(entries, e => Assert.Equal(IoPointType.DamperActuator, e.IoPointTypeHint));
    }

    [Fact]
    public void MischboxAufZu_ErzeugtZweiDigitalAntriebe()
    {
        var entries = Generate(("Mischbox", 1, ApparatTyp.Mischbox, "Auf/Zu"));

        Assert.Equal(2, entries.Count);
        Assert.All(entries, e => Assert.Equal("DO", e.IoTyp));
    }

    [Fact]
    public void MischboxAntriebslos_ErzeugtKeineIo()
    {
        Assert.Empty(Generate(("Mischbox", 1, ApparatTyp.Mischbox, "Antriebslos")));
        Assert.Equal("Stetig (0–10 V)", RegelTypDefaults.For(ApparatTyp.Mischbox));
    }

    [Fact]
    public void KlappenDefaults_PassenZuDenOptionen()
    {
        // Defaults müssen exakt einer wählbaren Option entsprechen, sonst greift
        // die IO-Generierung nicht (Doku-Vertrag in RegelTypDefaults).
        foreach (var typ in new[]
                 {
                     ApparatTyp.Einstellklappe, ApparatTyp.Jalousieklappe,
                     ApparatTyp.GliederklappeGleichlauf, ApparatTyp.GliederklappeGegenlauf,
                     ApparatTyp.Brandschutzklappe,
                 })
        {
            var def = RegelTypDefaults.For(typ);
            Assert.False(string.IsNullOrWhiteSpace(def));
        }

        Assert.Equal("Antriebslos", RegelTypDefaults.For(ApparatTyp.Einstellklappe));
        Assert.Equal("Motorisch (Federrücklauf)", RegelTypDefaults.For(ApparatTyp.Brandschutzklappe));
    }

    [Fact]
    public void OhneDruckUndOhneFanSequence_KeinVolumenstromkreis()
    {
        var cc = new ControlConceptDefinition
        {
            Functions = new FunctionConfig { DruckregelungEnabled = false },
        };
        cc.FanSequence = null;
        var fans = new[] { new ApparatInfo(1, ApparatTyp.Ventilator, "Ventilator ZUL") };

        var kreise = RegelkreisBuilder.Build(cc, fans);

        Assert.DoesNotContain(kreise, k => k.Key == "Volumenstrom");
    }
}
