using CommunityToolkit.Mvvm.ComponentModel;

namespace Lueftungstool.Wpf.ViewModels;

/// <summary>
/// Result of the hydraulic balancing calculation for one room branch (Strang).
/// </summary>
public partial class HydraulicBranchResult : ObservableObject
{
    /// <summary>Room name resolved from DisplayName</summary>
    [ObservableProperty] private string roomName = "";

    /// <summary>Medium: Zuluft or Abluft</summary>
    [ObservableProperty] private Medium medium;

    /// <summary>Sum of device pressure losses along the strand up to this room outlet [Pa]</summary>
    [ObservableProperty] private double dpStrang_Pa;

    /// <summary>Additional valve pressure drop needed for balancing [Pa]. 0 for the critical branch.</summary>
    [ObservableProperty] private double dpVentil_Pa;

    /// <summary>True if this is the critical branch (highest Δp, requires no additional valve)</summary>
    [ObservableProperty] private bool isCritical;
}
