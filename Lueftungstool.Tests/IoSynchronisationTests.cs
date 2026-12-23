using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Tests;

/// <summary>
/// Tests for the IO synchronisation rules between IoEntry (logical list) and
/// IoPointViewModel (graphical schema representation).
/// </summary>
public class IoSynchronisationTests
{
    // ── IoEntry – new properties ─────────────────────────────────────────────

    [Fact]
    public void IoEntry_Id_HasNonEmptyDefaultValue()
    {
        var entry = new IoEntry();
        Assert.NotEqual(Guid.Empty, entry.Id);
    }

    [Fact]
    public void IoEntry_TwoInstances_HaveDifferentIds()
    {
        var a = new IoEntry();
        var b = new IoEntry();
        Assert.NotEqual(a.Id, b.Id);
    }

    [Fact]
    public void IoEntry_IsDeactivated_DefaultsFalse()
    {
        var entry = new IoEntry();
        Assert.False(entry.IsDeactivated);
    }

    [Fact]
    public void IoEntry_IsDeactivated_CanBeSetToTrue()
    {
        var entry = new IoEntry { IsDeactivated = true };
        Assert.True(entry.IsDeactivated);
    }

    [Fact]
    public void IoEntry_Id_CanBeOverridden()
    {
        var id = Guid.NewGuid();
        var entry = new IoEntry { Id = id };
        Assert.Equal(id, entry.Id);
    }

    // ── IoPointViewModel – new property ──────────────────────────────────────

    [Fact]
    public void IoPointViewModel_IoEntryReferenceId_DefaultsNull()
    {
        var vm = new IoPointViewModel();
        Assert.Null(vm.IoEntryReferenceId);
    }

    [Fact]
    public void IoPointViewModel_IoEntryReferenceId_CanBeSet()
    {
        var id = Guid.NewGuid();
        var vm = new IoPointViewModel { IoEntryReferenceId = id };
        Assert.Equal(id, vm.IoEntryReferenceId);
    }

    // ── IoListGenerator – unique IDs per entry ───────────────────────────────

    [Fact]
    public void IoListGenerator_Generate_EntriesHaveUniqueIds()
    {
        var rows = new (string DisplayName, int DeviceId, ApparatTyp Typ, string RegelTyp)[]
        {
            ("Ventilator ZUL", 0, ApparatTyp.Ventilator, "Direktstart"),
        };
        var entries = IoListGenerator.Generate(
            rows,
            hasFrostschutz: false,
            hasBrandfall: false,
            hasFreigabeNachlauf: false,
            hasCo2Steuerung: false,
            hasAnwesenheit: false);

        var ids = entries.Select(e => e.Id).ToList();
        Assert.Equal(ids.Count, ids.Distinct().Count());
    }

    [Fact]
    public void IoListGenerator_Generate_AllEntriesHaveNonEmptyIds()
    {
        var rows = new (string DisplayName, int DeviceId, ApparatTyp Typ, string RegelTyp)[]
        {
            ("Ventilator ZUL", 0, ApparatTyp.Ventilator, "Druckregelung Staudruck"),
            ("Lufterhitzer ZUL", 1, ApparatTyp.Lufterhitzer, "Einfache Zulufttemperaturregelung"),
        };
        var entries = IoListGenerator.Generate(
            rows,
            hasFrostschutz: true,
            hasBrandfall: false,
            hasFreigabeNachlauf: false,
            hasCo2Steuerung: false,
            hasAnwesenheit: false);

        Assert.All(entries, e => Assert.NotEqual(Guid.Empty, e.Id));
    }

    [Fact]
    public void IoListGenerator_Generate_AllEntriesAreActiveByDefault()
    {
        var rows = new (string DisplayName, int DeviceId, ApparatTyp Typ, string RegelTyp)[]
        {
            ("Befeuchter ZUL", 0, ApparatTyp.Befeuchter, "Zuluftfeuchtesteuerung"),
        };
        var entries = IoListGenerator.Generate(
            rows,
            hasFrostschutz: false,
            hasBrandfall: false,
            hasFreigabeNachlauf: false,
            hasCo2Steuerung: false,
            hasAnwesenheit: false);

        Assert.All(entries, e => Assert.False(e.IsDeactivated));
    }
}
