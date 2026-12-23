using System;
using System.Collections.Generic;

namespace Lueftungstool.Core.Domain.Tender;

/// <summary>
/// Titel der BKP-Kapitel für Ausschreibung und Bericht. Das Programm bringt einen Vorschlag
/// mit (eigene Kurztitel für die Gliederung einer Lüftungsanlage); der Anwender kann ihn unter
/// «Eigene Vorgaben» ändern, ergänzen oder leeren. Ohne Titel steht nur die Nummer.
/// </summary>
public static class TenderBkpTitles
{
    /// <summary>Vorschlag des Programms, in der Reihenfolge der Nummern.</summary>
    public static IReadOnlyList<(string Code, string Title)> Vorschlag { get; } = new[]
    {
        ("244",   "Lufttechnische Anlagen"),
        ("244.0", "Apparate"),
        ("244.1", "Kanäle und Leitungen"),
        ("244.2", "Armaturen und Instrumente"),
        ("244.3", "Regelung"),
        ("244.4", "Schaltgerätekombinationen"),
        ("244.5", "Transport und Montage"),
        ("244.6", "Dämmungen"),
        ("244.7", "Unternehmerdienstleistungen"),
    };

    private static IReadOnlyDictionary<string, string> _titel = AlsVerzeichnis(Vorschlag);

    /// <summary>
    /// Setzt die Titel des Anwenders in Kraft. <c>null</c> = Vorschlag des Programms; eine leere
    /// Liste = bewusst keine Titel. Bei doppelter Nummer gilt der spätere Eintrag.
    /// </summary>
    public static void Set(IEnumerable<(string Code, string Title)>? eigene)
        => _titel = AlsVerzeichnis(eigene ?? Vorschlag);

    public static string GetTitle(string? bkpCode)
    {
        var code = bkpCode?.Trim();
        if (string.IsNullOrEmpty(code)) return "Ohne BKP-Zuordnung";

        return _titel.TryGetValue(code, out var titel) ? titel : $"BKP {code}";
    }

    private static IReadOnlyDictionary<string, string> AlsVerzeichnis(IEnumerable<(string Code, string Title)> eintraege)
    {
        var verzeichnis = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (code, title) in eintraege)
        {
            var c = code?.Trim();
            var t = title?.Trim();
            if (string.IsNullOrEmpty(c) || string.IsNullOrEmpty(t)) continue;
            verzeichnis[c] = t;
        }
        return verzeichnis;
    }
}
