using Lueftungstool.Wpf.Factories;
using Lueftungstool.Wpf.ViewModels;
using Lueftungstool.Wpf.ViewModels.Reporting;
using Lueftungstool.Wpf.ViewModels.Tender;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using System.Text;

namespace Lueftungstool.Tests;

/// <summary>
/// PDF-Ausgabe der projektweiten Vorblätter: Snapshot-Filterung, Titelblatt,
/// Gruppen-Layout, Kostenzusammenstellung mit Punktlinien und die
/// 1×-global-Regel in kombinierten Berichten.
/// </summary>
public class VorblaetterReportTests
{
    // ── Helpers (Muster wie InbetriebnahmeReportTests) ────────────────────────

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

    private static int CountOccurrences(string text, string needle)
    {
        int count = 0, index = 0;
        while ((index = text.IndexOf(needle, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += needle.Length;
        }
        return count;
    }

    // ── Factory-Snapshot ──────────────────────────────────────────────────────

    [Fact]
    public void Snapshot_FiltertAusgeblendeteKapitelUndFelder()
    {
        var (vm, _, _) = VorblaetterViewModelTests.MakeVm();

        var fach = vm.Chapters.First(c => c.Key == "vb-fachingenieur");
        fach.Fields.First(f => f.Key == "VBF.Grundlagen").Text = "Grundlage X";
        fach.Fields.First(f => f.Key == "VBF.Objektbedingungen").Text = "Bedingung Y";
        fach.Fields.First(f => f.Key == "VBF.Objektbedingungen").IsIncluded = false;

        var iso = vm.Chapters.First(c => c.Key == "vb-isolierungen");
        iso.Fields[0].Text = "Isolierung Z";
        iso.IsIncluded = false; // ganzes Kapitel ausgeblendet

        var snap = ReportContextFactory.BuildVorblaetterSnapshot(vm);

        var fachSnap = snap.Kapitel.Single(k => k.Title == "Bedingungen des Fachingenieurs");
        var feld = Assert.Single(fachSnap.Felder);
        Assert.Equal("Grundlage X", feld.Text);
        Assert.DoesNotContain(snap.Kapitel, k => k.Title == "Isolierungen");
        // Leere Standard-Kapitel entfallen komplett.
        Assert.DoesNotContain(snap.Kapitel, k => k.Title == "Adressverzeichnis");
    }

    [Fact]
    public void Snapshot_TitelblattArtUndGruppenTitel()
    {
        var (vm, _, info) = VorblaetterViewModelTests.MakeVm();
        info.ProjektName = "Halle 500";
        vm.Chapters.First(c => c.Key == "vb-apparate")
            .Fields.First(f => f.Key == "VAP.Gehaeuse").Text = "Spez";

        var snap = ReportContextFactory.BuildVorblaetterSnapshot(vm);

        var titelblatt = snap.Kapitel.First(k => k.Art == VorblattKapitelArtSnapshot.Titelblatt);
        Assert.Contains(titelblatt.Felder, f => f.Key == "TB.Projekt" && f.Text == "Halle 500");

        var apparate = snap.Kapitel.First(k => k.Title == "Apparate");
        Assert.Equal("Vorbedingungen für Ausschreibung", apparate.GroupTitle);
    }

    [Fact]
    public void Snapshot_ManuellerOverrideGewinnt()
    {
        var (vm, anlagen, _) = VorblaetterViewModelTests.MakeVm();
        anlagen[0].Schema.AddManualTextBlock("Auto-Kapitel", "Automatischer Beschrieb");
        var field = vm.Chapters.First(c => c.Art == VorblattKapitelArt.AnlagenBeschriebe).Fields[0];
        field.IsManual = true;
        field.Text = "Manueller Beschrieb";

        var snap = ReportContextFactory.BuildVorblaetterSnapshot(vm);

        var kapitel = snap.Kapitel.First(k => k.Art == VorblattKapitelArtSnapshot.AnlagenBeschriebe);
        Assert.Contains(kapitel.Felder, f => f.Text == "Manueller Beschrieb");
    }

    [Fact]
    public void Snapshot_KostenBloeckeAusAnlagen()
    {
        var (vm, anlagen, _) = VorblaetterViewModelTests.MakeVm();
        anlagen[0].AnlageInfo.AnlagenNummer = "244.2";
        anlagen[0].AnlageInfo.AnlagenBezeichnung = "WC Halle";

        var snap = ReportContextFactory.BuildVorblaetterSnapshot(vm);

        Assert.NotNull(snap.Kosten);
        var block = Assert.Single(snap.Kosten!.Bloecke);
        Assert.Equal("BKP 244.2 - WC Halle", block.Title); // NormalizePdfText: – → -
        Assert.Equal(6, block.Subpositionen.Count);
        Assert.Equal("Total BKP 244.2", block.TotalLabel);
    }

    [Fact]
    public void Snapshot_KostenKapitelAusgeblendet_KeinKostenBlock()
    {
        var (vm, _, _) = VorblaetterViewModelTests.MakeVm();
        vm.Chapters.First(c => c.Art == VorblattKapitelArt.Kosten).IsIncluded = false;

        var snap = ReportContextFactory.BuildVorblaetterSnapshot(vm);

        Assert.Null(snap.Kosten);
    }

    // ── PDF-Rendering ─────────────────────────────────────────────────────────

    private static ReportContext MakeContext(VorblaetterViewModel vm, AnlageContentVm anlage)
    {
        var ctx = ReportContextFactory.CreateForAnlage(
            anlage, new AnlagenInfoViewModel { ProjektName = "Testprojekt" }, new RoomsViewModel());
        return ctx with { Vorblaetter = ReportContextFactory.BuildVorblaetterSnapshot(vm) };
    }

    [Fact]
    public void VorblaetterBlock_RendertTitelblattGruppenUndKosten()
    {
        var (vm, anlagen, info) = VorblaetterViewModelTests.MakeVm();
        info.ProjektName = "Halle 500 Olten";
        anlagen[0].AnlageInfo.AnlagenNummer = "244.2";
        anlagen[0].AnlageInfo.AnlagenBezeichnung = "WC Halle";
        vm.Chapters.First(c => c.Key == "titelblatt")
            .Fields.First(f => f.Key == "TB.Bauherrschaft").Text = "SBB AG\n8048 Zürich";
        vm.Chapters.First(c => c.Key == "vb-apparate")
            .Fields.First(f => f.Key == "VAP.Gehaeuse").Text = "Gehäuse doppelwandig.\nInnen verzinkt.";

        var doc = MigraDocReportComposer.Build(
            MakeContext(vm, anlagen[0]),
            new[] { new ReportBlockSpec(ReportBlockId.Vorblaetter, "Vorblätter (Ausschreibung, projektweit)") },
            includeToc: false);
        var text = CollectText(doc);

        // Titelblatt
        Assert.Contains("Halle 500 Olten", text);
        Assert.Contains("ANGEBOT Lüftung", text);
        Assert.Contains("SBB AG", text);
        Assert.Contains("8048 Zürich", text); // Multiline-Split: zweite Zeile eigener Paragraph
        // Gruppen-Überschrift + Kapitel
        Assert.Contains("Vorbedingungen für Ausschreibung", text);
        Assert.Contains("Apparate", text);
        Assert.Contains("Innen verzinkt.", text);
        // Kostenzusammenstellung mit Preis-Platzhaltern
        Assert.Contains("Kostenzusammenstellung", text);
        Assert.Contains("244.2.0 Apparate", text);
        Assert.Contains("Total BKP 244.2", text);
        Assert.Contains("Fr.", text);
    }

    [Fact]
    public void VorblaetterBlock_OhneInhalt_RendertHinweis()
    {
        var (vm, anlagen, _) = VorblaetterViewModelTests.MakeVm();
        foreach (var chapter in vm.Chapters)
            chapter.IsIncluded = false;

        var doc = MigraDocReportComposer.Build(
            MakeContext(vm, anlagen[0]),
            new[] { new ReportBlockSpec(ReportBlockId.Vorblaetter, "Vorblätter (Ausschreibung, projektweit)") },
            includeToc: false);
        var text = CollectText(doc);

        Assert.Contains("Keine Vorblätter erfasst", text);
    }

    [Fact]
    public void BuildCombined_RendertVorblaetterGenauEinmal()
    {
        var (vm, anlagen, _) = VorblaetterViewModelTests.MakeVm(anlagenCount: 2);
        var marker = "EINMALIGER-VORBLATT-MARKER";
        vm.Chapters.First(c => c.Key == "vb-fachingenieur")
            .Fields.First(f => f.Key == "VBF.Grundlagen").Text = marker;

        var contexts = anlagen
            .Select((a, i) => (MakeContext(vm, a), $"Anlage {i + 1}"))
            .ToList();

        var doc = MigraDocReportComposer.BuildCombined(
            contexts,
            new[] { new ReportBlockSpec(ReportBlockId.Vorblaetter, "Vorblätter (Ausschreibung, projektweit)") },
            includeToc: false);
        var text = CollectText(doc);

        Assert.Equal(1, CountOccurrences(text, marker));
    }
}
