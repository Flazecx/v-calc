using Lueftungstool.Core.Loads;
using Xunit;

namespace Lueftungstool.Tests;

/// <summary>
/// Tests, die die eigenen Vorgaben des Anwenders setzen (Richtgeschwindigkeiten, Luftraten,
/// Grenzwerte). Die Vorgaben gelten programmweit; diese Tests laufen deshalb nacheinander
/// und nie gleichzeitig mit den übrigen, und jeder stellt den Ausgangszustand wieder her.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class EigeneVorgabenCollection
{
    public const string Name = "Eigene Vorgaben";
}

/// <summary>
/// Luftraten je Raumluft-Stufe: Das Programm bringt keine Raten mit, der Anwender hinterlegt
/// seine eigenen. Alle Zahlen in diesen Tests sind frei erfunden.
/// </summary>
[Collection(EigeneVorgabenCollection.Name)]
public class HygienicAirflowParametersTests : IDisposable
{
    public HygienicAirflowParametersTests() => HygienicAirflowParameters.Reset();

    public void Dispose() => HygienicAirflowParameters.Reset();

    private static void Hinterlege(RoomAirQualityCategory stufe, double jePerson, double jeFlaeche)
        => HygienicAirflowParameters.Set(new Dictionary<RoomAirQualityCategory, HygienicAirflowParameters.Parameters>
        {
            [stufe] = new(jePerson, jeFlaeche),
        });

    // ── Ausgangszustand: keine eingebauten Raten ─────────────────────────────

    [Theory]
    [InlineData(RoomAirQualityCategory.Category1)]
    [InlineData(RoomAirQualityCategory.Category2)]
    [InlineData(RoomAirQualityCategory.Category3)]
    [InlineData(RoomAirQualityCategory.Category4)]
    public void WithoutOwnRates_NoStageHasRates(RoomAirQualityCategory stufe)
    {
        Assert.False(HygienicAirflowParameters.IsDefined(stufe));
        Assert.Equal(0.0, HygienicAirflowParameters.GetPersonRate(stufe));
        Assert.Equal(0.0, HygienicAirflowParameters.GetAreaRate(stufe));
        Assert.Equal(0.0, HygienicAirflowParameters.CalculateBaseOutdoorAirflow(stufe, 12, 80.0));
    }

    // ── Eigene Raten ─────────────────────────────────────────────────────────

    [Fact]
    public void OwnRates_AreReturnedForTheirStage()
    {
        Hinterlege(RoomAirQualityCategory.Category2, jePerson: 22.0, jeFlaeche: 1.5);

        var p = HygienicAirflowParameters.GetParameters(RoomAirQualityCategory.Category2);

        Assert.Equal(22.0, p.q_p);
        Assert.Equal(1.5, p.q_B);
        Assert.Equal(22.0, HygienicAirflowParameters.GetPersonRate(RoomAirQualityCategory.Category2));
        Assert.Equal(1.5, HygienicAirflowParameters.GetAreaRate(RoomAirQualityCategory.Category2));
        Assert.True(HygienicAirflowParameters.IsDefined(RoomAirQualityCategory.Category2));
    }

    [Fact]
    public void OwnRates_ApplyOnlyToTheirStage()
    {
        Hinterlege(RoomAirQualityCategory.Category2, 22.0, 1.5);

        Assert.False(HygienicAirflowParameters.IsDefined(RoomAirQualityCategory.Category1));
        Assert.False(HygienicAirflowParameters.IsDefined(RoomAirQualityCategory.Category3));
        Assert.Equal(0.0, HygienicAirflowParameters.CalculateBaseOutdoorAirflow(RoomAirQualityCategory.Category3, 4, 30.0));
    }

    [Fact]
    public void Airflow_IsPersonsTimesRatePlusAreaTimesRate()
    {
        Hinterlege(RoomAirQualityCategory.Category2, 22.0, 1.5);

        // 4 Personen · 22 + 30 m² · 1.5 = 88 + 45 = 133 m³/h
        var v = HygienicAirflowParameters.CalculateBaseOutdoorAirflow(RoomAirQualityCategory.Category2, 4, 30.0);

        Assert.Equal(133.0, v, 6);
    }

    [Fact]
    public void Airflow_ZeroPersons_IsAreaShareOnly()
    {
        Hinterlege(RoomAirQualityCategory.Category3, 15.0, 0.8);

        Assert.Equal(40.0, HygienicAirflowParameters.CalculateBaseOutdoorAirflow(RoomAirQualityCategory.Category3, 0, 50.0), 6);
    }

    [Fact]
    public void Airflow_ZeroArea_IsPersonShareOnly()
    {
        Hinterlege(RoomAirQualityCategory.Category3, 15.0, 0.8);

        Assert.Equal(45.0, HygienicAirflowParameters.CalculateBaseOutdoorAirflow(RoomAirQualityCategory.Category3, 3, 0.0), 6);
    }

    [Fact]
    public void Airflow_NegativePersonsOrArea_CountAsZero()
    {
        Hinterlege(RoomAirQualityCategory.Category3, 15.0, 0.8);

        Assert.Equal(40.0, HygienicAirflowParameters.CalculateBaseOutdoorAirflow(RoomAirQualityCategory.Category3, -5, 50.0), 6);
        Assert.Equal(45.0, HygienicAirflowParameters.CalculateBaseOutdoorAirflow(RoomAirQualityCategory.Category3, 3, -20.0), 6);
    }

    [Fact]
    public void OnlyOneOfTheTwoRates_IsEnoughForAStage()
    {
        Hinterlege(RoomAirQualityCategory.Category4, jePerson: 0.0, jeFlaeche: 0.6);

        Assert.True(HygienicAirflowParameters.IsDefined(RoomAirQualityCategory.Category4));
        Assert.Equal(12.0, HygienicAirflowParameters.CalculateBaseOutdoorAirflow(RoomAirQualityCategory.Category4, 9, 20.0), 6);
    }

    [Fact]
    public void NegativeRates_CountAsZero()
    {
        Hinterlege(RoomAirQualityCategory.Category1, jePerson: -30.0, jeFlaeche: -2.0);

        Assert.False(HygienicAirflowParameters.IsDefined(RoomAirQualityCategory.Category1));
        Assert.Equal(0.0, HygienicAirflowParameters.CalculateBaseOutdoorAirflow(RoomAirQualityCategory.Category1, 5, 40.0));
    }

    [Fact]
    public void Reset_RemovesAllRates()
    {
        Hinterlege(RoomAirQualityCategory.Category2, 22.0, 1.5);

        HygienicAirflowParameters.Reset();

        Assert.False(HygienicAirflowParameters.IsDefined(RoomAirQualityCategory.Category2));
    }

    [Fact]
    public void Set_ReplacesEarlierRatesCompletely()
    {
        Hinterlege(RoomAirQualityCategory.Category2, 22.0, 1.5);
        Hinterlege(RoomAirQualityCategory.Category3, 15.0, 0.8);

        Assert.False(HygienicAirflowParameters.IsDefined(RoomAirQualityCategory.Category2));
        Assert.True(HygienicAirflowParameters.IsDefined(RoomAirQualityCategory.Category3));
    }
}
