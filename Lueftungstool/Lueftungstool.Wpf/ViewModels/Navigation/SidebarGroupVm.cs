using CommunityToolkit.Mvvm.ComponentModel;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Windows;

namespace Lueftungstool.Wpf.ViewModels.Navigation;

public partial class SidebarGroupVm : ObservableObject
{
    public string GroupLabel { get; }
    public ObservableCollection<SidebarItemVm> Items { get; }

    public Visibility GroupVisibility =>
        Items.Any(i => i.ItemVisibility == Visibility.Visible)
            ? Visibility.Visible
            : Visibility.Collapsed;

    public SidebarGroupVm(string groupLabel, params SidebarItemVm[] items)
    {
        GroupLabel = groupLabel;
        Items = new ObservableCollection<SidebarItemVm>(items);

        foreach (var item in Items)
            item.PropertyChanged += OnItemPropertyChanged;

        Items.CollectionChanged += OnItemsCollectionChanged;
    }

    private void OnItemPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SidebarItemVm.ItemVisibility))
            OnPropertyChanged(nameof(GroupVisibility));
    }

    private void OnItemsCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.OldItems != null)
            foreach (SidebarItemVm item in e.OldItems)
                item.PropertyChanged -= OnItemPropertyChanged;
        if (e.NewItems != null)
            foreach (SidebarItemVm item in e.NewItems)
                item.PropertyChanged += OnItemPropertyChanged;
        OnPropertyChanged(nameof(GroupVisibility));
    }
}
