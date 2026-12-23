using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services.Regeltechnik;

namespace Lueftungstool.Tests.Regeltechnik;

/// <summary>
/// Tests for <see cref="RegeltechnikSequenceBuilder"/>: section presence,
/// numbering with/without optional devices, conditional safety sequences.
/// </summary>
public class RegeltechnikSequenceBuilderTests
{
    private static string Build(
        IReadOnlyList<RegeltechnikRowData>? rows = null,
        FanSequenceDefinition? fanSequence = null,
        IReadOnlyList<OperatingStageDefinition>? stages = null,
        RegeltechnikFlags flags = default)
        => RegeltechnikSequenceBuilder.Build(
            rows ?? Array.Empty<RegeltechnikRowData>(),
            fanSequence,
            stages ?? Array.Empty<OperatingStageDefinition>(),
            flags);

    [Fact]
    public void EmptyState_HasOnOffSequencesOnly()
    {
        var text = Build();

        Assert.Contains("=== Einschalt-Sequenz ===", text);
        Assert.Contains("=== Ausschalt-Sequenz ===", text);
        Assert.DoesNotContain("Ventilatorsequenz", text);
        Assert.DoesNotContain("Frostschutz-Sequenz", text);
        Assert.DoesNotContain("Brandfall-Sequenz", text);
    }

    [Fact]
    public void FanSequence_StufenMode_ListsStagesWithSwitchNote()
    {
        var seq = new FanSequenceDefinition
        {
            InputType = FanSequenceInputType.CO2,
            Mode = FanSequenceMode.Stufen,
            InputUnit = "ppm",
            Stages =
            {
                new FanStageDefinition { StageNo = 1, LowerBound = 0, UpperBound = 800, SupplyAirflow_m3h = 1000, ExtractAirflow_m3h = 900 },
            },
        };

        var text = Build(fanSequence: seq);

        Assert.Contains("=== Ventilatorsequenz / CO₂-Führung ===", text);
        Assert.Contains("Sequenztyp: Stufen", text);
        Assert.Contains("Stufe 1: 0 bis 800 ppm → Zuluft V̇ 1000 m³/h, Abluft V̇ 900 m³/h", text);
        Assert.Contains("Umschaltung automatisch", text);
    }

    [Fact]
    public void FanSequence_StufenlosMode_ShowsLinearRange()
    {
        var seq = new FanSequenceDefinition
        {
            InputType = FanSequenceInputType.Druck,
            Mode = FanSequenceMode.Stufenlos,
            InputUnit = "Pa",
            LinearStart = 50,
            LinearEnd = 200,
            MinAirflowSupply_m3h = 800,
            MaxAirflowSupply_m3h = 2400,
        };

        var text = Build(fanSequence: seq);

        Assert.Contains("=== Ventilatorsequenz / Druck-Führung ===", text);
        Assert.Contains("Regelbereich: 50 bis 200 Pa", text);
        Assert.Contains("Zuluft V̇: 800 bis 2400 m³/h (linear moduliert)", text);
    }

    [Fact]
    public void NoFanSequence_OperatingStages_FallBackToCo2Stufen()
    {
        var stages = new[]
        {
            new OperatingStageDefinition { StageNo = 1, LowerBound = 0, UpperBound = 900, SupplyAirflow_m3h = 1200, ExtractAirflow_m3h = 1100 },
        };

        var text = Build(stages: stages);

        Assert.Contains("=== Betriebsstufen / CO₂-Führung ===", text);
        Assert.Contains("Stufe 1: 0 bis 900 ppm → Zuluft V̇ 1200 m³/h, Abluft V̇ 1100 m³/h", text);
    }

    [Fact]
    public void StartSequence_WithAllDeviceTypes_NumbersAllSteps()
    {
        var rows = new[]
        {
            new RegeltechnikRowData(ApparatTyp.Ventilator,   "ZUL-V1", "FU"),
            new RegeltechnikRowData(ApparatTyp.Lufterhitzer, "LE-1",   "PI"),
            new RegeltechnikRowData(ApparatTyp.Luftkuehler,  "LK-1",   "Stetig"),
            new RegeltechnikRowData(ApparatTyp.Befeuchter,   "BF-1",   "Stufenlos"),
        };

        var text = Build(rows: rows);

        Assert.Contains("3. Ventilatoren starten: ZUL-V1", text);
        Assert.Contains("Hochlauf über Frequenzumrichter (Soft-Start)", text);
        Assert.Contains("4. Heizregister freigeben: LE-1", text);
        Assert.Contains("5. Kühlregister freigeben: LK-1", text);
        Assert.Contains("6. Befeuchter freigeben: BF-1", text);
    }

    [Fact]
    public void StartSequence_NoRegulatedFans_GenericStep3()
    {
        var text = Build();

        Assert.Contains("3. Ventilatoren starten", text);
        Assert.DoesNotContain("Soft-Start", text);
        Assert.DoesNotContain("4. Heizregister", text);
    }

    [Fact]
    public void StopSequence_WithNachlauf_AddsNachlaufNote()
    {
        var text = Build(flags: new RegeltechnikFlags(
            false, false, false, false, false, false, false, false, false,
            FreigabeNachlauf: true));

        Assert.Contains("1. Ventilatoren stoppen", text);
        Assert.Contains("Nachlaufzeit aktiv", text);
    }

    [Fact]
    public void Frostschutz_OnlyWhenFlagActive()
    {
        var with = Build(flags: new RegeltechnikFlags(
            false, false, false, false, false,
            FrostschutzSteuerung: true,
            false, false, false, false));
        Assert.Contains("=== Frostschutz-Sequenz ===", with);
        Assert.Contains("Heizventil vollständig öffnen (100 %)", with);

        Assert.DoesNotContain("Frostschutz-Sequenz", Build());
    }

    [Fact]
    public void Brandfall_OnlyWhenFlagActive()
    {
        var with = Build(flags: new RegeltechnikFlags(
            false, false, false, false, false, false, false, false,
            Brandfall: true,
            false));
        Assert.Contains("=== Brandfall-Sequenz ===", with);
        Assert.Contains("Brandschutzklappen (BSK) schliessen", with);

        Assert.DoesNotContain("Brandfall-Sequenz", Build());
    }

    [Fact]
    public void RepresentativeConfig_FullTextSnapshot()
    {
        var rows = new[]
        {
            new RegeltechnikRowData(ApparatTyp.Ventilator,   "Zuluftventilator", "FU"),
            new RegeltechnikRowData(ApparatTyp.Lufterhitzer, "Lufterhitzer",     "PI"),
        };
        var flags = new RegeltechnikFlags(
            false, false, false, false, false,
            FrostschutzSteuerung: true,
            false, false, false,
            FreigabeNachlauf: true);

        var text = Build(rows: rows, flags: flags);

        var expected = string.Join(Environment.NewLine,
            "=== Einschalt-Sequenz ===",
            "  1. Freigabeprüfung: Zeitprogramm oder Manualbefehl aktiv?",
            "  2. Frostschutzprüfung: Frostschutzthermostat OK?",
            "  3. Ventilatoren starten: Zuluftventilator",
            "     Hochlauf über Frequenzumrichter (Soft-Start)",
            "  4. Heizregister freigeben: Lufterhitzer",
            "",
            "=== Ausschalt-Sequenz ===",
            "  1. Heizregister auf Minimalstellung",
            "  2. Ventilatoren stoppen",
            "     → Nachlaufzeit aktiv (gemäss Einstellung)",
            "",
            "=== Frostschutz-Sequenz ===",
            "  Auslösung: Frostschutzthermostat unterschreitet Grenzwert",
            "  1. Alarm ausgeben: Frostschutz ausgelöst",
            "  2. Heizventil vollständig öffnen (100 %)",
            "  3. Ventilatoren sperren (Verriegelung aktiv)",
            "  Wiederanlauf: Nur nach Quittierung und Temperaturprüfung");

        Assert.Equal(expected, text);
    }

    // ── Mit den Angaben der Sequenz-Editoren ─────────────────────────────────

    private static SequenzAngaben Angaben(
        StartlogikTyp freigabe = StartlogikTyp.Zeitprogramm,
        int? vorlauf = null,
        int? nachlauf = null,
        RegisterFrostschutz? frost = null,
        string ventil = "Heizventil",
        bool stop = true,
        bool klappen = true,
        int brandVerzoegerung = 0)
        => new(freigabe, vorlauf, nachlauf, frost, ventil, stop, klappen, brandVerzoegerung);

    [Fact]
    public void Schritte_SindFortlaufendNummeriert()
    {
        // Ohne Lufterhitzer keine Lücke in der Nummerierung
        var rows = new[]
        {
            new RegeltechnikRowData(ApparatTyp.Ventilator,  "ZUL-V1", "FU"),
            new RegeltechnikRowData(ApparatTyp.Luftkuehler, "LK-1",   "Stetig"),
        };

        var text = Build(rows: rows);

        Assert.Contains("  3. Ventilatoren starten: ZUL-V1", text);
        Assert.Contains("  4. Kühlregister freigeben: LK-1", text);
        Assert.Contains("  1. Kühlregister sperren", text);
        Assert.Contains("  2. Ventilatoren stoppen", text);
    }

    [Fact]
    public void MitAngaben_OhneFrostschutzDerRegister_KeineFrostpruefungUndKeineFrostsequenz()
    {
        // Regelfunktion «Frostschutz» ein, aber nichts, was einfrieren kann
        var flags = new RegeltechnikFlags(
            false, false, false, false, false,
            FrostschutzSteuerung: true,
            false, false, false, false);

        var text = RegeltechnikSequenceBuilder.Build(
            Array.Empty<RegeltechnikRowData>(), null, Array.Empty<OperatingStageDefinition>(), flags, Angaben());

        Assert.DoesNotContain("Frostschutz", text);
        Assert.Contains("  1. Freigabeprüfung: Zeitprogramm aktiv?", text);
        Assert.Contains("  2. Ventilatoren starten", text);
    }

    [Fact]
    public void MitAngaben_Frostsequenz_NenntGrenzwertVerzoegerungUndSchutzaktion()
    {
        var frost = new RegisterFrostschutz(6.5, FrostrategieTyp.Umluft, 45, AmLufterhitzer: true);

        var text = RegeltechnikSequenceBuilder.Build(
            Array.Empty<RegeltechnikRowData>(), null, Array.Empty<OperatingStageDefinition>(),
            default, Angaben(frost: frost, ventil: "Dampfventil"));

        Assert.Contains("Frostschutzprüfung: Frostschutzthermostat OK?", text);
        Assert.Contains($"  Auslösung: Frostschutzthermostat unterschreitet Grenzwert ({6.5:F1} °C), Verzögerung 45 s", text);
        Assert.Contains("  2. Dampfventil vollständig öffnen (100 %)", text);
        Assert.Contains("  3. Anlage auf Umluftbetrieb umstellen", text);
    }

    [Fact]
    public void MitAngaben_FrostNurAmLuftkuehler_OhneVentil()
    {
        var frost = new RegisterFrostschutz(5, FrostrategieTyp.VentilatorAus, null, AmLufterhitzer: false);

        var text = RegeltechnikSequenceBuilder.Build(
            Array.Empty<RegeltechnikRowData>(), null, Array.Empty<OperatingStageDefinition>(),
            default, Angaben(frost: frost));

        Assert.DoesNotContain("ventil", text);
        Assert.Contains("  2. Ventilatoren sperren (Verriegelung aktiv)", text);
    }

    [Theory]
    [InlineData(StartlogikTyp.ExterneFreigabe, "Freigabeprüfung: externes Freigabesignal aktiv?")]
    [InlineData(StartlogikTyp.Kombiniert, "Freigabeprüfung: Zeitprogramm und externes Freigabesignal aktiv?")]
    [InlineData(StartlogikTyp.Manuell, "Anlage von Hand eingeschaltet")]
    public void MitAngaben_Freigabe_FolgtDerFreigabelogik(StartlogikTyp logik, string erwartet)
    {
        var text = RegeltechnikSequenceBuilder.Build(
            Array.Empty<RegeltechnikRowData>(), null, Array.Empty<OperatingStageDefinition>(),
            default, Angaben(freigabe: logik));

        Assert.Contains("  1. " + erwartet, text);
    }

    [Fact]
    public void MitAngaben_VorUndNachlauf_MitIhrerZeit()
    {
        var mit = RegeltechnikSequenceBuilder.Build(
            Array.Empty<RegeltechnikRowData>(), null, Array.Empty<OperatingStageDefinition>(),
            default, Angaben(vorlauf: 4, nachlauf: 12));

        Assert.Contains("  2. Vorlaufzeit 4 min: Luftklappen öffnen, Register vorwärmen", mit);
        Assert.Contains("  3. Ventilatoren starten", mit);
        Assert.Contains("     → Nachlaufzeit 12 min, danach Luftklappen schliessen", mit);

        // Regelfunktion «Freigabe/Nachlauf» ein, Nachlauf im Editor aus: kein Nachlauf im Text
        var ohne = RegeltechnikSequenceBuilder.Build(
            Array.Empty<RegeltechnikRowData>(), null, Array.Empty<OperatingStageDefinition>(),
            new RegeltechnikFlags(false, false, false, false, false, false, false, false, false, FreigabeNachlauf: true),
            Angaben());

        Assert.DoesNotContain("Nachlauf", ohne);
        Assert.DoesNotContain("Vorlauf", ohne);
    }

    [Fact]
    public void MitAngaben_Brandfall_FolgtDenEingaben()
    {
        var flags = new RegeltechnikFlags(
            false, false, false, false, false, false, false, false,
            Brandfall: true,
            false);

        var nurKlappen = RegeltechnikSequenceBuilder.Build(
            Array.Empty<RegeltechnikRowData>(), null, Array.Empty<OperatingStageDefinition>(),
            flags, Angaben(stop: false, brandVerzoegerung: 20));

        Assert.DoesNotContain("Ventilatoren", nurKlappen.Substring(nurKlappen.IndexOf("=== Brandfall-Sequenz ===", StringComparison.Ordinal)));
        Assert.Contains("  1. Brandschutzklappen (BSK) nach 20 s schliessen", nurKlappen);
        Assert.Contains("  3. Alarm ausgeben: Brandfall aktiv", nurKlappen);

        var nurStop = RegeltechnikSequenceBuilder.Build(
            Array.Empty<RegeltechnikRowData>(), null, Array.Empty<OperatingStageDefinition>(),
            flags, Angaben(klappen: false));

        Assert.Contains("  1. Alle Ventilatoren sofort stoppen", nurStop);
        Assert.DoesNotContain("Brandschutzklappen", nurStop);
        Assert.Contains("  2. Alarm ausgeben: Brandfall aktiv", nurStop);
    }
}
