using Lueftungstool.Wpf.Factories;
using Lueftungstool.Wpf.Persistence.Tender;
using Lueftungstool.Wpf.Services;
using Lueftungstool.Wpf.Settings;
using Lueftungstool.Wpf.ViewModels;
using Lueftungstool.Wpf.ViewModels.Tender;
using System.IO;

namespace Lueftungstool.Tests;

/// <summary>
/// Feld-Verhalten des Vorblätter-Editors: Auto-Werte, manuelles Übersteuern,
/// Zurücksetzen, Export-Ausschluss und Vollständigkeit ("–" zählt als leer).
/// </summary>
public class VorblattFieldVmTests
{
    [Fact]
    public void AutoField_OhneOverride_ZeigtBerechnetenWert()
    {
        var field = new VorblattFieldVm("T.X", "Testwert", autoProvider: () => "1200 m³/h");

        Assert.True(field.HasAutoValue);
        Assert.Equal("1200 m³/h", field.AutoValue);
        Assert.Equal("1200 m³/h", field.EffectiveText);
        Assert.True(field.IsFilled);
    }

    [Fact]
    public void AutoField_ManuellUebersteuert_NimmtEigenenText()
    {
        var field = new VorblattFieldVm("T.X", "Testwert", autoProvider: () => "1200 m³/h");

        field.IsManual = true;
        field.Text = "individuell";

        Assert.Equal("individuell", field.EffectiveText);
    }

    [Fact]
    public void ResetToAuto_StelltBerechnetenWertWiederHer()
    {
        var field = new VorblattFieldVm("T.X", "Testwert", autoProvider: () => "1200 m³/h");
        field.IsManual = true;
        field.Text = "individuell";

        field.ResetToAutoCommand.Execute(null);

        Assert.False(field.IsManual);
        Assert.Equal("", field.Text);
        Assert.Equal("1200 m³/h", field.EffectiveText);
    }

    [Fact]
    public void AutoField_MitStrichPlatzhalter_ZaehltAlsLeer()
    {
        var field = new VorblattFieldVm("T.X", "Testwert", autoProvider: () => "–");

        Assert.False(field.IsFilled);
    }

    [Fact]
    public void Freitextfeld_TextBestimmtEffectiveUndFilled()
    {
        var field = new VorblattFieldVm("T.Y", "Freitext");

        Assert.False(field.HasAutoValue);
        Assert.False(field.IsFilled);

        field.Text = "Inhalt";

        Assert.Equal("Inhalt", field.EffectiveText);
        Assert.True(field.IsFilled);
    }

    [Fact]
    public void RefreshAuto_AktualisiertNurNichtUebersteuerte()
    {
        var value = "alt";
        var field = new VorblattFieldVm("T.X", "Testwert", autoProvider: () => value);

        value = "neu";
        field.RefreshAuto();
        Assert.Equal("neu", field.EffectiveText);

        field.IsManual = true;
        field.Text = "fix";
        value = "nochneuer";
        field.RefreshAuto();
        Assert.Equal("fix", field.EffectiveText);
    }

    [Fact]
    public void InitialText_SetztDefaultOhneProtokoll()
    {
        var marker = Guid.NewGuid().ToString("N");
        var field = new VorblattFieldVm("T.Z", "Mit Default", initialText: marker);

        Assert.Equal(marker, field.Text);
        Assert.True(field.IsFilled);
        Assert.DoesNotContain(ChangeLogService.Instance.Entries, e => e.NewValue == marker);
    }
}

/// <summary>
/// Projektweites Vorblätter-ViewModel: fester Kapitelsatz nach der realen
/// Submissions-Struktur, eigene Kapitel/Felder, Anlagen-Sektionen und
/// Kostenzusammenstellung folgen dem Anlagenbestand.
/// </summary>
public class VorblaetterViewModelTests
{
    internal static AnlageContentVm MakeAnlage(string name = "Anlage 1")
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

    internal static (VorblaetterViewModel Vm, List<AnlageContentVm> Anlagen, AnlagenInfoViewModel Info) MakeVm(
        int anlagenCount = 1)
    {
        var info = new AnlagenInfoViewModel();
        var anlagen = new List<AnlageContentVm>();
        for (int i = 0; i < anlagenCount; i++)
            anlagen.Add(MakeAnlage($"Anlage {i + 1}"));

        var storePath = Path.Combine(Path.GetTempPath(), "vcalc-tests",
            Guid.NewGuid().ToString("N"), "vorblatt_vorlagen.json");
        var vm = new VorblaetterViewModel(
            info,
            () => anlagen,
            () => new AppSettings
            {
                FirmaName = "Testfirma AG",
                Adresse = "Teststrasse 1, 6000 Luzern",
                Phone = "041 000 00 00",
                Email = "info@testfirma.ch"
            },
            new VorblattTemplateStore(storePath));
        return (vm, anlagen, info);
    }

    private static VorblattFieldVm Field(VorblaetterViewModel vm, string chapterKey, string fieldKey)
        => vm.Chapters.First(c => c.Key == chapterKey).Fields.First(f => f.Key == fieldKey);

    // ── Katalog ──

    [Fact]
    public void FesterKapitelsatz_KeysReihenfolgeUndFixFlag()
    {
        var (vm, _, _) = MakeVm();

        Assert.Equal(VorblattChapterCatalog.FixedChapterKeys,
            vm.Chapters.Where(c => c.IsFixed).Select(c => c.Key).ToList());
        Assert.All(vm.Chapters, c => Assert.True(c.IsFixed));
        Assert.Same(vm.Chapters[0], vm.SelectedChapter);
        Assert.Equal("titelblatt", vm.Chapters[0].Key);
    }

    [Fact]
    public void FeldKeys_SindEindeutig()
    {
        var (vm, _, _) = MakeVm(anlagenCount: 2);

        var keys = vm.Chapters.SelectMany(c => c.Fields).Select(f => f.Key).ToList();

        Assert.Equal(keys.Count, keys.Distinct().Count());
    }

    [Fact]
    public void Vorbedingungen_SindGruppiert_MitGroupStart()
    {
        var (vm, _, _) = MakeVm();

        var gruppe = vm.Chapters.Where(c => c.GroupKey == VorblattChapterCatalog.VorbedingungenGroupKey).ToList();

        Assert.Equal(10, gruppe.Count);
        Assert.True(gruppe.First().IsGroupStart);
        Assert.All(gruppe.Skip(1), c => Assert.False(c.IsGroupStart));
        Assert.All(gruppe, c => Assert.Equal(VorblattChapterCatalog.VorbedingungenGroupTitle, c.GroupTitle));
    }

    // ── Titelblatt-Autowerte ──

    [Fact]
    public void Titelblatt_AutoWerteAusProjektdatenUndSettings()
    {
        var (vm, _, info) = MakeVm();
        info.ProjektName = "Halle 500, Werkstatt";
        info.Sachbearbeiter = "M. Muster";

        Assert.Equal("Halle 500, Werkstatt", Field(vm, "titelblatt", "TB.Projekt").EffectiveText);
        Assert.Equal("M. Muster", Field(vm, "titelblatt", "TB.Sachbearbeiter").EffectiveText);
        Assert.Contains("Testfirma AG", Field(vm, "titelblatt", "TB.Fachingenieur").EffectiveText);
        Assert.Contains("info@testfirma.ch", Field(vm, "titelblatt", "TB.Fachingenieur").EffectiveText);
        // Defaults aus dem Katalog
        Assert.Equal("ANGEBOT Lüftung", Field(vm, "titelblatt", "TB.Angebot").Text);
    }

    // ── Kapitel-Kommandos ──

    [Fact]
    public void FixesKapitel_KannNichtEntferntOderVerschobenWerden()
    {
        var (vm, _, _) = MakeVm();
        vm.SelectedChapter = vm.Chapters[0];

        Assert.False(vm.RemoveSelectedChapterCommand.CanExecute(null));
        Assert.False(vm.MoveChapterUpCommand.CanExecute(null));
        Assert.False(vm.MoveChapterDownCommand.CanExecute(null));
    }

    [Fact]
    public void AddCustomChapter_HaengtAnUndSelektiert()
    {
        var (vm, _, _) = MakeVm();
        int before = vm.Chapters.Count;

        vm.AddCustomChapterCommand.Execute(null);

        Assert.Equal(before + 1, vm.Chapters.Count);
        var custom = vm.Chapters[^1];
        Assert.False(custom.IsFixed);
        Assert.Same(custom, vm.SelectedChapter);
        Assert.True(vm.RemoveSelectedChapterCommand.CanExecute(null));
    }

    [Fact]
    public void MoveCommands_NurInnerhalbDesCustomBlocks()
    {
        var (vm, _, _) = MakeVm();
        vm.AddCustomChapterCommand.Execute(null);
        vm.AddCustomChapterCommand.Execute(null);
        var first = vm.Chapters[^2];
        var second = vm.Chapters[^1];

        vm.SelectedChapter = first;
        Assert.False(vm.MoveChapterUpCommand.CanExecute(null));   // oberster Custom: nicht über den fixen Block
        Assert.True(vm.MoveChapterDownCommand.CanExecute(null));

        vm.MoveChapterDownCommand.Execute(null);

        Assert.Same(second, vm.Chapters[^2]);
        Assert.Same(first, vm.Chapters[^1]);
        Assert.False(vm.MoveChapterDownCommand.CanExecute(null)); // jetzt unterster
        Assert.True(vm.MoveChapterUpCommand.CanExecute(null));
    }

    [Fact]
    public void RemoveCustomChapter_MitInhalt_FragtNach()
    {
        var (vm, _, _) = MakeVm();
        vm.AddCustomChapterCommand.Execute(null);
        var custom = vm.Chapters[^1];
        custom.Fields[0].Text = "wichtiger Inhalt";

        bool asked = false;
        vm.ConfirmationInvoker = (_, _) => { asked = true; return false; };
        vm.RemoveSelectedChapterCommand.Execute(null);

        Assert.True(asked);
        Assert.Contains(custom, vm.Chapters); // abgelehnt → bleibt

        vm.ConfirmationInvoker = (_, _) => true;
        vm.RemoveSelectedChapterCommand.Execute(null);

        Assert.DoesNotContain(custom, vm.Chapters);
    }

    // ── Feld-Verwaltung ──

    [Fact]
    public void Completion_ZaehltNurExportierteFelder()
    {
        var (vm, _, _) = MakeVm();
        var iso = vm.Chapters.First(c => c.Key == "vb-isolierungen"); // 4 reine Textfelder

        Assert.Equal(VorblattCompletion.Empty, iso.Completion);

        iso.Fields[0].Text = "etwas";
        Assert.Equal(VorblattCompletion.Partial, iso.Completion);

        // Die drei leeren Felder aus dem Export nehmen → 1/1 = vollständig.
        foreach (var f in iso.Fields.Skip(1))
            f.IsIncluded = false;
        Assert.Equal(VorblattCompletion.Complete, iso.Completion);
        Assert.Equal("1/1 Felder", iso.CompletionSummary);
    }

    [Fact]
    public void CustomFeld_HinzufuegenVerschiebenEntfernen()
    {
        var (vm, _, _) = MakeVm();
        var chapter = vm.Chapters.First(c => c.Key == "vb-ausfuehrung"); // 2 fixe Felder
        int before = chapter.Fields.Count;

        chapter.AddCustomFieldCommand.Execute(null);

        var custom = chapter.Fields[^1];
        Assert.True(custom.IsCustom);
        Assert.Equal(before + 1, chapter.Fields.Count);

        chapter.MoveFieldUpCommand.Execute(custom);
        Assert.Same(custom, chapter.Fields[^2]);

        chapter.RemoveFieldCommand.Execute(custom);
        Assert.DoesNotContain(custom, chapter.Fields);

        // Fixe Felder sind nicht löschbar.
        var fixedField = chapter.Fields[0];
        chapter.RemoveFieldCommand.Execute(fixedField);
        Assert.Contains(fixedField, chapter.Fields);
    }

    [Fact]
    public void CustomFeld_NichtInAutoKapiteln()
    {
        var (vm, _, _) = MakeVm();
        var anlagenKapitel = vm.Chapters.First(c => c.Art == VorblattKapitelArt.AnlagenBeschriebe);
        int before = anlagenKapitel.Fields.Count;

        anlagenKapitel.AddCustomFieldCommand.Execute(null);

        Assert.Equal(before, anlagenKapitel.Fields.Count);
    }

    // ── Anlagen-Sektionen (Kap. Anlage-/Funktionsbeschrieb) ──

    [Fact]
    public void AnlagenSektionen_FolgenDemAnlagenbestand()
    {
        var (vm, anlagen, _) = MakeVm(anlagenCount: 1);
        var chapter = vm.Chapters.First(c => c.Art == VorblattKapitelArt.AnlagenBeschriebe);

        Assert.Single(chapter.Fields);
        Assert.StartsWith(VorblattChapterCatalog.AnlagenFieldPrefix, chapter.Fields[0].Key);

        anlagen.Add(MakeAnlage("Anlage 2"));
        vm.RebuildAnlagenSections();
        Assert.Equal(2, chapter.Fields.Count);

        // Manuellen Text der verbleibenden Anlage übersteht das Entfernen der anderen.
        var keep = chapter.Fields[1];
        keep.IsManual = true;
        keep.Text = "manueller Beschrieb";
        anlagen.RemoveAt(0);
        vm.RebuildAnlagenSections();

        var remaining = Assert.Single(chapter.Fields);
        Assert.Same(keep, remaining);
        Assert.Equal("manueller Beschrieb", remaining.EffectiveText);
    }

    [Fact]
    public void AnlagenSektion_AutoWertIstFunktionsbeschrieb()
    {
        var (vm, anlagen, _) = MakeVm();
        var field = vm.Chapters.First(c => c.Art == VorblattKapitelArt.AnlagenBeschriebe).Fields[0];

        anlagen[0].Schema.AddManualTextBlock("Versorgung", "Die Anlage versorgt die Halle.");

        Assert.Contains("Die Anlage versorgt die Halle.", field.EffectiveText);
        Assert.True(field.IsFilled);

        field.IsManual = true;
        field.Text = "Eigener Text";
        Assert.Equal("Eigener Text", field.EffectiveText);

        field.ResetToAutoCommand.Execute(null);
        Assert.Contains("Die Anlage versorgt die Halle.", field.EffectiveText);
    }

    [Fact]
    public void AnlagenSektion_LabelAusAnlageInfo()
    {
        var (vm, anlagen, _) = MakeVm();
        anlagen[0].AnlageInfo.AnlagenNummer = "244.2";
        anlagen[0].AnlageInfo.AnlagenBezeichnung = "WC Halle";

        vm.RebuildAnlagenSections();

        var field = vm.Chapters.First(c => c.Art == VorblattKapitelArt.AnlagenBeschriebe).Fields[0];
        Assert.Equal("244.2 – WC Halle", field.Label);
    }

    // ── Kostenzusammenstellung ──

    [Fact]
    public void KostenPreview_BautBkpBloeckeAusAnlagen()
    {
        var (vm, anlagen, _) = MakeVm();
        anlagen[0].AnlageInfo.AnlagenNummer = "244.2";
        anlagen[0].AnlageInfo.AnlagenBezeichnung = "WC Halle";

        vm.RebuildAnlagenSections();

        var block = Assert.Single(vm.KostenPreview);
        Assert.Equal("BKP 244.2 – WC Halle", block.Title);
        Assert.Equal(6, block.Subpositionen.Count); // kein .4 — wie in der Vorlage
        Assert.Equal("244.2.0 Apparate", block.Subpositionen[0]);
        Assert.Equal("244.2.6 Dämmungen", block.Subpositionen[^1]);
        Assert.Equal("Total BKP 244.2", block.TotalLabel);
    }

    [Fact]
    public void KostenPreview_OhneAnlagenNummer_FallbackName()
    {
        var (vm, _, _) = MakeVm();

        vm.RebuildAnlagenSections();

        var block = Assert.Single(vm.KostenPreview);
        Assert.Equal("Anlage 1", block.Title);
        Assert.Equal("Apparate", block.Subpositionen[0]);
    }

    [Fact]
    public void KostenKapitel_CompletionImmerComplete()
    {
        var (vm, _, _) = MakeVm();
        var kosten = vm.Chapters.First(c => c.Art == VorblattKapitelArt.Kosten);

        Assert.Equal(VorblattCompletion.Complete, kosten.Completion);
        Assert.Equal("Automatisch generiert", kosten.CompletionSummary);
    }

    // ── Änderungsprotokoll / Reset ──

    [Fact]
    public void Feldbearbeitung_LandetImAenderungsprotokoll()
    {
        var (vm, _, _) = MakeVm();
        var marker = Guid.NewGuid().ToString("N");

        Field(vm, "vb-fachingenieur", "VBF.Grundlagen").Text = marker;

        Assert.Contains(ChangeLogService.Instance.Entries,
            e => e.Tab == "Vorblätter" && e.NewValue == marker);
    }

    [Fact]
    public void RebuildAnlagenSections_ProtokolliertNichts()
    {
        var (vm, anlagen, _) = MakeVm();
        var marker = Guid.NewGuid().ToString("N");
        anlagen.Add(MakeAnlage(marker));

        vm.RebuildAnlagenSections();

        Assert.DoesNotContain(ChangeLogService.Instance.Entries, e => e.NewValue == marker);
    }

    [Fact]
    public void Reset_LeertTexteUndEntferntEigeneKapitel()
    {
        var (vm, _, _) = MakeVm();
        Field(vm, "vb-apparate", "VAP.Gehaeuse").Text = "Spezifikation";
        vm.Chapters.First(c => c.Key == "vb-apparate").IsIncluded = false;
        vm.AddCustomChapterCommand.Execute(null);

        vm.Reset();

        Assert.Equal(VorblattChapterCatalog.FixedChapterKeys.Count, vm.Chapters.Count);
        Assert.Equal("", Field(vm, "vb-apparate", "VAP.Gehaeuse").Text);
        Assert.True(vm.Chapters.First(c => c.Key == "vb-apparate").IsIncluded);
    }
}
