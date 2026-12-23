using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Tests.Regeltechnik;

/// <summary>
/// Tests für <see cref="RegelTypDefaults"/> und die Vorbelegung beim
/// Hinzufügen von Apparaten im Schema.
/// </summary>
public class RegelTypDefaultsTests
{
    [Theory]
    [InlineData(ApparatTyp.Ventilator)]
    [InlineData(ApparatTyp.Lufterhitzer)]
    [InlineData(ApparatTyp.Luftkuehler)]
    [InlineData(ApparatTyp.Befeuchter)]
    [InlineData(ApparatTyp.Einstellklappe)]
    [InlineData(ApparatTyp.Jalousieklappe)]
    [InlineData(ApparatTyp.GliederklappeGleichlauf)]
    [InlineData(ApparatTyp.GliederklappeGegenlauf)]
    [InlineData(ApparatTyp.Brandschutzklappe)]
    [InlineData(ApparatTyp.Mischbox)]
    public void Default_IstEineGueltigeOptionDesApparattyps(ApparatTyp typ)
    {
        var standard = RegelTypDefaults.For(typ);
        Assert.False(string.IsNullOrWhiteSpace(standard));

        // Muss exakt einer wählbaren Option entsprechen, sonst greift die
        // IO-Generierung nicht (String-Matching im IoListGenerator).
        var device = new DeviceViewModel(1, Medium.Zuluft, "Test", 0, 0) { Typ = typ };
        var row = new RegeltechnikRowViewModel(device);
        Assert.Contains(standard, row.AvailableRegelTypen);
    }

    [Theory]
    [InlineData(ApparatTyp.Geraet)]
    [InlineData(ApparatTyp.Filter)]
    [InlineData(ApparatTyp.UmluftAbgriff)]
    [InlineData(ApparatTyp.Schalldaempfer)]
    public void NichtRegelbareTypen_HabenKeinenDefault(ApparatTyp typ)
    {
        Assert.Null(RegelTypDefaults.For(typ));
    }

    [Fact]
    public void AddZul_NeuerVentilator_HatStandardRegelTypUndErzeugtIo()
    {
        var vm = new SchemaViewModel();
        vm.AddZulCommand.Execute(null);

        var fan = Assert.Single(vm.Devices, d => d.Typ == ApparatTyp.Ventilator);
        Assert.Equal("Drehzahlregelung", fan.RegelTyp);

        // Drehzahlregelung erzeugt u. a. den Frequenzumrichter-Ausgang
        Assert.Contains(vm.IoList, e => e.Bezeichnung == "Frequenzumrichter" && e.IoTyp == "AO");
    }
}
