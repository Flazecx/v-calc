using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Tests;

/// <summary>
/// Tests for the improved placement of MSRL IO points in the schema:
/// device-anchored sensors, manual drag offsets that follow the device,
/// automatic overlap resolution, reset-to-auto, and offset persistence.
/// </summary>
public class IoPointPlacementTests
{
    private static DeviceViewModel AddZulDevice(SchemaViewModel vm, int id, double x)
    {
        var dev = new DeviceViewModel(id, Medium.Zuluft, $"ZUL{id}", x, 130)
        {
            Typ = ApparatTyp.Lufterhitzer,
            Width = 70,
            Height = 40,
        };
        vm.Devices.Add(dev);
        return dev;
    }

    [Fact]
    public void Sensor_IsPlacedOutsideHousing_OnTheLine_AndDecoupledFromDevice()
    {
        var vm = new SchemaViewModel();
        vm.GeraetX = 500;
        vm.GeraetWidth = 200;             // Gehäuse 500..700
        var dev = AddZulDevice(vm, id: 1, x: 600);  // ZUL = rechte Seite
        var trackY = vm.GetLimit(Medium.Zuluft).YLine;

        var s = vm.AddIoPoint(dev.Id, IoPointType.TemperatureSensor, IoPlacement.AfterDevice);

        // Fühler liegt rechts AUSSERHALB des Gehäuses (x > 700); die Mess-Spitze (Unterkante) endet
        // auf der Spurlinie, die Bubble sitzt darüber.
        double sensorCenterX = s.CanvasLeft + s.RenderWidth / 2.0;
        double sensorTipY = s.CanvasTop + s.RenderHeight;
        Assert.True(sensorCenterX >= 700, $"Fühler sollte rechts ausserhalb des Gehäuses liegen, war x={sensorCenterX}");
        Assert.Equal(trackY, sensorTipY, 1);
        Assert.True(s.CanvasTop < trackY, "Bubble sitzt oberhalb der Spur");

        // Apparat bewegt sich → Fühler bleibt stehen (entkoppelt).
        double before = s.CanvasLeft;
        dev.X += 50;
        vm.RebuildIoPointPositionsForDevice(dev);
        Assert.Equal(before, s.CanvasLeft, 3);
    }

    [Fact]
    public void MultipleSensors_OnSameTrack_AreSpacedApart()
    {
        var vm = new SchemaViewModel();
        vm.GeraetX = 500;
        vm.GeraetWidth = 200;
        var devA = AddZulDevice(vm, id: 1, x: 600);
        var devB = AddZulDevice(vm, id: 2, x: 610);

        var sA = vm.AddIoPoint(devA.Id, IoPointType.TemperatureSensor, IoPlacement.AfterDevice);
        var sB = vm.AddIoPoint(devB.Id, IoPointType.TemperatureSensor, IoPlacement.AfterDevice);

        double left = System.Math.Min(sA.CanvasLeft, sB.CanvasLeft);
        double right = System.Math.Max(sA.CanvasLeft, sB.CanvasLeft);

        // Kein Überlappen: rechts beginnt frühestens an der rechten Kante des linken Symbols.
        Assert.True(right >= left + IoPointViewModel.SensorDiameter,
            $"Sensors overlap: left={left}, right={right}");
    }

    [Fact]
    public void DifferentialPressureSwitch_OnFan_SpansAboveComponent_AndFollows()
    {
        var vm = new SchemaViewModel();
        vm.GeraetX = 500;
        vm.GeraetWidth = 200; // 500..700
        var fan = new DeviceViewModel(1, Medium.Zuluft, "Vent", 600, 150)
        {
            Typ = ApparatTyp.Ventilator, Width = 56, Height = 56,
        };
        vm.Devices.Add(fan);

        var dpw = vm.AddIoPoint(fan.Id, IoPointType.DifferentialPressureSwitch, IoPlacement.AfterDevice);

        // Δp-Wächter spreizt fix ÜBER dem Apparat (∏): zwei Schenkel flankieren ihn.
        Assert.True(dpw.IsSpanning);
        Assert.False(dpw.IsDuctSensor);
        Assert.True(dpw.CanvasTop < fan.Y, $"Δp soll über dem Apparat sitzen (top={dpw.CanvasTop}, fan.Y={fan.Y}).");
        Assert.True(dpw.CanvasLeft < fan.X, "linker Schenkel links vom Apparat");
        Assert.True(dpw.CanvasLeft + dpw.RenderWidth > fan.X + fan.Width, "rechter Schenkel rechts vom Apparat");
        // Footprint-Unterkante = Spurlinie (Apparatmitte) → Schenkel reichen bis auf die Linie.
        Assert.Equal(fan.Y + fan.Height / 2.0, dpw.CanvasTop + dpw.RenderHeight, 1);

        // Folgt dem Apparat, wenn dieser sich bewegt.
        double before = dpw.CanvasLeft;
        fan.X += 40;
        vm.RebuildIoPointPositionsForDevice(fan);
        Assert.Equal(before + 40, dpw.CanvasLeft, 3);
    }

    [Fact]
    public void AulSensor_IsPlacedLeftOfHousing_ZulSensor_Right()
    {
        var vm = new SchemaViewModel();
        vm.GeraetX = 500;
        vm.GeraetWidth = 200; // 500..700

        var aul = new DeviceViewModel(1, Medium.Aussenluft, "AUL", 200, 50) { Typ = ApparatTyp.Lufterhitzer, Width = 70, Height = 40 };
        var zul = new DeviceViewModel(2, Medium.Zuluft, "ZUL", 600, 150) { Typ = ApparatTyp.Lufterhitzer, Width = 70, Height = 40 };
        vm.Devices.Add(aul);
        vm.Devices.Add(zul);

        var sAul = vm.AddIoPoint(aul.Id, IoPointType.TemperatureSensor, IoPlacement.AfterDevice);
        var sZul = vm.AddIoPoint(zul.Id, IoPointType.TemperatureSensor, IoPlacement.AfterDevice);

        Assert.True(sAul.CanvasLeft + sAul.RenderWidth / 2.0 <= 500, "AUL-Fühler links vom Gehäuse");
        Assert.True(sZul.CanvasLeft + sZul.RenderWidth / 2.0 >= 700, "ZUL-Fühler rechts vom Gehäuse");
    }

    [Fact]
    public void ManualOffset_IsPreserved_WhenDeviceMoves()
    {
        var vm = new SchemaViewModel();
        var dev = AddZulDevice(vm, id: 1, x: 600);
        var p = vm.AddIoPoint(dev.Id, IoPointType.DamperActuator, IoPlacement.Above);

        double autoLeft = p.CanvasLeft;
        double autoTop = p.CanvasTop;

        vm.ApplyIoPointDrag(p, 15, -10);
        Assert.True(p.HasManualPosition);
        Assert.Equal(autoLeft + 15, p.CanvasLeft, 3);
        Assert.Equal(autoTop - 10, p.CanvasTop, 3);

        double manualLeft = p.CanvasLeft;

        // Device moves right by 50 → manual symbol follows, keeping its offset.
        dev.X += 50;
        vm.RebuildIoPointPositionsForDevice(dev);

        Assert.Equal(manualLeft + 50, p.CanvasLeft, 3);
        Assert.True(p.HasManualPosition);
    }

    [Fact]
    public void ResetIoPointPosition_RestoresAutomaticPlacement()
    {
        var vm = new SchemaViewModel();
        var dev = AddZulDevice(vm, id: 1, x: 600);
        var p = vm.AddIoPoint(dev.Id, IoPointType.DamperActuator, IoPlacement.Above);

        double autoLeft = p.CanvasLeft;
        double autoTop = p.CanvasTop;

        vm.ApplyIoPointDrag(p, 25, 30);
        Assert.True(p.HasManualPosition);

        vm.ResetIoPointPosition(p);

        Assert.False(p.HasManualPosition);
        Assert.Equal(0, p.ManualOffsetX, 3);
        Assert.Equal(0, p.ManualOffsetY, 3);
        Assert.Equal(autoLeft, p.CanvasLeft, 3);
        Assert.Equal(autoTop, p.CanvasTop, 3);
    }

    [Fact]
    public void SchemaDtoRoundTrip_PreservesManualIoPosition()
    {
        var vm = new SchemaViewModel();
        var dev = AddZulDevice(vm, id: 1, x: 600);
        var p = vm.AddIoPoint(dev.Id, IoPointType.DamperActuator, IoPlacement.Above);
        vm.ApplyIoPointDrag(p, 18, -12);

        var dto = vm.ToSchemaDto();

        var vm2 = new SchemaViewModel();
        vm2.ApplySchemaDto(dto);

        var p2 = Assert.Single(vm2.IoPoints);
        Assert.True(p2.HasManualPosition);
        Assert.Equal(18, p2.ManualOffsetX, 3);
        Assert.Equal(-12, p2.ManualOffsetY, 3);
    }

    [Fact]
    public void AutoPoint_GetsConnectorTowardsDevice()
    {
        var vm = new SchemaViewModel();
        var dev = AddZulDevice(vm, id: 1, x: 600);
        var p = vm.AddIoPoint(dev.Id, IoPointType.DamperActuator, IoPlacement.Above);

        // Above placement → connector ends at the device top-edge centre.
        Assert.Equal(dev.X + dev.Width / 2.0, p.ConnectorX2, 3);
        Assert.Equal(dev.Y, p.ConnectorY2, 3);
    }
}
