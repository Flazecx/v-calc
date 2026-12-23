using Lueftungstool.Wpf.ViewModels;
using System.Collections.ObjectModel;
using Xunit;

namespace Lueftungstool.Tests;

/// <summary>
/// Tests für die strikte Kopplung des Geschoss-Dropdowns im Raumbuch an die in den Projektdaten
/// gepflegten Geschosse (Bug #425: Raumbuch zeigte mehr Geschosse als eingegeben).
/// </summary>
public class RoomsGeschossKopplungTests
{
    private static GeschossHoeheRowViewModel G(string name)
        => new() { Geschoss = name };

    [Fact]
    public void OhneBindung_KeineVorschlaege()
    {
        var vm = new RoomsViewModel();
        Assert.Empty(vm.GeschossVorschlaege);
    }

    [Fact]
    public void BindGeschosse_UebernimmtEingegebeneGeschosseInReihenfolge()
    {
        var vm = new RoomsViewModel();
        var geschosse = new ObservableCollection<GeschossHoeheRowViewModel>
        {
            G("UG"), G("EG"), G("1.OG")
        };

        vm.BindGeschosse(geschosse);

        Assert.Equal(new[] { "UG", "EG", "1.OG" }, vm.GeschossVorschlaege);
    }

    [Fact]
    public void HinzufuegenEinesGeschosses_WirdNachgefuehrt()
    {
        var vm = new RoomsViewModel();
        var geschosse = new ObservableCollection<GeschossHoeheRowViewModel> { G("EG") };
        vm.BindGeschosse(geschosse);

        geschosse.Add(G("1.OG"));

        Assert.Equal(new[] { "EG", "1.OG" }, vm.GeschossVorschlaege);
    }

    [Fact]
    public void EntfernenEinesGeschosses_WirdNachgefuehrt()
    {
        var vm = new RoomsViewModel();
        var eg = G("EG");
        var geschosse = new ObservableCollection<GeschossHoeheRowViewModel> { eg, G("1.OG") };
        vm.BindGeschosse(geschosse);

        geschosse.Remove(eg);

        Assert.Equal(new[] { "1.OG" }, vm.GeschossVorschlaege);
    }

    [Fact]
    public void UmbenennenEinesGeschosses_WirdNachgefuehrt()
    {
        var vm = new RoomsViewModel();
        var row = G("EG");
        var geschosse = new ObservableCollection<GeschossHoeheRowViewModel> { row };
        vm.BindGeschosse(geschosse);

        row.Geschoss = "Erdgeschoss";

        Assert.Equal(new[] { "Erdgeschoss" }, vm.GeschossVorschlaege);
    }

    [Fact]
    public void LeereUndDoppelteGeschosse_WerdenIgnoriertBzwDedupliziert()
    {
        var vm = new RoomsViewModel();
        var geschosse = new ObservableCollection<GeschossHoeheRowViewModel>
        {
            G("EG"), G(""), G("  "), G("eg")
        };

        vm.BindGeschosse(geschosse);

        Assert.Single(vm.GeschossVorschlaege);
        Assert.Equal("EG", vm.GeschossVorschlaege[0]);
    }
}
