using Lueftungstool.Wpf.ViewModels.Navigation;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Lueftungstool.Wpf.Controls;

public partial class SidebarNavigation : UserControl
{
    public static readonly DependencyProperty GroupsProperty =
        DependencyProperty.Register(
            nameof(Groups),
            typeof(IEnumerable<SidebarGroupVm>),
            typeof(SidebarNavigation),
            new PropertyMetadata(null));

    public IEnumerable<SidebarGroupVm>? Groups
    {
        get => (IEnumerable<SidebarGroupVm>?)GetValue(GroupsProperty);
        set => SetValue(GroupsProperty, value);
    }

    public static readonly DependencyProperty SelectedItemProperty =
        DependencyProperty.Register(
            nameof(SelectedItem),
            typeof(SidebarItemVm),
            typeof(SidebarNavigation),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

    public SidebarItemVm? SelectedItem
    {
        get => (SidebarItemVm?)GetValue(SelectedItemProperty);
        set => SetValue(SelectedItemProperty, value);
    }

    public static readonly DependencyProperty IsExpandedProperty =
        DependencyProperty.Register(
            nameof(IsExpanded),
            typeof(bool),
            typeof(SidebarNavigation),
            new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnIsExpandedChanged));

    public bool IsExpanded
    {
        get => (bool)GetValue(IsExpandedProperty);
        set => SetValue(IsExpandedProperty, value);
    }

    private static void OnIsExpandedChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is SidebarNavigation sidebar)
            sidebar.Width = (bool)e.NewValue ? 220 : 48;
    }

    public SidebarNavigation()
    {
        InitializeComponent();
        Width = 220;
    }

    private void OnToggleCollapse(object sender, RoutedEventArgs e)
    {
        IsExpanded = !IsExpanded;
    }

    private void OnItemClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.Tag is SidebarItemVm item)
            SelectedItem = item;
    }
}
