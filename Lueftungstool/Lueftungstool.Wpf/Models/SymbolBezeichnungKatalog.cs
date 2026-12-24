using System;
using System.Collections.Generic;
using System.Linq;

namespace Lueftungstool.Wpf.Models;

/// <summary>Ein Eintrag des Bezeichnungs-Katalogs im Vorlagen-Popup.</summary>
public sealed record SymbolBezeichnung(string Name, ApparatTyp Typ);

/// <summary>
/// Vordefinierte Bezeichnungen für Vorlagen-Zeilen (Dropdown im Schema-Vorlagen-Popup).
/// Klassische Apparate tragen ihr internes Typ-Mapping — die Berechnung versteht sie.
/// WRG-/Fühler-Einträge und frei eingegebene eigene Bezeichnungen laufen als
/// generisches Gerät (rein visuell); ein Parameter-Schema pro Bezeichnung, damit
/// das System sie auswerten kann, ist als Folgefeature vorgesehen.
/// </summary>
public static class SymbolBezeichnungKatalog
{
    public static readonly IReadOnlyList<SymbolBezeichnung> Eintraege = new List<SymbolBezeichnung>
    {
        new("Ventilator", ApparatTyp.Ventilator),
        new("Lufterhitzer", ApparatTyp.Lufterhitzer),
        new("Luftkühler", ApparatTyp.Luftkuehler),
        new("Befeuchter", ApparatTyp.Befeuchter),
        new("Filter", ApparatTyp.Filter),
        new("Schalldämpfer", ApparatTyp.Schalldaempfer),
        new("Tropfenabscheider", ApparatTyp.Tropfenabscheider),
        new("Wetterschutzgitter", ApparatTyp.Wetterschutzgitter),
        new("Regenhut", ApparatTyp.Regenhut),
        new("Umluftklappe", ApparatTyp.Mischbox),
        new("Umluft-Abgriff", ApparatTyp.UmluftAbgriff),
        new("Kreuzstrom WRG", ApparatTyp.Geraet),
        new("Rotor WRG", ApparatTyp.Geraet),
        new("KVS WRG", ApparatTyp.Geraet),
        new("Temperaturfühler", ApparatTyp.Geraet),
        new("Temperaturwächter", ApparatTyp.Geraet),
    };

    /// <summary>Alle Katalog-Namen (Dropdown-Inhalt).</summary>
    public static IReadOnlyList<string> Namen { get; } = Eintraege.Select(e => e.Name).ToList();

    /// <summary>Interner Apparat-Typ zur Bezeichnung; unbekannte/eigene → generisches Gerät.</summary>
    public static ApparatTyp TypFor(string? bezeichnung)
        => Eintraege.FirstOrDefault(e =>
               string.Equals(e.Name, bezeichnung?.Trim(), StringComparison.OrdinalIgnoreCase))
           ?.Typ ?? ApparatTyp.Geraet;
}
