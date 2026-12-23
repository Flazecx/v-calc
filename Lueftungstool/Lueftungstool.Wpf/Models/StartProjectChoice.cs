namespace Lueftungstool.Wpf.Models;

/// <summary>Vom Startfenster gewählte Aktion.</summary>
public enum StartProjectAction
{
    /// <summary>Ohne Projekt starten (leeres Projekt, bisheriges Verhalten).</summary>
    StartEmpty,

    /// <summary>Neues Projekt mit den erfassten Projektdaten anlegen.</summary>
    NewProject,

    /// <summary>Bestehende Projektdatei öffnen (zuletzt verwendet oder Durchsuchen).</summary>
    OpenPath,

    /// <summary>Mitgeliefertes Beispielprojekt öffnen (Arbeitskopie).</summary>
    OpenSample,
}

/// <summary>Im Folgefenster „Neues Projekt" erfasste Projektdaten.</summary>
public sealed record NewProjectData(
    string ProjektName,
    string? Standort,
    string? Plz,
    string? Sachbearbeiter);

/// <summary>
/// Ergebnis des Startfensters. Wird nach dem Öffnen des MainWindow in
/// <c>App.ApplyStartChoice</c> auf das MainViewModel angewendet.
/// </summary>
public sealed record StartProjectChoice(
    StartProjectAction Action,
    string? Path = null,
    NewProjectData? NewProjectData = null);
