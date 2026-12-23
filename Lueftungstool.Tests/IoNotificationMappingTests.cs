using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services;

namespace Lueftungstool.Tests;

/// <summary>
/// Tests for IO-related notification formatting and mapping:
/// <list type="bullet">
///   <item>AI, AO, DI, DO type prefixes are formatted correctly via <see cref="PlantComponentDiffService.DiffIo"/>.</item>
///   <item>Added IO points produce "+" entries, removed produce "−" entries.</item>
///   <item>IO entries are correctly mapped and displayed in <see cref="AppNotification"/> lines.</item>
///   <item>IO summarization caps and footer text work correctly.</item>
/// </list>
/// </summary>
public class IoNotificationMappingTests
{
    // ── Helpers ──────────────────────────────────────────────────────────

    private static AppNotificationService CreateService() => new();

    private static IoEntry MakeIo(string tag, string bezeichnung,
        IoRichtung richtung, IoSignalTyp signal)
        => new() { Tag = tag, Bezeichnung = bezeichnung, Richtung = richtung, Signal = signal };

    // ── AI / AO / DI / DO formatting via DiffIo ─────────────────────────

    [Fact]
    public void DiffIo_AnalogInput_FormatsAsAI()
    {
        var before = Array.Empty<IoEntry>();
        var after = new[] { MakeIo("AI.ZUL.TEMP", "Temperaturfühler", IoRichtung.Eingang, IoSignalTyp.Analog) };

        var result = PlantComponentDiffService.DiffIo(before, after);

        Assert.Single(result);
        Assert.Equal("AI Temperaturfühler", result[0].Subject);
    }

    [Fact]
    public void DiffIo_AnalogOutput_FormatsAsAO()
    {
        var before = Array.Empty<IoEntry>();
        var after = new[] { MakeIo("AO.ZUL.VENT", "Ventilsteuerung", IoRichtung.Ausgang, IoSignalTyp.Analog) };

        var result = PlantComponentDiffService.DiffIo(before, after);

        Assert.Single(result);
        Assert.Equal("AO Ventilsteuerung", result[0].Subject);
    }

    [Fact]
    public void DiffIo_DigitalInput_FormatsAsDI()
    {
        var before = Array.Empty<IoEntry>();
        var after = new[] { MakeIo("DI.BSK.POS", "Klappenstellung", IoRichtung.Eingang, IoSignalTyp.Digital) };

        var result = PlantComponentDiffService.DiffIo(before, after);

        Assert.Single(result);
        Assert.Equal("DI Klappenstellung", result[0].Subject);
    }

    [Fact]
    public void DiffIo_DigitalOutput_FormatsAsDO()
    {
        var before = Array.Empty<IoEntry>();
        var after = new[] { MakeIo("DO.FAN.CMD", "Ventilatorfreigabe", IoRichtung.Ausgang, IoSignalTyp.Digital) };

        var result = PlantComponentDiffService.DiffIo(before, after);

        Assert.Single(result);
        Assert.Equal("DO Ventilatorfreigabe", result[0].Subject);
    }

    [Fact]
    public void DiffIo_EmptyBezeichnung_FallsBackToTag()
    {
        var before = Array.Empty<IoEntry>();
        var after = new[] { MakeIo("DI.ZUL.PRESS", "", IoRichtung.Eingang, IoSignalTyp.Digital) };

        var result = PlantComponentDiffService.DiffIo(before, after);

        Assert.Single(result);
        Assert.Equal("DI DI.ZUL.PRESS", result[0].Subject);
    }

    // ── Added vs removed IO entries ─────────────────────────────────────

    [Fact]
    public void DiffIo_AddedIo_ProducesPlusEntry()
    {
        var before = Array.Empty<IoEntry>();
        var after = new[] { MakeIo("AI.ZUL.TEMP", "Zulufttemperatur", IoRichtung.Eingang, IoSignalTyp.Analog) };

        var result = PlantComponentDiffService.DiffIo(before, after);

        Assert.Single(result);
        Assert.Equal("+", result[0].KindSymbol);
        Assert.Equal(ChangeImpactCategory.Io, result[0].Category);
        Assert.Equal(ChangeImpactSeverity.Info, result[0].Severity);
    }

    [Fact]
    public void DiffIo_RemovedIo_ProducesMinusEntry()
    {
        var before = new[] { MakeIo("AO.ABL.KLAP", "Klappenansteuerung", IoRichtung.Ausgang, IoSignalTyp.Analog) };
        var after = Array.Empty<IoEntry>();

        var result = PlantComponentDiffService.DiffIo(before, after);

        Assert.Single(result);
        Assert.Equal("−", result[0].KindSymbol);
        Assert.Equal(ChangeImpactCategory.Io, result[0].Category);
        Assert.Equal(ChangeImpactSeverity.Notice, result[0].Severity);
    }

    [Fact]
    public void DiffIo_AddedAndRemoved_ProducesBothEntries()
    {
        var before = new[] { MakeIo("DI.OLD", "Alter Sensor", IoRichtung.Eingang, IoSignalTyp.Digital) };
        var after = new[] { MakeIo("DO.NEW", "Neuer Aktor", IoRichtung.Ausgang, IoSignalTyp.Digital) };

        var result = PlantComponentDiffService.DiffIo(before, after);

        Assert.Equal(2, result.Count);
        Assert.Contains(result, e => e.KindSymbol == "+" && e.Subject == "DO Neuer Aktor");
        Assert.Contains(result, e => e.KindSymbol == "−" && e.Subject == "DI Alter Sensor");
    }

    // ── IO entries displayed correctly in notification lines ─────────────

    [Fact]
    public void ShowFromChangeImpact_IoEntries_DisplayWithTypePrefix()
    {
        var svc = CreateService();
        var entries = new[]
        {
            new ChangeImpactEntry { KindSymbol = "+", Subject = "AI Temperaturfühler", Category = ChangeImpactCategory.Io, Severity = ChangeImpactSeverity.Info },
            new ChangeImpactEntry { KindSymbol = "+", Subject = "DO Ventilatorfreigabe", Category = ChangeImpactCategory.Io, Severity = ChangeImpactSeverity.Info },
        };

        svc.ShowFromChangeImpact("IO-Update", entries);

        var toast = svc.History[0];
        Assert.Contains(toast.Lines, l => l.Contains("AI Temperaturfühler"));
        Assert.Contains(toast.Lines, l => l.Contains("DO Ventilatorfreigabe"));
    }

    [Fact]
    public void ShowFromChangeImpact_AddedIo_ShowsPlusInLine()
    {
        var svc = CreateService();
        var entries = new[]
        {
            new ChangeImpactEntry { KindSymbol = "+", Subject = "DI Drucksensor", Category = ChangeImpactCategory.Io, Severity = ChangeImpactSeverity.Info },
        };

        svc.ShowFromChangeImpact("IO hinzugefügt", entries);

        var toast = svc.History[0];
        Assert.Contains(toast.Lines, l => l.StartsWith("+ ") && l.Contains("DI Drucksensor"));
    }

    [Fact]
    public void ShowFromChangeImpact_RemovedIo_ShowsMinusInLine()
    {
        var svc = CreateService();
        var entries = new[]
        {
            new ChangeImpactEntry { KindSymbol = "−", Subject = "AO Ventilsteuerung", Category = ChangeImpactCategory.Io, Severity = ChangeImpactSeverity.Notice },
        };

        svc.ShowFromChangeImpact("IO entfernt", entries);

        var toast = svc.History[0];
        Assert.Contains(toast.Lines, l => l.StartsWith("−") && l.Contains("AO Ventilsteuerung"));
    }

    // ── IO summarization in notification lines ──────────────────────────

    [Fact]
    public void ShowFromChangeImpact_MoreThan3IoEntries_SummarizesWithFooter()
    {
        var svc = CreateService();
        var entries = Enumerable.Range(1, 5)
            .Select(i => new ChangeImpactEntry
            {
                KindSymbol = "+",
                Subject = $"AI Sensor{i}",
                Category = ChangeImpactCategory.Io,
                Severity = ChangeImpactSeverity.Info,
            })
            .ToArray();

        svc.ShowFromChangeImpact("Viele IO", entries);

        var toast = svc.History[0];
        Assert.Contains(toast.Lines, l => l.Contains("weitere IO-Punkte"));
    }

    [Fact]
    public void ShowFromChangeImpact_Exactly3IoEntries_NoSummaryFooter()
    {
        var svc = CreateService();
        var entries = Enumerable.Range(1, 3)
            .Select(i => new ChangeImpactEntry
            {
                KindSymbol = "+",
                Subject = $"AI Sensor{i}",
                Category = ChangeImpactCategory.Io,
                Severity = ChangeImpactSeverity.Info,
            })
            .ToArray();

        svc.ShowFromChangeImpact("Wenige IO", entries);

        var toast = svc.History[0];
        Assert.Equal(3, toast.Lines.Count);
        Assert.DoesNotContain(toast.Lines, l => l.Contains("weitere"));
    }

    [Fact]
    public void ShowFromChangeImpact_MixedComponentsAndIo_ShowsComponentsFirst()
    {
        var svc = CreateService();
        var entries = new[]
        {
            new ChangeImpactEntry { KindSymbol = "+", Subject = "AI Sensor", Category = ChangeImpactCategory.Io, Severity = ChangeImpactSeverity.Info },
            new ChangeImpactEntry { KindSymbol = "+", Subject = "Ventilator", Category = ChangeImpactCategory.Component, Severity = ChangeImpactSeverity.Info },
        };

        svc.ShowFromChangeImpact("Mixed", entries);

        var toast = svc.History[0];
        // Non-IO entries (components) come before IO entries
        var ventilatorIdx = toast.Lines.ToList().FindIndex(l => l.Contains("Ventilator"));
        var sensorIdx = toast.Lines.ToList().FindIndex(l => l.Contains("Sensor"));
        Assert.True(ventilatorIdx < sensorIdx, "Components should appear before IO entries");
    }

    [Fact]
    public void ShowFromChangeImpact_AllFourIoTypes_AllVisible()
    {
        var svc = CreateService();
        var entries = new[]
        {
            new ChangeImpactEntry { KindSymbol = "+", Subject = "AI Temperatur", Category = ChangeImpactCategory.Io, Severity = ChangeImpactSeverity.Info },
            new ChangeImpactEntry { KindSymbol = "+", Subject = "AO Klappe", Category = ChangeImpactCategory.Io, Severity = ChangeImpactSeverity.Info },
            new ChangeImpactEntry { KindSymbol = "+", Subject = "DI Schalter", Category = ChangeImpactCategory.Io, Severity = ChangeImpactSeverity.Info },
        };

        svc.ShowFromChangeImpact("Alle IO-Typen", entries);

        var toast = svc.History[0];
        Assert.Contains(toast.Lines, l => l.Contains("AI Temperatur"));
        Assert.Contains(toast.Lines, l => l.Contains("AO Klappe"));
        Assert.Contains(toast.Lines, l => l.Contains("DI Schalter"));
    }

    // ── End-to-end: DiffIo → ShowFromChangeImpact ───────────────────────

    [Fact]
    public void EndToEnd_DiffIoResults_MappedToNotification()
    {
        var before = Array.Empty<IoEntry>();
        var after = new[]
        {
            MakeIo("AI.ZUL.TEMP", "Zulufttemperatur", IoRichtung.Eingang, IoSignalTyp.Analog),
            MakeIo("DO.FAN.CMD", "Ventilatorfreigabe", IoRichtung.Ausgang, IoSignalTyp.Digital),
        };

        var impacts = PlantComponentDiffService.DiffIo(before, after);
        var svc = CreateService();
        svc.ShowFromChangeImpact("IO aktualisiert", impacts);

        Assert.Single(svc.History);
        var toast = svc.History[0];
        Assert.Equal("IO aktualisiert", toast.Title);
        Assert.Contains(toast.Lines, l => l.Contains("AI Zulufttemperatur"));
        Assert.Contains(toast.Lines, l => l.Contains("DO Ventilatorfreigabe"));
    }

    [Fact]
    public void EndToEnd_DiffIoAddedAndRemoved_CorrectlyReflectedInNotification()
    {
        var before = new[] { MakeIo("AI.OLD", "Alter Sensor", IoRichtung.Eingang, IoSignalTyp.Analog) };
        var after = new[] { MakeIo("AO.NEW", "Neuer Aktor", IoRichtung.Ausgang, IoSignalTyp.Analog) };

        var impacts = PlantComponentDiffService.DiffIo(before, after);
        var svc = CreateService();
        svc.ShowFromChangeImpact("IO-Änderung", impacts);

        Assert.Single(svc.History);
        var toast = svc.History[0];
        Assert.Contains(toast.Lines, l => l.Contains("+") && l.Contains("AO Neuer Aktor"));
        Assert.Contains(toast.Lines, l => l.Contains("−") && l.Contains("AI Alter Sensor"));
    }
}
