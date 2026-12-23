namespace Lueftungstool.Wpf.Models.Pruefung;

/// <summary>Schweregrad eines Prüfbericht-Eintrags.</summary>
public enum PruefSeverity
{
    Info,
    Warnung,
    Fehler,
}

/// <summary>Fachliche Kategorie eines Prüfbericht-Eintrags (bestimmt das Navigationsziel).</summary>
public enum PruefKategorie
{
    Kondensation,
    Schall,
    Msrl,
    Luftbilanz,
    Umluft,
    VolumenstromFallback,
    WrgFrost,
    Datenqualitaet,
    /// <summary>Energiebewertung (im Druckverlust-Bereich der Anlage).</summary>
    Energie,
}

/// <summary>
/// Ein einzelner Befund der zentralen Projektprüfung (Prüfbericht).
/// WPF-frei und ohne ViewModel-Verweis: Die Navigation löst <see cref="AnlageId"/>
/// erst zur Klickzeit gegen die aktuell offenen Anlagen-Tabs auf.
/// </summary>
/// <param name="Quelle">Anzeige-Quelle: Anlagen-Name oder "Projekt" / "Raumbuch".</param>
/// <param name="AnlageId">Stabile Anlagen-Kennung; null bei Projekt-/Raumbuch-Ebene.</param>
public sealed record ProjektPruefEintrag(
    PruefSeverity Severity,
    PruefKategorie Kategorie,
    string Quelle,
    string? AnlageId,
    string Titel,
    string Meldung);
