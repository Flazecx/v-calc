using CommunityToolkit.Mvvm.ComponentModel;
using System;
using System.Collections.Generic;

namespace Lueftungstool.Wpf.ViewModels.FloorPlan;

public partial class RoomMappingVm : ObservableObject
{
    public double AreaM2 { get; }
    public List<(double X, double Y)> Polygon { get; }

    [ObservableProperty] private string finalName;
    [ObservableProperty] private string? selectedNutzung;
    [ObservableProperty] private bool willCreate = true;

    /// <summary>
    /// Personenzahl. <c>null</c> = nicht gesetzt → beim Anlegen wird automatisch geschätzt
    /// (Wizard-Pfad). Im KI-Pfad wird der Wert explizit gesetzt (auch 0 = "leer lassen").
    /// </summary>
    [ObservableProperty] private int? persons;

    /// <summary>Kurzer KI-Hinweis (z.B. Grundlage der Personenzahl). Nur Anzeige.</summary>
    [ObservableProperty] private string? aiNote;

    /// <summary>KI-Sicherheit 0..1. Nur Anzeige.</summary>
    [ObservableProperty] private double? confidence;

    /// <summary>True, wenn die gewählte Nutzung (noch) nicht in der Stammdaten-Library steht.</summary>
    [ObservableProperty] private bool isNewNutzung;

    /// <summary>
    /// Vorschau des Auslegungs-Volumenstroms [m³/h] für diese Zuordnung – über denselben
    /// Pfad wie ein real angelegter Raum (Library-Defaults + max(Hygiene, Wärme, Feuchte)).
    /// Wird neu berechnet, sobald Nutzung oder Personen geändert werden.
    /// </summary>
    [ObservableProperty] private double estimatedVdot_m3h;

    /// <summary>Massgebender Auslegungsfall der V̇-Vorschau (Hygiene / Wärme / Feuchte).</summary>
    [ObservableProperty] private string? vdotDriver;

    private Func<string?, double, int?, (double Vdot, string Driver)>? _vdotEstimator;

    public RoomMappingVm(DetectedRoomVm room, string? guessedNutzung)
    {
        finalName = room.Name;
        AreaM2 = room.AreaM2;
        Polygon = room.Polygon;
        selectedNutzung = guessedNutzung;
    }

    /// <summary>
    /// Hinterlegt die Volumenstrom-Schätzfunktion (liefert RoomsViewModel) und berechnet die
    /// Vorschau einmalig. Danach aktualisiert sie sich bei Nutzungs-/Personen-Änderung selbst.
    /// </summary>
    public void SetVdotEstimator(Func<string?, double, int?, (double Vdot, string Driver)> estimator)
    {
        _vdotEstimator = estimator;
        RecomputeVdot();
    }

    private void RecomputeVdot()
    {
        if (_vdotEstimator is null) return;
        var (vdot, driver) = _vdotEstimator(SelectedNutzung, AreaM2, Persons);
        EstimatedVdot_m3h = vdot;
        VdotDriver = driver;
    }

    partial void OnSelectedNutzungChanged(string? value) => RecomputeVdot();
    partial void OnPersonsChanged(int? value) => RecomputeVdot();
}
