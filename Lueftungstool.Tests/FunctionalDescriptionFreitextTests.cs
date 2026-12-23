using System.Linq;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Persistence;
using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Tests;

/// <summary>
/// Einheitliches Funktionsbeschrieb-Dokument: Persistenz der Detailfelder
/// (FunktionsbeschriebFreitextDto) und einmalige Migration des früheren
/// geschützten „KI/Freitext"-Texts als manuelles Kapitel.
/// </summary>
public class FunctionalDescriptionFreitextTests
{
    [Fact]
    public void ToFreitextDto_SchreibtDetailfelder_AberKeinenLegacyText()
    {
        var vm = new FunctionalDescriptionViewModel();
        vm.Options.Anlagenzweck = "Büro-RLT";
        vm.AiUserNotes = "Bitte Frostschutz erwähnen";
        vm.Options.Heizmedium = "PWW 60/40";
        vm.Options.WrgTyp = "Rotationswärmetauscher";
        vm.Options.FrostschutzVerriegelung = true;

        var dto = vm.ToFreitextDto();

        Assert.Null(dto.Text);
        Assert.False(dto.TextGeschuetzt);
        Assert.Equal("Bitte Frostschutz erwähnen", dto.KiNotizen);
        Assert.Equal("Büro-RLT", dto.Anlagenzweck);
        Assert.Equal("PWW 60/40", dto.Heizmedium);
        Assert.Equal("Rotationswärmetauscher", dto.WrgTypText);
        Assert.True(dto.FrostschutzVerriegelung);
    }

    [Fact]
    public void RoundTrip_Detailfelder_UeberlebenSpeichernUndLaden()
    {
        var vm1 = new FunctionalDescriptionViewModel();
        vm1.Options.Anlagenzweck = "Laborlüftung mit ä/ö/ü";
        vm1.Options.Kuehlmedium = "Kaltwasser 6/12";
        vm1.Options.KuehlartTyp = "Nass";
        vm1.Options.SollZulufttemperaturHeizfall = "21";
        vm1.Options.VavCo2Grenzwert = "1000";
        var dto = vm1.ToFreitextDto();

        var vm2 = new FunctionalDescriptionViewModel();
        vm2.ApplyFreitextDto(dto);

        Assert.Equal("Laborlüftung mit ä/ö/ü", vm2.Options.Anlagenzweck);
        Assert.Equal("Kaltwasser 6/12", vm2.Options.Kuehlmedium);
        Assert.Equal("Nass", vm2.Options.KuehlartTyp);
        Assert.Equal("21", vm2.Options.SollZulufttemperaturHeizfall);
        Assert.Equal("1000", vm2.Options.VavCo2Grenzwert);
    }

    [Fact]
    public void ApplyFreitextDto_AltesProjektOhneDetailfelder_BehaeltDefaults()
    {
        var vm = new FunctionalDescriptionViewModel();
        vm.Options.Heizmedium = "Bestehender Wert";

        // Altprojekt-DTO ohne Detailfelder (alle null) darf nichts überschreiben.
        vm.ApplyFreitextDto(new FunktionsbeschriebFreitextDto { Anlagenzweck = "Zweck" });

        Assert.Equal("Bestehender Wert", vm.Options.Heizmedium);
        Assert.Equal("Zweck", vm.Options.Anlagenzweck);
    }

    [Fact]
    public void ApplyFreitextDto_Null_IstNoOp()
    {
        var vm = new FunctionalDescriptionViewModel();
        vm.ApplyFreitextDto(null);
        Assert.Equal(string.Empty, vm.AiUserNotes);
    }

    [Fact]
    public void LegacyGeschuetzterFreitext_WirdAlsManuellesKapitelMigriert()
    {
        var schema = new SchemaViewModel();
        var vm = new FunctionalDescriptionViewModel { Schema = schema };

        vm.ApplyFreitextDto(new FunktionsbeschriebFreitextDto
        {
            Text = "Persistierter KI-Text",
            TextGeschuetzt = true,
        });

        var manual = schema.ManualTextBlocks.SingleOrDefault(b => b.Content == "Persistierter KI-Text");
        Assert.NotNull(manual);
        Assert.Equal("Übernommener Freitext", manual!.Heading);
        Assert.Equal(FunctionTextBlockOrigin.ManuallyAdded, manual.Origin);

        // Migration ist idempotent: zweites Anwenden desselben DTO erzeugt kein Duplikat.
        vm.ApplyFreitextDto(new FunktionsbeschriebFreitextDto
        {
            Text = "Persistierter KI-Text",
            TextGeschuetzt = true,
        });
        Assert.Single(schema.ManualTextBlocks.Where(b => b.Content == "Persistierter KI-Text"));
    }

    [Fact]
    public void UngeschuetzterLegacyText_WirdNichtMigriert()
    {
        var schema = new SchemaViewModel();
        var vm = new FunctionalDescriptionViewModel { Schema = schema };

        vm.ApplyFreitextDto(new FunktionsbeschriebFreitextDto
        {
            Text = "Nur ableitbarer Standardtext",
            TextGeschuetzt = false,
        });

        Assert.Empty(schema.ManualTextBlocks);
    }
}
