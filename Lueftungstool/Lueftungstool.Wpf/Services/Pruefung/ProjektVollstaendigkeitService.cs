using Lueftungstool.Wpf.Config;
using System.Collections.Generic;

namespace Lueftungstool.Wpf.Services.Pruefung;

/// <summary>
/// Ein Schritt der Projekt-Vollständigkeits-Checkliste (Workflow-Fortschritt).
/// </summary>
/// <param name="Label">Anzeigetext des Schritts.</param>
/// <param name="IsDone">True, wenn der Schritt erledigt ist.</param>
/// <param name="Hint">Optionaler Hinweis, was noch fehlt.</param>
/// <param name="NavTarget">Ziel-Subtab-Index (siehe <see cref="NavigationIndex"/>).</param>
/// <param name="AnlageIndex">
/// Wenn gesetzt: in diese Anlage (0-basiert) springen; sonst auf Projekt-Ebene.
/// </param>
public sealed record ChecklistStep(
    string Label,
    bool IsDone,
    string? Hint,
    int NavTarget,
    int? AnlageIndex);

/// <summary>Eingabewerte für die Vollständigkeits-Checkliste (WPF-frei, testbar).</summary>
public sealed record VollstaendigkeitInput(
    bool HasSachbearbeiter,
    bool HasStandort,
    int RoomCount,
    int RoomsIncomplete,
    int AnlagenCount,
    int FirstAnlageWithoutDevicesIndex, // -1 = alle Anlagen haben Geräte
    bool HasOpenErrors);

/// <summary>
/// Leitet aus dem Projektzustand eine geordnete Workflow-Checkliste ab.
/// Reine Funktion — wird im Dashboard-Cockpit und in Tests genutzt.
/// </summary>
public static class ProjektVollstaendigkeitService
{
    public static IReadOnlyList<ChecklistStep> Build(VollstaendigkeitInput input)
    {
        var steps = new List<ChecklistStep>
        {
            new(
                "Projektdaten erfasst",
                input.HasSachbearbeiter && input.HasStandort,
                input.HasSachbearbeiter && input.HasStandort
                    ? null
                    : "Sachbearbeiter und Standort angeben",
                NavigationIndex.Projekt_Projektdaten,
                null),

            new(
                "Räume angelegt",
                input.RoomCount > 0,
                input.RoomCount > 0 ? null : "Im Raumbuch mindestens einen Raum erfassen",
                NavigationIndex.Projekt_Raumbuch_Tab,
                null),

            new(
                "Räume vollständig (Nutzung & Fläche)",
                input.RoomCount > 0 && input.RoomsIncomplete == 0,
                input.RoomsIncomplete > 0
                    ? $"{input.RoomsIncomplete} Raum/Räume ohne Nutzung oder Fläche"
                    : (input.RoomCount == 0 ? "Noch keine Räume vorhanden" : null),
                NavigationIndex.Projekt_Raumbuch_Tab,
                null),

            new(
                "Anlage(n) angelegt",
                input.AnlagenCount > 0,
                input.AnlagenCount > 0 ? null : "In der Anlagenaufteilung eine Anlage hinzufügen",
                NavigationIndex.Projekt_Anlagenaufteilung,
                null),

            new(
                "Geräte in jeder Anlage",
                input.AnlagenCount > 0 && input.FirstAnlageWithoutDevicesIndex < 0,
                input.FirstAnlageWithoutDevicesIndex >= 0
                    ? "Mindestens eine Anlage hat noch keine Geräte"
                    : (input.AnlagenCount == 0 ? "Noch keine Anlage vorhanden" : null),
                NavigationIndex.Anlage_Schema,
                input.FirstAnlageWithoutDevicesIndex >= 0
                    ? input.FirstAnlageWithoutDevicesIndex
                    : null),

            new(
                "Keine offenen Fehler im Prüfbericht",
                !input.HasOpenErrors,
                input.HasOpenErrors ? "Es gibt offene Fehler im Prüfbericht" : null,
                NavigationIndex.Projekt_Pruefbericht,
                null),
        };

        return steps;
    }
}
