using System;
using System.Linq;
using System.Windows;

namespace Lueftungstool.Wpf.Services;

public enum AppTheme { Light, Dark }

public interface IThemeService
{
    AppTheme CurrentTheme { get; }
    void Apply(AppTheme theme);
}

public class ThemeService : IThemeService
{
    public AppTheme CurrentTheme { get; private set; } = AppTheme.Light;

    public void Apply(AppTheme theme)
    {
        var dictUri = theme == AppTheme.Dark
            ? new Uri("/Lueftungstool.Wpf;component/Themes/DarkTheme.xaml",  UriKind.Relative)
            : new Uri("/Lueftungstool.Wpf;component/Themes/LightTheme.xaml", UriKind.Relative);

        var dict = new ResourceDictionary { Source = dictUri };

        var appRes  = Application.Current.Resources.MergedDictionaries;
        var existing = appRes.FirstOrDefault(
            d => d.Source != null && d.Source.OriginalString.Contains("Theme.xaml"));

        if (existing != null)
            appRes.Remove(existing);

        appRes.Add(dict);

        CurrentTheme = theme;
    }
}
