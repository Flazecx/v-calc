using System.Linq;
using System.Windows;

namespace Lueftungstool.Wpf.Utilities;

/// <summary>
/// Hilfsmethoden zum sicheren Ermitteln des Hauptfensters.
/// <para>
/// <c>Application.Current.MainWindow</c> kann bei modalen Dialogen
/// (<see cref="Window.ShowDialog"/>) auf den Dialog statt auf das echte
/// Hauptfenster zeigen. Diese Klasse durchsucht stattdessen
/// <see cref="Application.Current"/> .<see cref="Application.Windows"/>.
/// </para>
/// </summary>
public static class WindowHelper
{
    /// <summary>
    /// Gibt das echte <see cref="MainWindow"/> zurück, indem
    /// <see cref="Application.Windows"/> nach dem Typ durchsucht wird.
    /// Fällt auf <see cref="Application.Current.MainWindow"/> zurück,
    /// falls kein Treffer gefunden wird.
    /// </summary>
    public static Window? FindMainWindow()
    {
        return Application.Current?.Windows
                   .OfType<MainWindow>()
                   .FirstOrDefault()
               ?? Application.Current?.MainWindow;
    }
}
