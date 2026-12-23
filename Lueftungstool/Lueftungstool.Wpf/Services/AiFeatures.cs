using System.Windows;

namespace Lueftungstool.Wpf.Services;

/// <summary>
/// Zentraler Schalter für alle KI-Funktionen (Funktionsbeschrieb ausformulieren,
/// Fragen zum Projekt, KI-Raumerkennung, AI-Assistent).
///
/// Die KI-Funktionen brauchen einen eigenen Proxy-Dienst, der die Anfragen an ein
/// Sprachmodell weiterreicht. Ohne konfigurierte Proxy-Adresse sind sie in der
/// Oberfläche ausgeblendet und es findet keine Netzwerkanfrage statt.
/// Aktivieren: Umgebungsvariable <c>VCALC_AI_PROXY_URL</c> auf die Adresse des
/// eigenen Proxys setzen.
/// </summary>
public static class AiFeatures
{
    public const string ProxyUrlEnvVar = "VCALC_AI_PROXY_URL";

    /// <summary>Konfigurierte Proxy-Adresse oder <c>null</c>, wenn keine gesetzt ist.</summary>
    public static string? ProxyUrl
    {
        get
        {
            var url = Environment.GetEnvironmentVariable(ProxyUrlEnvVar);
            return string.IsNullOrWhiteSpace(url) ? null : url.Trim();
        }
    }

    /// <summary>True, wenn ein Proxy konfiguriert ist und die KI-Funktionen angeboten werden.</summary>
    public static bool IsEnabled => ProxyUrl is not null;

    /// <summary>Für XAML: sichtbar nur bei aktivierten KI-Funktionen.</summary>
    public static Visibility Visibility => IsEnabled ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Meldung für Aufrufer, wenn eine KI-Funktion ohne Proxy angestossen wird.</summary>
    public const string DisabledMessage =
        "Die KI-Funktionen sind nicht aktiviert (keine Proxy-Adresse konfiguriert).";
}
