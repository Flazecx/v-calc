using System.Globalization;
using System.Linq;
using System.Text.Json;
using Lueftungstool.Core.Acoustics;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Persistence;
using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Tests.Acoustics;

/// <summary>
/// Schallkette im <see cref="SchemaViewModel"/>: die vier Gerätezeilen sind voneinander
/// unabhängig, die Kette läuft vom Gerät weg, und eine eigene Reihenfolge löst sie von
/// der Zeichnung. Es werden nur synchrone Recalc-Pfade ausgelöst.
/// </summary>
public class SoundChainIntegrationTests
{
    private static double FlatLevel(double db)
        => SoundMath.AWeightedTotal(Enumerable.Repeat(db, SoundMath.OctaveHz.Length).ToArray());

    private static void SetBands(DeviceViewModel dev, string prefix, double value)
    {
        foreach (var hz in SoundMath.OctaveHz)
            dev.Params[$"{prefix}{hz}"] = value.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>Ventilator im Schema als Schallquelle (Lw in allen Bändern gleich).</summary>
    private static DeviceViewModel AddSource(SchemaViewModel vm, int id, Medium medium, double x, double lw)
    {
        var dev = new DeviceViewModel(id, medium, $"Ventilator {id}", x, 0)
        {
            Typ = ApparatTyp.Ventilator,
            IncludeSound = true,
            SoundIsSource = true,
            SoundIsDamper = false,
        };
        SetBands(dev, "lw_", lw);
        vm.Devices.Add(dev);
        return dev;
    }

    /// <summary>Schalldämpfer im Schema (Einfügungsdämpfung in allen Bändern gleich).</summary>
    private static DeviceViewModel AddDamper(SchemaViewModel vm, int id, Medium medium, double x, double il)
    {
        var dev = new DeviceViewModel(id, medium, $"Schalldämpfer {id}", x, 0)
        {
            Typ = ApparatTyp.Schalldaempfer,
            IncludeSound = true,
            SoundIsSource = false,
            SoundIsDamper = true,
        };
        SetBands(dev, "il_", il);
        vm.Devices.Add(dev);
        return dev;
    }

    private static double EndLevel(SchemaViewModel vm, string mediumCode)
        => vm.BuildSoundReportSnapshot().Media.Single(m => m.MediumCode == mediumCode).LA_End_dBA;

    private static int[] ChainIds(SchemaViewModel vm, string mediumCode)
        => vm.BuildSoundReportSnapshot().Media.Single(m => m.MediumCode == mediumCode)
             .Steps.Select(s => s.DeviceId).ToArray();

    private static DeviceViewModel GlobalDevice(SchemaViewModel vm, Medium medium)
        => vm.GlobalSoundDevices.Single(d => d.Medium == medium);

    // ── Gerätezeilen: jeder Stutzen für sich ─────────────────────────────

    [Theory]
    [InlineData(Medium.Aussenluft, Medium.Zuluft)]
    [InlineData(Medium.Zuluft, Medium.Aussenluft)]
    [InlineData(Medium.Abluft, Medium.Fortluft)]
    [InlineData(Medium.Fortluft, Medium.Abluft)]
    public void GlobalDevice_LevelsAreNotCopiedToTheOtherSide(Medium edited, Medium other)
    {
        var vm = new SchemaViewModel();
        vm.SelectedSoundMedium = "ZUL";

        var source = GlobalDevice(vm, edited);
        SetBands(source, "lw_", 78);
        source.NotifyParamsChanged();

        var untouched = GlobalDevice(vm, other);
        foreach (var hz in SoundMath.OctaveHz)
            Assert.Equal("", untouched.Params[$"lw_{hz}"]);
    }

    [Fact]
    public void GlobalDevice_CountIsNotCopiedToTheOtherSide()
    {
        var vm = new SchemaViewModel();
        vm.SelectedSoundMedium = "ZUL";

        GlobalDevice(vm, Medium.Aussenluft).SoundCount = 3;

        Assert.Equal(1, GlobalDevice(vm, Medium.Zuluft).SoundCount);
    }

    [Fact]
    public void GlobalDevices_SuctionAndDischargeSide_GiveDifferentEndLevels()
    {
        var vm = new SchemaViewModel();
        vm.SelectedSoundMedium = "ZUL";

        var aul = GlobalDevice(vm, Medium.Aussenluft);
        var zul = GlobalDevice(vm, Medium.Zuluft);
        var abl = GlobalDevice(vm, Medium.Abluft);
        var fol = GlobalDevice(vm, Medium.Fortluft);

        SetBands(aul, "lw_", 62); aul.NotifyParamsChanged();   // Saugseite Zuluftventilator
        SetBands(zul, "lw_", 71); zul.NotifyParamsChanged();   // Druckseite Zuluftventilator
        SetBands(abl, "lw_", 58); abl.NotifyParamsChanged();   // Saugseite Abluftventilator
        SetBands(fol, "lw_", 69); fol.NotifyParamsChanged();   // Druckseite Abluftventilator

        Assert.Equal(FlatLevel(62), EndLevel(vm, "AUL"), 6);
        Assert.Equal(FlatLevel(71), EndLevel(vm, "ZUL"), 6);
        Assert.Equal(FlatLevel(58), EndLevel(vm, "ABL"), 6);
        Assert.Equal(FlatLevel(69), EndLevel(vm, "FOL"), 6);
    }

    // ── Richtung: die Kette läuft vom Gerät weg ──────────────────────────

    // Spuren der Zu-/Abluftanlage: AUL und FOL links vom Gerät, ZUL und ABL rechts.
    // «nah» liegt am Gerät, «fern» am Ende des Strangs.
    [Theory]
    [InlineData("AUL", Medium.Aussenluft, 500.0, 100.0)]
    [InlineData("FOL", Medium.Fortluft, 500.0, 100.0)]
    [InlineData("ZUL", Medium.Zuluft, 900.0, 1100.0)]
    [InlineData("ABL", Medium.Abluft, 900.0, 1100.0)]
    public void Chain_DamperBehindTheSource_AttenuatesIt(string code, Medium medium, double near, double far)
    {
        var vm = new SchemaViewModel();
        var source = AddSource(vm, 1, medium, near, lw: 80);
        var damper = AddDamper(vm, 2, medium, far, il: 10);

        Assert.Equal(new[] { source.Id, damper.Id }, ChainIds(vm, code).Skip(1));
        Assert.Equal(FlatLevel(70), EndLevel(vm, code), 6);
    }

    [Theory]
    [InlineData("AUL", Medium.Aussenluft, 500.0, 100.0)]
    [InlineData("FOL", Medium.Fortluft, 500.0, 100.0)]
    [InlineData("ZUL", Medium.Zuluft, 900.0, 1100.0)]
    [InlineData("ABL", Medium.Abluft, 900.0, 1100.0)]
    public void Chain_DamperBetweenUnitAndSource_DoesNotAttenuateIt(string code, Medium medium, double near, double far)
    {
        var vm = new SchemaViewModel();
        var damper = AddDamper(vm, 1, medium, near, il: 10);
        var source = AddSource(vm, 2, medium, far, lw: 80);

        Assert.Equal(new[] { damper.Id, source.Id }, ChainIds(vm, code).Skip(1));
        Assert.Equal(FlatLevel(80), EndLevel(vm, code), 6);
    }

    [Fact]
    public void Chain_GlobalDeviceIsAlwaysFirst()
    {
        var vm = new SchemaViewModel();
        AddSource(vm, 1, Medium.Aussenluft, 500, lw: 80);
        AddDamper(vm, 2, Medium.Aussenluft, 100, il: 10);

        Assert.Equal(GlobalDevice(vm, Medium.Aussenluft).Id, ChainIds(vm, "AUL")[0]);
    }

    [Fact]
    public void Chain_ExhaustOnlySystem_RunsAwayFromTheUnit()
    {
        // Nur Abluft: ABL links, FOL rechts auf einer Linie – das Gerät sitzt dazwischen.
        var vm = new SchemaViewModel();
        vm.ApplyAnlagenArt(AnlagenArt.NurAbluft);

        var ablSource = AddSource(vm, 1, Medium.Abluft, 500, lw: 80);
        var ablDamper = AddDamper(vm, 2, Medium.Abluft, 100, il: 10);
        var folSource = AddSource(vm, 3, Medium.Fortluft, 700, lw: 80);
        var folDamper = AddDamper(vm, 4, Medium.Fortluft, 1100, il: 10);

        Assert.Equal(new[] { ablSource.Id, ablDamper.Id }, ChainIds(vm, "ABL").Skip(1));
        Assert.Equal(new[] { folSource.Id, folDamper.Id }, ChainIds(vm, "FOL").Skip(1));
        Assert.Equal(FlatLevel(70), EndLevel(vm, "ABL"), 6);
        Assert.Equal(FlatLevel(70), EndLevel(vm, "FOL"), 6);
    }

    [Fact]
    public void Chain_TableAndReport_UseTheSameOrder()
    {
        var vm = new SchemaViewModel();
        vm.SelectedSoundMedium = "AUL";
        AddSource(vm, 1, Medium.Aussenluft, 500, lw: 80);
        AddDamper(vm, 2, Medium.Aussenluft, 100, il: 10);

        Assert.Equal(ChainIds(vm, "AUL"), vm.SoundSteps.Select(s => s.Device.Id));
        Assert.Equal(EndLevel(vm, "AUL"), vm.SoundResultLA, 9);
        Assert.Equal($"{FlatLevel(70):0.0}", vm.SoundLaAulText);
    }

    // ── Zusatzzeilen ─────────────────────────────────────────────────────

    [Fact]
    public void ManualRows_AreAppendedInTheOrderTheyWereAdded()
    {
        var vm = new SchemaViewModel();
        vm.SelectedSoundMedium = "ZUL";

        var source = SoundComponentPresets.All.First(p => p.Kind == SchallBeitragTyp.Erzeugung);
        var damper = SoundComponentPresets.All.First(p => p.Kind == SchallBeitragTyp.Daempfung);
        vm.InsertSoundPresetCommand.Execute(source);
        var afterSource = vm.SoundResultLA;
        vm.InsertSoundPresetCommand.Execute(damper);

        var manual = vm.ManualSoundDevices.Select(d => d.Id).ToArray();
        Assert.Equal(manual, ChainIds(vm, "ZUL").Skip(1));
        Assert.True(vm.SoundResultLA < afterSource, "Der später eingefügte Dämpfer muss die Quelle dämpfen.");
        Assert.False(vm.HasCustomSoundOrder);
    }

    // ── Eigene Reihenfolge ───────────────────────────────────────────────

    [Fact]
    public void MoveRow_CreatesOwnOrder_AndChangesTheResult()
    {
        var vm = new SchemaViewModel();
        vm.SelectedSoundMedium = "ZUL";
        var source = AddSource(vm, 1, Medium.Zuluft, 900, lw: 80);
        var damper = AddDamper(vm, 2, Medium.Zuluft, 1100, il: 10);

        Assert.False(vm.HasCustomSoundOrder);
        Assert.Equal(FlatLevel(70), vm.SoundResultLA, 6);

        vm.SelectedSoundRow = vm.SoundRows.First(r => r.Device.Id == damper.Id);
        Assert.True(vm.MoveSoundRowUpCommand.CanExecute(null));
        vm.MoveSoundRowUpCommand.Execute(null);

        Assert.True(vm.HasCustomSoundOrder);
        Assert.Equal(new[] { damper.Id, source.Id }, ChainIds(vm, "ZUL").Skip(1));
        Assert.Equal(FlatLevel(80), vm.SoundResultLA, 6);
        Assert.Equal(damper.Id, vm.SelectedSoundRow?.Device.Id);
    }

    [Fact]
    public void MoveRow_BackToTheSchemaOrder_DropsTheOwnOrder()
    {
        var vm = new SchemaViewModel();
        vm.SelectedSoundMedium = "ZUL";
        AddSource(vm, 1, Medium.Zuluft, 900, lw: 80);
        var damper = AddDamper(vm, 2, Medium.Zuluft, 1100, il: 10);

        vm.SelectedSoundRow = vm.SoundRows.First(r => r.Device.Id == damper.Id);
        vm.MoveSoundRowUpCommand.Execute(null);
        vm.MoveSoundRowDownCommand.Execute(null);

        Assert.False(vm.HasCustomSoundOrder);
        Assert.Equal(FlatLevel(70), vm.SoundResultLA, 6);
    }

    [Fact]
    public void MoveRow_GlobalDeviceAndEdges_CannotBeMoved()
    {
        var vm = new SchemaViewModel();
        vm.SelectedSoundMedium = "ZUL";
        var source = AddSource(vm, 1, Medium.Zuluft, 900, lw: 80);
        var damper = AddDamper(vm, 2, Medium.Zuluft, 1100, il: 10);

        vm.SelectedSoundRow = vm.SoundRows.First(r => r.IsGlobal);
        Assert.False(vm.MoveSoundRowUpCommand.CanExecute(null));
        Assert.False(vm.MoveSoundRowDownCommand.CanExecute(null));

        vm.SelectedSoundRow = vm.SoundRows.First(r => r.Device.Id == source.Id);
        Assert.False(vm.MoveSoundRowUpCommand.CanExecute(null));   // steht schon direkt am Gerät
        Assert.True(vm.MoveSoundRowDownCommand.CanExecute(null));

        vm.SelectedSoundRow = vm.SoundRows.First(r => r.Device.Id == damper.Id);
        Assert.False(vm.MoveSoundRowDownCommand.CanExecute(null)); // steht schon am Strangende
    }

    [Fact]
    public void ManualRow_CanBeMovedBetweenSchemaDevices()
    {
        var vm = new SchemaViewModel();
        vm.SelectedSoundMedium = "ZUL";
        var source = AddSource(vm, 1, Medium.Zuluft, 900, lw: 80);
        var damper = AddDamper(vm, 2, Medium.Zuluft, 1100, il: 10);
        vm.AddManualSoundRowCommand.Execute(null);
        var manual = vm.ManualSoundDevices.Single();

        vm.SelectedSoundRow = vm.SoundRows.First(r => r.Device.Id == manual.Id);
        vm.MoveSoundRowUpCommand.Execute(null);

        Assert.Equal(new[] { source.Id, manual.Id, damper.Id }, ChainIds(vm, "ZUL").Skip(1));
    }

    [Fact]
    public void ResetOrder_ReturnsToTheSchemaOrder()
    {
        var vm = new SchemaViewModel();
        vm.SelectedSoundMedium = "ZUL";
        var source = AddSource(vm, 1, Medium.Zuluft, 900, lw: 80);
        var damper = AddDamper(vm, 2, Medium.Zuluft, 1100, il: 10);

        Assert.False(vm.ResetSoundOrderCommand.CanExecute(null));

        vm.SelectedSoundRow = vm.SoundRows.First(r => r.Device.Id == damper.Id);
        vm.MoveSoundRowUpCommand.Execute(null);
        Assert.True(vm.ResetSoundOrderCommand.CanExecute(null));

        vm.ResetSoundOrderCommand.Execute(null);

        Assert.False(vm.HasCustomSoundOrder);
        Assert.Equal(new[] { source.Id, damper.Id }, ChainIds(vm, "ZUL").Skip(1));
        Assert.Equal(FlatLevel(70), vm.SoundResultLA, 6);
    }

    [Fact]
    public void OwnOrder_BelongsToOneStrangOnly()
    {
        var vm = new SchemaViewModel();
        vm.SelectedSoundMedium = "ZUL";
        AddSource(vm, 1, Medium.Zuluft, 900, lw: 80);
        var damper = AddDamper(vm, 2, Medium.Zuluft, 1100, il: 10);
        AddSource(vm, 3, Medium.Abluft, 900, lw: 80);
        AddDamper(vm, 4, Medium.Abluft, 1100, il: 10);

        vm.SelectedSoundRow = vm.SoundRows.First(r => r.Device.Id == damper.Id);
        vm.MoveSoundRowUpCommand.Execute(null);
        vm.SelectedSoundMedium = "ABL";

        Assert.False(vm.HasCustomSoundOrder);
        Assert.Equal(FlatLevel(70), vm.SoundResultLA, 6);
        Assert.Equal(FlatLevel(80), EndLevel(vm, "ZUL"), 6);
    }

    [Fact]
    public void OwnOrder_NewSchemaDevice_IsInsertedBehindItsNeighbour()
    {
        var vm = new SchemaViewModel();
        vm.SelectedSoundMedium = "ZUL";
        var source = AddSource(vm, 1, Medium.Zuluft, 900, lw: 80);
        var damper = AddDamper(vm, 2, Medium.Zuluft, 1100, il: 10);

        vm.SelectedSoundRow = vm.SoundRows.First(r => r.Device.Id == damper.Id);
        vm.MoveSoundRowUpCommand.Execute(null);          // eigene Reihenfolge: Dämpfer, Quelle

        // Neuer Apparat liegt im Schema zwischen Quelle und Dämpfer → hinter die Quelle.
        var added = AddDamper(vm, 3, Medium.Zuluft, 1000, il: 5);

        Assert.Equal(new[] { damper.Id, source.Id, added.Id }, ChainIds(vm, "ZUL").Skip(1));
    }

    [Fact]
    public void OwnOrder_RemovedDevice_IsForgotten()
    {
        var vm = new SchemaViewModel();
        vm.SelectedSoundMedium = "ZUL";
        var source = AddSource(vm, 1, Medium.Zuluft, 900, lw: 80);
        var damper = AddDamper(vm, 2, Medium.Zuluft, 1100, il: 10);

        vm.SelectedSoundRow = vm.SoundRows.First(r => r.Device.Id == damper.Id);
        vm.MoveSoundRowUpCommand.Execute(null);
        Assert.True(vm.HasCustomSoundOrder);

        vm.Devices.Remove(damper);

        Assert.False(vm.HasCustomSoundOrder);
        Assert.Equal(new[] { source.Id }, ChainIds(vm, "ZUL").Skip(1));
    }

    [Fact]
    public void ResetSoundForNewProject_DropsOwnOrders()
    {
        var vm = new SchemaViewModel();
        vm.SelectedSoundMedium = "ZUL";
        AddSource(vm, 1, Medium.Zuluft, 900, lw: 80);
        var damper = AddDamper(vm, 2, Medium.Zuluft, 1100, il: 10);
        vm.SelectedSoundRow = vm.SoundRows.First(r => r.Device.Id == damper.Id);
        vm.MoveSoundRowUpCommand.Execute(null);

        vm.ResetSoundForNewProject();

        Assert.False(vm.HasCustomSoundOrder);
    }

    // ── Speichern und Laden ──────────────────────────────────────────────

    [Fact]
    public void OwnOrder_SurvivesSaveAndLoad()
    {
        var vm = new SchemaViewModel();
        vm.SelectedSoundMedium = "ZUL";
        var source = AddSource(vm, 1, Medium.Zuluft, 900, lw: 80);
        var damper = AddDamper(vm, 2, Medium.Zuluft, 1100, il: 10);
        vm.SelectedSoundRow = vm.SoundRows.First(r => r.Device.Id == damper.Id);
        vm.MoveSoundRowUpCommand.Execute(null);

        // über JSON, wie die Projektdatei
        var json = JsonSerializer.Serialize(vm.ToSchemaDto());
        var dto = JsonSerializer.Deserialize<SchemaDto>(json)!;

        var loaded = new SchemaViewModel();
        loaded.ApplySchemaDto(dto);
        loaded.SelectedSoundMedium = "ZUL";

        Assert.True(loaded.HasCustomSoundOrder);
        Assert.Equal(new[] { damper.Id, source.Id }, ChainIds(loaded, "ZUL").Skip(1));
        Assert.Equal(FlatLevel(80), EndLevel(loaded, "ZUL"), 6);
    }

    [Fact]
    public void SchemaOrder_WithoutOwnOrder_StaysCoupledAfterSaveAndLoad()
    {
        var vm = new SchemaViewModel();
        AddSource(vm, 1, Medium.Zuluft, 900, lw: 80);
        AddDamper(vm, 2, Medium.Zuluft, 1100, il: 10);

        var dto = vm.ToSchemaDto();
        Assert.NotNull(dto.SoundOrder);
        Assert.Empty(dto.SoundOrder!);

        var loaded = new SchemaViewModel();
        loaded.ApplySchemaDto(dto);
        loaded.SelectedSoundMedium = "ZUL";

        Assert.False(loaded.HasCustomSoundOrder);
        Assert.Equal(FlatLevel(70), EndLevel(loaded, "ZUL"), 6);
    }

    [Fact]
    public void GlobalDevices_StayIndependentAfterSaveAndLoad()
    {
        var vm = new SchemaViewModel();
        vm.SelectedSoundMedium = "ZUL";
        var aul = GlobalDevice(vm, Medium.Aussenluft);
        var zul = GlobalDevice(vm, Medium.Zuluft);
        SetBands(aul, "lw_", 62); aul.NotifyParamsChanged();
        SetBands(zul, "lw_", 71); zul.NotifyParamsChanged();

        var loaded = new SchemaViewModel();
        loaded.ApplySchemaDto(vm.ToSchemaDto());

        Assert.Equal(FlatLevel(62), EndLevel(loaded, "AUL"), 6);
        Assert.Equal(FlatLevel(71), EndLevel(loaded, "ZUL"), 6);
    }

    [Fact]
    public void OlderProject_KeepsTheFormerArrangementOfManualRows()
    {
        // Vor der eigenen Reihenfolge standen Zusatzzeilen in umgekehrter Anlagereihenfolge:
        // die zuletzt angelegte Zeile zuerst. Solche Projekte sollen ihre Pegel behalten.
        var vm = new SchemaViewModel();
        vm.SelectedSoundMedium = "ZUL";
        var source = SoundComponentPresets.All.First(p => p.Kind == SchallBeitragTyp.Erzeugung);
        var damper = SoundComponentPresets.All.First(p => p.Kind == SchallBeitragTyp.Daempfung);
        vm.InsertSoundPresetCommand.Execute(source);
        var unattenuated = vm.SoundResultLA;
        vm.InsertSoundPresetCommand.Execute(damper);

        var dto = vm.ToSchemaDto();
        dto.SoundOrder = null;                           // Datei aus der Zeit davor

        var loaded = new SchemaViewModel();
        loaded.ApplySchemaDto(dto);
        loaded.SelectedSoundMedium = "ZUL";

        var manualNewestFirst = loaded.ManualSoundDevices.Select(d => d.Id).OrderBy(id => id).ToArray();
        Assert.Equal(manualNewestFirst, ChainIds(loaded, "ZUL").Skip(1));
        Assert.Equal(unattenuated, EndLevel(loaded, "ZUL"), 6);
        Assert.True(loaded.HasCustomSoundOrder);         // sichtbar als eigene Reihenfolge
    }

    // ── Texte ────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("AUL", "Aussenluftfassung", "Saugseite")]
    [InlineData("ZUL", "Raum", "Druckseite")]
    [InlineData("ABL", "Raum", "Saugseite")]
    [InlineData("FOL", "Fortluftaustritt", "Druckseite")]
    public void PathText_NamesTargetAndSideOfTheUnit(string code, string target, string side)
    {
        var vm = new SchemaViewModel();
        vm.SelectedSoundMedium = code;

        Assert.Contains(target, vm.SoundPathText);
        Assert.Contains(side, vm.SoundPathText);
        Assert.Contains($"Gerät ({code})", vm.SoundPathText);
    }

    [Fact]
    public void OrderSourceText_TellsWhereTheOrderComesFrom()
    {
        var vm = new SchemaViewModel();
        vm.SelectedSoundMedium = "ZUL";
        AddSource(vm, 1, Medium.Zuluft, 900, lw: 80);
        var damper = AddDamper(vm, 2, Medium.Zuluft, 1100, il: 10);

        Assert.Contains("aus dem Schema", vm.SoundOrderSourceText);

        vm.SelectedSoundRow = vm.SoundRows.First(r => r.Device.Id == damper.Id);
        vm.MoveSoundRowUpCommand.Execute(null);

        Assert.Contains("Eigene Reihenfolge", vm.SoundOrderSourceText);
    }
}
