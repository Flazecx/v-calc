using Lueftungstool.Wpf.Models;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Lueftungstool.Wpf.Views;

public partial class WrgSymbolView : UserControl
{
    public WrgSymbolView()
    {
        InitializeComponent();
    }

    // WrgTyp
    public static readonly DependencyProperty WrgTypProperty =
        DependencyProperty.Register(
            nameof(WrgTyp),
            typeof(WrgTyp),
            typeof(WrgSymbolView),
            new PropertyMetadata(WrgTyp.Plattentauscher));

    public WrgTyp WrgTyp
    {
        get => (WrgTyp)GetValue(WrgTypProperty);
        set => SetValue(WrgTypProperty, value);
    }

    // BottomText
    public static readonly DependencyProperty BottomTextProperty =
        DependencyProperty.Register(
            nameof(BottomText),
            typeof(string),
            typeof(WrgSymbolView),
            new PropertyMetadata(string.Empty));

    public string BottomText
    {
        get => (string)GetValue(BottomTextProperty);
        set => SetValue(BottomTextProperty, value);
    }
}
