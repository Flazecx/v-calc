using CommunityToolkit.Mvvm.ComponentModel;
using Lueftungstool.Core.FloorPlan;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace Lueftungstool.Wpf.ViewModels.FloorPlan;

public partial class GrundrissRoomVm : ObservableObject
{
    public string RoomId { get; set; } = "";

    [ObservableProperty] private string name;
    [ObservableProperty] private string? nutzung;
    [ObservableProperty] private bool isSelected;
    [ObservableProperty] private bool isHovered;

    /// <summary>Fläche [m²]. Editierbar, da das Korrigieren des Polygons sie verändert.</summary>
    [ObservableProperty] private double areaM2;

    public List<(double X, double Y)> RawPolygon { get; }

    /// <summary>Schwerpunkt in Rohkoordinaten; wird bei jeder Transformation neu bestimmt
    /// (das Polygon kann sich durch Vertex-Editing ändern).</summary>
    public (double X, double Y) RawCentroid { get; private set; }

    public PointCollection PolygonPoints { get; private set; } = new();
    public double LabelX { get; private set; }
    public double LabelY { get; private set; }

    public string ToolTipText => $"{Name}\n{AreaM2:F1} m²" +
        (Nutzung != null ? $"\n{Nutzung}" : "");

    public Brush FillBrush => GetFillBrush();

    partial void OnIsSelectedChanged(bool value) => OnPropertyChanged(nameof(FillBrush));
    partial void OnIsHoveredChanged(bool value) => OnPropertyChanged(nameof(FillBrush));
    partial void OnNutzungChanged(string? value) => OnPropertyChanged(nameof(FillBrush));
    partial void OnAreaM2Changed(double value) => OnPropertyChanged(nameof(ToolTipText));

    public GrundrissRoomVm(string name, double areaM2, List<(double X, double Y)> polygon)
    {
        this.name = name;
        this.areaM2 = areaM2;
        RawPolygon = polygon;
        RawCentroid = PolygonMath.ComputeCentroid(polygon);
    }

    public void UpdateTransformedPoints(double scale, double offsetX, double offsetY, double canvasH)
    {
        RawCentroid = PolygonMath.ComputeCentroid(RawPolygon);

        var pts = new PointCollection(RawPolygon.Count);
        double minX = double.MaxValue, minY = double.MaxValue;
        foreach (var (x, y) in RawPolygon)
        {
            if (x < minX) minX = x;
            if (y < minY) minY = y;
        }

        foreach (var (x, y) in RawPolygon)
        {
            pts.Add(new Point(
                (x - offsetX) * scale,
                canvasH - (y - offsetY) * scale));
        }
        PolygonPoints = pts;
        OnPropertyChanged(nameof(PolygonPoints));

        LabelX = (RawCentroid.X - offsetX) * scale;
        LabelY = canvasH - (RawCentroid.Y - offsetY) * scale;
        OnPropertyChanged(nameof(LabelX));
        OnPropertyChanged(nameof(LabelY));
    }

    private static readonly Dictionary<string, Color> NutzungColors = new()
    {
        ["Büro"] = Color.FromArgb(80, 51, 102, 153),
        ["Sitzungszimmer"] = Color.FromArgb(80, 153, 102, 51),
        ["WC/Sanitär"] = Color.FromArgb(80, 102, 153, 153),
        ["Küche"] = Color.FromArgb(80, 204, 153, 51),
        ["Archiv/Lager"] = Color.FromArgb(80, 153, 153, 102),
        ["Verkehrsfläche"] = Color.FromArgb(80, 180, 180, 150),
        ["Serverraum"] = Color.FromArgb(80, 153, 51, 102),
        ["Aufenthaltsraum"] = Color.FromArgb(80, 102, 153, 102),
    };

    private Brush GetFillBrush()
    {
        if (IsSelected)
            return new SolidColorBrush(Color.FromArgb(120, 33, 150, 243));

        if (IsHovered)
            return new SolidColorBrush(Color.FromArgb(100, 100, 181, 246));

        if (Nutzung != null && NutzungColors.TryGetValue(Nutzung, out var color))
            return new SolidColorBrush(color);

        return new SolidColorBrush(Color.FromArgb(50, 128, 128, 128));
    }
}
