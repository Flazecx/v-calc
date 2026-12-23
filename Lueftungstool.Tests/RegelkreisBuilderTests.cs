using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services.Regeltechnik;

namespace Lueftungstool.Tests;

/// <summary>
/// Tests für die Ableitung der Regelkreise (Sensor → Regler → Stellglied) aus den
/// Sequenz-Definitionen: Split-Range-Reihenfolge, Priorität, Kaskade, Feuchte und Begrenzer.
/// </summary>
public class RegelkreisBuilderTests
{
    private static List<ApparatInfo> StandardApparate() => new()
    {
        new ApparatInfo(1, ApparatTyp.Lufterhitzer, "Lufterhitzer"),
        new ApparatInfo(2, ApparatTyp.Luftkuehler, "Luftkühler"),
        new ApparatInfo(3, ApparatTyp.Befeuchter, "Befeuchter"),
        new ApparatInfo(4, ApparatTyp.Ventilator, "Zuluftventilator"),
    };

    [Fact]
    public void Zulufttemperatur_SplitRange_CoolerFirst_WrgBeforeHeater()
    {
        var cc = new ControlConceptDefinition
        {
            Functions = new FunctionConfig { WrgEnabled = true },
            WrgSequence = new WrgSequenceDefinition { Prioritaet = WrgPrioritaet.VorHeizregister },
            HeaterSequence = new HeaterSequenceDefinition(), // Sollwert 20 °C
            CoolerSequence = new CoolerSequenceDefinition(),
        };

        var zuluft = RegelkreisBuilder.Build(cc, StandardApparate())
            .Single(l => l.Key == "Zulufttemperatur");

        Assert.Equal(3, zuluft.Stellglieder.Count);
        Assert.Equal("Kühler", zuluft.Stellglieder[0].Label); // niedrigster Reglerausgang
        var labels = zuluft.Stellglieder.Select(s => s.Label).ToList();
        Assert.True(labels.IndexOf("WRG") < labels.IndexOf("Heizregister"));
        Assert.Equal(ReglerArt.Sequenz, zuluft.ReglerArt);
        Assert.Equal(20.0, zuluft.DefaultSollwert);
        Assert.Equal("TC", zuluft.ReglerKuerzel);
    }

    [Fact]
    public void Zulufttemperatur_NachHeizregister_HeaterBeforeWrg()
    {
        var cc = new ControlConceptDefinition
        {
            Functions = new FunctionConfig { WrgEnabled = true },
            WrgSequence = new WrgSequenceDefinition { Prioritaet = WrgPrioritaet.NachHeizregister },
            HeaterSequence = new HeaterSequenceDefinition(),
        };

        var zuluft = RegelkreisBuilder.Build(cc, StandardApparate())
            .Single(l => l.Key == "Zulufttemperatur");

        var labels = zuluft.Stellglieder.Select(s => s.Label).ToList();
        Assert.True(labels.IndexOf("Heizregister") < labels.IndexOf("WRG"));
    }

    [Fact]
    public void Zulufttemperatur_Kaskade_AddsRoomLeadSensor()
    {
        var cc = new ControlConceptDefinition
        {
            HeaterSequence = new HeaterSequenceDefinition { KaskadenregelungEnabled = true },
        };

        var zuluft = RegelkreisBuilder.Build(cc, StandardApparate())
            .Single(l => l.Key == "Zulufttemperatur");

        Assert.Equal(ReglerArt.Kaskade, zuluft.ReglerArt);
        Assert.NotNull(zuluft.KaskadeFuehrung);
        Assert.Equal(EndpointRolle.Fuehrung, zuluft.KaskadeFuehrung!.Rolle);
    }

    [Fact]
    public void Feuchte_BuildsHumidityLoop_OnHumidifierDevice()
    {
        var cc = new ControlConceptDefinition
        {
            HumidifierSequence = new HumidifierSequenceDefinition { SollwertMin_Percent = 30, SollwertMax_Percent = 60 },
        };

        var feuchte = RegelkreisBuilder.Build(cc, StandardApparate())
            .Single(l => l.Key == "Feuchte");

        Assert.Equal(Regelgroesse.Feuchte, feuchte.Regelgroesse);
        Assert.Equal("MC", feuchte.ReglerKuerzel);
        // Der Befeuchter hebt die Feuchte auf den unteren Grenzwert an: dieser ist der Sollwert,
        // nicht die Mitte des Bandes (der obere Grenzwert ist die Begrenzung).
        Assert.Equal(30.0, feuchte.DefaultSollwert);
        Assert.Equal(3, feuchte.Stellglieder.Single().DeviceId); // Befeuchter-Gerät
    }

    [Fact]
    public void Frostschutz_BuildsPriorityLimiter()
    {
        var cc = new ControlConceptDefinition
        {
            HeaterSequence = new HeaterSequenceDefinition { FrostschutzEnabled = true, FrostGrenzwert_C = 5 },
        };

        var frost = RegelkreisBuilder.Build(cc, StandardApparate())
            .Single(l => l.Key == "Frostschutz");

        Assert.True(frost.IstBegrenzer);
        Assert.Equal(100, frost.Vorrang);
        Assert.Equal(ReglerArt.Begrenzer, frost.ReglerArt);
        Assert.Equal(Regelgroesse.Frostschutz, frost.Regelgroesse);
        Assert.Equal(5.0, frost.DefaultSollwert);
    }

    [Fact]
    public void Taupunkt_BuildsLimiter_WhenCoolerHasTaupunktbegrenzung()
    {
        var cc = new ControlConceptDefinition
        {
            CoolerSequence = new CoolerSequenceDefinition { TaupunktbegrenzungEnabled = true, TaupunktGrenzwert_C = 12 },
        };

        var loops = RegelkreisBuilder.Build(cc, StandardApparate());
        var taupunkt = loops.Single(l => l.Key == "Taupunkt");

        Assert.True(taupunkt.IstBegrenzer);
        Assert.Equal(12.0, taupunkt.DefaultSollwert);
    }

    [Fact]
    public void EmptyConcept_ProducesNoLoops()
    {
        var loops = RegelkreisBuilder.Build(new ControlConceptDefinition(), StandardApparate());
        Assert.Empty(loops);
    }
}
