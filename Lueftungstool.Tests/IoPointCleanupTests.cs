using System.Linq;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Tests;

/// <summary>
/// Tests für die Bereinigung doppelter IO-Punkte (Altbestände aus lange fortgeführten Projekten),
/// z. B. mehrere "B-FT"-Frostschutzthermostate, die nicht mehr mit der IO-Liste verknüpft sind.
/// </summary>
public class IoPointCleanupTests
{
    [Fact]
    public void RemoveDuplicateIoPointsByTag_CollapsesDuplicateFrostThermostats()
    {
        var vm = new SchemaViewModel();
        vm.ReglFrostschutzSteuerung = true;
        vm.UpdateIoList(); // erzeugt B-FT-Eintrag + einen verknüpften IO-Punkt

        var bft = vm.IoPoints.Single(p => p.Name == "B-FT");

        // Altbestand simulieren: zwei zusätzliche, nicht verknüpfte B-FT-Punkte.
        vm.IoPoints.Add(new IoPointViewModel { Name = "B-FT", Type = IoPointType.FrostProtectionThermostat });
        vm.IoPoints.Add(new IoPointViewModel { Name = "B-FT", Type = IoPointType.FrostProtectionThermostat });
        Assert.Equal(3, vm.IoPoints.Count(p => p.Name == "B-FT"));

        vm.RemoveDuplicateIoPointsByTag();

        var remaining = Assert.Single(vm.IoPoints.Where(p => p.Name == "B-FT"));
        Assert.Same(bft, remaining); // der verknüpfte Punkt bleibt
    }

    [Fact]
    public void FrostThermostat_OnExhaustDevice_IsRemoved()
    {
        var vm = new SchemaViewModel();
        var ablFan = new DeviceViewModel(1, Medium.Abluft, "Vent ABL", 800, 50)
        {
            Typ = ApparatTyp.Ventilator, Width = 56, Height = 56,
        };
        vm.Devices.Add(ablFan);

        var frost = vm.AddIoPoint(ablFan.Id, IoPointType.FrostProtectionThermostat, IoPlacement.AfterDevice);
        Assert.Contains(frost, vm.IoPoints);

        vm.UpdateIoList(); // Sync → RemoveFrostThermostatsOnExhaust

        Assert.DoesNotContain(frost, vm.IoPoints);
    }

    [Fact]
    public void FrostThermostat_OnSupplyDevice_IsKept()
    {
        var vm = new SchemaViewModel();
        var zulCoil = new DeviceViewModel(1, Medium.Zuluft, "LE ZUL", 600, 150)
        {
            Typ = ApparatTyp.Lufterhitzer, Width = 36, Height = 72,
        };
        vm.Devices.Add(zulCoil);

        var frost = vm.AddIoPoint(zulCoil.Id, IoPointType.FrostProtectionThermostat, IoPlacement.AfterDevice);

        vm.UpdateIoList();

        Assert.Contains(frost, vm.IoPoints); // Zuluftseite → bleibt
    }

    [Fact]
    public void RemoveDuplicateIoPointsByTag_KeepsDistinctlyNamedManualPoints()
    {
        var vm = new SchemaViewModel();
        vm.ReglFrostschutzSteuerung = true;
        vm.UpdateIoList();

        // Manuell platzierter Punkt mit eigenem Namen darf NICHT entfernt werden.
        vm.IoPoints.Add(new IoPointViewModel { Name = "FS", Type = IoPointType.FrostProtectionThermostat });
        int before = vm.IoPoints.Count;

        vm.RemoveDuplicateIoPointsByTag();

        Assert.Equal(before, vm.IoPoints.Count);
        Assert.Contains(vm.IoPoints, p => p.Name == "FS");
    }
}
