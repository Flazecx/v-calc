using CommunityToolkit.Mvvm.ComponentModel;
using Lueftungstool.Core.Parsing;
using Lueftungstool.Core.Psychrometrics;
using Lueftungstool.Wpf.Models;

namespace Lueftungstool.Wpf.ViewModels;

/// <summary>
/// ViewModel für einfache Temperatur- / Feuchte-Eingaben und deren Umrechnung
/// (z.B. im Temperatur-Tab).
///
/// Methode Recalculate liest die vier definierten Luftpunkte (Sommer/Winter AUL/ABL)
/// und berechnet x, h und Taupunkt. Ergebnisse sind für UI-Anzeigen vorgesehen.
/// </summary>
public partial class TemperaturenViewModel : ObservableObject
{
    // Höhe kommt später aus Anlageninfo
    public double Anlagenhoehe_m { get; set; } = 0.0;

    public AirPointInput AulSommer { get; } = new("Sommer – Aussenluft");
    public AirPointInput AblSommer { get; } = new("Sommer – Abluft");
    public AirPointInput AulWinter { get; } = new("Winter – Aussenluft");
    public AirPointInput AblWinter { get; } = new("Winter – Abluft");

    /// <summary>
    /// Führt die Berechnung für alle vier Eingabepunkte durch.
    /// </summary>
    public void Recalculate()
    {
        RecalcPoint(AulSommer);
        RecalcPoint(AblSommer);
        RecalcPoint(AulWinter);
        RecalcPoint(AblWinter);
    }

    /// <summary>
    /// Hilfsfunktion: berechnet für einen Punkt x (g/kg), h (kJ/kg) und Td (°C).
    ///
    /// Erwartet gültige numerische Eingaben in p.TC (°C) und p.RhPercent (%).
    /// Falls unvollständig, wird eine Meldung gesetzt.
    /// </summary>
    private void RecalcPoint(AirPointInput p)
    {
        var t = Parse.DoubleOrNull(p.TC);
        var rh = Parse.DoubleOrNull(p.RhPercent);

        if (t is null || rh is null)
        {
            p.Result = "Eingang unvollständig";
            return;
        }

        var rhClamped = Parse.Clamp(rh.Value, 0, 100);

        var x = Psychrometrics.AbsoluteHumidity_gPerKg(t.Value, rhClamped, Anlagenhoehe_m);
        var h = Psychrometrics.Enthalpy_kJPerKg(t.Value, x);
        var td = Psychrometrics.DewPoint_C(t.Value, rhClamped);

        p.Result = $"x={x:0.0} g/kg | h={h:0.0} kJ/kg | Td={td:0.0} °C";
    }
}
