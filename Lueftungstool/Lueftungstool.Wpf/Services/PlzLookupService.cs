using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Persistence;

namespace Lueftungstool.Wpf.Services;

/// <summary>
/// Offline-Lookup PLZ → Ortsname und passender Standort aus den eigenen Klimadaten des Anwenders.
/// </summary>
public static class PlzLookupService
{
    private static readonly Dictionary<string, string> _lookup;

    // Aliase: PlzOrtData-Name → KlimaStation-Name (für Abweichungen)
    private static readonly Dictionary<string, string> _ortAlias = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Genève"]               = "Genf",
        ["Grand-Lancy"]          = "Genf",
        ["Petit-Lancy"]          = "Genf",
        ["Vernier"]              = "Genf",
        ["Meyrin"]               = "Genf",
        ["Le Lignon"]            = "Genf",
        ["Carouge"]              = "Genf",
        ["Plan-les-Ouates"]      = "Genf",
        ["Les Avanchets"]        = "Genf",
        ["Vésenaz"]              = "Genf",
        ["Prilly"]               = "Lausanne",
        ["Pully"]                = "Lausanne",
        ["Renens"]               = "Lausanne",
        ["Bussigny"]             = "Lausanne",
        ["Morges"]               = "Lausanne",
        ["Gland"]                = "Lausanne",
        ["Vevey"]                = "Lausanne",
        ["Montreux"]             = "Lausanne",
        ["Nyon"]                 = "Lausanne",
        ["Yverdon-les-Bains"]    = "Lausanne",
        ["Monthey"]              = "Sion",
        ["Martigny"]             = "Sion",
        ["Allschwil"]            = "Basel",
        ["Muttenz"]              = "Basel",
        ["Pratteln"]             = "Basel",
        ["Arlesheim"]            = "Basel",
        ["Reinach"]              = "Basel",
        ["Liestal"]              = "Basel",
        ["Köniz"]                = "Bern",
        ["Wabern"]               = "Bern",
        ["Muri b. Bern"]         = "Bern",
        ["Gümligen"]             = "Bern",
        ["Ittigen"]              = "Bern",
        ["Zollikofen"]           = "Bern",
        ["Bremgarten b. Bern"]   = "Bern",
        ["Burgdorf"]             = "Bern",
        ["Lyss"]                 = "Bern",
        ["Münsingen"]            = "Bern",
        ["Konolfingen"]          = "Bern",
        ["Murten"]               = "Fribourg",
        ["Le Locle"]             = "La Chaux-de-Fonds",
        ["Spiez"]                = "Thun",
        ["Grindelwald"]          = "Interlaken",
        ["Meiringen"]            = "Interlaken",
        ["Brig"]                 = "Visp",
        ["Naters"]               = "Visp",
        ["Zofingen"]             = "Aarau",
        ["Lenzburg"]             = "Aarau",
        ["Brugg"]                = "Aarau",
        ["Baden"]                = "Aarau",
        ["Wettingen"]            = "Aarau",
        ["Kriens"]               = "Luzern",
        ["Emmenbrücke"]          = "Luzern",
        ["Ebikon"]               = "Luzern",
        ["Horw"]                 = "Luzern",
        ["Sarnen"]               = "Luzern",
        ["Zug"]                  = "Luzern",
        ["Cham"]                 = "Luzern",
        ["Baar"]                 = "Luzern",
        ["Stans"]                = "Luzern",
        ["Schwyz"]               = "Luzern",
        ["Andermatt"]            = "Altdorf",
        ["Ascona"]               = "Locarno",
        ["Bellinzona"]           = "Locarno",
        ["Arosa"]                = "Chur",
        ["Ilanz"]                = "Chur",
        ["Disentis/Mustér"]      = "Disentis",
        ["Davos Dorf"]           = "Davos",
        ["Davos Platz"]          = "Davos",
        ["St. Moritz"]           = "Samedan",
        ["Pontresina"]           = "Samedan",
        ["Scuol"]                = "Samedan",
        ["Schlieren"]            = "Zürich",
        ["Dietikon"]             = "Zürich",
        ["Oberengstringen"]      = "Zürich",
        ["Unterengstringen"]     = "Zürich",
        ["Weiningen"]            = "Zürich",
        ["Regensdorf"]           = "Zürich",
        ["Glattbrugg"]           = "Zürich",
        ["Rümlang"]              = "Zürich",
        ["Dielsdorf"]            = "Zürich",
        ["Bülach"]               = "Zürich",
        ["Kloten"]               = "Zürich",
        ["Wallisellen"]          = "Zürich",
        ["Dietlikon"]            = "Zürich",
        ["Brüttisellen"]         = "Zürich",
        ["Effretikon"]           = "Zürich",
        ["Dübendorf"]            = "Zürich",
        ["Uster"]                = "Zürich",
        ["Wetzikon"]             = "Zürich",
        ["Küsnacht"]             = "Zürich",
        ["Thalwil"]              = "Zürich",
        ["Horgen"]               = "Zürich",
        ["Wädenswil"]            = "Zürich",
        ["Rapperswil-Jona"]      = "St. Gallen",
        ["Frauenfeld"]           = "Winterthur",
        ["Weinfelden"]           = "Winterthur",
        ["Amriswil"]             = "St. Gallen",
        ["Romanshorn"]           = "St. Gallen",
        ["Herisau"]              = "St. Gallen",
        ["Gossau"]               = "St. Gallen",
        ["Rorschach"]            = "St. Gallen",
        ["St. Margrethen"]       = "St. Gallen",
        ["Altstätten"]           = "St. Gallen",
        ["Buchs"]                = "St. Gallen",
        ["Wil"]                  = "St. Gallen",
        ["Appenzell"]            = "St. Gallen",
        ["Einsiedeln"]           = "Luzern",
        ["Frankfurt am Main"]    = "Frankfurt/Main",
        ["Freiburg im Breisgau"] = "Freiburg i. Br.",
    };

    // Fallback: PLZ-Präfix → Klimastation (wenn weder Ort noch Alias matchen)
    private static readonly (string Prefix, string Land, string Station)[] _plzPrefixMap =
    {
        // CH (4-stellig, 2-stelliger Präfix)
        ("10", "CH", "Lausanne"),  ("11", "CH", "Lausanne"),
        ("12", "CH", "Genf"),      ("13", "CH", "Lausanne"),
        ("14", "CH", "Lausanne"),   ("15", "CH", "Payerne"),
        ("17", "CH", "Fribourg"),   ("18", "CH", "Lausanne"),
        ("19", "CH", "Sion"),
        ("20", "CH", "Neuchâtel"), ("23", "CH", "La Chaux-de-Fonds"),
        ("24", "CH", "La Chaux-de-Fonds"), ("25", "CH", "Biel/Bienne"),
        ("26", "CH", "Biel/Bienne"),
        ("30", "CH", "Bern"),  ("31", "CH", "Bern"),  ("32", "CH", "Bern"),
        ("33", "CH", "Bern"),  ("34", "CH", "Bern"),  ("35", "CH", "Thun"),
        ("36", "CH", "Thun"),  ("37", "CH", "Interlaken"), ("38", "CH", "Interlaken"),
        ("39", "CH", "Visp"),
        ("40", "CH", "Basel"), ("41", "CH", "Basel"), ("42", "CH", "Basel"),
        ("43", "CH", "Basel"), ("44", "CH", "Basel"),
        ("45", "CH", "Olten"), ("46", "CH", "Olten"), ("47", "CH", "Olten"),
        ("48", "CH", "Aarau"),
        ("50", "CH", "Aarau"), ("51", "CH", "Aarau"), ("52", "CH", "Aarau"),
        ("53", "CH", "Aarau"), ("54", "CH", "Aarau"), ("55", "CH", "Aarau"),
        ("56", "CH", "Aarau"),
        ("60", "CH", "Luzern"), ("61", "CH", "Luzern"), ("62", "CH", "Luzern"),
        ("63", "CH", "Luzern"), ("64", "CH", "Altdorf"),
        ("65", "CH", "Locarno"), ("66", "CH", "Locarno"),
        ("69", "CH", "Lugano"),
        ("70", "CH", "Chur"), ("71", "CH", "Chur"), ("72", "CH", "Davos"),
        ("73", "CH", "Davos"), ("74", "CH", "Chur"), ("75", "CH", "Samedan"),
        ("80", "CH", "Zürich"), ("81", "CH", "Zürich"),
        ("82", "CH", "Schaffhausen"),
        ("83", "CH", "Zürich"), ("84", "CH", "Winterthur"),
        ("85", "CH", "Winterthur"),
        ("86", "CH", "Zürich"), ("87", "CH", "Zürich"),
        ("88", "CH", "Zürich"), ("89", "CH", "Zürich"),
        ("90", "CH", "St. Gallen"), ("91", "CH", "St. Gallen"),
        ("92", "CH", "St. Gallen"), ("93", "CH", "St. Gallen"),
        ("94", "CH", "St. Gallen"), ("95", "CH", "St. Gallen"),

        // DE (5-stellig, 2-stelliger Präfix)
        ("04", "DE", "Leipzig"),
        ("10", "DE", "Berlin"),  ("12", "DE", "Berlin"),  ("13", "DE", "Berlin"), ("14", "DE", "Berlin"),
        ("20", "DE", "Hamburg"), ("21", "DE", "Hamburg"), ("22", "DE", "Hamburg"),
        ("23", "DE", "Hamburg"), ("24", "DE", "Hamburg"), ("25", "DE", "Hamburg"),
        ("26", "DE", "Bremen"), ("27", "DE", "Bremen"), ("28", "DE", "Bremen"), ("29", "DE", "Bremen"),
        ("30", "DE", "Hannover"), ("31", "DE", "Hannover"), ("32", "DE", "Hannover"),
        ("33", "DE", "Hannover"), ("34", "DE", "Hannover"), ("35", "DE", "Frankfurt/Main"),
        ("36", "DE", "Frankfurt/Main"), ("37", "DE", "Hannover"),
        ("38", "DE", "Hannover"), ("39", "DE", "Hannover"),
        ("40", "DE", "Düsseldorf"), ("41", "DE", "Düsseldorf"), ("42", "DE", "Köln"),
        ("44", "DE", "Köln"), ("45", "DE", "Köln"), ("46", "DE", "Düsseldorf"),
        ("47", "DE", "Düsseldorf"), ("48", "DE", "Hannover"), ("49", "DE", "Hannover"),
        ("50", "DE", "Köln"), ("51", "DE", "Köln"), ("52", "DE", "Köln"),
        ("53", "DE", "Köln"), ("54", "DE", "Köln"), ("55", "DE", "Frankfurt/Main"),
        ("56", "DE", "Köln"),
        ("60", "DE", "Frankfurt/Main"), ("61", "DE", "Frankfurt/Main"),
        ("63", "DE", "Frankfurt/Main"), ("64", "DE", "Frankfurt/Main"),
        ("65", "DE", "Frankfurt/Main"),
        ("66", "DE", "Mannheim"), ("67", "DE", "Mannheim"), ("68", "DE", "Mannheim"),
        ("69", "DE", "Mannheim"),
        ("70", "DE", "Stuttgart"), ("71", "DE", "Stuttgart"), ("72", "DE", "Stuttgart"),
        ("73", "DE", "Stuttgart"), ("74", "DE", "Stuttgart"), ("75", "DE", "Karlsruhe"),
        ("76", "DE", "Karlsruhe"), ("77", "DE", "Freiburg i. Br."),
        ("78", "DE", "Konstanz"), ("79", "DE", "Freiburg i. Br."),
        ("80", "DE", "München"), ("81", "DE", "München"), ("82", "DE", "München"),
        ("83", "DE", "Rosenheim"), ("84", "DE", "München"), ("85", "DE", "München"),
        ("86", "DE", "Augsburg"), ("87", "DE", "Augsburg"),
        ("88", "DE", "Konstanz"), ("89", "DE", "Augsburg"),
        ("90", "DE", "Nürnberg"), ("91", "DE", "Nürnberg"),
        ("92", "DE", "Nürnberg"), ("93", "DE", "Nürnberg"),
        ("94", "DE", "Nürnberg"), ("95", "DE", "Nürnberg"),
        ("96", "DE", "Nürnberg"),
        ("97", "DE", "Würzburg"), ("98", "DE", "Würzburg"), ("99", "DE", "Würzburg"),

        // AT (4-stellig, 1-2-stelliger Präfix)
        ("10", "AT", "Wien"),  ("11", "AT", "Wien"),  ("12", "AT", "Wien"),  ("13", "AT", "Wien"),
        ("20", "AT", "Wien"),  ("21", "AT", "Wien"),  ("22", "AT", "Wien"),
        ("23", "AT", "Wien"),  ("24", "AT", "Wien"),  ("25", "AT", "Wien"),
        ("30", "AT", "Wien"),  ("31", "AT", "Wien"),  ("32", "AT", "Wien"),
        ("33", "AT", "Wien"),  ("34", "AT", "Wien"),  ("35", "AT", "Wien"),
        ("40", "AT", "Linz"),  ("41", "AT", "Linz"),  ("42", "AT", "Linz"),
        ("43", "AT", "Linz"),  ("44", "AT", "Linz"),  ("45", "AT", "Linz"),
        ("46", "AT", "Linz"),  ("47", "AT", "Linz"),  ("48", "AT", "Linz"),
        ("49", "AT", "Linz"),
        ("50", "AT", "Salzburg"), ("51", "AT", "Salzburg"), ("52", "AT", "Salzburg"),
        ("53", "AT", "Salzburg"), ("54", "AT", "Salzburg"), ("55", "AT", "Salzburg"),
        ("56", "AT", "Salzburg"),
        ("60", "AT", "Innsbruck"), ("61", "AT", "Innsbruck"), ("62", "AT", "Innsbruck"),
        ("63", "AT", "Innsbruck"), ("64", "AT", "Innsbruck"), ("65", "AT", "Innsbruck"),
        ("66", "AT", "Innsbruck"), ("67", "AT", "Innsbruck"),
        ("70", "AT", "Graz"),  ("71", "AT", "Graz"),  ("72", "AT", "Graz"),
        ("73", "AT", "Graz"),  ("74", "AT", "Graz"),  ("75", "AT", "Graz"),
        ("76", "AT", "Graz"),  ("77", "AT", "Graz"),  ("78", "AT", "Graz"),
        ("80", "AT", "Graz"),  ("81", "AT", "Graz"),  ("82", "AT", "Graz"),
        ("83", "AT", "Graz"),  ("84", "AT", "Graz"),  ("85", "AT", "Graz"),
        ("86", "AT", "Graz"),  ("87", "AT", "Graz"),  ("88", "AT", "Graz"),
        ("89", "AT", "Graz"),
        ("90", "AT", "Klagenfurt"), ("91", "AT", "Klagenfurt"), ("92", "AT", "Klagenfurt"),
        ("93", "AT", "Klagenfurt"), ("94", "AT", "Klagenfurt"), ("95", "AT", "Klagenfurt"),
        ("96", "AT", "Klagenfurt"), ("97", "AT", "Klagenfurt"), ("98", "AT", "Klagenfurt"),
        ("99", "AT", "Klagenfurt"),
    };

    static PlzLookupService()
    {
        _lookup = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var e in PlzOrtData.Alle)
            _lookup.TryAdd(e.Plz, e.Ort);
    }

    /// <summary>
    /// Ortsname zur PLZ, oder <c>null</c> falls unbekannt.
    /// </summary>
    public static string? Lookup(string? plz)
    {
        if (string.IsNullOrWhiteSpace(plz)) return null;
        return _lookup.TryGetValue(plz.Trim(), out var ort) ? ort : null;
    }

    /// <summary>
    /// Prüft ob die PLZ-Länge vollständig ist (4 für CH/AT, 5 für DE).
    /// </summary>
    public static bool IsCompletePlz(string? plz)
    {
        if (string.IsNullOrWhiteSpace(plz)) return false;
        var len = plz.Trim().Length;
        return len is 4 or 5;
    }

    /// <summary>
    /// Sucht in den eigenen Klimadaten des Anwenders den Standort, der zu Ort/PLZ passt.
    /// Ablauf: 1) Exakter Name, 2) Alias-Tabelle, 3) Enthält-Match, 4) PLZ-Präfix.
    /// Ohne hinterlegte Standorte gibt es keinen Treffer.
    /// </summary>
    public static KlimaStation? FindNearestStation(
        string? ort, string? plz, IReadOnlyList<KlimaStation>? eigeneStationen = null)
    {
        if (string.IsNullOrWhiteSpace(ort) && string.IsNullOrWhiteSpace(plz))
            return null;

        // Nur benannte Standorte: Ein leerer Name würde sonst auf jeden Ort passen
        var stations = (eigeneStationen ?? KlimadatenStore.LoadAll().Select(KlimaStation.FromDto).ToList())
            .Where(s => !string.IsNullOrWhiteSpace(s.Name))
            .ToList();
        if (stations.Count == 0) return null;

        var ortTrimmed = ort?.Trim() ?? "";

        if (ortTrimmed.Length > 0)
        {
            // 1) Exakter Name-Match (case-insensitive)
            var exact = stations.FirstOrDefault(s =>
                s.Name.Equals(ortTrimmed, StringComparison.OrdinalIgnoreCase));
            if (exact is not null) return exact;

            // 2) Alias-Tabelle
            if (_ortAlias.TryGetValue(ortTrimmed, out var aliasStation))
            {
                var byAlias = stations.FirstOrDefault(s =>
                    s.Name.Equals(aliasStation, StringComparison.OrdinalIgnoreCase));
                if (byAlias is not null) return byAlias;
            }

            // 3) Enthält-Match (z.B. "Davos Platz" enthält "Davos")
            var contains = stations.FirstOrDefault(s =>
                ortTrimmed.Contains(s.Name, StringComparison.OrdinalIgnoreCase));
            if (contains is not null) return contains;

            // Umgekehrt: Station-Name enthält Ort
            var reverseContains = stations.FirstOrDefault(s =>
                s.Name.Contains(ortTrimmed, StringComparison.OrdinalIgnoreCase));
            if (reverseContains is not null) return reverseContains;
        }

        // 4) PLZ-Präfix-Fallback
        if (!string.IsNullOrWhiteSpace(plz))
        {
            var p = plz.Trim();
            if (p.Length >= 2)
            {
                var prefix = p[..2];

                // Land aus PLZ-Länge ableiten
                string? plzLand = p.Length == 5 ? "DE" : null; // 4 Stellen = CH oder AT

                foreach (var (pfx, land, stName) in _plzPrefixMap)
                {
                    if (pfx != prefix) continue;
                    if (plzLand is not null && land != plzLand) continue;
                    // Bei 4-stellig: CH bevorzugen, dann AT
                    if (plzLand is null && land == "DE") continue;

                    var match = stations.FirstOrDefault(s =>
                        s.Name.Equals(stName, StringComparison.OrdinalIgnoreCase) && s.Land == land);
                    if (match is not null) return match;
                }

                // Bei 4-stelligen AT-Fallback (wenn CH nichts gefunden hat)
                if (plzLand is null)
                {
                    foreach (var (pfx, land, stName) in _plzPrefixMap)
                    {
                        if (pfx != prefix || land != "AT") continue;
                        var match = stations.FirstOrDefault(s =>
                            s.Name.Equals(stName, StringComparison.OrdinalIgnoreCase) && s.Land == land);
                        if (match is not null) return match;
                    }
                }
            }
        }

        return null;
    }
}
