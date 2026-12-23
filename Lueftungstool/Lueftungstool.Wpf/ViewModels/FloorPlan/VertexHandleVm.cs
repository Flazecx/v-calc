using CommunityToolkit.Mvvm.ComponentModel;

namespace Lueftungstool.Wpf.ViewModels.FloorPlan;

/// <summary>
/// Ein ziehbarer Eckpunkt-Griff des ausgewählten Raums (Canvas-Koordinaten). Beim Verschieben
/// werden nur <see cref="X"/>/<see cref="Y"/> aktualisiert, damit der WPF-Maus-Capture während
/// des Ziehens erhalten bleibt (die Griff-Collection wird nicht neu aufgebaut).
/// </summary>
public partial class VertexHandleVm : ObservableObject
{
    public int Index { get; }

    [ObservableProperty] private double x;
    [ObservableProperty] private double y;

    public VertexHandleVm(int index, double x, double y)
    {
        Index = index;
        this.x = x;
        this.y = y;
    }
}
