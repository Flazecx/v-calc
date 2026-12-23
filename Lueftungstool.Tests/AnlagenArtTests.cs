using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Tests;

/// <summary>
/// Tests für die Anlagenart (Zu-/Abluft vs. unidirektional nur Zuluft / nur Abluft):
/// Einzellinien-Geometrie, Umschalt-Validierung (Block), WRG-Zwangsabschaltung,
/// Allow-Flags, Persistenz und Geräte-Snapping.
/// </summary>
public class AnlagenArtTests
{
    private static DeviceViewModel AddDevice(SchemaViewModel vm, int id, Medium medium, double x)
    {
        var d = new DeviceViewModel(id, medium, $"{medium}{id}", x, 0)
        {
            Typ = ApparatTyp.Ventilator,
            Width = 70,
            Height = 40,
        };
        vm.Devices.Add(d);
        return d;
    }

    [Fact]
    public void GetLimit_NurZuluft_AulAndZulOnOneLine_AulLeftOfZul()
    {
        var vm = new SchemaViewModel();
        vm.ApplyAnlagenArt(AnlagenArt.NurZuluft);

        var aul = vm.GetLimit(Medium.Aussenluft);
        var zul = vm.GetLimit(Medium.Zuluft);

        Assert.Equal(aul.YLine, zul.YLine);   // eine gemeinsame Linie
        Assert.True(aul.XMax <= zul.XMin);     // AUL (Einlass) links von ZUL (Raum)
    }

    [Fact]
    public void GetLimit_NurAbluft_AblAndFolOnOneLine_AblLeftOfFol()
    {
        var vm = new SchemaViewModel();
        vm.ApplyAnlagenArt(AnlagenArt.NurAbluft);

        var abl = vm.GetLimit(Medium.Abluft);
        var fol = vm.GetLimit(Medium.Fortluft);

        Assert.Equal(abl.YLine, fol.YLine);   // eine gemeinsame Linie
        Assert.True(abl.XMax <= fol.XMin);     // ABL (aus Raum) links von FOL (Auslass)
    }

    [Fact]
    public void CanSwitchTo_Blocks_WhenDeviceOnDroppedPath()
    {
        var vm = new SchemaViewModel();
        AddDevice(vm, 1, Medium.Abluft, 600); // Abluft entfällt bei NurZuluft

        Assert.False(vm.CanSwitchTo(AnlagenArt.NurZuluft, out var reason));
        Assert.False(string.IsNullOrWhiteSpace(reason));

        // ApplyAnlagenArt darf dann nicht umschalten.
        Assert.False(vm.ApplyAnlagenArt(AnlagenArt.NurZuluft));
        Assert.Equal(AnlagenArt.ZuUndAbluft, vm.AnlagenArt);
    }

    [Fact]
    public void CanSwitchTo_Allows_WhenDroppedPathEmpty()
    {
        var vm = new SchemaViewModel();
        AddDevice(vm, 1, Medium.Zuluft, 600); // nur Zuluft-Gerät → NurZuluft ist erlaubt

        Assert.True(vm.CanSwitchTo(AnlagenArt.NurZuluft, out _));
        Assert.True(vm.ApplyAnlagenArt(AnlagenArt.NurZuluft));
        Assert.Equal(AnlagenArt.NurZuluft, vm.AnlagenArt);
    }

    [Fact]
    public void SwitchToUnidirectional_ForcesWrgOff()
    {
        var vm = new SchemaViewModel();
        Assert.True(vm.WrgEnabled); // Default an

        Assert.True(vm.ApplyAnlagenArt(AnlagenArt.NurZuluft));

        Assert.Equal(AnlagenArt.NurZuluft, vm.AnlagenArt);
        Assert.False(vm.WrgEnabled);
        Assert.False(vm.WrgAvailable);
        Assert.True(vm.IsUnidirectional);
    }

    [Theory]
    [InlineData(AnlagenArt.ZuUndAbluft, true,  true,  true,  true)]
    [InlineData(AnlagenArt.NurZuluft,   true,  true,  false, false)]
    [InlineData(AnlagenArt.NurAbluft,   false, false, true,  true)]
    public void AllowFlags_AreCorrect_PerMode(AnlagenArt art, bool aul, bool zul, bool abl, bool fol)
    {
        var vm = new SchemaViewModel();
        Assert.True(vm.ApplyAnlagenArt(art));

        Assert.Equal(aul, vm.AllowAul);
        Assert.Equal(zul, vm.AllowZul);
        Assert.Equal(abl, vm.AllowAbl);
        Assert.Equal(fol, vm.AllowFol);
    }

    [Fact]
    public void SchemaDtoRoundTrip_PreservesAnlagenArt()
    {
        var vm = new SchemaViewModel();
        vm.ApplyAnlagenArt(AnlagenArt.NurAbluft);

        var dto = vm.ToSchemaDto();

        var vm2 = new SchemaViewModel();
        vm2.ApplySchemaDto(dto);

        Assert.Equal(AnlagenArt.NurAbluft, vm2.AnlagenArt);
    }

    [Fact]
    public void ZulDevice_AddedInNurZuluft_SnapsToUnidirectionalLine()
    {
        var vm = new SchemaViewModel();
        vm.ApplyAnlagenArt(AnlagenArt.NurZuluft);

        vm.AddZulCommand.Execute(null);

        var dev = Assert.Single(vm.Devices);
        Assert.Equal(Medium.Zuluft, dev.Medium);
        double center = dev.Y + dev.Height / 2.0;
        Assert.True(System.Math.Abs(center - 100) <= 1.0, $"center={center}");
    }
}
