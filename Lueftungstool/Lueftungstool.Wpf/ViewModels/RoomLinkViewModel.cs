using CommunityToolkit.Mvvm.ComponentModel;
using Lueftungstool.Wpf.Models;

namespace Lueftungstool.Wpf.ViewModels;

/// <summary>
/// Represents a single room connection symbol placed on the schema canvas.
/// Volumenstrom is intentionally not stored here – it is read live from the room book via RoomId.
/// </summary>
public partial class RoomLinkViewModel : ObservableObject
{
    /// <summary>Stable unique identifier (survives session reload).</summary>
    public string Id { get; }

    /// <summary>Reference to the room in the room book.</summary>
    [ObservableProperty] private string roomId = "";

    /// <summary>Air stream direction of this connection (Zuluft or Abluft).</summary>
    [ObservableProperty] private Medium medium = Medium.Zuluft;

    /// <summary>Horizontal position on the schema canvas.</summary>
    [ObservableProperty] private double x;

    /// <summary>Vertical position on the schema canvas (set via snap-to-track, not persisted).</summary>
    [ObservableProperty] private double y;

    /// <summary>Display name resolved externally (injected by SchemaViewModel or MainViewModel).</summary>
    [ObservableProperty] private string displayName = "(Raum)";

    public RoomLinkViewModel(string id)
    {
        Id = id;
    }
}
