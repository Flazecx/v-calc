using System;
using System.Globalization;
using System.Resources;
using System.Windows.Markup;

namespace Lueftungstool.Wpf.Localization;

/// <summary>
/// XAML Markup Extension for localized strings.
/// Usage: Text="{loc:Loc App_Title}"
/// </summary>
public class LocExtension : MarkupExtension
{
    public string Key { get; set; } = string.Empty;

    private static readonly ResourceManager ResourceManager =
        new ResourceManager("Lueftungstool.Wpf.Resources.Strings",
            typeof(LocExtension).Assembly);

    public LocExtension() { }
    public LocExtension(string key) => Key = key;

    public override object ProvideValue(IServiceProvider serviceProvider)
    {
        if (string.IsNullOrWhiteSpace(Key)) return string.Empty;
        return ResourceManager.GetString(Key, CultureInfo.CurrentUICulture) ?? $"!{Key}!";
    }
}
