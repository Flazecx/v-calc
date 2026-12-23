using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services;

namespace Lueftungstool.Tests;

/// <summary>
/// Focused tests that verify the change-impact diff logic produces correct
/// <see cref="ChangeImpactEntry"/> records when components or IO points are
/// added, removed, or replaced.
/// <para>
/// These tests confirm the three core scenarios required by the feature:
/// <list type="bullet">
///   <item>Adding an item generates a "+" entry.</item>
///   <item>Removing an item generates a "−" entry.</item>
///   <item>Replacing an item generates both entries.</item>
///   <item>The diff is deterministic — identical inputs always yield identical output.</item>
/// </list>
/// </para>
/// </summary>
public class ChangeImpactDiffTests
{
    // ── Helpers ───────────────────────────────────────────────────────────────

    private static PlantComponentEntry Component(string name) => new() { Name = name };

    private static IoEntry IoPoint(string tag, string bezeichnung = "",
        IoRichtung richtung = IoRichtung.Eingang, IoSignalTyp signal = IoSignalTyp.Digital)
        => new() { Tag = tag, Bezeichnung = bezeichnung, Richtung = richtung, Signal = signal };

    // ── Adding a component ────────────────────────────────────────────────────

    [Fact]
    public void AddComponent_ProducesPlus_Entry()
    {
        var before = Array.Empty<PlantComponentEntry>();
        var after  = new[] { Component("Zuluftventilator") };

        var impacts = PlantComponentDiffService.DiffComponents(before, after);

        Assert.Single(impacts);
        Assert.Equal("+", impacts[0].KindSymbol);
        Assert.Equal("Zuluftventilator", impacts[0].Subject);
    }

    [Fact]
    public void AddComponent_CategoryIsComponent()
    {
        var before = Array.Empty<PlantComponentEntry>();
        var after  = new[] { Component("Filter Zuluft") };

        var impacts = PlantComponentDiffService.DiffComponents(before, after);

        Assert.Equal(ChangeImpactCategory.Component, impacts[0].Category);
    }

    [Fact]
    public void AddComponent_SeverityIsInfo()
    {
        var before = Array.Empty<PlantComponentEntry>();
        var after  = new[] { Component("WRG") };

        var impacts = PlantComponentDiffService.DiffComponents(before, after);

        Assert.Equal(ChangeImpactSeverity.Info, impacts[0].Severity);
    }

    // ── Removing a component ──────────────────────────────────────────────────

    [Fact]
    public void RemoveComponent_ProducesMinus_Entry()
    {
        var before = new[] { Component("Abluftventilator") };
        var after  = Array.Empty<PlantComponentEntry>();

        var impacts = PlantComponentDiffService.DiffComponents(before, after);

        Assert.Single(impacts);
        Assert.Equal("−", impacts[0].KindSymbol);
        Assert.Equal("Abluftventilator", impacts[0].Subject);
    }

    [Fact]
    public void RemoveComponent_SeverityIsNotice()
    {
        var before = new[] { Component("Lufterhitzer") };
        var after  = Array.Empty<PlantComponentEntry>();

        var impacts = PlantComponentDiffService.DiffComponents(before, after);

        Assert.Equal(ChangeImpactSeverity.Notice, impacts[0].Severity);
    }

    // ── Replacing a component (remove + add) ─────────────────────────────────

    [Fact]
    public void ReplaceComponent_ProducesBothPlusAndMinus_Entries()
    {
        var before = new[] { Component("Zuluftventilator") };
        var after  = new[] { Component("Filter Zuluft") };

        var impacts = PlantComponentDiffService.DiffComponents(before, after);

        Assert.Equal(2, impacts.Count);
        Assert.Contains(impacts, e => e.KindSymbol == "+" && e.Subject == "Filter Zuluft");
        Assert.Contains(impacts, e => e.KindSymbol == "−" && e.Subject == "Zuluftventilator");
    }

    // ── Adding an IO point ────────────────────────────────────────────────────

    [Fact]
    public void AddIoPoint_ProducesPlus_Entry()
    {
        var before = Array.Empty<IoEntry>();
        var after  = new[] { IoPoint("AI.ZUL.TEMP", "Zulufttemperaturfühler", IoRichtung.Eingang, IoSignalTyp.Analog) };

        var impacts = PlantComponentDiffService.DiffIo(before, after);

        Assert.Single(impacts);
        Assert.Equal("+", impacts[0].KindSymbol);
        Assert.Equal("AI Zulufttemperaturfühler", impacts[0].Subject);
        Assert.Equal(ChangeImpactCategory.Io, impacts[0].Category);
    }

    // ── Removing an IO point ──────────────────────────────────────────────────

    [Fact]
    public void RemoveIoPoint_ProducesMinus_Entry()
    {
        var before = new[] { IoPoint("DO.ABL.FAN", "Ventilatorfreigabe", IoRichtung.Ausgang, IoSignalTyp.Digital) };
        var after  = Array.Empty<IoEntry>();

        var impacts = PlantComponentDiffService.DiffIo(before, after);

        Assert.Single(impacts);
        Assert.Equal("−", impacts[0].KindSymbol);
        Assert.Equal("DO Ventilatorfreigabe", impacts[0].Subject);
    }

    // ── DiffAll: combined component and IO changes ────────────────────────────

    [Fact]
    public void DiffAll_AddComponentAndIo_ReturnsBothImpacts()
    {
        var compBefore = Array.Empty<PlantComponentEntry>();
        var compAfter  = new[] { Component("Brandschutzklappe") };
        var ioBefore   = Array.Empty<IoEntry>();
        var ioAfter    = new[] { IoPoint("DI.BSK.POS", "Klappenstellung", IoRichtung.Eingang, IoSignalTyp.Digital) };

        var impacts = PlantComponentDiffService.DiffAll(compBefore, compAfter, ioBefore, ioAfter);

        Assert.Equal(2, impacts.Count);
        Assert.Contains(impacts, e => e.Category == ChangeImpactCategory.Component && e.Subject == "Brandschutzklappe");
        Assert.Contains(impacts, e => e.Category == ChangeImpactCategory.Io        && e.Subject == "DI Klappenstellung");
    }

    // ── No changes → empty result ─────────────────────────────────────────────

    [Fact]
    public void NoChanges_Components_ReturnsEmpty()
    {
        var list = new[] { Component("Zuluftventilator"), Component("Filter Zuluft") };
        Assert.Empty(PlantComponentDiffService.DiffComponents(list, list));
    }

    [Fact]
    public void NoChanges_Io_ReturnsEmpty()
    {
        var list = new[] { IoPoint("AI.ZUL.TEMP") };
        Assert.Empty(PlantComponentDiffService.DiffIo(list, list));
    }

    // ── Determinism ───────────────────────────────────────────────────────────

    [Fact]
    public void Diff_IsDeterministic_SameInputsProduceSameOutput()
    {
        var before = new[] { Component("Ventilator"), Component("Filter") };
        var after  = new[] { Component("Ventilator"), Component("WRG") };

        var first  = PlantComponentDiffService.DiffComponents(before, after);
        var second = PlantComponentDiffService.DiffComponents(before, after);

        Assert.Equal(first.Count, second.Count);
        for (int i = 0; i < first.Count; i++)
        {
            Assert.Equal(first[i].KindSymbol, second[i].KindSymbol);
            Assert.Equal(first[i].Subject,    second[i].Subject);
            Assert.Equal(first[i].Category,   second[i].Category);
            Assert.Equal(first[i].Severity,   second[i].Severity);
        }
    }

    // ── ChangeImpactEntry.DisplayLabel ────────────────────────────────────────

    [Fact]
    public void DisplayLabel_AddEntry_FormatsCorrectly()
    {
        var entry = new ChangeImpactEntry { KindSymbol = "+", Subject = "Befeuchter" };
        Assert.Equal("+ Befeuchter", entry.DisplayLabel);
    }

    [Fact]
    public void DisplayLabel_RemoveEntry_FormatsCorrectly()
    {
        var entry = new ChangeImpactEntry { KindSymbol = "−", Subject = "WRG" };
        Assert.Equal("− WRG", entry.DisplayLabel);
    }

    [Fact]
    public void DisplayLabel_WithDetail_IncludesDetail()
    {
        var entry = new ChangeImpactEntry
        {
            KindSymbol = "~",
            Subject    = "Wartungsintervall",
            Detail     = "Auto → Manuell",
        };
        Assert.Equal("~ Wartungsintervall: Auto → Manuell", entry.DisplayLabel);
    }
}
