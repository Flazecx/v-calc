using CommunityToolkit.Mvvm.ComponentModel;
using System.Windows;

namespace Lueftungstool.Wpf.ViewModels.Navigation;

public partial class SidebarItemVm : ObservableObject
{
    public string Label { get; }
    public string IconGlyph { get; }
    public string GroupKey { get; }
    public int SubTabIndex { get; }

    [ObservableProperty] private bool isSelected;
    [ObservableProperty] private Visibility itemVisibility = Visibility.Visible;

    public SidebarItemVm(string label, string iconGlyph, string groupKey, int subTabIndex)
    {
        Label = label;
        IconGlyph = iconGlyph;
        GroupKey = groupKey;
        SubTabIndex = subTabIndex;
    }
}
