using System;
using System.Collections.ObjectModel;
using Lueftungstool.Wpf.Models;

namespace Lueftungstool.Wpf.Services;

/// <summary>
/// Projektbezogenes Änderungsprotokoll (Issue #432). Sammelt strukturierte
/// Änderungseinträge (wer/wann/wo/was: alt→neu) für das aktuell geöffnete Projekt.
/// <para>
/// Die Einträge werden im <c>.vcalc</c>-Projekt persistiert (max. <see cref="MaxEntries"/>
/// Einträge) und im Änderungsprotokoll-Dialog angezeigt. Der Dienst ist ein prozessweiter
/// Singleton (<see cref="Instance"/>) analog zu <see cref="AppNotificationService"/>, damit
/// Bearbeitungspunkte tief im ViewModel-Baum ohne Konstruktor-Injection protokollieren können.
/// </para>
/// <para>
/// Benutzer und Tab werden nicht pro Aufruf durchgereicht, sondern zentral über
/// <see cref="CurrentUserProvider"/> / <see cref="CurrentTabProvider"/> gestellt (vom
/// MainViewModel gesetzt). <see cref="Record"/> braucht daher nur Subject + alt + neu.
/// </para>
/// </summary>
public sealed class ChangeLogService
{
    /// <summary>Maximale Anzahl Einträge (die ältesten werden verworfen).</summary>
    public const int MaxEntries = 200;

    /// <summary>
    /// Zeitfenster, in dem aufeinanderfolgende Änderungen desselben Feldes (gleicher
    /// Benutzer/Tab/Subject) zu einem Eintrag zusammengefasst werden. Fängt Tippen in
    /// PropertyChanged-gebundenen Textfeldern ab, damit nicht jeder Tastendruck eine
    /// eigene Zeile erzeugt — der Eintrag behält den Ursprungswert und zeigt den Endwert.
    /// </summary>
    private static readonly TimeSpan CoalesceWindow = TimeSpan.FromSeconds(30);

    /// <summary>Prozessweiter Singleton.</summary>
    public static readonly ChangeLogService Instance = new();

    /// <summary>
    /// Einträge des aktuell geladenen Projekts, neueste zuerst (Index 0),
    /// auf <see cref="MaxEntries"/> begrenzt.
    /// </summary>
    public ObservableCollection<ChangeLogEntry> Entries { get; } = new();

    /// <summary>Liefert den aktuellen Benutzernamen (vom MainViewModel gesetzt).</summary>
    public Func<string>? CurrentUserProvider { get; set; }

    /// <summary>Liefert den aktuell aktiven Tab/Bereich (vom MainViewModel gesetzt).</summary>
    public Func<string>? CurrentTabProvider { get; set; }

    private int _suppressDepth;

    /// <summary>
    /// Beginnt eine Unterdrückungs-Phase. Während aktiv werden alle <see cref="Record"/>-
    /// Aufrufe verworfen. Für Projekt-Load/Reset verwenden, damit das erneute Anwenden
    /// gespeicherter Werte keine Schein-Änderungen protokolliert. Scopes nisten.
    /// </summary>
    public void BeginSuppress() => _suppressDepth++;

    /// <summary>Beendet eine Unterdrückungs-Phase.</summary>
    public void EndSuppress()
    {
        if (_suppressDepth > 0) _suppressDepth--;
    }

    /// <summary>Ob aktuell unterdrückt wird (z. B. während Projekt-Load).</summary>
    public bool IsSuppressed => _suppressDepth > 0;

    /// <summary>
    /// Protokolliert eine Änderung. Benutzer und Zeitpunkt werden automatisch gestempelt;
    /// der Tab wird aus <paramref name="tab"/> (falls angegeben) oder
    /// <see cref="CurrentTabProvider"/> abgeleitet.
    /// </summary>
    /// <param name="subject">Betroffenes Feld / kurze Beschreibung (z. B. "Projektname").</param>
    /// <param name="oldValue">Wert vorher (null/leer → „—").</param>
    /// <param name="newValue">Wert nachher (null/leer → „—").</param>
    /// <param name="tab">Optionaler Tab-Name; überschreibt den <see cref="CurrentTabProvider"/>.</param>
    public void Record(string subject, string? oldValue, string? newValue, string? tab = null)
    {
        if (_suppressDepth > 0) return;
        if (string.IsNullOrWhiteSpace(subject)) return;

        var now      = DateTime.Now;
        var user     = SafeInvoke(CurrentUserProvider);
        var tabName  = !string.IsNullOrWhiteSpace(tab) ? tab!.Trim() : SafeInvoke(CurrentTabProvider);
        var subj     = subject.Trim();
        var newVal   = newValue?.Trim() ?? string.Empty;

        // Coalescing: derselbe Benutzer editiert dasselbe Feld erneut innerhalb des
        // Zeitfensters → letzten Eintrag ersetzen, Ursprungswert behalten, Endwert aktualisieren.
        if (Entries.Count > 0)
        {
            var last = Entries[0];
            if (last.Subject == subj && last.Tab == tabName && last.User == user
                && (now - last.Timestamp) <= CoalesceWindow)
            {
                // Zurück auf den Ursprungswert: unter dem Strich hat sich nichts geändert,
                // der Eintrag entfällt (sonst stünde «A → A» im Protokoll).
                if (string.Equals(last.OldValue, newVal, StringComparison.Ordinal))
                {
                    Entries.RemoveAt(0);
                    return;
                }

                Entries[0] = new ChangeLogEntry
                {
                    User      = user,
                    Timestamp = now,
                    Tab       = tabName,
                    Subject   = subj,
                    OldValue  = last.OldValue,   // Ursprungswert erhalten
                    NewValue  = newVal,
                };
                return;
            }
        }

        var oldVal = oldValue?.Trim() ?? string.Empty;

        // Gleicher Alt- und Neuwert ist keine Änderung.
        if (string.Equals(oldVal, newVal, StringComparison.Ordinal)) return;

        Entries.Insert(0, new ChangeLogEntry
        {
            User      = user,
            Timestamp = now,
            Tab       = tabName,
            Subject   = subj,
            OldValue  = oldVal,
            NewValue  = newVal,
        });

        while (Entries.Count > MaxEntries)
            Entries.RemoveAt(Entries.Count - 1);
    }

    /// <summary>Fügt einen bereits fertigen Eintrag am Ende an (für das Laden aus dem Projekt).</summary>
    public void AddLoaded(ChangeLogEntry entry)
    {
        Entries.Add(entry);
        while (Entries.Count > MaxEntries)
            Entries.RemoveAt(Entries.Count - 1);
    }

    /// <summary>Leert das Protokoll (neues Projekt / Reset).</summary>
    public void Clear() => Entries.Clear();

    private static string SafeInvoke(Func<string>? provider)
    {
        try { return provider?.Invoke()?.Trim() ?? string.Empty; }
        catch { return string.Empty; }
    }
}
