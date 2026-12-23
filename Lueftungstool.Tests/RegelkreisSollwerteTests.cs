using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Tests;

/// <summary>
/// Tests für die betriebsartabhängigen Regelkreis-Sollwerte: Editor-Parsing und Persistenz
/// (Round-Trip über SchemaDto).
/// </summary>
public class RegelkreisSollwerteTests
{
    [Fact]
    public void DialogVm_BuildOverrides_ParsesOnlyFilledCells()
    {
        var loops = new List<Regelkreis>
        {
            new() { Key = "Zulufttemperatur", Label = "Zulufttemperatur", SollwertEinheit = "°C", DefaultSollwert = 20 },
        };

        var dvm = new RegelkreisSollwerteViewModel(loops, new List<RegelkreisSollwertOverride>());
        var row = dvm.Rows.Single();
        row.Nacht = "16";
        row.Komfort = "";       // leer → kein Override
        row.Reduziert = "18,5"; // Komma-Dezimal

        var built = dvm.BuildOverrides();

        var ovr = built.Single();
        Assert.Equal("Zulufttemperatur", ovr.Key);
        Assert.Equal(2, ovr.Werte.Count);
        Assert.Equal(16.0, ovr.Werte.Single(w => w.Betriebsart == Betriebsart.Nacht).Sollwert);
        Assert.Equal(18.5, ovr.Werte.Single(w => w.Betriebsart == Betriebsart.Reduziert).Sollwert);
    }

    [Fact]
    public void DialogVm_PreloadsExistingOverrides()
    {
        var loops = new List<Regelkreis>
        {
            new() { Key = "Zulufttemperatur", Label = "Zulufttemperatur", SollwertEinheit = "°C", DefaultSollwert = 20 },
        };
        var existing = new List<RegelkreisSollwertOverride>
        {
            new() { Key = "Zulufttemperatur", Werte = new() { new() { Betriebsart = Betriebsart.Nacht, Sollwert = 15 } } },
        };

        var dvm = new RegelkreisSollwerteViewModel(loops, existing);

        Assert.Equal("15", dvm.Rows.Single().Nacht);
        Assert.Equal("", dvm.Rows.Single().Komfort);
    }

    [Fact]
    public void SchemaDtoRoundTrip_PreservesBetriebsartSollwerte()
    {
        var vm = new SchemaViewModel();
        vm.ApplyRegelkreisSollwerte(new List<RegelkreisSollwertOverride>
        {
            new()
            {
                Key = "Zulufttemperatur",
                Werte = new() { new() { Betriebsart = Betriebsart.Nacht, Sollwert = 16 } },
            },
        });

        var dto = vm.ToSchemaDto();

        var vm2 = new SchemaViewModel();
        vm2.ApplySchemaDto(dto);

        var ovr = vm2.RegelkreisSollwertOverrides.Single(o => o.Key == "Zulufttemperatur");
        Assert.Equal(16.0, ovr.Werte.Single(w => w.Betriebsart == Betriebsart.Nacht).Sollwert);
    }
}
