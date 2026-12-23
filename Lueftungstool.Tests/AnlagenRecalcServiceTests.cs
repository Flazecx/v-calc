using Lueftungstool.Wpf.Services;
using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Tests;

/// <summary>
/// AnlagenRecalcService schiebt die globalen Eingaben in ein beliebiges Anlagen-Schema
/// und rechnet es durch — die Grundlage für MainViewModel.RecalcAllAnlagen (erzwungener
/// Recalc ALLER Anlagen vor dem PDF-Export). Vorher war der Recalc-Pfad lazy: nur die
/// gewählte Anlage wurde gerechnet, andere behielten veraltete Ergebnisse und hatten
/// nach dem Projektladen gar keine Startzustände (StartAussenluft == null).
/// </summary>
public class AnlagenRecalcServiceTests
{
    private static TemperaturenViewModel MakeTemps()
    {
        var t = new TemperaturenViewModel();
        t.AulSommer.TC = "32";
        t.AulSommer.RhPercent = "40";
        t.AblSommer.TC = "26";
        t.AblSommer.RhPercent = "50";
        t.AulWinter.TC = "-8";
        t.AulWinter.RhPercent = "90";
        t.AblWinter.TC = "22";
        t.AblWinter.RhPercent = "40";
        t.Recalculate();
        return t;
    }

    [Fact]
    public void PushInputsAndRecalc_SetsStartStates_OnFreshSchema()
    {
        var temps = MakeTemps();
        var anlage = new AnlageViewModel();
        var schema = anlage.Schema;

        // Zustand wie nach dem Projektladen einer nicht-gewählten Anlage.
        Assert.Null(schema.StartAussenluft);

        AnlagenRecalcService.PushInputsAndRecalc(schema, anlage, temps,
            anlagenhoeheM: 450, fallbackVdotM3h: 1200);

        Assert.NotNull(schema.StartAussenluft);
        Assert.NotNull(schema.StartAbluft);
        Assert.Equal(450, schema.Anlagenhoehe_m, 3);
        // Keine Räume zugewiesen → Fallback-Volumenstrom greift auf beiden Seiten.
        Assert.Equal(1200, schema.Volumenstrom_m3h, 3);
        Assert.Equal(1200, schema.SupplyVdot_m3h, 3);
        Assert.Equal(1200, schema.ExtractVdot_m3h, 3);
    }

    [Fact]
    public void PushInputsAndRecalc_RespectsWinterToggle()
    {
        var temps = MakeTemps();
        var schema = new SchemaViewModel { UseWinter = true };

        AnlagenRecalcService.PushInputsAndRecalc(schema, anlage: null, temps,
            anlagenhoeheM: 0, fallbackVdotM3h: 1000);

        Assert.NotNull(schema.StartAussenluft);
        Assert.Equal(-8, schema.StartAussenluft!.Value.T_C, 1);

        schema.UseWinter = false;
        AnlagenRecalcService.PushInputsAndRecalc(schema, anlage: null, temps,
            anlagenhoeheM: 0, fallbackVdotM3h: 1000);

        Assert.Equal(32, schema.StartAussenluft!.Value.T_C, 1);
    }

    [Fact]
    public void PushInputsAndRecalc_UnparsableTemps_LeaveStartStatesNull_WithoutThrowing()
    {
        var temps = new TemperaturenViewModel(); // TC/RhPercent = null
        var schema = new SchemaViewModel();

        AnlagenRecalcService.PushInputsAndRecalc(schema, anlage: null, temps,
            anlagenhoeheM: 0, fallbackVdotM3h: 800);

        Assert.Null(schema.StartAussenluft);
        Assert.Null(schema.StartAbluft);
        Assert.Equal(800, schema.Volumenstrom_m3h, 3);
    }

    [Fact]
    public void PushInputsAndRecalc_KeepsSeparateSupplyAndExtractFlows_InThePressureTable()
    {
        // Raum im Unterdruck: 400 m³/h Zuluft, 600 m³/h Abluft. Die Druckverlust-Tabelle muss
        // die Abluftseite mit 600 m³/h rechnen – früher schrieb der Dienst am Schluss den einen
        // Gesamt-Volumenstrom (400) auf beide Seiten.
        var raum = new RoomRowViewModel
        {
            Name = "Labor", Area_m2 = 100, VdotPerArea_m3h = 4, VdotPerPerson_m3h = 0,
            PressureOffsetAirflow_m3h = -200,
        };
        Assert.Equal(400, raum.SupplyAirflow_m3h, 6);
        Assert.Equal(600, raum.ExtractAirflowToSystem_m3h, 6);

        var anlage = new AnlageViewModel();
        anlage.RoomAssignments.Add(new RoomAssignmentViewModel(raum, isAssigned: true));
        var schema = anlage.Schema;

        AnlagenRecalcService.PushInputsAndRecalc(schema, anlage, MakeTemps(),
            anlagenhoeheM: 450, fallbackVdotM3h: 1200);

        Assert.Equal(400, schema.SupplyVdot_m3h, 3);
        Assert.Equal(600, schema.ExtractVdot_m3h, 3);
        Assert.Equal(400, schema.DuctLoss.SupplyVdotDefaultM3h, 3);
        Assert.Equal(600, schema.DuctLoss.ExtractVdotDefaultM3h, 3);
    }
}
