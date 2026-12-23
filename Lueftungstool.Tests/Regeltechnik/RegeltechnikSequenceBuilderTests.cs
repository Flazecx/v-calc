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

        Assert.Contains("4. Ventilatoren stoppen", text);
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
            "  2. Heizregister auf Minimalstellung",
            "  4. Ventilatoren stoppen",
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
}
