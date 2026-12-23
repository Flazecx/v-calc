using CommunityToolkit.Mvvm.ComponentModel;
using System.Windows.Media;
using Lueftungstool.Wpf.Services.Schema;

namespace Lueftungstool.Wpf.ViewModels;

/// <summary>
/// Eine Signal-Linie eines Regelkreises im Schema-Overlay als orthogonaler (Manhattan-)Pfad:
/// absolute Canvas-Koordinaten, gerendert als Polyline (senkrecht ↔ Grundlinie ↔ Regler).
/// </summary>
public sealed class RegelkreisLink
{
    public PointCollection Points { get; init; } = new();
    public bool IstBegrenzer { get; init; }
}

/// <summary>Ein Regler-Knoten eines Regelkreises im Schema-Overlay.</summary>
/// <remarks>
/// Position ist beobachtbar, damit sie beim Verschieben IN-PLACE aktualisiert werden kann
/// (Knoten wird NICHT neu erzeugt → der Thumb behält die Maus-Capture und der Drag läuft
/// kontinuierlich statt nur 1 px pro Klick).
/// </remarks>
public sealed partial class RegelkreisViewModel : ObservableObject
{
    /// <summary>Stabiler Regelkreis-Schlüssel (für manuellen Verschiebe-Offset + Sollwert-Editor).</summary>
    public string Key { get; init; } = "";
    [ObservableProperty] private double reglerLeft;
    [ObservableProperty] private double reglerTop;
    [ObservableProperty] private string kuerzel = "";
    [ObservableProperty] private bool istBegrenzer;
    [ObservableProperty] private string tooltip = "";

    /// <summary>Regler-Symbol (Kasten mit Eingangs-Dreieck) für den Knoten.</summary>
    public HvacSymbolData ReglerSymbol => HvacSchemaSymbols.Regler();
}
