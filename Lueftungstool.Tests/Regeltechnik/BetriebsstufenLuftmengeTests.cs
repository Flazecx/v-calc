using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services;
using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Tests.Regeltechnik;

/// <summary>
/// Die Betriebsstufen starten als Anteil der Auslegungsluftmenge (25/50/75/100 %) und folgen ihr,
/// bis der Anwender eine Luftmenge selbst setzt. Früher standen sie auf den Anteilen von
/// 1000 m³/h – gleich, wie gross die Anlage war – und blieben nach dem Speichern so stehen.
/// </summary>
public class BetriebsstufenLuftmengeTests
{
    private static SchemaViewModel AnlageMitStufen(double volumenstrom_m3h = 0)
    {
        var schema = new SchemaViewModel();
        if (volumenstrom_m3h > 0)
            schema.Volumenstrom_m3h = volumenstrom_m3h;

        schema.Devices.Add(new DeviceViewModel(903, Medium.Zuluft, "Ventilator ZUL", 800, 0)
        {
            Typ = ApparatTyp.Ventilator, Width = 40, Height = 40,
        });
        schema.ReglCo2Steuerung = true;
        schema.OnRegeltechnikStateChanged();

        Assert.Equal(4, schema.OperatingStageRows.Count);
        return schema;
    }

    private static double[] Zuluft(SchemaViewModel s) =>
        s.OperatingStageRows.OrderBy(r => r.StageNo).Select(r => r.SupplyAirflow_m3h).ToArray();

    private static double[] Abluft(SchemaViewModel s) =>
        s.OperatingStageRows.OrderBy(r => r.StageNo).Select(r => r.ExtractAirflow_m3h).ToArray();

    [Fact]
    public void NeueAnlage_StufenSindAnteileDerAuslegungsluftmenge()
    {
        var schema = AnlageMitStufen(4000);

        Assert.Equal(new double[] { 1000, 2000, 3000, 4000 }, Zuluft(schema));
        Assert.Equal(new double[] { 1000, 2000, 3000, 4000 }, Abluft(schema));
        Assert.True(schema.DerivedControlConcept.FanSequence!.LuftmengenFolgenAuslegung);
        Assert.Equal(4000, schema.DerivedControlConcept.FanSequence.MaxAirflowSupply_m3h);
    }

    [Fact]
    public void LuftmengeAendertSich_StufenFolgen()
    {
        var schema = AnlageMitStufen(4000);

        schema.Volumenstrom_m3h = 6000;

        Assert.Equal(new double[] { 1500, 3000, 4500, 6000 }, Zuluft(schema));
        Assert.Equal(new double[] { 1500, 3000, 4500, 6000 }, Abluft(schema));
        Assert.Equal(6000, schema.DerivedControlConcept.FanSequence!.MaxAirflowSupply_m3h);
    }

    /// <summary>Zuluft und Abluft dürfen verschieden gross sein – jede Seite trägt ihre Anteile.</summary>
    [Fact]
    public void GetrennteLuftmengen_JedeSeiteTraegtIhreAnteile()
    {
        var schema = AnlageMitStufen(4000);

        schema.SupplyVdot_m3h = 5000;
        schema.ExtractVdot_m3h = 4400;

        Assert.Equal(new double[] { 1250, 2500, 3750, 5000 }, Zuluft(schema));
        Assert.Equal(new double[] { 1100, 2200, 3300, 4400 }, Abluft(schema));
    }

    /// <summary>Ohne Luftmenge der Anlage stehen die Platzhalter; sie rücken nach, sobald es eine gibt.</summary>
    [Fact]
    public void NochKeineLuftmenge_PlatzhalterRueckenSpaeterNach()
    {
        var schema = AnlageMitStufen();
        Assert.Equal(new double[] { 250, 500, 750, 1000 }, Zuluft(schema));

        schema.Volumenstrom_m3h = 2400;

        Assert.Equal(new double[] { 600, 1200, 1800, 2400 }, Zuluft(schema));
    }

    [Fact]
    public void AnwenderSetztEineLuftmenge_SeineWerteBleiben()
    {
        var schema = AnlageMitStufen(4000);

        schema.OperatingStageRows[0].SupplyAirflow_m3h = 1300;
        Assert.False(schema.DerivedControlConcept.FanSequence!.LuftmengenFolgenAuslegung);

        schema.Volumenstrom_m3h = 6000;
        schema.OnRegeltechnikStateChanged();

        Assert.Equal(new double[] { 1300, 2000, 3000, 4000 }, Zuluft(schema));
    }

    /// <summary>Bezeichnung und Schaltgrenzen gehören nicht zur Luftmenge: Die Stufen folgen weiter.</summary>
    [Fact]
    public void AnwenderAendertNurGrenzenUndNamen_StufenFolgenWeiter()
    {
        var schema = AnlageMitStufen(4000);

        schema.OperatingStageRows[0].UpperBound = 777;
        schema.OperatingStageRows[1].LowerBound = 777;
        schema.OperatingStageRows[3].Label = "Maximum";
        Assert.True(schema.DerivedControlConcept.FanSequence!.LuftmengenFolgenAuslegung);

        schema.Volumenstrom_m3h = 2000;

        Assert.Equal(new double[] { 500, 1000, 1500, 2000 }, Zuluft(schema));
        Assert.Equal(777, schema.OperatingStageRows[0].UpperBound);
        Assert.Equal("Maximum", schema.OperatingStageRows[3].Label);
    }

    /// <summary>Nach Speichern und Öffnen folgen unberührte Stufen weiter, gesetzte bleiben.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SpeichernUndOeffnen_MerkmalBleibt(bool vomAnwenderGesetzt)
    {
        var schema = AnlageMitStufen(4000);
        if (vomAnwenderGesetzt)
            schema.OperatingStageRows[1].SupplyAirflow_m3h = 2222;

        var geladen = new SchemaViewModel { Volumenstrom_m3h = 4000 };
        geladen.ApplySchemaDto(schema.ToSchemaDto());
        Assert.Equal(Zuluft(schema), Zuluft(geladen));

        geladen.Volumenstrom_m3h = 8000;
        geladen.OnRegeltechnikStateChanged();

        Assert.Equal(
            vomAnwenderGesetzt
                ? new double[] { 1000, 2222, 3000, 4000 }
                : new double[] { 2000, 4000, 6000, 8000 },
            Zuluft(geladen));
    }

    /// <summary>
    /// Eine ältere Projektdatei kennt das Merkmal nicht und trägt die früheren Startwerte
    /// (Anteile von 1000 m³/h). Sie gelten als unberührt und rücken auf die Anlage nach.
    /// </summary>
    [Fact]
    public void AeltereProjektdatei_FruehereStartwerte_RueckenAufDieAnlageNach()
    {
        var schema = AnlageMitStufen();
        var dto = schema.ToSchemaDto();
        dto.ControlConcept!.FanSequence!.LuftmengenFolgenAuslegung = false; // wie in einer alten Datei
        Assert.True(MsrlOperatingStageDefaults.SindPlatzhalter(dto.ControlConcept.FanSequence));

        var geladen = new SchemaViewModel { Volumenstrom_m3h = 3200 };
        geladen.ApplySchemaDto(dto);

        Assert.Equal(new double[] { 800, 1600, 2400, 3200 }, Zuluft(geladen));
    }

    /// <summary>Eigene Werte einer älteren Projektdatei bleiben, wie sie gespeichert sind.</summary>
    [Fact]
    public void AeltereProjektdatei_EigeneWerte_BleibenStehen()
    {
        var schema = AnlageMitStufen();
        schema.OperatingStageRows[0].SupplyAirflow_m3h = 400;
        var dto = schema.ToSchemaDto();
        Assert.False(dto.ControlConcept!.FanSequence!.LuftmengenFolgenAuslegung);

        var geladen = new SchemaViewModel { Volumenstrom_m3h = 3200 };
        geladen.ApplySchemaDto(dto);

        Assert.Equal(new double[] { 400, 500, 750, 1000 }, Zuluft(geladen));
    }

    /// <summary>Der Funktionsbeschrieb nennt die Luftmengen der Anlage, nicht die Platzhalter.</summary>
    [Fact]
    public void Funktionsbeschrieb_NenntDieLuftmengenDerAnlage()
    {
        var schema = AnlageMitStufen(4000);

        var text = string.Join("\n", schema.GenerateFunktionsbeschriebBlocks().Select(b => b.Content));

        Assert.Contains("4000", text.Replace("'", "").Replace("’", "").Replace(" ", ""));
        Assert.DoesNotContain("250 m³/h", text);
    }
}
