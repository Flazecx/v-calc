using Lueftungstool.Core.Domain.Tender;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;

namespace Lueftungstool.Core.Export;

/// <summary>Eingaben für den GAEB-Export (projekt-/anlagenbezogene Kopfdaten).</summary>
public sealed record GaebExportOptions(
    string ProjectName,
    string BoqName,
    string Currency = "CHF",
    string CurrencyLabel = "Schweizer Franken",
    DateTime? Timestamp = null);

/// <summary>
/// Exportiert die zugewiesenen Ausschreibungspositionen einer Anlage als
/// GAEB DA XML 3.2, Phase 83 (X83 = Angebotsaufforderung: LV ohne Preise,
/// der Bieter füllt die Preise in seiner AVA-Software aus).
/// <para>
/// Struktur nach GAEB DA XML 3.2 (Namespace DA83/3.2), verifiziert gegen
/// Referenz-X83-Dateien: BoQ-Gliederung = 1 Ebene „BoQLevel" (BKP-Kapitel,
/// 2-stellig) + „Item" (4-stellig, 10er-Schritte). Kurztext ≤ 70 Zeichen,
/// Einheit ≤ 4 Zeichen (GAEB-Feldgrenzen). Interne Bemerkungen werden nie
/// exportiert; Bedarfspositionen erhalten einen Langtext-Hinweis.
/// </para>
/// </summary>
public static class GaebX83Exporter
{
    private static readonly XNamespace Ns = "http://www.gaeb.de/GAEB_DA_XML/DA83/3.2";

    /// <summary>GAEB-Feldgrenze Kurztext (Zeichen).</summary>
    private const int MaxOutlineTextLength = 70;

    /// <summary>GAEB-Feldgrenze Einheit (Zeichen).</summary>
    private const int MaxUnitLength = 4;

    /// <summary>
    /// Baut das X83-Dokument aus den enthaltenen (<see cref="AssignedTenderPosition.IsIncluded"/>)
    /// Positionen. Wirft <see cref="InvalidOperationException"/>, wenn keine Position enthalten ist.
    /// </summary>
    public static XDocument BuildDocument(
        IEnumerable<AssignedTenderPosition> positions,
        GaebExportOptions options)
    {
        var included = positions
            .Where(p => p.IsIncluded)
            .ToList();

        if (included.Count == 0)
            throw new InvalidOperationException(
                "GAEB-Export: keine enthaltenen Ausschreibungspositionen vorhanden.");

        var ts = options.Timestamp ?? DateTime.Now;

        var chapters = included
            .GroupBy(p => p.BkpCode ?? "")
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .ToList();

        var boqBody = new XElement(Ns + "BoQBody");
        int ctgyNo = 0;
        foreach (var chapter in chapters)
        {
            ctgyNo++;
            var itemList = new XElement(Ns + "Itemlist");

            int itemNo = 0;
            foreach (var pos in chapter
                         .OrderBy(p => p.SortOrder)
                         .ThenBy(p => p.PositionNumber, StringComparer.Ordinal)
                         .ThenBy(p => p.Title, StringComparer.Ordinal))
            {
                itemNo += 10;
                itemList.Add(BuildItem(pos, itemNo));
            }

            var label = string.IsNullOrWhiteSpace(chapter.Key)
                ? "Ohne BKP-Zuordnung"
                : $"BKP {chapter.Key}";

            boqBody.Add(new XElement(Ns + "BoQCtgy",
                new XAttribute("ID", $"ID_CTGY_{ctgyNo}"),
                new XAttribute("RNoPart", ctgyNo.ToString("00", CultureInfo.InvariantCulture)),
                new XElement(Ns + "LblTx", Paragraph(label)),
                new XElement(Ns + "BoQBody", itemList)));
        }

        var gaeb = new XElement(Ns + "GAEB",
            new XElement(Ns + "GAEBInfo",
                new XElement(Ns + "Version", "3.2"),
                new XElement(Ns + "VersDate", "2013-10"),
                new XElement(Ns + "Date", ts.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
                new XElement(Ns + "Time", ts.ToString("HH:mm:ss", CultureInfo.InvariantCulture)),
                new XElement(Ns + "ProgSystem", "v-calc"),
                new XElement(Ns + "ProgName", "v-calc Lüftungstool")),
            new XElement(Ns + "Award",
                new XElement(Ns + "DP", "83"),
                new XElement(Ns + "AwardInfo",
                    new XElement(Ns + "Cur", options.Currency),
                    new XElement(Ns + "CurLbl", options.CurrencyLabel)),
                new XElement(Ns + "BoQ",
                    new XAttribute("ID", "ID_BOQ_1"),
                    new XElement(Ns + "BoQInfo",
                        new XElement(Ns + "Name", Truncate(options.BoqName, 60)),
                        new XElement(Ns + "LblBoQ", Truncate(
                            string.IsNullOrWhiteSpace(options.ProjectName)
                                ? options.BoqName
                                : $"{options.ProjectName} – {options.BoqName}", 60)),
                        new XElement(Ns + "Date", ts.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
                        new XElement(Ns + "BoQBkdn",
                            new XElement(Ns + "Type", "BoQLevel"),
                            new XElement(Ns + "Length", "2"),
                            new XElement(Ns + "Num", "Yes")),
                        new XElement(Ns + "BoQBkdn",
                            new XElement(Ns + "Type", "Item"),
                            new XElement(Ns + "Length", "4"),
                            new XElement(Ns + "Num", "Yes"))),
                    boqBody)));

        return new XDocument(
            new XDeclaration("1.0", "utf-8", null),
            gaeb);
    }

    /// <summary>Serialisiert das X83-Dokument als XML-Text (UTF-8-Deklaration).</summary>
    public static string Export(
        IEnumerable<AssignedTenderPosition> positions,
        GaebExportOptions options)
    {
        var doc = BuildDocument(positions, options);
        return doc.Declaration + Environment.NewLine + doc.ToString(SaveOptions.None);
    }

    private static XElement BuildItem(AssignedTenderPosition pos, int itemNo)
    {
        // Langtext: Ausschreibungstext zeilenweise als Absätze; danach optionale
        // druckbare Bemerkung und der Bedarfspositions-Hinweis. InternalRemarks nie!
        var textParas = new List<XElement>();
        foreach (var line in SplitLines(pos.TenderText))
            textParas.Add(Paragraph(line));

        if (!string.IsNullOrWhiteSpace(pos.PrintRemarks))
            textParas.Add(Paragraph($"Hinweis: {pos.PrintRemarks!.Trim()}"));

        if (pos.IsOptional)
            textParas.Add(Paragraph("Bedarfsposition (Eventualposition): Ausführung nur auf besondere Anordnung."));

        if (textParas.Count == 0)
            textParas.Add(Paragraph(pos.Title));

        var shortText = Truncate(
            string.IsNullOrWhiteSpace(pos.Title) ? pos.PositionNumber : pos.Title,
            MaxOutlineTextLength);

        var unit = string.IsNullOrWhiteSpace(pos.Unit)
            ? AssignedTenderPosition.DefaultUnit
            : pos.Unit.Trim();

        return new XElement(Ns + "Item",
            new XAttribute("ID", $"ID_{pos.AssignedId:N}"),
            new XAttribute("RNoPart", itemNo.ToString("0000", CultureInfo.InvariantCulture)),
            new XElement(Ns + "Qty", pos.Quantity.ToString("0.###", CultureInfo.InvariantCulture)),
            new XElement(Ns + "QU", Truncate(unit, MaxUnitLength)),
            new XElement(Ns + "Description",
                new XElement(Ns + "CompleteText",
                    new XElement(Ns + "DetailTxt",
                        new XElement(Ns + "Text", textParas)),
                    new XElement(Ns + "OutlineText",
                        new XElement(Ns + "OutlTxt",
                            new XElement(Ns + "TextOutlTxt",
                                new XElement(Ns + "span", shortText)))))));
    }

    /// <summary>Formatierter GAEB-Absatz: &lt;p&gt;&lt;span&gt;Text&lt;/span&gt;&lt;/p&gt;.</summary>
    private static XElement Paragraph(string text)
        => new(Ns + "p", new XElement(Ns + "span", text));

    private static IEnumerable<string> SplitLines(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            yield break;

        foreach (var raw in text.Replace("\r\n", "\n").Split('\n'))
        {
            var line = raw.TrimEnd();
            if (line.Length > 0)
                yield return line;
        }
    }

    private static string Truncate(string? value, int maxLength)
    {
        var s = (value ?? "").Trim();
        return s.Length <= maxLength ? s : s[..maxLength];
    }
}
