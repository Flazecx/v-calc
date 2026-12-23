using System.Globalization;
using System.Threading;

namespace Lueftungstool.Wpf.Localization;

/// <summary>
/// Service for switching the application UI language at startup.
/// A restart is required to fully apply language changes.
/// </summary>
public static class LocalizationService
{
    /// <summary>
    /// Applies the given language code to the current thread.
    /// </summary>
    /// <param name="language">"system", "de", or "en"</param>
    public static void Apply(string language)
    {
        var culture = language switch
        {
            "de" => new CultureInfo("de-DE"),
            "en" => new CultureInfo("en-US"),
            _    => CultureInfo.CurrentUICulture
        };

        Thread.CurrentThread.CurrentUICulture = culture;
        Thread.CurrentThread.CurrentCulture   = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        CultureInfo.DefaultThreadCurrentCulture   = culture;
    }
}
