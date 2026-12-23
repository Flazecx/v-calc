using System.Linq;
using Lueftungstool.Core.Acoustics;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Tests.Acoustics;

/// <summary>
/// Integrationstests für Phase 1: Bauteil-Vorlagen und Eigengeräusch in der
/// Schallkette des <see cref="SchemaViewModel"/>. Es werden nur synchrone
/// Recalc-Pfade ausgelöst (keine Debounce-Dispatcher-Pfade).
/// </summary>
public class SoundEigenIntegrationTests
{
    [Fact]
    public void InsertSoundPreset_Damper_AddsManualDamperRow()
    {
        var vm = new SchemaViewModel();
        vm.SelectedSoundMedium = "ZUL";

        var damper = SoundComponentPresets.All.First(p => p.Kind == SchallBeitragTyp.Daempfung);
        vm.InsertSoundPresetCommand.Execute(damper);

        Assert.Single(vm.ManualSoundDevices);
        Assert.Contains(vm.SoundRows, r => r.Kind == SoundRowKind.Damper && r.IsManual);
    }

    [Fact]
    public void InsertSoundPreset_Source_RaisesEndLevel()
    {
        var vm = new SchemaViewModel();
        vm.SelectedSoundMedium = "ZUL";
        Assert.True(double.IsNegativeInfinity(vm.SoundResultLA));

        var source = SoundComponentPresets.All.First(p => p.Kind == SchallBeitragTyp.Erzeugung);
        vm.InsertSoundPresetCommand.Execute(source);

        Assert.False(double.IsNegativeInfinity(vm.SoundResultLA));
        Assert.True(vm.SoundResultLA > 40);
    }

    [Fact]
    public void Eigen_OnManualDamper_ProducesEigenRow_AndSetsFloorLevel()
    {
        var vm = new SchemaViewModel();
        vm.SelectedSoundMedium = "ZUL";

        var damper = SoundComponentPresets.All.First(p => p.Kind == SchallBeitragTyp.Daempfung);
        vm.InsertSoundPresetCommand.Execute(damper);
        var dev = vm.ManualSoundDevices.Single();

        // Ohne Quelle und ohne Eigengeräusch: kein Pegel (Dämpfer auf "Stille").
        Assert.True(double.IsNegativeInfinity(vm.SoundResultLA));

        // Eigengeräusch aktivieren (strukturelle Änderung -> Eigen-Zeile) und Werte setzen.
        dev.SoundHasEigen = true;
        foreach (var hz in SoundMath.OctaveHz)
            dev.Params[$"lwe_{hz}"] = "50";
        dev.NotifyParamsChanged();

        Assert.Contains(vm.SoundRows, r => r.Kind == SoundRowKind.Eigen);

        var expected = SoundMath.AWeightedTotal(Enumerable.Repeat(50.0, SoundMath.OctaveHz.Length).ToArray());
        Assert.Equal(expected, vm.SoundResultLA, 1);
    }

    [Fact]
    public void SchemaDtoRoundTrip_PreservesEigenSoundData()
    {
        var vm = new SchemaViewModel();
        vm.SelectedSoundMedium = "ZUL";

        var damper = SoundComponentPresets.All.First(p => p.Kind == SchallBeitragTyp.Daempfung);
        vm.InsertSoundPresetCommand.Execute(damper);
        var dev = vm.ManualSoundDevices.Single();

        dev.SoundHasEigen = true;
        foreach (var hz in SoundMath.OctaveHz)
            dev.Params[$"lwe_{hz}"] = "44";
        dev.NotifyParamsChanged();

        var dto = vm.ToSchemaDto();
        var vm2 = new SchemaViewModel();
        vm2.ApplySchemaDto(dto);

        var dev2 = vm2.ManualSoundDevices.Single();
        Assert.True(dev2.SoundHasEigen);
        foreach (var hz in SoundMath.OctaveHz)
            Assert.Equal("44", dev2.Params[$"lwe_{hz}"]);
    }

    [Fact]
    public void ReferenceRoom_LpIsBelowStrangPowerLevel()
    {
        var vm = new SchemaViewModel();
        vm.SelectedSoundMedium = "ZUL";
        Assert.True(double.IsNegativeInfinity(vm.RefRoomLpA));

        var source = SoundComponentPresets.All.First(p => p.Kind == SchallBeitragTyp.Erzeugung);
        vm.InsertSoundPresetCommand.Execute(source);

        // Schalldruck im Raum liegt unter der Schallleistung am Strangende (Raumdämpfung).
        Assert.False(double.IsNegativeInfinity(vm.RefRoomLpA));
        Assert.True(vm.RefRoomLpA < vm.SoundResultLA);
    }

    [Fact]
    public void ReferenceRoom_MoreAbsorption_LowersLp()
    {
        var vm = new SchemaViewModel();
        vm.SelectedSoundMedium = "ZUL";
        var source = SoundComponentPresets.All.First(p => p.Kind == SchallBeitragTyp.Erzeugung);
        vm.InsertSoundPresetCommand.Execute(source);

        vm.RefRoomMeanAlpha = 0.10;
        var live = vm.RefRoomLpA;
        vm.RefRoomMeanAlpha = 0.40;
        var dry = vm.RefRoomLpA;

        Assert.True(dry < live);
    }

    [Fact]
    public void SchemaDtoRoundTrip_PreservesReferenceRoomParams()
    {
        var vm = new SchemaViewModel();
        vm.RefRoomVolume_m3 = 123;
        vm.RefRoomOutletCount = 5;
        vm.RefRoomOutletDiameter_mm = 200;
        vm.RefRoomDistance_m = 3.5;
        vm.RefRoomDirectivityQ = 4;
        vm.RefRoomMeanAlpha = 0.22;

        var dto = vm.ToSchemaDto();
        var vm2 = new SchemaViewModel();
        vm2.ApplySchemaDto(dto);

        Assert.Equal(123, vm2.RefRoomVolume_m3, 3);
        Assert.Equal(5, vm2.RefRoomOutletCount);
        Assert.Equal(200, vm2.RefRoomOutletDiameter_mm, 3);
        Assert.Equal(3.5, vm2.RefRoomDistance_m, 3);
        Assert.Equal(4, vm2.RefRoomDirectivityQ, 3);
        Assert.Equal(0.22, vm2.RefRoomMeanAlpha, 3);
    }

    [Fact]
    public void ReportSnapshot_IncludesEigenBand_AndReferenceRoom()
    {
        var vm = new SchemaViewModel();
        vm.SelectedSoundMedium = "ZUL";

        var damper = SoundComponentPresets.All.First(p => p.Kind == SchallBeitragTyp.Daempfung);
        vm.InsertSoundPresetCommand.Execute(damper);
        var dev = vm.ManualSoundDevices.Single();
        dev.SoundHasEigen = true;
        foreach (var hz in SoundMath.OctaveHz)
            dev.Params[$"lwe_{hz}"] = "48";
        dev.NotifyParamsChanged();

        var snap = vm.BuildSoundReportSnapshot();

        // Eigengeräusch erscheint als eigene Band-Zeile im ZUL-Strang
        var zul = snap.Media.First(m => m.MediumCode == "ZUL");
        Assert.Contains(zul.Bands, b => b.Kind == SoundRowKind.Eigen);

        // Referenzraum-Snapshot gilt für die Stränge, die im Raum münden, und liegt unter dem Strangpegel
        Assert.NotNull(snap.Room);
        Assert.Equal("Zuluft + Abluft", snap.Room!.StrangCode);
        Assert.False(double.IsNegativeInfinity(snap.Room.Lp_A_dBA));
        Assert.True(snap.Room.Lp_A_dBA < zul.LA_End_dBA);
    }

    [Fact]
    public void ApplyReferenceRoomFromRoom_PrefillsVolume()
    {
        var vm = new SchemaViewModel { SelectedSoundMedium = "ZUL" };
        var room = new RoomRowViewModel { Name = "Büro 1", RoomVolume_m3 = 120 };
        var assignment = new RoomAssignmentViewModel(room, isAssigned: true);
        vm.AssignedRooms = new[] { assignment };

        Assert.True(vm.HasSoundReferenceRoomChoices);
        Assert.Contains(assignment, vm.SoundReferenceRoomChoices);

        vm.ApplyReferenceRoomFromRoomCommand.Execute(assignment);

        Assert.Equal(120, vm.RefRoomVolume_m3, 3);
    }

    [Fact]
    public void SoundReferenceRoomChoices_ExcludesUnassignedAndZeroVolume()
    {
        var vm = new SchemaViewModel();
        var assigned = new RoomAssignmentViewModel(
            new RoomRowViewModel { Name = "A", RoomVolume_m3 = 80 }, isAssigned: true);
        var unassigned = new RoomAssignmentViewModel(
            new RoomRowViewModel { Name = "B", RoomVolume_m3 = 80 }, isAssigned: false);
        var zeroVolume = new RoomAssignmentViewModel(
            new RoomRowViewModel { Name = "C", RoomVolume_m3 = 0 }, isAssigned: true);
        vm.AssignedRooms = new[] { assigned, unassigned, zeroVolume };

        Assert.Single(vm.SoundReferenceRoomChoices);
        Assert.Contains(assigned, vm.SoundReferenceRoomChoices);
    }
}
