using System.Text.RegularExpressions;

namespace Lueftungstool.Core.FloorPlan;

public static class NutzungGuesser
{
    private static readonly (Regex Pattern, string Nutzung)[] Rules =
    {
        (new Regex(@"(?i)(büro|buero|office)", RegexOptions.Compiled), "Büro"),
        (new Regex(@"(?i)(sitzung|besprechung|konferenz|meeting)", RegexOptions.Compiled), "Sitzungszimmer"),
        (new Regex(@"(?i)(wc|toilette|sanitär|sanitaer|nasszelle)", RegexOptions.Compiled), "WC/Sanitär"),
        (new Regex(@"(?i)(küche|kueche|teeküche|teekueche)", RegexOptions.Compiled), "Küche"),
        (new Regex(@"(?i)(archiv|lager|abstellraum|abstell)", RegexOptions.Compiled), "Archiv/Lager"),
        (new Regex(@"(?i)(gang|korridor|flur|verkehr)", RegexOptions.Compiled), "Verkehrsfläche"),
        (new Regex(@"(?i)(server|technik|edv|it[-\s]?raum)", RegexOptions.Compiled), "Serverraum"),
        (new Regex(@"(?i)(aufenthalt|pause|sozial)", RegexOptions.Compiled), "Aufenthaltsraum"),
        (new Regex(@"(?i)(garderobe|umkleide)", RegexOptions.Compiled), "Garderobe"),
        (new Regex(@"(?i)(schulung|seminar|training)", RegexOptions.Compiled), "Schulungsraum"),
        (new Regex(@"(?i)(empfang|rezeption|foyer|lobby)", RegexOptions.Compiled), "Empfang"),
        (new Regex(@"(?i)(labor)", RegexOptions.Compiled), "Labor"),
        (new Regex(@"(?i)(drucke?r?|kopier)", RegexOptions.Compiled), "Druckerraum"),
        (new Regex(@"(?i)(treppe|stieg)", RegexOptions.Compiled), "Treppenhaus"),
        (new Regex(@"(?i)(lift|aufzug|elevator)", RegexOptions.Compiled), "Aufzug"),
        (new Regex(@"(?i)(putz|reinigung|hauswart)", RegexOptions.Compiled), "Putzraum"),
    };

    public static string? GuessNutzung(string roomNameText)
    {
        if (string.IsNullOrWhiteSpace(roomNameText)) return null;

        foreach (var (pattern, nutzung) in Rules)
        {
            if (pattern.IsMatch(roomNameText))
                return nutzung;
        }

        return null;
    }

    public static int EstimatePersons(string? nutzung, double areaM2)
    {
        if (areaM2 <= 0) return 0;

        var m2PerPerson = nutzung switch
        {
            "Büro" => 12.0,
            "Sitzungszimmer" => 3.0,
            "Schulungsraum" => 3.0,
            "Aufenthaltsraum" => 5.0,
            "Küche" => 8.0,
            "Empfang" => 10.0,
            "Labor" => 15.0,
            _ => 15.0
        };

        return Math.Max(1, (int)Math.Round(areaM2 / m2PerPerson));
    }
}
