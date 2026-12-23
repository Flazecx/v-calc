using Lueftungstool.Wpf.Factories;
using Lueftungstool.Wpf.ViewModels;
using Lueftungstool.Wpf.ViewModels.Reporting;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Lueftungstool.Tests;

/// <summary>
/// Tests für die „Berechnungsnachweis"-Politur des PDF-Reports:
/// PDF-Dokumenteigenschaften, Freigabe-/Unterschriftsblock
/// und die Rückverfolgbarkeits-Fusszeile.
/// </summary>
public class ReportNachweisTests
{
    // ── Helpers ───────────────────────────────────────────────────────────────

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

    private static ReportContext MakeContext(string projekt = "Bürohaus Nord", string anlage = "Anlage EG")
    {
        var info = new AnlagenInfoViewModel { ProjektName = projekt };
        return ReportContextFactory.CreateForAnlage(MakeAnlage(anlage), info, new RoomsViewModel());
    }

    private static ReportBlockSpec Spec(ReportBlockId id) => new(id, id.ToString());

    /// <summary>Sammelt allen sichtbaren Text (inkl. Tabellen, Kopf-/Fusszeilen) aus einem MigraDoc-Dokument.</summary>
    private static string CollectText(Document doc)
    {
        var sb = new StringBuilder();
        foreach (Section? sec in doc.Sections)
        {
            if (sec is null) continue;
            CollectElements(sec.Elements, sb);
            CollectElements(sec.Footers.Primary.Elements, sb);
            CollectElements(sec.Headers.Primary.Elements, sb);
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
            case Hyperlink h:
                foreach (DocumentObject? e in h.Elements)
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

    // ── PDF-Dokumenteigenschaften ──────────────────────────────────────────────

    [Fact]
    public void Build_SetsPdfDocumentInfo_TitleAuthorSubjectKeywords()
    {
        var ctx = MakeContext(projekt: "Bürohaus Nord", anlage: "Anlage EG");

        var doc = MigraDocReportComposer.Build(ctx, new[] { Spec(ReportBlockId.RoomBook) }, includeToc: false);

        Assert.Contains("Berechnungsbericht", doc.Info.Title);
        Assert.Contains("Bürohaus Nord", doc.Info.Title);
        Assert.False(string.IsNullOrWhiteSpace(doc.Info.Author));
        Assert.False(string.IsNullOrWhiteSpace(doc.Info.Subject));
        Assert.Contains("v-calc", doc.Info.Keywords);
        Assert.Contains("Anlage EG", doc.Info.Keywords);
    }

    [Fact]
    public void BuildCombined_SetsPdfDocumentInfo_CombinedTitle()
    {
        var ctx = MakeContext(projekt: "Campus Süd", anlage: "Anlage 1");

        var doc = MigraDocReportComposer.BuildCombined(
            new[] { (ctx, "Anlage 1") },
            new[] { Spec(ReportBlockId.RoomBook) },
            includeToc: false);

        Assert.Contains("Kombinierter Berechnungsbericht", doc.Info.Title);
        Assert.Contains("Campus Süd", doc.Info.Title);
    }

    // ── Freigabe-/Unterschriftsblock ────────────────────────────────────────────

    [Fact]
    public void Build_RendersFreigabeSignatureBlock()
    {
        var ctx = MakeContext();

        var doc = MigraDocReportComposer.Build(ctx, new[] { Spec(ReportBlockId.RoomBook) }, includeToc: false);
        var text = CollectText(doc);

        Assert.Contains("Freigabe", text);
        Assert.Contains("Erstellt", text);
        Assert.Contains("Geprüft", text);
    }

    // ── Rückverfolgbarkeits-Fusszeile ──────────────────────────────────────────

    [Fact]
    public void Build_Footer_ContainsExportTimestampToolAndPageMarker()
    {
        var ctx = MakeContext();

        var doc = MigraDocReportComposer.Build(ctx, new[] { Spec(ReportBlockId.RoomBook) }, includeToc: false);
        var text = CollectText(doc);

        Assert.Contains("Exportiert", text);   // nur in der Fusszeile
        Assert.Contains("v-calc", text);
        Assert.Contains("Seite", text);
    }

    // ── Kein Normverweis im Bericht ─────────────────────────────────────

    [Theory]
    [InlineData(ReportBlockId.RoomBook)]
    [InlineData(ReportBlockId.DuctLoss)]
    [InlineData(ReportBlockId.Sound)]
    [InlineData(ReportBlockId.ProjectOverview)]
    public void Build_Block_PrintsNoNormReference(ReportBlockId block)
    {
        var ctx = MakeContext();

        var doc = MigraDocReportComposer.Build(ctx, new[] { Spec(block) }, includeToc: false);
        var text = CollectText(doc);

        // Der Bericht nennt keine Normen: weder als Verweis noch als «Normbezug».
        Assert.DoesNotContain("Normbezug", text);
    }

    // ── Render-Smoke-Test (fängt render-seitige Fehler der neuen Konstrukte) ────

    [Fact]
    public void Build_RendersToNonEmptyPdf()
    {
        var ctx = MakeContext();
        var doc = MigraDocReportComposer.Build(
            ctx,
            new[] { Spec(ReportBlockId.RoomBook), Spec(ReportBlockId.DuctLoss) },
            includeToc: true);

        var path = Path.Combine(Path.GetTempPath(), $"vcalc_nachweis_test_{Guid.NewGuid():N}.pdf");
        try
        {
            MigraDocPdfRenderer.SavePdf(doc, path);

            Assert.True(File.Exists(path), "PDF wurde nicht erzeugt.");
            Assert.True(new FileInfo(path).Length > 0, "PDF ist leer.");
        }
        finally
        {
            if (File.Exists(path))
                File.Delete(path);
        }
    }
}
