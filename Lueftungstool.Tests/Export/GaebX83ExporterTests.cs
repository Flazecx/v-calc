using Lueftungstool.Core.Domain.Tender;
using Lueftungstool.Core.Export;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace Lueftungstool.Tests;

/// <summary>
/// GAEB-Export der Ausschreibung (Plan 2.2): Positionen → GAEB DA XML 3.2,
/// Phase 83 (X83). Struktur verifiziert gegen Referenz-X83-Dateien; die finale
/// Abnahme in einer echten AVA-Software bleibt ein manueller Schritt.
/// </summary>
public class GaebX83ExporterTests
{
    private static readonly XNamespace Ns = "http://www.gaeb.de/GAEB_DA_XML/DA83/3.2";

    private static GaebExportOptions Options() => new(
        ProjectName: "Bürohaus Nord",
        BoqName: "Anlage L01",
        Timestamp: new DateTime(2026, 7, 2, 10, 30, 0));

    private static AssignedTenderPosition Pos(
        string bkp, string title, double qty = 1, string unit = "Stk",
        string text = "Liefern und montieren.", int sort = 0,
        bool included = true, bool optional = false) => new()
    {
        BkpCode = bkp,
        PositionNumber = $"{bkp}.{sort:000}",
        Title = title,
        TenderText = text,
        Quantity = qty,
        Unit = unit,
        SortOrder = sort,
        IsIncluded = included,
        IsOptional = optional,
    };

    [Fact]
    public void BuildDocument_HatGaebWurzel_NamespaceUndPhase83()
    {
        var doc = GaebX83Exporter.BuildDocument(new[] { Pos("244", "Ventilator") }, Options());

        Assert.Equal(Ns + "GAEB", doc.Root!.Name);
        Assert.Equal("83", doc.Root.Element(Ns + "Award")!.Element(Ns + "DP")!.Value);
        Assert.Equal("3.2", doc.Root.Element(Ns + "GAEBInfo")!.Element(Ns + "Version")!.Value);
        Assert.Equal("CHF", doc.Root.Element(Ns + "Award")!
            .Element(Ns + "AwardInfo")!.Element(Ns + "Cur")!.Value);
    }

    [Fact]
    public void BuildDocument_DefiniertOzGliederung_BoQLevelPlusItem()
    {
        var doc = GaebX83Exporter.BuildDocument(new[] { Pos("244", "Ventilator") }, Options());

        var bkdn = doc.Descendants(Ns + "BoQBkdn").ToList();
        Assert.Equal(2, bkdn.Count);
        Assert.Equal("BoQLevel", bkdn[0].Element(Ns + "Type")!.Value);
        Assert.Equal("2", bkdn[0].Element(Ns + "Length")!.Value);
        Assert.Equal("Yes", bkdn[0].Element(Ns + "Num")!.Value);
        Assert.Equal("Item", bkdn[1].Element(Ns + "Type")!.Value);
        Assert.Equal("4", bkdn[1].Element(Ns + "Length")!.Value);
    }

    [Fact]
    public void BuildDocument_GruppiertNachBkp_UndNummeriertOz()
    {
        var doc = GaebX83Exporter.BuildDocument(new[]
        {
            Pos("244", "Ventilator", sort: 1),
            Pos("244", "Schalldämpfer", sort: 2),
            Pos("242", "Wärmeverteilung", sort: 1),
        }, Options());

        var ctgys = doc.Descendants(Ns + "BoQCtgy").ToList();
        Assert.Equal(2, ctgys.Count);
        // Kapitel sortiert nach BKP-Code (242 vor 244), RNoPart 2-stellig.
        Assert.Equal("01", ctgys[0].Attribute("RNoPart")!.Value);
        Assert.Contains("242", ctgys[0].Element(Ns + "LblTx")!.Value);
        Assert.Equal("02", ctgys[1].Attribute("RNoPart")!.Value);

        // Items in 10er-Schritten, Neustart je Kapitel, RNoPart 4-stellig.
        var items244 = ctgys[1].Descendants(Ns + "Item").ToList();
        Assert.Equal(2, items244.Count);
        Assert.Equal("0010", items244[0].Attribute("RNoPart")!.Value);
        Assert.Equal("0020", items244[1].Attribute("RNoPart")!.Value);
    }

    [Fact]
    public void BuildDocument_ItemTraegtMengeEinheitKurzUndLangtext()
    {
        var pos = Pos("244", "Radialventilator ZUL", qty: 2.5, unit: "Stk",
            text: "Radialventilator liefern.\nInkl. Schwingungsdämpfer.");
        var doc = GaebX83Exporter.BuildDocument(new[] { pos }, Options());

        var item = doc.Descendants(Ns + "Item").Single();
        Assert.Equal("2.5", item.Element(Ns + "Qty")!.Value); // invariante Kultur
        Assert.Equal("Stk", item.Element(Ns + "QU")!.Value);

        var shortText = item.Descendants(Ns + "TextOutlTxt").Single().Value;
        Assert.Equal("Radialventilator ZUL", shortText);

        var paras = item.Descendants(Ns + "DetailTxt").Single()
            .Descendants(Ns + "span").Select(s => s.Value).ToList();
        Assert.Contains("Radialventilator liefern.", paras);
        Assert.Contains("Inkl. Schwingungsdämpfer.", paras);
    }

    [Fact]
    public void BuildDocument_RespektiertGaebFeldgrenzen()
    {
        var pos = Pos("244", new string('X', 100), unit: "Pauschal");
        var doc = GaebX83Exporter.BuildDocument(new[] { pos }, Options());

        var item = doc.Descendants(Ns + "Item").Single();
        Assert.Equal(70, item.Descendants(Ns + "TextOutlTxt").Single().Value.Length);
        Assert.Equal(4, item.Element(Ns + "QU")!.Value.Length); // "Paus"
    }

    [Fact]
    public void BuildDocument_UeberspringtInaktive_UndMarkiertBedarfspositionen()
    {
        var doc = GaebX83Exporter.BuildDocument(new[]
        {
            Pos("244", "Aktiv", sort: 1),
            Pos("244", "Inaktiv", sort: 2, included: false),
            Pos("244", "Eventualposition", sort: 3, optional: true),
        }, Options());

        var items = doc.Descendants(Ns + "Item").ToList();
        Assert.Equal(2, items.Count);
        Assert.DoesNotContain("Inaktiv", doc.ToString());

        var optionalText = items[1].Descendants(Ns + "DetailTxt").Single().Value;
        Assert.Contains("Bedarfsposition", optionalText);
    }

    [Fact]
    public void BuildDocument_ExportiertNieInterneBemerkungen()
    {
        var pos = Pos("244", "Ventilator");
        pos.InternalRemarks = "GEHEIM: Marge 40%";
        pos.PrintRemarks = "Montagehöhe beachten.";

        var doc = GaebX83Exporter.BuildDocument(new[] { pos }, Options());
        var xml = doc.ToString();

        Assert.DoesNotContain("GEHEIM", xml);
        Assert.Contains("Montagehöhe beachten.", xml);
    }

    [Fact]
    public void BuildDocument_OhneAktivePositionen_Wirft()
    {
        Assert.Throws<InvalidOperationException>(() =>
            GaebX83Exporter.BuildDocument(
                new[] { Pos("244", "Inaktiv", included: false) }, Options()));
    }

    [Fact]
    public void Export_LiefertWohlgeformtesXmlMitUtf8Deklaration()
    {
        var xml = GaebX83Exporter.Export(
            new[] { Pos("244", "Lüftungsgerät mit ä/ö/ü") }, Options());

        Assert.StartsWith("<?xml version=\"1.0\" encoding=\"utf-8\"?>", xml);
        var reparsed = XDocument.Parse(xml); // wirft bei Wohlgeformtheits-Fehlern
        Assert.Contains("ä/ö/ü", reparsed.Descendants(Ns + "TextOutlTxt").Single().Value);
    }

    [Fact]
    public void BuildDocument_LeererBkpCode_LandetInKapitelOhneZuordnung()
    {
        var doc = GaebX83Exporter.BuildDocument(new[] { Pos("", "Diverses") }, Options());

        var ctgy = doc.Descendants(Ns + "BoQCtgy").Single();
        Assert.Contains("Ohne BKP-Zuordnung", ctgy.Element(Ns + "LblTx")!.Value);
    }
}
