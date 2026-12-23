using System;
using System.Collections.Generic;
using System.Linq;

namespace Lueftungstool.Core.PressureLoss;

/// <summary>Eine Stufe der Richtgeschwindigkeit: gilt bis zum genannten Volumenstrom.</summary>
/// <param name="BisVdotM3h">Obere Grenze des Volumenstroms in m³/h; die letzte Stufe gilt auch darüber.</param>
/// <param name="VMaxMps">Richtwert der Luftgeschwindigkeit in m/s.</param>
public sealed record VelocityStep(double BisVdotM3h, double VMaxMps);

/// <summary>
/// Richtgeschwindigkeiten in Luftleitungen, gestuft nach dem Volumenstrom. Die Stufen sind
/// Vorgaben des Anwenders; ohne eigene Vorgaben gelten die Startwerte. Die Startwerte sind
/// frei gewählte, runde Anhaltswerte und keiner Norm oder Richtlinie entnommen.
/// </summary>
public static class DuctVelocityGuide
{
    /// <summary>Startwerte, solange der Anwender keine eigenen Stufen hinterlegt hat.</summary>
    public static IReadOnlyList<VelocityStep> Startwerte { get; } = new[]
    {
        new VelocityStep(500, 2.5),
        new VelocityStep(2000, 3.5),
        new VelocityStep(5000, 4.5),
        new VelocityStep(10000, 5.5),
        new VelocityStep(double.PositiveInfinity, 6.0),
    };

    private static volatile IReadOnlyList<VelocityStep> _current = Startwerte;

    /// <summary>Aktuell geltende Stufen, aufsteigend nach Volumenstrom.</summary>
    public static IReadOnlyList<VelocityStep> Current => _current;

    /// <summary>
    /// Setzt die Stufen des Anwenders. Ungültige Zeilen (Geschwindigkeit oder Volumenstrom
    /// nicht positiv) fallen weg; null stellt die Startwerte wieder her. Eine leere Liste
    /// heisst «keine Vorgabe»: Es gibt dann keinen Richtwert.
    /// </summary>
    public static void Set(IEnumerable<VelocityStep>? steps)
    {
        if (steps is null)
        {
            _current = Startwerte;
            return;
        }

        _current = steps
            .Where(s => s.VMaxMps > 0 && s.BisVdotM3h > 0 && !double.IsNaN(s.BisVdotM3h))
            .OrderBy(s => s.BisVdotM3h)
            .ToArray();
    }

    /// <summary>Stellt die Startwerte wieder her.</summary>
    public static void Reset() => _current = Startwerte;

    /// <summary>
    /// Richtgeschwindigkeit für einen Volumenstrom: die erste Stufe, deren Grenze der
    /// Volumenstrom nicht überschreitet; über der letzten Grenze gilt die letzte Stufe.
    /// 0 = kein Richtwert hinterlegt.
    /// </summary>
    public static double VMaxMps(double vdotM3h)
    {
        var steps = _current;
        if (steps.Count == 0) return 0.0;

        foreach (var s in steps)
            if (vdotM3h <= s.BisVdotM3h) return s.VMaxMps;

        return steps[^1].VMaxMps;
    }
}
