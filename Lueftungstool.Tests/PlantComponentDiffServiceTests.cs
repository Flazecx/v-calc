using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services;

namespace Lueftungstool.Tests;

/// <summary>
/// Tests for <see cref="PlantComponentDiffService"/> — verifies that the diff methods
/// correctly identify added and removed items in component, IO, and text-block lists.
/// </summary>
public class PlantComponentDiffServiceTests
{
    // ── Helpers ───────────────────────────────────────────────────────────────

    private static PlantComponentEntry Component(string name) => new() { Name = name };

    private static IoEntry IoPoint(string tag, string bezeichnung = "",
        IoRichtung richtung = IoRichtung.Eingang, IoSignalTyp signal = IoSignalTyp.Digital)
        => new() { Tag = tag, Bezeichnung = bezeichnung, Richtung = richtung, Signal = signal };

    private static FunctionTextBlock TextBlock(string sectionKey, string heading = "") =>
        new() { SectionKey = sectionKey, Heading = heading };

    // ── DiffComponents ────────────────────────────────────────────────────────

    [Fact]
    public void DiffComponents_EmptyLists_ReturnsNoImpacts()
    {
        var result = PlantComponentDiffService.DiffComponents(
            Array.Empty<PlantComponentEntry>(),
            Array.Empty<PlantComponentEntry>());

        Assert.Empty(result);
    }

    [Fact]
    public void DiffComponents_SameLists_ReturnsNoImpacts()
    {
        var list = new[] { Component("Zuluftventilator"), Component("Abluftventilator") };

        var result = PlantComponentDiffService.DiffComponents(list, list);

        Assert.Empty(result);
    }

    [Fact]
    public void DiffComponents_AddedComponent_ReturnsInfoEntry()
    {
        var before = new[] { Component("Zuluftventilator") };
        var after  = new[] { Component("Zuluftventilator"), Component("Filter Zuluft") };

        var result = PlantComponentDiffService.DiffComponents(before, after);

        Assert.Single(result);
        Assert.Equal("+", result[0].KindSymbol);
        Assert.Equal("Filter Zuluft", result[0].Subject);
        Assert.Equal(ChangeImpactCategory.Component, result[0].Category);
        Assert.Equal(ChangeImpactSeverity.Info, result[0].Severity);
    }

    [Fact]
    public void DiffComponents_RemovedComponent_ReturnsNoticeEntry()
    {
        var before = new[] { Component("Zuluftventilator"), Component("WRG") };
        var after  = new[] { Component("Zuluftventilator") };

        var result = PlantComponentDiffService.DiffComponents(before, after);

        Assert.Single(result);
        Assert.Equal("−", result[0].KindSymbol);
        Assert.Equal("WRG", result[0].Subject);
        Assert.Equal(ChangeImpactCategory.Component, result[0].Category);
        Assert.Equal(ChangeImpactSeverity.Notice, result[0].Severity);
    }

    [Fact]
    public void DiffComponents_MultipleChanges_ReturnsAllImpacts()
    {
        var before = new[] { Component("A"), Component("B") };
        var after  = new[] { Component("B"), Component("C") };

        var result = PlantComponentDiffService.DiffComponents(before, after);

        Assert.Equal(2, result.Count);
        Assert.Contains(result, e => e.KindSymbol == "+" && e.Subject == "C");
        Assert.Contains(result, e => e.KindSymbol == "−" && e.Subject == "A");
    }

    [Fact]
    public void DiffComponents_CaseInsensitiveMatching_TreatsAsEqual()
    {
        var before = new[] { Component("zuluftventilator") };
        var after  = new[] { Component("ZULUFTVENTILATOR") };

        var result = PlantComponentDiffService.DiffComponents(before, after);

        Assert.Empty(result);
    }

    // ── DiffIo ────────────────────────────────────────────────────────────────

    [Fact]
    public void DiffIo_EmptyLists_ReturnsNoImpacts()
    {
        var result = PlantComponentDiffService.DiffIo(
            Array.Empty<IoEntry>(),
            Array.Empty<IoEntry>());

        Assert.Empty(result);
    }

    [Fact]
    public void DiffIo_AddedIoPoint_ReturnsInfoEntry()
    {
        var before = new[] { IoPoint("AI.ZUL.TEMP", "Zulufttemperaturfühler", IoRichtung.Eingang, IoSignalTyp.Analog) };
        var after  = new[] { IoPoint("AI.ZUL.TEMP", "Zulufttemperaturfühler", IoRichtung.Eingang, IoSignalTyp.Analog),
                             IoPoint("DI.ZUL.PRESS", "Drucksensor", IoRichtung.Eingang, IoSignalTyp.Digital) };

        var result = PlantComponentDiffService.DiffIo(before, after);

        Assert.Single(result);
        Assert.Equal("+", result[0].KindSymbol);
        Assert.Equal("DI Drucksensor", result[0].Subject);
        Assert.Equal(ChangeImpactCategory.Io, result[0].Category);
        Assert.Equal(ChangeImpactSeverity.Info, result[0].Severity);
    }

    [Fact]
    public void DiffIo_RemovedIoPoint_ReturnsNoticeEntry()
    {
        var before = new[] { IoPoint("AI.ZUL.TEMP", "Zulufttemperaturfühler", IoRichtung.Eingang, IoSignalTyp.Analog),
                             IoPoint("DI.ZUL.PRESS", "Drucksensor", IoRichtung.Eingang, IoSignalTyp.Digital) };
        var after  = new[] { IoPoint("AI.ZUL.TEMP", "Zulufttemperaturfühler", IoRichtung.Eingang, IoSignalTyp.Analog) };

        var result = PlantComponentDiffService.DiffIo(before, after);

        Assert.Single(result);
        Assert.Equal("−", result[0].KindSymbol);
        Assert.Equal("DI Drucksensor", result[0].Subject);
        Assert.Equal(ChangeImpactCategory.Io, result[0].Category);
        Assert.Equal(ChangeImpactSeverity.Notice, result[0].Severity);
    }

    [Fact]
    public void DiffIo_CaseInsensitiveTags_TreatsAsEqual()
    {
        var before = new[] { IoPoint("AI.ZUL.TEMP") };
        var after  = new[] { IoPoint("ai.zul.temp") };

        var result = PlantComponentDiffService.DiffIo(before, after);

        Assert.Empty(result);
    }

    // ── DiffFunctionTexts ─────────────────────────────────────────────────────

    [Fact]
    public void DiffFunctionTexts_EmptyLists_ReturnsNoImpacts()
    {
        var result = PlantComponentDiffService.DiffFunctionTexts(
            Array.Empty<FunctionTextBlock>(),
            Array.Empty<FunctionTextBlock>());

        Assert.Empty(result);
    }

    [Fact]
    public void DiffFunctionTexts_AddedBlock_UsesHeadingAsSubject()
    {
        var before = new[] { TextBlock("Fan", "Ventilator") };
        var after  = new[] { TextBlock("Fan", "Ventilator"), TextBlock("Frost", "Frostschutz") };

        var result = PlantComponentDiffService.DiffFunctionTexts(before, after);

        Assert.Single(result);
        Assert.Equal("+", result[0].KindSymbol);
        Assert.Equal("Frostschutz", result[0].Subject);
        Assert.Equal(ChangeImpactCategory.FunctionText, result[0].Category);
    }

    [Fact]
    public void DiffFunctionTexts_AddedBlockWithoutHeading_UsesSectionKeyAsSubject()
    {
        var before = Array.Empty<FunctionTextBlock>();
        var after  = new[] { TextBlock("Safety.Frost") };

        var result = PlantComponentDiffService.DiffFunctionTexts(before, after);

        Assert.Single(result);
        Assert.Equal("Safety.Frost", result[0].Subject);
    }

    [Fact]
    public void DiffFunctionTexts_RemovedBlock_ReturnsNoticeEntry()
    {
        var before = new[] { TextBlock("Fan", "Ventilator"), TextBlock("WRG", "Wärmerückgewinnung") };
        var after  = new[] { TextBlock("Fan", "Ventilator") };

        var result = PlantComponentDiffService.DiffFunctionTexts(before, after);

        Assert.Single(result);
        Assert.Equal("−", result[0].KindSymbol);
        Assert.Equal("Wärmerückgewinnung", result[0].Subject);
        Assert.Equal(ChangeImpactSeverity.Notice, result[0].Severity);
    }

    // ── DiffAll ───────────────────────────────────────────────────────────────

    [Fact]
    public void DiffAll_CombinesComponentAndIoChanges()
    {
        var compBefore = new[] { Component("Ventilator") };
        var compAfter  = new[] { Component("Ventilator"), Component("Filter") };
        var ioBefore   = new[] { IoPoint("DI.START", "Start", IoRichtung.Eingang, IoSignalTyp.Digital) };
        var ioAfter    = new[] { IoPoint("DI.START", "Start", IoRichtung.Eingang, IoSignalTyp.Digital),
                                 IoPoint("AI.PRESS", "Drucksensor", IoRichtung.Eingang, IoSignalTyp.Analog) };

        var result = PlantComponentDiffService.DiffAll(compBefore, compAfter, ioBefore, ioAfter);

        Assert.Equal(2, result.Count);
        Assert.Contains(result, e => e.Category == ChangeImpactCategory.Component && e.Subject == "Filter");
        Assert.Contains(result, e => e.Category == ChangeImpactCategory.Io && e.Subject == "AI Drucksensor");
    }

    [Fact]
    public void DiffAll_NoChanges_ReturnsEmpty()
    {
        var comps = new[] { Component("Ventilator") };
        var io    = new[] { IoPoint("DI.START") };

        var result = PlantComponentDiffService.DiffAll(comps, comps, io, io);

        Assert.Empty(result);
    }

    // ── ChangeImpactEntry.DisplayLabel ────────────────────────────────────────

    [Fact]
    public void ChangeImpactEntry_DisplayLabel_WithoutDetail_FormatsCorrectly()
    {
        var entry = new ChangeImpactEntry { KindSymbol = "+", Subject = "Filter Zuluft" };
        Assert.Equal("+ Filter Zuluft", entry.DisplayLabel);
    }

    [Fact]
    public void ChangeImpactEntry_DisplayLabel_WithDetail_IncludesDetail()
    {
        var entry = new ChangeImpactEntry
        {
            KindSymbol = "~",
            Subject    = "Wartungsintervall Filter",
            Detail     = "Auto → Manuell",
        };
        Assert.Equal("~ Wartungsintervall Filter: Auto → Manuell", entry.DisplayLabel);
    }

    // ── FormatIoSubject (tested through DiffIo) ─────────────────────────────

    [Fact]
    public void DiffIo_WithBezeichnung_SubjectContainsSignalTypeAndBezeichnung()
    {
        var before = Array.Empty<IoEntry>();
        var after  = new[]
        {
            new IoEntry
            {
                Tag = "AI.ZUL.TEMP",
                Bezeichnung = "Zulufttemperaturfühler",
                Richtung = IoRichtung.Eingang,
                Signal = IoSignalTyp.Analog,
            },
        };

        var result = PlantComponentDiffService.DiffIo(before, after);

        Assert.Single(result);
        Assert.Equal("AI Zulufttemperaturfühler", result[0].Subject);
    }

    [Fact]
    public void DiffIo_WithoutBezeichnung_SubjectFallsBackToTag()
    {
        var before = Array.Empty<IoEntry>();
        var after  = new[]
        {
            new IoEntry
            {
                Tag = "DI.ZUL.PRESS",
                Richtung = IoRichtung.Eingang,
                Signal = IoSignalTyp.Digital,
            },
        };

        var result = PlantComponentDiffService.DiffIo(before, after);

        Assert.Single(result);
        Assert.Equal("DI DI.ZUL.PRESS", result[0].Subject);
    }

    [Fact]
    public void DiffIo_AllSignalTypes_CorrectPrefix()
    {
        var before = Array.Empty<IoEntry>();
        var after = new[]
        {
            new IoEntry { Tag = "1", Bezeichnung = "Sensor",   Richtung = IoRichtung.Eingang,  Signal = IoSignalTyp.Analog },
            new IoEntry { Tag = "2", Bezeichnung = "Ventil",   Richtung = IoRichtung.Ausgang,  Signal = IoSignalTyp.Analog },
            new IoEntry { Tag = "3", Bezeichnung = "Schalter", Richtung = IoRichtung.Eingang,  Signal = IoSignalTyp.Digital },
            new IoEntry { Tag = "4", Bezeichnung = "Freigabe", Richtung = IoRichtung.Ausgang,  Signal = IoSignalTyp.Digital },
        };

        var result = PlantComponentDiffService.DiffIo(before, after);

        Assert.Contains(result, e => e.Subject == "AI Sensor");
        Assert.Contains(result, e => e.Subject == "AO Ventil");
        Assert.Contains(result, e => e.Subject == "DI Schalter");
        Assert.Contains(result, e => e.Subject == "DO Freigabe");
    }

    [Fact]
    public void DiffIo_DisplayLabel_IncludesSignalType()
    {
        var before = Array.Empty<IoEntry>();
        var after = new[]
        {
            new IoEntry { Tag = "AI.ZUL.TEMP", Bezeichnung = "Temperaturfühler",
                          Richtung = IoRichtung.Eingang, Signal = IoSignalTyp.Analog },
        };

        var result = PlantComponentDiffService.DiffIo(before, after);

        Assert.Single(result);
        Assert.Equal("+ AI Temperaturfühler", result[0].DisplayLabel);
    }
}
