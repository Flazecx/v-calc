using System.Linq;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services;

namespace Lueftungstool.Tests.Anlage;

/// <summary>
/// Tests für <see cref="AnlageTemplateBuilder"/>: deterministische
/// Kettenzusammensetzung, Regelungsarten und WRG-/Frost-Flags.
/// </summary>
public class AnlageTemplateBuilderTests
{
    [Fact]
    public void Minimal_NoOptions_ProducesBaseChainOnly()
    {
        var plan = AnlageTemplateBuilder.Build(new AnlageTemplateOptions());

        // Basiskette ohne Register/Befeuchter/Umluft.
        Assert.Equal(
            new[]
            {
                (Medium.Aussenluft, ApparatTyp.Wetterschutzgitter),
                (Medium.Aussenluft, ApparatTyp.Schalldaempfer),
                (Medium.Aussenluft, ApparatTyp.Filter),
                (Medium.Zuluft,     ApparatTyp.Ventilator),
                (Medium.Zuluft,     ApparatTyp.Schalldaempfer),
                (Medium.Abluft,     ApparatTyp.Filter),
                (Medium.Abluft,     ApparatTyp.Ventilator),
                (Medium.Fortluft,   ApparatTyp.Schalldaempfer),
                (Medium.Fortluft,   ApparatTyp.Regenhut),
            },
            plan.Devices.Select(d => (d.Medium, d.Typ)).ToArray());

        Assert.False(plan.WrgEnabled);
        Assert.False(plan.FrostschutzEnabled); // nichts zu schützen
    }

    [Fact]
    public void Heizen_AddsLufterhitzerWithDefaultRegelTyp_AndEnablesFrost()
    {
        var plan = AnlageTemplateBuilder.Build(new AnlageTemplateOptions { Heizen = true });

        var heater = plan.Devices.Single(d => d.Typ == ApparatTyp.Lufterhitzer);
        Assert.Equal(Medium.Zuluft, heater.Medium);
        Assert.Equal(RegelTypDefaults.For(ApparatTyp.Lufterhitzer), heater.RegelTyp);
        Assert.True(plan.FrostschutzEnabled);
    }

    [Fact]
    public void Kuehlen_AddsLuftkuehler()
    {
        var plan = AnlageTemplateBuilder.Build(new AnlageTemplateOptions { Kuehlen = true });

        var cooler = plan.Devices.Single(d => d.Typ == ApparatTyp.Luftkuehler);
        Assert.Equal(Medium.Zuluft, cooler.Medium);
        Assert.Equal(RegelTypDefaults.For(ApparatTyp.Luftkuehler), cooler.RegelTyp);
    }

    [Fact]
    public void Befeuchten_AddsBefeuchter()
    {
        var plan = AnlageTemplateBuilder.Build(new AnlageTemplateOptions { Befeuchten = true });

        var hum = plan.Devices.Single(d => d.Typ == ApparatTyp.Befeuchter);
        Assert.Equal(RegelTypDefaults.For(ApparatTyp.Befeuchter), hum.RegelTyp);
    }

    [Fact]
    public void Ventilator_GetsDrehzahlregelung()
    {
        var plan = AnlageTemplateBuilder.Build(new AnlageTemplateOptions());

        Assert.All(
            plan.Devices.Where(d => d.Typ == ApparatTyp.Ventilator),
            v => Assert.Equal(RegelTypDefaults.For(ApparatTyp.Ventilator), v.RegelTyp));
    }

    [Fact]
    public void AllRegisters_KeepSupplyOrder_FanHeaterCoolerHumidifierSilencer()
    {
        var plan = AnlageTemplateBuilder.Build(new AnlageTemplateOptions
        {
            Heizen = true,
            Kuehlen = true,
            Befeuchten = true,
        });

        var zuluftChain = plan.Devices
            .Where(d => d.Medium == Medium.Zuluft)
            .Select(d => d.Typ)
            .ToArray();

        Assert.Equal(
            new[]
            {
                ApparatTyp.Ventilator,
                ApparatTyp.Lufterhitzer,
                ApparatTyp.Luftkuehler,
                ApparatTyp.Befeuchter,
                ApparatTyp.Schalldaempfer,
            },
            zuluftChain);
    }

    [Fact]
    public void Wrg_EnablesWrgWithSelectedType()
    {
        var plan = AnlageTemplateBuilder.Build(new AnlageTemplateOptions
        {
            Wrg = WrgTyp.Rotationswaermetauscher,
        });

        Assert.True(plan.WrgEnabled);
        Assert.Equal(WrgTyp.Rotationswaermetauscher, plan.WrgTyp);
        Assert.True(plan.FrostschutzEnabled); // WRG vorhanden + Frost default an
    }

    [Fact]
    public void FrostschutzOff_OverridesEvenWithWrg()
    {
        var plan = AnlageTemplateBuilder.Build(new AnlageTemplateOptions
        {
            Wrg = WrgTyp.Plattentauscher,
            Frostschutz = false,
        });

        Assert.True(plan.WrgEnabled);
        Assert.False(plan.FrostschutzEnabled);
    }

    [Fact]
    public void Umluft_AddsAbgriffAndMischbox()
    {
        var plan = AnlageTemplateBuilder.Build(new AnlageTemplateOptions { Umluft = true });

        Assert.Contains(plan.Devices, d => d.Typ == ApparatTyp.UmluftAbgriff && d.Medium == Medium.Abluft);
        Assert.Contains(plan.Devices, d => d.Typ == ApparatTyp.Mischbox && d.Medium == Medium.Zuluft);
    }

    /// <summary>
    /// Der Plan nennt die Apparate je Luftart in Luftrichtung: Die Umluftklappe steht vor den
    /// Registern, der Abgriff ist der letzte Apparat der Abluft. Im Schema stehen beide
    /// übereinander – siehe AssistentAnordnungTests.
    /// </summary>
    [Fact]
    public void Umluft_KlappeVorDenRegistern_AbgriffAmSelbenPlatz()
    {
        var plan = AnlageTemplateBuilder.Build(new AnlageTemplateOptions
        {
            Heizen = true,
            Kuehlen = true,
            Befeuchten = true,
            Umluft = true,
        });

        Assert.Equal(
            new[]
            {
                ApparatTyp.Mischbox,
                ApparatTyp.Ventilator,
                ApparatTyp.Lufterhitzer,
                ApparatTyp.Luftkuehler,
                ApparatTyp.Befeuchter,
                ApparatTyp.Schalldaempfer,
            },
            plan.Devices.Where(d => d.Medium == Medium.Zuluft).Select(d => d.Typ).ToArray());

        Assert.Equal(
            new[] { ApparatTyp.Filter, ApparatTyp.Ventilator, ApparatTyp.UmluftAbgriff },
            plan.Devices.Where(d => d.Medium == Medium.Abluft).Select(d => d.Typ).ToArray());

        Assert.Single(plan.Devices, d => d.Typ == ApparatTyp.Mischbox);
        Assert.Single(plan.Devices, d => d.Typ == ApparatTyp.UmluftAbgriff);
    }
}
