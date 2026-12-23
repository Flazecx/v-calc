using Lueftungstool.Wpf.Models;

namespace Lueftungstool.Wpf.Services;

/// <summary>
/// Creates conservative default operating-stage programs for the MSRL module.
/// The first implementation focuses on CO2-based fan stages and provides a
/// directly editable seed that can later be refined in the UI.
/// </summary>
public static class MsrlOperatingStageDefaults
{
    /// <summary>
    /// Anteile der Auslegungsluftmenge, mit denen die vier Betriebsstufen starten. Eigene
    /// Startwerte des Programms, vom Anwender überschreibbar.
    /// </summary>
    public static IReadOnlyList<double> StufenAnteile { get; } = new[] { 0.25, 0.50, 0.75, 1.00 };

    /// <summary>Luftmenge, mit der die Stufen starten, solange die Anlage noch keine hat.</summary>
    private const double PlatzhalterLuftmenge_m3h = 1000;

    /// <summary>
    /// Die Stufen tragen genau die Luftmengen, die das Programm ohne Bezug zur Anlage vorbelegt
    /// (die Anteile von 1000 m³/h auf beiden Seiten). So erkennt es Stufen, die noch niemand
    /// angefasst hat – auch in Projektdateien, die das Merkmal dafür noch nicht kennen.
    /// </summary>
    public static bool SindPlatzhalter(FanSequenceDefinition sequenz)
    {
        if (sequenz.Stages.Count != StufenAnteile.Count)
            return false;

        var stufen = sequenz.Stages.OrderBy(s => s.StageNo).ToList();
        for (int i = 0; i < stufen.Count; i++)
        {
            var erwartet = Math.Round(StufenAnteile[i] * PlatzhalterLuftmenge_m3h, 0);
            if (stufen[i].SupplyAirflow_m3h != erwartet || stufen[i].ExtractAirflow_m3h != erwartet)
                return false;
        }
        return true;
    }

    /// <summary>
    /// Setzt die Luftmengen der Stufen auf ihre Anteile der Auslegungsluftmenge je Seite.
    /// Wirkt nur, solange <see cref="FanSequenceDefinition.LuftmengenFolgenAuslegung"/> gilt
    /// (oder die Stufen noch die Platzhalter tragen) und die Anlage eine Luftmenge hat.
    /// </summary>
    /// <param name="sequenz">Die Ventilatorsequenz.</param>
    /// <param name="programm">Das ältere Stufenprogramm, das dieselben Stufen führt; optional.</param>
    /// <param name="zuluft_m3h">Auslegungsluftmenge der Zuluftseite.</param>
    /// <param name="abluft_m3h">Auslegungsluftmenge der Abluftseite.</param>
    /// <returns><c>true</c>, wenn sich eine Luftmenge geändert hat.</returns>
    public static bool FuehreLuftmengenNach(
        FanSequenceDefinition sequenz,
        OperatingStageProgramDefinition? programm,
        double zuluft_m3h,
        double abluft_m3h)
    {
        if (!sequenz.LuftmengenFolgenAuslegung && SindPlatzhalter(sequenz))
            sequenz.LuftmengenFolgenAuslegung = true;

        if (!sequenz.LuftmengenFolgenAuslegung)
            return false;

        if (sequenz.Stages.Count != StufenAnteile.Count)
        {
            // Die Anteile gelten für die vier Stufen der Vorbelegung.
            sequenz.LuftmengenFolgenAuslegung = false;
            return false;
        }

        var zuluft = Math.Max(0, zuluft_m3h);
        var abluft = Math.Max(0, abluft_m3h);
        if (zuluft <= 0 && abluft <= 0)
            return false; // noch keine Luftmenge: die Platzhalter bleiben stehen
        if (zuluft <= 0) zuluft = abluft;
        if (abluft <= 0) abluft = zuluft;

        var stufen = sequenz.Stages.OrderBy(s => s.StageNo).ToList();
        var alteStufen = programm?.Stages.Count == stufen.Count
            ? programm.Stages.OrderBy(s => s.StageNo).ToList()
            : null;

        // Die Obergrenzen der Sequenz folgen mit, solange sie aus den Stufen stammen.
        var bisherMaxZuluft = stufen.Max(s => s.SupplyAirflow_m3h);
        var bisherMaxAbluft = stufen.Max(s => s.ExtractAirflow_m3h);

        bool geaendert = false;
        for (int i = 0; i < stufen.Count; i++)
        {
            var zul = Math.Round(StufenAnteile[i] * zuluft, 0);
            var abl = Math.Round(StufenAnteile[i] * abluft, 0);

            geaendert |= stufen[i].SupplyAirflow_m3h != zul || stufen[i].ExtractAirflow_m3h != abl;
            stufen[i].SupplyAirflow_m3h = zul;
            stufen[i].ExtractAirflow_m3h = abl;

            if (alteStufen is not null)
            {
                alteStufen[i].SupplyAirflow_m3h = zul;
                alteStufen[i].ExtractAirflow_m3h = abl;
            }
        }

        if (sequenz.MaxAirflowSupply_m3h == bisherMaxZuluft || sequenz.MaxAirflowSupply_m3h <= 0)
            sequenz.MaxAirflowSupply_m3h = stufen.Max(s => s.SupplyAirflow_m3h);
        if (sequenz.MaxAirflowExtract_m3h == bisherMaxAbluft || sequenz.MaxAirflowExtract_m3h <= 0)
            sequenz.MaxAirflowExtract_m3h = stufen.Max(s => s.ExtractAirflow_m3h);

        return geaendert;
    }

    /// <summary>
    /// Builds a four-stage CO2 operating program.
    /// </summary>
    /// <param name="nominalSupplyAirflow_m3h">Nominal supply airflow of the plant.</param>
    /// <param name="nominalExtractAirflow_m3h">Nominal extract airflow of the plant.</param>
    /// <remarks>
    /// Einen Drucksollwert je Stufe setzt das Programm nicht: Er hängt vom Netz ab und wird bei der
    /// Inbetriebnahme festgelegt.
    /// </remarks>
    public static OperatingStageProgramDefinition CreateCo2FanStageProgram(
        double nominalSupplyAirflow_m3h,
        double nominalExtractAirflow_m3h)
    {
        var supply = Math.Max(0, nominalSupplyAirflow_m3h);
        var extract = Math.Max(0, nominalExtractAirflow_m3h);

        if (supply <= 0) supply = 1000;
        if (extract <= 0) extract = supply;

        return new OperatingStageProgramDefinition
        {
            Name = "CO2-Betriebsstufen",
            TriggerType = StageTriggerType.Co2,
            TriggerUnit = "ppm",
            Stages = new List<OperatingStageDefinition>
            {
                CreateStage(1, "Grundlüftung", 0,    800, 0.25 * supply, 0.25 * extract),
                CreateStage(2, "Stufe 2",      800,  1000, 0.50 * supply, 0.50 * extract),
                CreateStage(3, "Stufe 3",      1000, 1200, 0.75 * supply, 0.75 * extract),
                CreateStage(4, "Volllast",     1200, 1500, 1.00 * supply, 1.00 * extract),
            }
        };
    }

    /// <summary>
    /// Builds a default <see cref="FanSequenceDefinition"/> with four CO₂-based
    /// stages using the same conservative percentages as
    /// <see cref="CreateCo2FanStageProgram"/>.
    /// </summary>
    public static FanSequenceDefinition CreateDefaultCo2FanSequence(
        double nominalSupplyAirflow_m3h,
        double nominalExtractAirflow_m3h)
    {
        var supply  = Math.Max(0, nominalSupplyAirflow_m3h);
        var extract = Math.Max(0, nominalExtractAirflow_m3h);

        if (supply  <= 0) supply  = 1000;
        if (extract <= 0) extract = supply;

        return new FanSequenceDefinition
        {
            InputType             = FanSequenceInputType.CO2,
            Mode                  = FanSequenceMode.Stufen,
            DisplayName           = "CO2-Betriebsstufen",
            InputUnit             = "ppm",
            MaxAirflowSupply_m3h  = supply,
            MaxAirflowExtract_m3h = extract,
            LuftmengenFolgenAuslegung = true,
            Stages = new List<FanStageDefinition>
            {
                CreateFanStage(1, "Grundlüftung", 0,    800,  Math.Round(0.25 * supply, 0), Math.Round(0.25 * extract, 0)),
                CreateFanStage(2, "Stufe 2",      800,  1000, Math.Round(0.50 * supply, 0), Math.Round(0.50 * extract, 0)),
                CreateFanStage(3, "Stufe 3",      1000, 1200, Math.Round(0.75 * supply, 0), Math.Round(0.75 * extract, 0)),
                CreateFanStage(4, "Volllast",     1200, 1500, Math.Round(1.00 * supply, 0), Math.Round(1.00 * extract, 0)),
            },
        };
    }

    private static FanStageDefinition CreateFanStage(
        int stageNo,
        string label,
        double lowerBound,
        double upperBound,
        double supplyAirflow_m3h,
        double extractAirflow_m3h)
        => new()
        {
            StageNo            = stageNo,
            Label              = label,
            LowerBound         = lowerBound,
            UpperBound         = upperBound,
            SupplyAirflow_m3h  = supplyAirflow_m3h,
            ExtractAirflow_m3h = extractAirflow_m3h,
        };

    private static OperatingStageDefinition CreateStage(
        int stageNo,
        string label,
        double lowerPpm,
        double upperPpm,
        double supplyAirflow_m3h,
        double extractAirflow_m3h)
        => new()
        {
            StageNo = stageNo,
            Label = label,
            LowerBound = lowerPpm,
            UpperBound = upperPpm,
            SupplyAirflow_m3h = Math.Round(supplyAirflow_m3h, 0),
            ExtractAirflow_m3h = Math.Round(extractAirflow_m3h, 0),
            PressureSetpointPa = null,
            FanSpeedPercent = null,
        };
}
