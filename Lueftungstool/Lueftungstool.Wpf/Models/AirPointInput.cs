using CommunityToolkit.Mvvm.ComponentModel;

namespace Lueftungstool.Wpf.Models;

public partial class AirPointInput : ObservableObject
{
    [ObservableProperty] private string? tC;
    [ObservableProperty] private string? rhPercent;

    [ObservableProperty] private string result = "—";

    public string Title { get; }

    public AirPointInput(string title)
    {
        Title = title;
    }
}
