using Lueftungstool.Wpf.Factories;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.ViewModels;
using Lueftungstool.Wpf.ViewModels.Reporting;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using System.Text;

namespace Lueftungstool.Tests;

/// <summary>
/// Die im Inbetriebnahme-Tab erfassten Soll/Ist-Messpunkte müssen im PDF-Protokoll
/// landen. Vorher renderte der Block nur ein Blanko-Formular — die erfassten Werte
/// existierten ausschliesslich als Zwischenablage-Klartext.
/// </summary>
public class InbetriebnahmeReportTests
{
    // ── Helpers (Muster wie ReportNachweisTests) ──────────────────────────────

    private static AnlageContentVm MakeAnlage(string name = "Anlage 1")
    {
        var anlage = new AnlageViewModel { Name = name };
        var rooms = new RoomsViewModel();
        var factory = new AnlageModuleFactory(new AnlagenInfoViewModel());
        var (fd, maint, ibn) = factory.CreateModules();
        return new AnlageContentVm(
            anlage,
            new SystemSizingViewModel(rooms),
            new TemperaturenViewModel(),
            fd, maint, ibn);
    }

    private static string CollectText(Document doc)
    {
        var sb = new StringBuilder();
        foreach (Section? sec in doc.Sections)
        {
            if (sec is null) continue;
            CollectElements(sec.Elements, sb);
        }
        return sb.ToString();
    }

    private static void CollectElements(DocumentElements elements, StringBuilder sb)
    {
        foreach (DocumentObject? obj in elements)
            Collect(obj, sb);
    }

    private static void Collect(DocumentObject? obj, StringBuilder sb)
    {
        switch (obj)
        {
            case Text t:
                sb.Append(t.Content).Append(' ');
                break;
            case Paragraph p:
                foreach (DocumentObject? e in p.Elements)
                    Collect(e, sb);
                sb.Append('\n');
                break;
            case FormattedText ft:
                foreach (DocumentObject? e in ft.Elements)
                    Collect(e, sb);
                break;
            case Table table:
                foreach (Row? row in table.Rows)
                {
                    if (row is null) continue;
                    foreach (Cell? cell in row.Cells)
                    {
                        if (cell is not null)
                            CollectElements(cell.Elements, sb);
                    }
                }
                break;
        }
    }

    private static void AddSampleMesspunkte(InbetriebnahmeViewModel ibn)
    {
        ibn.Pruefer = "M. Muster";
        ibn.DatumMessung = "01.07.2026";
        ibn.AuftragNummer = "A-4711";
        ibn.MaengelListe = "Klappe ZUL-03 schwergängig";
        ibn.Messpunkte.Add(new InbetriebnahmeMesspunkt
        {
            Nr = 1,
            Bezeichnung = "Volumenstrom Zuluft",
            MesspunktOrt = "Hauptkanal EG",
            Einheit = "m³/h",
            SollWert = "1200",
            IstWert = "1150",
            EinreguliertWert = "1195",
            Status = MesspunktStatus.InOrdnung,
        });
        ibn.Messpunkte.Add(new InbetriebnahmeMesspunkt
        {
            Nr = 2,
            Bezeichnung = "Gesamtdruck Abluft",
            MesspunktOrt = "Ventilator ABL",
            Einheit = "Pa",
            SollWert = "340",
            IstWert = "395",
            Status = MesspunktStatus.Abweichung,
            Bemerkung = "Filter verschmutzt",
        });
    }

    // ── Factory-Snapshot ──────────────────────────────────────────────────────

    [Fact]
    public void BuildInbetriebnahmeSnapshot_MapsMesspunkteUndKopfdaten()
    {
        var anlage = MakeAnlage();
        AddSampleMesspunkte(anlage.Inbetriebnahme);

        var snap = ReportContextFactory.BuildInbetriebnahmeSnapshot(anlage.Inbetriebnahme);

        Assert.Equal("M. Muster", snap.Pruefer);
        Assert.Equal("01.07.2026", snap.DatumMessung);
        Assert.Equal("A-4711", snap.AuftragNummer);
        Assert.Equal(2, snap.Messpunkte.Count);
        Assert.Equal("i.O.", snap.Messpunkte[0].StatusLabel);
        Assert.Equal("Abweichung", snap.Messpunkte[1].StatusLabel);
        Assert.Equal(1, snap.AnzahlInOrdnung);
        Assert.Equal(1, snap.AnzahlAbweichungen);
        Assert.Equal(0, snap.AnzahlMaengel);
    }

    // ── PDF-Rendering ─────────────────────────────────────────────────────────

    [Fact]
    public void InbetriebnahmeBlock_MitMesspunkten_RendertErfassteWerte()
    {
        var anlage = MakeAnlage("Anlage EG");
        AddSampleMesspunkte(anlage.Inbetriebnahme);
        var ctx = ReportContextFactory.CreateForAnlage(
            anlage, new AnlagenInfoViewModel { ProjektName = "Testprojekt" }, new RoomsViewModel());

        var doc = MigraDocReportComposer.Build(
            ctx,
            new[] { new ReportBlockSpec(ReportBlockId.Inbetriebnahme, "Inbetriebnahme") },
            includeToc: false);
        var text = CollectText(doc);

        // Kopfdaten
        Assert.Contains("M. Muster", text);
        Assert.Contains("01.07.2026", text);
        Assert.Contains("A-4711", text);
        // Messpunkte mit Soll/Ist/Einreguliert + Status
        Assert.Contains("Volumenstrom Zuluft", text);
        Assert.Contains("Hauptkanal EG", text);
        Assert.Contains("1150", text);
        Assert.Contains("1195", text);
        Assert.Contains("i.O.", text);
        Assert.Contains("Filter verschmutzt", text);
        // Zusammenfassung + Mängel
        Assert.Contains("2 Messpunkte", text);
        Assert.Contains("Klappe ZUL-03 schwergängig", text);
    }

    [Fact]
    public void InbetriebnahmeBlock_OhneMesspunkte_RendertBlankoFormular()
    {
        var anlage = MakeAnlage();
        var ctx = ReportContextFactory.CreateForAnlage(
            anlage, new AnlagenInfoViewModel(), new RoomsViewModel());

        var doc = MigraDocReportComposer.Build(
            ctx,
            new[] { new ReportBlockSpec(ReportBlockId.Inbetriebnahme, "Inbetriebnahme") },
            includeToc: false);
        var text = CollectText(doc);

        // Blanko-Formular wie bisher (Messgrössen-Vorlage zum Ausfüllen vor Ort)
        Assert.Contains("Messgrösse", text);
        Assert.Contains("Volumenstrom Zuluft", text);
        Assert.DoesNotContain("Messpunkte –", text);
    }

    [Fact]
    public void InbetriebnahmeBlock_Blanko_FuehrtDenVolumenstromJeLuftseite()
    {
        var anlage = MakeAnlage();
        anlage.Schema.SupplyVdot_m3h = 2150;
        anlage.Schema.ExtractVdot_m3h = 1840;
        var ctx = ReportContextFactory.CreateForAnlage(
            anlage, new AnlagenInfoViewModel(), new RoomsViewModel());

        var doc = MigraDocReportComposer.Build(
            ctx,
            new[] { new ReportBlockSpec(ReportBlockId.Inbetriebnahme, "Inbetriebnahme") },
            includeToc: false);
        var text = CollectText(doc);

        Assert.Equal(2150.0, ctx.SupplyVdot_m3h);
        Assert.Equal(1840.0, ctx.ExtractVdot_m3h);
        Assert.Contains("2150", text);                 // Soll Zuluft
        Assert.Contains("1840", text);                 // Soll Abluft
    }

    [Fact]
    public void InbetriebnahmeBlock_Blanko_NurAbluft_FuehrtKeineZuluftZeilen()
    {
        var anlage = MakeAnlage();
        Assert.True(anlage.Schema.ApplyAnlagenArt(Lueftungstool.Wpf.Models.AnlagenArt.NurAbluft));
        var ctx = ReportContextFactory.CreateForAnlage(
            anlage, new AnlagenInfoViewModel(), new RoomsViewModel());

        var doc = MigraDocReportComposer.Build(
            ctx,
            new[] { new ReportBlockSpec(ReportBlockId.Inbetriebnahme, "Inbetriebnahme") },
            includeToc: false);
        var text = CollectText(doc);

        Assert.False(ctx.HasSupplyAir);
        Assert.Null(ctx.SupplyVdot_m3h);
        Assert.DoesNotContain("Volumenstrom Zuluft [m", text);     // Messgrössen-Zeile, nicht die allgemeine Checkliste
        Assert.DoesNotContain("Gesamtdruck Zuluft", text);
        Assert.DoesNotContain("Zulufttemperatur", text);
        Assert.Contains("Volumenstrom Abluft [m", text);
        Assert.Contains("Gesamtdruck Abluft", text);
    }
}
