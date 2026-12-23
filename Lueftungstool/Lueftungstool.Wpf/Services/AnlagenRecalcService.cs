using Lueftungstool.Core.Parsing;
using Lueftungstool.Core.Psychrometrics;
using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Wpf.Services;

/// <summary>
/// Schiebt die globalen Auslegungs-Eingaben (Anlagenhöhe, Temperaturen, Anlagen-Volumenströme)
/// in ein Schema und rechnet es vollständig durch.
/// <para>
/// Wird von <c>MainViewModel.RunRecalc</c> für die gewählte Anlage bei jeder Eingabe-Änderung
/// benutzt — und von <c>MainViewModel.RecalcAllAnlagen</c> für ALLE Anlagen vor dem PDF-Export,
/// damit der Bericht keine veralteten Ergebnisse nicht-gewählter Anlagen druckt.
/// </para>
/// </summary>
public static class AnlagenRecalcService
{
    /// <param name="schema">Das Schema der zu rechnenden Anlage.</param>
    /// <param name="anlage">Die zugehörige Anlage (liefert Design-Volumenströme); <c>null</c> = nur Fallback-V̇.</param>
    /// <param name="temperaturen">Globale Temperaturen-Eingaben (bereits via <c>Recalculate()</c> aktuell).</param>
    /// <param name="anlagenhoeheM">Anlagenhöhe über Meer [m] (bestimmt den Luftdruck).</param>
    /// <param name="fallbackVdotM3h">Legacy-Gesamtvolumenstrom aus AnlagenInfo, falls die Anlage keinen liefert.</param>
    public static void PushInputsAndRecalc(
        SchemaViewModel schema,
        AnlageViewModel? anlage,
        TemperaturenViewModel temperaturen,
        double anlagenhoeheM,
        double fallbackVdotM3h)
    {
        // Schema-Startwerte setzen (Sommer/Winter via Toggle des Schemas)
        var useWinter = schema.UseWinter;
        var aulSrc = useWinter ? temperaturen.AulWinter : temperaturen.AulSommer;
        var ablSrc = useWinter ? temperaturen.AblWinter : temperaturen.AblSommer;

        var tAul = Parse.DoubleOrNull(aulSrc.TC);
        var rhAul = Parse.DoubleOrNull(aulSrc.RhPercent);
        var tAbl = Parse.DoubleOrNull(ablSrc.TC);
        var rhAbl = Parse.DoubleOrNull(ablSrc.RhPercent);

        schema.Anlagenhoehe_m = anlagenhoeheM;

        // Per-Anlage Design-Volumenstrom; Fallback auf globale Eingabe ohne Raumzuordnung
        var vdot = (anlage != null && anlage.DesignVdot_m3h > 0)
            ? anlage.DesignVdot_m3h
            : fallbackVdotM3h;
        schema.Volumenstrom_m3h = vdot;

        // Getrennte ZUL/ABL-Volumenströme wenn verfügbar; fehlende Seite mit Legacy-Wert auffüllen.
        if (anlage != null && (anlage.DesignSupplyVdot_m3h > 0 || anlage.DesignExtractVdot_m3h > 0))
        {
            schema.SupplyVdot_m3h = anlage.DesignSupplyVdot_m3h > 0
                ? anlage.DesignSupplyVdot_m3h
                : vdot;
            schema.ExtractVdot_m3h = anlage.DesignExtractVdot_m3h > 0
                ? anlage.DesignExtractVdot_m3h
                : vdot;
        }
        else
        {
            schema.SupplyVdot_m3h = vdot;
            schema.ExtractVdot_m3h = vdot;
        }

        schema.StartAussenluft = (tAul is null || rhAul is null)
            ? null
            : Psychrometrics.StateFrom_TRh(tAul.Value, rhAul.Value, anlagenhoeheM);

        schema.StartAbluft = (tAbl is null || rhAbl is null)
            ? null
            : Psychrometrics.StateFrom_TRh(tAbl.Value, rhAbl.Value, anlagenhoeheM);

        // Schema rechnen (AUL/ABL → WRG → ZUL/FOL + Devices)
        schema.Recalculate();

        // Sicherstellen, dass neu erzeugte Auto-Zeilen den Volumenstrom ihrer Seite übernehmen –
        // Zuluft und Abluft getrennt. (Früher wurde hier der eine Gesamt-Volumenstrom auf beide
        // Seiten geschrieben und überschrieb den Abluft-Volumenstrom der Druckverlust-Tabelle.)
        schema.DuctLoss.ApplyDefaultVdot(schema.SupplySideVdot_m3h, schema.ExtractSideVdot_m3h);
    }
}
