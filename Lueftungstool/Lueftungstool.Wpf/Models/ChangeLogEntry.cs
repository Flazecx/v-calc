using System;

namespace Lueftungstool.Wpf.Models;

/// <summary>
/// Ein Eintrag im projektbezogenen Änderungsprotokoll: wer hat wann in welchem Tab
/// was von welchem auf welchen Wert geändert.
/// <para>
/// Wird von <see cref="Services.ChangeLogService"/> erzeugt, im <c>.vcalc</c>-Projekt
/// persistiert (siehe <c>ChangeLogEntryDto</c>) und im Änderungsprotokoll-Dialog als
/// Tabelle angezeigt (Spalten: Name · Datum/Uhrzeit · Tab · Feld/Änderung · Wert alt · Wert neu).
/// </para>
/// </summary>
public sealed class ChangeLogEntry
{
    /// <summary>Anzeigename der Person, die die Änderung vorgenommen hat.</summary>
    public string User { get; init; } = string.Empty;

    /// <summary>Zeitpunkt der Änderung (lokale Zeit).</summary>
    public DateTime Timestamp { get; init; } = DateTime.Now;

    /// <summary>Tab/Bereich, in dem die Änderung erfolgte (z. B. "Projektdaten", "Komponenten").</summary>
    public string Tab { get; init; } = string.Empty;

    /// <summary>Betroffenes Feld / kurze Beschreibung der Änderung (z. B. "Projektname").</summary>
    public string Subject { get; init; } = string.Empty;

    /// <summary>Wert vor der Änderung. Leer/„—" wenn nicht anwendbar (z. B. Hinzufügen).</summary>
    public string OldValue { get; init; } = string.Empty;

    /// <summary>Wert nach der Änderung. Leer/„—" wenn nicht anwendbar (z. B. Entfernen).</summary>
    public string NewValue { get; init; } = string.Empty;

    /// <summary>„—" für leere Werte, sonst der Wert selbst — für die Tabellendarstellung.</summary>
    public string OldValueDisplay => string.IsNullOrWhiteSpace(OldValue) ? "—" : OldValue;

    /// <summary>„—" für leere Werte, sonst der Wert selbst — für die Tabellendarstellung.</summary>
    public string NewValueDisplay => string.IsNullOrWhiteSpace(NewValue) ? "—" : NewValue;
}
