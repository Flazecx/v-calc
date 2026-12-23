using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Tests;

/// <summary>
/// Tests für das Gehäuse-Rechteck "Luftaufbereitungsgerät": Auto-Fit um die Apparate,
/// Verschieben/Skalieren mit Canvas-Grenzen + Mindestgrösse, und Persistenz-Round-Trip.
/// </summary>
public class GeraetRahmenTests
{
    [Fact]
    public void AutoFit_EnclosesDevices()
    {
        var vm = new SchemaViewModel();
        vm.AddZulCommand.Execute(null);
        vm.GeraetRahmenAutoFitCommand.Execute(null);

        var dev = Assert.Single(vm.Devices);
        Assert.True(vm.GeraetWidth > 0);
        Assert.True(vm.GeraetX <= dev.X);
        Assert.True(vm.GeraetY <= dev.Y);
        Assert.True(vm.GeraetX + vm.GeraetWidth >= dev.X + dev.Width);
        Assert.True(vm.GeraetY + vm.GeraetHeight >= dev.Y + dev.Height);
    }

    [Fact]
    public void Move_StaysWithinCanvas()
    {
        var vm = new SchemaViewModel();
        vm.GeraetRahmenAutoFitCommand.Execute(null); // Default auch ohne Geräte

        vm.ApplyGeraetDrag("Move", -100000, -100000);
        Assert.Equal(0, vm.GeraetX);
        // Oben darf der Rahmen ins obere Polster (negativ) — um die über den Apparaten sitzenden
        // Differenzdruckwächter zu umschliessen.
        Assert.Equal(-SchemaViewModel.SchemaTopPad, vm.GeraetY);

        vm.ApplyGeraetDrag("Move", 100000, 100000);
        Assert.True(vm.GeraetX + vm.GeraetWidth <= 1300);
        Assert.True(vm.GeraetY + vm.GeraetHeight <= 200);
    }

    [Fact]
    public void TopEdge_CanBeDraggedIntoUpperPad_BottomStays()
    {
        var vm = new SchemaViewModel();
        vm.GeraetRahmenAutoFitCommand.Execute(null);
        double bottomBefore = vm.GeraetY + vm.GeraetHeight;

        vm.ApplyGeraetDrag("T", 0, -100000); // Oberkante weit nach oben

        Assert.Equal(-SchemaViewModel.SchemaTopPad, vm.GeraetY, 3);
        Assert.Equal(bottomBefore, vm.GeraetY + vm.GeraetHeight, 3); // Unterkante unverändert
    }

    [Fact]
    public void AutoFit_EnclosesSpanningDpBracket_AboveFilter()
    {
        var vm = new SchemaViewModel();
        var filter = new DeviceViewModel(1, Medium.Zuluft, "F", 600, 150)
        {
            Typ = ApparatTyp.Filter, Width = 40, Height = 60,
        };
        vm.Devices.Add(filter);
        vm.AddIoPoint(filter.Id, IoPointType.DifferentialPressureSwitch, IoPlacement.AfterDevice);

        vm.GeraetRahmenAutoFitCommand.Execute(null);

        // Gehäuse-Oberkante liegt klar ÜBER dem Apparat → umschliesst den darüber sitzenden Δp-Bügel.
        Assert.True(vm.GeraetY < filter.Y - 30,
            $"Gehäuse soll den Δp-Bügel umschliessen (GeraetY={vm.GeraetY}, filter.Y={filter.Y}).");
    }

    [Fact]
    public void Resize_RespectsMinimumSize_WithoutThrowing()
    {
        var vm = new SchemaViewModel();
        vm.GeraetRahmenAutoFitCommand.Execute(null);

        // Kanten weit über die Gegenkante hinausziehen darf nicht werfen und nicht unter Min fallen.
        vm.ApplyGeraetDrag("R", -100000, 0);
        Assert.True(vm.GeraetWidth >= 60);

        vm.ApplyGeraetDrag("B", 0, -100000);
        Assert.True(vm.GeraetHeight >= 40);

        vm.ApplyGeraetDrag("L", 100000, 0);
        Assert.True(vm.GeraetWidth >= 60);

        vm.ApplyGeraetDrag("T", 0, 100000);
        Assert.True(vm.GeraetHeight >= 40);
    }

    [Fact]
    public void SchemaDtoRoundTrip_PreservesGeraetRahmen()
    {
        var vm = new SchemaViewModel();
        vm.GeraetRahmenAutoFitCommand.Execute(null);
        vm.ApplyGeraetDrag("Move", 30, 10);
        vm.GeraetRahmenVisible = false;

        double x = vm.GeraetX, y = vm.GeraetY, w = vm.GeraetWidth, h = vm.GeraetHeight;

        var dto = vm.ToSchemaDto();
        var vm2 = new SchemaViewModel();
        vm2.ApplySchemaDto(dto);

        Assert.False(vm2.GeraetRahmenVisible);
        Assert.Equal(x, vm2.GeraetX, 3);
        Assert.Equal(y, vm2.GeraetY, 3);
        Assert.Equal(w, vm2.GeraetWidth, 3);
        Assert.Equal(h, vm2.GeraetHeight, 3);
    }

    [Fact]
    public void OldProject_WithoutGeraetRahmen_AutoFitsOnLoad()
    {
        // Simuliert ein altes Projekt: SchemaDto ohne gesetztes Gehäuse (Width == 0).
        var vm = new SchemaViewModel();
        vm.AddZulCommand.Execute(null);
        var dto = vm.ToSchemaDto();
        dto.GeraetWidth = 0;
        dto.GeraetHeight = 0;
        dto.GeraetX = 0;
        dto.GeraetY = 0;

        var vm2 = new SchemaViewModel();
        vm2.ApplySchemaDto(dto);

        Assert.True(vm2.GeraetWidth > 0, "Altes Projekt sollte beim Laden einen Auto-Fit-Rahmen erhalten.");
        Assert.True(vm2.GeraetRahmenVisible);
    }
}
