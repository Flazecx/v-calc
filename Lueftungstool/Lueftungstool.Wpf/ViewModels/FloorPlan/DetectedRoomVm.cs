using CommunityToolkit.Mvvm.ComponentModel;
using Lueftungstool.Core.FloorPlan;
using System;
using System.Collections.Generic;

namespace Lueftungstool.Wpf.ViewModels.FloorPlan;

public partial class DetectedRoomVm : ObservableObject
{
    /// <summary>
    /// Ab dieser Konfidenz gilt eine Fläche als wahrscheinlicher Raum und wird im Review
    /// vorausgewählt. Darunter bleibt sie abgewählt, aber sichtbar – der Anwender kann sie
    /// bei Bedarf doch übernehmen.
    /// </summary>
    public const double SelectionThreshold = 0.5;

    [ObservableProperty] private string name;
    [ObservableProperty] private bool isSelected;

    public double AreaM2 { get; }
    public List<(double X, double Y)> Polygon { get; }

    /// <summary>Konfidenz der KI-Erkennung 0..1 (1.0 = ungewertet/manuell).</summary>
    public double Confidence { get; }

    /// <summary>Konfidenz in Prozent für die Anzeige.</summary>
    public int ConfidencePercent => (int)Math.Round(Confidence * 100.0);

    /// <summary>True, wenn die Fläche unsicher ist (vermutlich Hilfslinie/Möbel) und Prüfung braucht.</summary>
    public bool IsUncertain => Confidence < SelectionThreshold;

    public DetectedRoomVm(DetectedRoom room)
    {
        name = room.Name;
        AreaM2 = room.AreaM2;
        Polygon = room.Polygon;
        Confidence = room.Confidence;
        isSelected = room.Confidence >= SelectionThreshold;
    }
}
