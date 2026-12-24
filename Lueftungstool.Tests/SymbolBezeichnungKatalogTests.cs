using Lueftungstool.Wpf.Models;
using Xunit;

namespace Lueftungstool.Tests;

/// <summary>Bezeichnungs-Katalog des Vorlagen-Popups: Mapping Bezeichnung → Apparat-Typ.</summary>
public class SymbolBezeichnungKatalogTests
{
    [Theory]
    [InlineData("Ventilator", ApparatTyp.Ventilator)]
    [InlineData("Lufterhitzer", ApparatTyp.Lufterhitzer)]
    [InlineData("Luftkühler", ApparatTyp.Luftkuehler)]
    [InlineData("Filter", ApparatTyp.Filter)]
    [InlineData("Schalldämpfer", ApparatTyp.Schalldaempfer)]
    [InlineData("Wetterschutzgitter", ApparatTyp.Wetterschutzgitter)]
    [InlineData("Regenhut", ApparatTyp.Regenhut)]
    public void TypFor_KlassischeApparate_LiefertInternesMapping(string name, ApparatTyp erwartet)
    {
        Assert.Equal(erwartet, SymbolBezeichnungKatalog.TypFor(name));
    }

    [Theory]
    [InlineData("Kreuzstrom WRG")]
    [InlineData("Rotor WRG")]
    [InlineData("KVS WRG")]
    [InlineData("Temperaturfühler")]
    [InlineData("Temperaturwächter")]
    public void TypFor_WrgUndFuehler_LaufenAlsGenerischesGeraet(string name)
    {
        Assert.Contains(name, SymbolBezeichnungKatalog.Namen);
        Assert.Equal(ApparatTyp.Geraet, SymbolBezeichnungKatalog.TypFor(name));
    }

    [Fact]
    public void TypFor_EigeneBezeichnung_LiefertGenerischesGeraet()
    {
        Assert.Equal(ApparatTyp.Geraet, SymbolBezeichnungKatalog.TypFor("Meine Spezialklappe"));
    }

    [Fact]
    public void TypFor_IgnoriertGrossKleinschreibungUndLeerraum()
    {
        Assert.Equal(ApparatTyp.Ventilator, SymbolBezeichnungKatalog.TypFor("  ventilator "));
    }

    [Fact]
    public void TypFor_LeerOderNull_LiefertGenerischesGeraet()
    {
        Assert.Equal(ApparatTyp.Geraet, SymbolBezeichnungKatalog.TypFor(null));
        Assert.Equal(ApparatTyp.Geraet, SymbolBezeichnungKatalog.TypFor(""));
    }
}
