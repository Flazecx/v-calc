using CommunityToolkit.Mvvm.ComponentModel;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace Lueftungstool.Wpf.ViewModels.FloorPlan;

/// <summary>
/// Kontroll-Ansicht für ein generiertes Raumbuch: Der Benutzer prüft/korrigiert Nutzung
/// und Personenzahl je Raum, bevor die Einträge übernommen werden. Wird sowohl vom lokalen
/// (tokenfreien) als auch vom KI-Pfad genutzt.
/// </summary>
public partial class RaumbuchReviewViewModel : ObservableObject
{
    public ObservableCollection<RoomMappingVm> RoomMappings { get; } = new();

    /// <summary>Nutzungs-Vorschläge für die Combo (Library + Vorschläge).</summary>
    public ObservableCollection<string> AvailableNutzungsarten { get; } = new();

    /// <summary>Überschrift/Quelle des Vorschlags (z.B. "lokal" oder "KI").</summary>
    [ObservableProperty] private string headerText = "Vorgeschlagenes Raumbuch";

    /// <summary>Verbleibendes KI-Kontingent (nur KI-Pfad), sonst null.</summary>
    [ObservableProperty] private int? remaining;

    /// <summary>Geschoss, das allen erzeugten Räumen zugewiesen wird.</summary>
    [ObservableProperty] private string geschoss = "";

    /// <summary>Geschosshöhe [m] für die Raumvolumen-Berechnung (V = Fläche × Höhe).</summary>
    [ObservableProperty] private double storeyHeightM = 3.0;

    /// <summary>Geschoss-Vorschläge für das Dropdown.</summary>
    public ObservableCollection<string> GeschossVorschlaege { get; } = new();

    public RaumbuchReviewViewModel(
        IEnumerable<RoomMappingVm> mappings,
        IEnumerable<string> availableNutzungen,
        string headerText,
        int? remaining,
        IEnumerable<string>? geschossVorschlaege = null,
        string? geschoss = null,
        double storeyHeightM = 3.0,
        Func<string?, double, int?, (double Vdot, string Driver)>? vdotEstimator = null)
    {
        foreach (var m in mappings)
        {
            if (vdotEstimator != null)
                m.SetVdotEstimator(vdotEstimator);
            RoomMappings.Add(m);
        }

        foreach (var n in availableNutzungen
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Distinct())
            AvailableNutzungsarten.Add(n);

        if (geschossVorschlaege != null)
            foreach (var g in geschossVorschlaege)
                GeschossVorschlaege.Add(g);

        HeaderText = headerText;
        Remaining = remaining;
        Geschoss = geschoss ?? "";
        StoreyHeightM = storeyHeightM;
    }

    public bool HasRemaining => Remaining.HasValue;

    public IReadOnlyList<RoomMappingVm> GetApprovedMappings() =>
        RoomMappings.Where(m => m.WillCreate).ToList();
}
