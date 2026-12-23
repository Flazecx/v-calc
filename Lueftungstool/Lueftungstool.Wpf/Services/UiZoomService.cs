using System;
using System.Windows;
using System.Windows.Media;

namespace Lueftungstool.Wpf.Services;

/// <summary>
/// Globaler UI-Zoom (80–110 %) für kleine Laptop-Bildschirme: ein
/// LayoutTransform auf dem Wurzel-Visual jedes Fensters skaliert die komplette
/// Oberfläche geometrisch — der einzige Ansatz, der auch die vielen hartcodierten
/// FontSize-Werte konsistent mitnimmt. Neue Fenster (inkl. aller Dialoge) werden
/// über einen Klassen-Handler auf <see cref="FrameworkElement.LoadedEvent"/>
/// automatisch erfasst; persistiert wird der Wert in
/// <see cref="Settings.AppSettings.UiScale"/>.
/// </summary>
public static class UiZoomService
{
    public const double MinScale = 0.8;
    public const double MaxScale = 1.1;

    private static double _scale = 1.0;
    private static bool _initialized;

    /// <summary>Aktueller Zoomfaktor (1.0 = 100 %).</summary>
    public static double Scale => _scale;

    /// <summary>
    /// Einmalig beim App-Start aufrufen (nach dem Settings-Load): setzt den
    /// Startwert und registriert den Klassen-Handler für alle künftigen Fenster.
    /// </summary>
    public static void Initialize(double scale)
    {
        _scale = Clamp(scale);
        if (_initialized) return;
        _initialized = true;

        EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent,
            new RoutedEventHandler((sender, _) =>
            {
                if (sender is Window w) ApplyTo(w);
            }));
    }

    /// <summary>Setzt den Zoom und wendet ihn sofort auf alle offenen Fenster an.</summary>
    public static void SetScale(double scale)
    {
        _scale = Clamp(scale);
        if (Application.Current == null) return;
        foreach (Window w in Application.Current.Windows)
            ApplyTo(w);
    }

    private static void ApplyTo(Window window)
    {
        // Wurzel-Visual (bei DialogBase der Template-Border inkl. Header/Footer,
        // bei normalen Fenstern der Fenster-Border) — skaliert damit alles,
        // nicht nur Window.Content.
        if (VisualTreeHelper.GetChildrenCount(window) == 0) return;
        if (VisualTreeHelper.GetChild(window, 0) is not FrameworkElement root) return;

        root.LayoutTransform = Math.Abs(_scale - 1.0) < 0.001
            ? Transform.Identity
            : new ScaleTransform(_scale, _scale);
    }

    private static double Clamp(double value)
        => double.IsFinite(value) ? Math.Clamp(value, MinScale, MaxScale) : 1.0;
}
