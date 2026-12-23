using System;

namespace Lueftungstool.Wpf.Services;

/// <summary>Antwort auf die Frage, was mit ungespeicherten Änderungen geschehen soll.</summary>
public enum UngespeichertEntscheid
{
    /// <summary>Erst speichern, dann fortfahren.</summary>
    Speichern,

    /// <summary>Die Änderungen verwerfen und fortfahren.</summary>
    Verwerfen,

    /// <summary>Beim Projekt bleiben.</summary>
    Abbrechen,
}

/// <summary>
/// Merkt sich den zuletzt gespeicherten Projektstand und klärt, bevor ein Projekt ersetzt oder
/// das Programm beendet wird, was mit seither gemachten Änderungen geschehen soll.
/// </summary>
/// <remarks>
/// Verglichen wird der Inhalt, nicht ein Merker, den jede Eingabe einzeln setzen müsste: Ein
/// vergessener Merker hiesse verlorene Arbeit ohne Rückfrage. Lässt sich der Stand nicht
/// bestimmen, wird gefragt – eine Rückfrage zu viel schadet nicht, eine zu wenig schon.
/// </remarks>
public sealed class ProjektAenderungsWaechter
{
    private string? _gespeichert;

    /// <summary>Der übergebene Stand ist gespeichert (nach Laden, Speichern, neuem Projekt).</summary>
    public void MerkeGespeichert(string abbild) => _gespeichert = abbild;

    /// <summary>
    /// Der Stand liegt in keiner Datei des Anwenders – etwa nach dem Wiederherstellen einer
    /// automatischen Sicherung.
    /// </summary>
    public void MerkeUngespeichert() => _gespeichert = null;

    /// <summary>True, wenn <paramref name="abbild"/> vom gespeicherten Stand abweicht.</summary>
    public bool HatAenderungen(string abbild)
        => _gespeichert is null || !string.Equals(_gespeichert, abbild, StringComparison.Ordinal);

    /// <summary>
    /// Klärt ungespeicherte Änderungen. Ohne Änderungen wird nicht gefragt.
    /// </summary>
    /// <param name="abbild">Liefert den aktuellen Projektstand.</param>
    /// <param name="frage">Fragt den Anwender; wird nur bei Änderungen aufgerufen.</param>
    /// <param name="speichern">Speichert das Projekt; false, wenn das nicht gelang oder abgebrochen wurde.</param>
    /// <returns>True, wenn fortgefahren werden darf; false, wenn das Projekt offen bleiben soll.</returns>
    public bool DarfFortfahren(Func<string> abbild, Func<UngespeichertEntscheid> frage, Func<bool> speichern)
    {
        bool geaendert;
        try
        {
            geaendert = HatAenderungen(abbild());
        }
        catch (Exception)
        {
            geaendert = true;
        }

        if (!geaendert) return true;

        return frage() switch
        {
            UngespeichertEntscheid.Speichern => speichern(),
            UngespeichertEntscheid.Verwerfen => true,
            _ => false,
        };
    }
}
