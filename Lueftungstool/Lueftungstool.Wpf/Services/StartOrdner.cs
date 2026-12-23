using System.IO;
using Lueftungstool.Wpf.Settings;
using Microsoft.Win32;

namespace Lueftungstool.Wpf.Services;

/// <summary>
/// Startordner der Dateidialoge aus den Einstellungen («Standard-Projektverzeichnis» und
/// «Standard-Exportverzeichnis»).
/// <para>
/// Die beiden Ordner gelten nur, solange das Projekt noch keinen eigenen Ort hat. Ein
/// gespeichertes Projekt soll seine Dateien nicht in einen fremden Ordner lenken: Dort bleibt es
/// beim Ordner, den Windows sich zuletzt gemerkt hat. Der Ordner ist immer nur ein Vorschlag –
/// im Dialog lässt sich jeder andere wählen.
/// </para>
/// </summary>
public static class StartOrdner
{
    /// <summary>Pfad der geöffneten Projektdatei; leer, solange das Projekt nicht gespeichert ist.</summary>
    public static string? ProjektPfad { get; set; }

    /// <summary>Dialoge zum Öffnen und Speichern von Projekten.</summary>
    public static void FuerProjekt(FileDialog dialog)
        => Setze(dialog, SettingsService.Load().DefaultProjectDirectory);

    /// <summary>Dialoge, die etwas aus dem Projekt ausgeben (PDF, DXF, Excel …).</summary>
    public static void FuerExport(FileDialog dialog)
        => Setze(dialog, SettingsService.Load().DefaultExportDirectory);

    /// <summary>
    /// Das Standard-Exportverzeichnis, wenn es gilt; sonst <paramref name="ersatz"/>. Für Ziele,
    /// die schon vor dem Dialog einen Vorschlag brauchen.
    /// </summary>
    public static string ExportOrdnerOder(string ersatz)
        => Waehle(ProjektPfad, SettingsService.Load().DefaultExportDirectory, Directory.Exists) ?? ersatz;

    private static void Setze(FileDialog dialog, string? standardOrdner)
    {
        var ordner = Waehle(ProjektPfad, standardOrdner, Directory.Exists);
        if (ordner is not null)
            dialog.InitialDirectory = ordner;
    }

    /// <summary>
    /// Der Ordner, in dem ein Dialog starten soll – oder <c>null</c>: Dann entscheidet Windows.
    /// </summary>
    /// <param name="projektPfad">Pfad der Projektdatei; leer, solange das Projekt nicht gespeichert ist.</param>
    /// <param name="standardOrdner">Der Ordner aus den Einstellungen.</param>
    /// <param name="ordnerVorhanden">Prüft, ob es den Ordner gibt.</param>
    internal static string? Waehle(string? projektPfad, string? standardOrdner, Func<string, bool> ordnerVorhanden)
    {
        if (!string.IsNullOrWhiteSpace(projektPfad))
            return null;

        var ordner = standardOrdner?.Trim();
        if (string.IsNullOrEmpty(ordner))
            return null;

        return ordnerVorhanden(ordner) ? ordner : null;
    }
}
