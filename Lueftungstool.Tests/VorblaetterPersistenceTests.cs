using Lueftungstool.Wpf.Persistence.Tender;
using Lueftungstool.Wpf.Services;
using Lueftungstool.Wpf.Settings;
using Lueftungstool.Wpf.ViewModels;
using Lueftungstool.Wpf.ViewModels.Tender;
using System.IO;
using System.Text.Json;

namespace Lueftungstool.Tests;

/// <summary>
/// Persistenz der projektweiten Vorblätter: Roundtrip über ToDto/ApplyDto,
/// Feld-Konfiguration (IsIncluded/Reihenfolge/eigene Felder), ANL.*-Zuordnung,
/// Kompatibilität (unbekannte/fehlende Keys) und Vorlagen-Semantik.
/// </summary>
public class VorblaetterPersistenceTests
{
    /// <summary>Baut zwei VMs über derselben Anlagen-Liste (Load-Szenario: Anlagen zuerst).</summary>
    private static (VorblaetterViewModel Source, VorblaetterViewModel Target, List<AnlageContentVm> Anlagen)
        MakePair(int anlagenCount = 1)
    {
        var info = new AnlagenInfoViewModel();
        var anlagen = new List<AnlageContentVm>();
        for (int i = 0; i < anlagenCount; i++)
            anlagen.Add(VorblaetterViewModelTests.MakeAnlage($"Anlage {i + 1}"));

        VorblaetterViewModel Make() => new(
            info,
            () => anlagen,
            () => new AppSettings(),
            new VorblattTemplateStore(Path.Combine(Path.GetTempPath(), "vcalc-tests",
                Guid.NewGuid().ToString("N"), "vorblatt_vorlagen.json")));

        return (Make(), Make(), anlagen);
    }

    [Fact]
    public void Roundtrip_ErhaeltTexteKonfigurationUndEigeneKapitel()
    {
        var (source, target, _) = MakePair();

        // Freitext + manuell übersteuertes Auto-Feld
        source.Chapters.First(c => c.Key == "vb-fachingenieur")
            .Fields.First(f => f.Key == "VBF.Grundlagen").Text = "Es gelten die Vertragsgrundlagen.";
        var projekt = source.Chapters.First(c => c.Key == "titelblatt")
            .Fields.First(f => f.Key == "TB.Projekt");
        projekt.IsManual = true;
        projekt.Text = "Manueller Projekttitel";

        // Kapitel + Feld ausblenden
        source.Chapters.First(c => c.Key == "vb-isolierungen").IsIncluded = false;
        source.Chapters.First(c => c.Key == "vb-armaturen")
            .Fields.First(f => f.Key == "VAI.Regenhut").IsIncluded = false;

        // Eigene Kapitel + eigenes Feld
        source.AddCustomChapterCommand.Execute(null);
        source.Chapters[^1].Title = "Kapitel A";
        source.Chapters[^1].Fields[0].Text = "Inhalt A";
        var apparate = source.Chapters.First(c => c.Key == "vb-apparate");
        apparate.AddCustomFieldCommand.Execute(null);
        apparate.Fields[^1].Label = "Sonderfeld";
        apparate.Fields[^1].Text = "Sondertext";

        target.ApplyDto(source.ToDto());

        Assert.Equal("Es gelten die Vertragsgrundlagen.",
            target.Chapters.First(c => c.Key == "vb-fachingenieur")
                .Fields.First(f => f.Key == "VBF.Grundlagen").Text);

        var projekt2 = target.Chapters.First(c => c.Key == "titelblatt")
            .Fields.First(f => f.Key == "TB.Projekt");
        Assert.True(projekt2.IsManual);
        Assert.Equal("Manueller Projekttitel", projekt2.EffectiveText);

        Assert.False(target.Chapters.First(c => c.Key == "vb-isolierungen").IsIncluded);
        Assert.False(target.Chapters.First(c => c.Key == "vb-armaturen")
            .Fields.First(f => f.Key == "VAI.Regenhut").IsIncluded);

        var customChapter = Assert.Single(target.Chapters.Where(c => !c.IsFixed));
        Assert.Equal("Kapitel A", customChapter.Title);
        Assert.Equal("Inhalt A", customChapter.Fields[0].Text);

        var sonderfeld = target.Chapters.First(c => c.Key == "vb-apparate")
            .Fields.First(f => f.IsCustom);
        Assert.Equal("Sonderfeld", sonderfeld.Label);
        Assert.Equal("Sondertext", sonderfeld.Text);
        Assert.True(sonderfeld.IsMultiline);
    }

    [Fact]
    public void Roundtrip_ErhaeltFeldReihenfolge()
    {
        var (source, target, _) = MakePair();
        var chapter = source.Chapters.First(c => c.Key == "vb-ausfuehrung"); // Instruktion, Dokumentation

        chapter.MoveFieldDownCommand.Execute(chapter.Fields[0]); // → Dokumentation, Instruktion

        target.ApplyDto(source.ToDto());

        var keys = target.Chapters.First(c => c.Key == "vb-ausfuehrung")
            .Fields.Select(f => f.Key).ToList();
        Assert.Equal(new[] { "VAU.Dokumentation", "VAU.Instruktion" }, keys);
    }

    [Fact]
    public void Roundtrip_ErhaeltAnlagenSektionstexte()
    {
        var (source, target, _) = MakePair();
        var field = source.Chapters.First(c => c.Art == VorblattKapitelArt.AnlagenBeschriebe).Fields[0];
        field.IsManual = true;
        field.Text = "Manueller Anlagenbeschrieb";

        target.ApplyDto(source.ToDto());

        var field2 = target.Chapters.First(c => c.Art == VorblattKapitelArt.AnlagenBeschriebe).Fields[0];
        Assert.Equal(field.Key, field2.Key); // gleiche Anlage → gleicher ANL.*-Key
        Assert.True(field2.IsManual);
        Assert.Equal("Manueller Anlagenbeschrieb", field2.EffectiveText);
    }

    [Fact]
    public void ApplyDto_Null_BehaeltDefaultKapitelsatz()
    {
        var (vm, _, _) = MakePair();
        int count = vm.Chapters.Count;

        vm.ApplyDto(null);

        Assert.Equal(count, vm.Chapters.Count);
        Assert.All(vm.Chapters, c => Assert.True(c.IsFixed));
    }

    [Fact]
    public void ApplyDto_UnbekannteKeysWerdenIgnoriert_FehlendeBleibenDefault()
    {
        var (vm, _, _) = MakePair();
        var dto = new VorblaetterDto
        {
            Kapitel =
            {
                new VorblattKapitelDto
                {
                    Key = "vb-fachingenieur",
                    IsFixed = true,
                    Felder =
                    {
                        new VorblattFeldDto { Key = "VBF.GibtEsNichtMehr", Text = "verwaist" },
                        new VorblattFeldDto { Key = "VBF.Objektbedingungen", Text = "Bedingung X" },
                    }
                },
                new VorblattKapitelDto { Key = "gibt-es-nicht", IsFixed = true },
            }
        };

        vm.ApplyDto(dto);

        var chapter = vm.Chapters.First(c => c.Key == "vb-fachingenieur");
        Assert.Equal("Bedingung X", chapter.Fields.First(f => f.Key == "VBF.Objektbedingungen").Text);
        Assert.Equal("", chapter.Fields.First(f => f.Key == "VBF.Grundlagen").Text); // fehlt im DTO → Default
        Assert.DoesNotContain(chapter.Fields, f => f.Key == "VBF.GibtEsNichtMehr");
        Assert.DoesNotContain(vm.Chapters, c => c.Key == "gibt-es-nicht");
    }

    [Fact]
    public void ApplyDto_ProtokolliertKeineAenderungen()
    {
        var (vm, _, _) = MakePair();
        var marker = Guid.NewGuid().ToString("N");
        var dto = new VorblaetterDto
        {
            Kapitel =
            {
                new VorblattKapitelDto
                {
                    Key = "vb-fachingenieur",
                    IsFixed = true,
                    Felder = { new VorblattFeldDto { Key = "VBF.Grundlagen", Text = marker } }
                }
            }
        };

        vm.ApplyDto(dto);

        Assert.DoesNotContain(ChangeLogService.Instance.Entries, e => e.NewValue == marker);
    }

    [Fact]
    public void VorblaetterDto_JsonRoundtrip()
    {
        var (source, target, _) = MakePair();
        source.Chapters.First(c => c.Key == "vb-kanaele")
            .Fields.First(f => f.Key == "VKR.Kanaele").Text = "JSON-Test";
        source.AddCustomChapterCommand.Execute(null);
        source.Chapters[^1].Title = "Eigenes";

        var json = JsonSerializer.Serialize(source.ToDto());
        var restored = JsonSerializer.Deserialize<VorblaetterDto>(json);

        Assert.NotNull(restored);
        target.ApplyDto(restored);

        Assert.Equal("JSON-Test",
            target.Chapters.First(c => c.Key == "vb-kanaele")
                .Fields.First(f => f.Key == "VKR.Kanaele").Text);
        Assert.Contains(target.Chapters, c => !c.IsFixed && c.Title == "Eigenes");
    }

    // ── Vorlagen-Semantik ──

    [Fact]
    public void ToTemplateDto_EnthaeltKeineAnlagenSektionen()
    {
        var (source, _, _) = MakePair();
        var anlField = source.Chapters.First(c => c.Art == VorblattKapitelArt.AnlagenBeschriebe).Fields[0];
        anlField.IsManual = true;
        anlField.Text = "projektspezifisch";
        source.Chapters.First(c => c.Key == "vb-apparate")
            .Fields.First(f => f.Key == "VAP.Gehaeuse").Text = "Standardtext";

        var vorlage = source.ToTemplateDto("Test");

        Assert.DoesNotContain(vorlage.Kapitel.SelectMany(k => k.Felder),
            f => f.Key!.StartsWith(VorblattChapterCatalog.AnlagenFieldPrefix));
        Assert.Contains(vorlage.Kapitel.SelectMany(k => k.Felder),
            f => f.Key == "VAP.Gehaeuse" && f.Text == "Standardtext");
    }

    [Fact]
    public void ApplyTemplateDto_LaesstAnlagenSektionenUnberuehrt()
    {
        var (source, target, _) = MakePair();
        source.Chapters.First(c => c.Key == "vb-apparate")
            .Fields.First(f => f.Key == "VAP.Gehaeuse").Text = "Standardtext";
        var vorlage = source.ToTemplateDto("Test");

        var anlField = target.Chapters.First(c => c.Art == VorblattKapitelArt.AnlagenBeschriebe).Fields[0];
        anlField.IsManual = true;
        anlField.Text = "bleibt erhalten";

        target.ApplyTemplateDto(vorlage);

        Assert.Equal("Standardtext",
            target.Chapters.First(c => c.Key == "vb-apparate")
                .Fields.First(f => f.Key == "VAP.Gehaeuse").Text);
        var anlField2 = target.Chapters.First(c => c.Art == VorblattKapitelArt.AnlagenBeschriebe).Fields[0];
        Assert.True(anlField2.IsManual);
        Assert.Equal("bleibt erhalten", anlField2.EffectiveText);
    }
}
