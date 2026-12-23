using System.Collections.ObjectModel;
using Lueftungstool.Wpf.Factories;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Persistence;
using Lueftungstool.Wpf.Services;
using Lueftungstool.Wpf.ViewModels;
using Lueftungstool.Wpf.ViewModels.Reporting;

namespace Lueftungstool.Tests;

/// <summary>
/// Apparateliste des Wartungsdokuments: Auswahl und Zusatzangaben überstehen Änderungen am Schema
/// und das Speichern; die Wärmerückgewinnung steht von selbst darin, mit den Arbeiten ihrer Bauart.
/// Früher entstand die Liste bei jeder Änderung neu, und alles Eingetragene war weg.
/// </summary>
public class WartungsdokumentApparateTests
{
    private static PlantComponentEntry Filter(int nummer, string name = "Filter") => new()
    {
        Name = name,
        Bezeichnung = name,
        Typ = PlantComponentType.Filter,
        Source = PlantComponentSource.SchemaDerived,
        SchemaApparatId = nummer,
        RelevantForWartungsdokument = true,
    };

    private static (MaintenanceDocumentViewModel Vm, ObservableCollection<PlantComponentEntry> Verzeichnis) Dokument(
        params PlantComponentEntry[] eintraege)
    {
        var verzeichnis = new ObservableCollection<PlantComponentEntry>(eintraege);
        return (new MaintenanceDocumentViewModel { PlantComponentRegistry = verzeichnis }, verzeichnis);
    }

    private static AnlageContentVm Reiter(AnlageViewModel anlage) => new(
        anlage, new SystemSizingViewModel(new RoomsViewModel()), new TemperaturenViewModel(),
        new FunctionalDescriptionViewModel(), new MaintenanceDocumentViewModel(), new InbetriebnahmeViewModel());

    private static void NeuAufbauen(
        MaintenanceDocumentViewModel vm, ObservableCollection<PlantComponentEntry> verzeichnis,
        params PlantComponentEntry[] eintraege)
    {
        vm.BeginRegistryRebuild();
        verzeichnis.Clear();
        foreach (var e in eintraege) verzeichnis.Add(e);
        vm.EndRegistryRebuild();
    }

    /// <summary>
    /// Zwei gleich heissende Filter: Fällt der erste weg, darf der zweite nicht dessen Angaben
    /// bekommen. Kommt der erste zurück («Rückgängig»), hat er sie wieder.
    /// </summary>
    [Fact]
    public void Angaben_FolgenDemApparat_NichtSeinemPlatzInDerListe()
    {
        var (vm, verzeichnis) = Dokument(Filter(1), Filter(2));
        vm.AvailableDevices[0].Einbauort = "Dach";
        vm.AvailableDevices[1].Einbauort = "Keller";
        vm.AvailableDevices[1].IsSelected = false;

        NeuAufbauen(vm, verzeichnis, Filter(2));
        var zweiter = Assert.Single(vm.AvailableDevices);
        Assert.Equal("Keller", zweiter.Einbauort);
        Assert.False(zweiter.IsSelected);

        NeuAufbauen(vm, verzeichnis, Filter(1), Filter(2));
        Assert.Equal(["Dach", "Keller"], vm.AvailableDevices.Select(d => d.Einbauort));
    }

    /// <summary>Die eingebaute Vorgabeliste war nie in der Anlage; ihr Verschwinden ist keine Änderung.</summary>
    [Fact]
    public void LetzteAenderungen_MeldenNurWasInDerAnlageWar()
    {
        var (vm, verzeichnis) = Dokument(Filter(1, "Filter ZUL"));
        Assert.Empty(vm.ChangeImpactPanel.Entries);

        vm.AvailableDevices[0].Bezeichnung = "Mein Filter"; // eine eigene Bezeichnung ist kein Umbau
        NeuAufbauen(vm, verzeichnis, Filter(1, "Filter ZUL"));
        Assert.Empty(vm.ChangeImpactPanel.Entries);

        NeuAufbauen(vm, verzeichnis, Filter(1, "Filter ZUL"), Filter(2, "Filter ABL"));
        Assert.Contains("Filter ABL", Assert.Single(vm.ChangeImpactPanel.Entries).Subject);
    }

    [Fact]
    public void NeuerAufbau_BehaeltHandangefuegteUndDieMarkierung()
    {
        var (vm, verzeichnis) = Dokument(Filter(1), Filter(2));
        vm.AddCustomDeviceCommand.Execute(null);
        vm.SelectedDevice!.Bezeichnung = "Hebebühne";
        Assert.Equal("Hebebühne", vm.SelectedDevice.Name);
        vm.SelectedDevice = vm.AvailableDevices[1];
        Assert.False(vm.RemoveCustomDeviceCommand.CanExecute(null));

        NeuAufbauen(vm, verzeichnis, Filter(1), Filter(2), Filter(3));

        Assert.Equal(4, vm.AvailableDevices.Count);
        Assert.Same(vm.AvailableDevices[1], vm.SelectedDevice);

        vm.SelectedDevice = vm.AvailableDevices.Single(d => d.VonHand);
        Assert.True(vm.RemoveCustomDeviceCommand.CanExecute(null));
        vm.RemoveCustomDeviceCommand.Execute(null);
        Assert.Equal(3, vm.AvailableDevices.Count);
    }

    [Fact]
    public void Angaben_UeberstehenSpeichernUndOeffnen()
    {
        var (vm, _) = Dokument(Filter(1), Filter(2));
        Assert.Null(vm.ToDto().Apparate); // nichts Eigenes, nichts in der Datei

        vm.AvailableDevices[0].IsSelected = false;
        vm.AvailableDevices[1].Filterklasse = "laut Datenblatt";
        vm.AddCustomDeviceCommand.Execute(null);
        vm.SelectedDevice!.Bezeichnung = "Hebebühne";

        var datei = ProjectSerializer.FromJson(ProjectSerializer.ToJson(new ProjectDto
        {
            Anlagen = { new AnlageDto { Name = "A", Wartungsdokument = vm.ToDto() } }
        })).Anlagen[0];

        var (geladen, _) = Dokument(Filter(1), Filter(2));
        geladen.ApplyDto(datei.Wartungsdokument);

        Assert.False(geladen.AvailableDevices[0].IsSelected);
        Assert.True(geladen.AvailableDevices[1].IsSelected);
        Assert.Equal("laut Datenblatt", geladen.AvailableDevices[1].Filterklasse);
        Assert.Equal("Hebebühne", Assert.Single(geladen.AvailableDevices, d => d.VonHand).Name);

        // «Neu» und ältere Dateien: keine Angaben, keine fremden Apparate
        geladen.ApplyDto(null);
        Assert.Equal(2, geladen.AvailableDevices.Count);
        Assert.Null(geladen.ToDto().Apparate);
    }

    [Fact]
    public void Waermerueckgewinnung_StehtInDerListe_SolangeDieAnlageEineHat()
    {
        var anlage = new AnlageViewModel { Name = "Anlage 1" };
        var schema = anlage.Schema;
        Assert.True(schema.ApplyAnlagenArt(AnlagenArt.ZuUndAbluft));
        schema.ApplyAnlageTemplate(new AnlageTemplateOptions
        {
            Wrg = WrgTyp.Rotationswaermetauscher, Heizen = true, ReplaceExisting = true,
        });
        using var tab = Reiter(anlage);
        var vm = tab.MaintenanceDocument;

        var wrg = Assert.Single(vm.AvailableDevices, d => d.Name == "Wärmerückgewinnung");
        Assert.Equal("Rotationswärmetauscher", wrg.WrgTypBezeichnung);

        schema.SelectedWrgTyp = WrgTyp.KVS;
        wrg = Assert.Single(vm.AvailableDevices, d => d.Name == "Wärmerückgewinnung");
        Assert.Equal("Kreislaufverbundsystem (KVS)", wrg.WrgTypBezeichnung);

        schema.WrgEnabled = false;
        Assert.DoesNotContain(vm.AvailableDevices, d => d.Name == "Wärmerückgewinnung");
    }

    /// <summary>Der Assistent vergibt die Apparatenummern neu: Angaben zur alten Kette gelten nicht mehr.</summary>
    [Fact]
    public void KetteErsetzt_AlteAngabenGehenNichtAufNeueApparateUeber()
    {
        var anlage = new AnlageViewModel { Name = "Anlage 1" };
        var vorlage = new AnlageTemplateOptions { Wrg = null, Heizen = true, ReplaceExisting = true };
        anlage.Schema.ApplyAnlageTemplate(vorlage);
        using var tab = Reiter(anlage);
        foreach (var d in tab.MaintenanceDocument.AvailableDevices)
            d.Einbauort = "Dach";

        anlage.Schema.ApplyAnlageTemplate(vorlage);

        Assert.NotEmpty(tab.MaintenanceDocument.AvailableDevices);
        Assert.DoesNotContain(tab.MaintenanceDocument.AvailableDevices, d => d.Einbauort == "Dach" && d.Typ != ApparatTyp.Mischbox);
    }

    [Theory]
    [InlineData("Plattenwärmetauscher", "Bypassklappe", "Riemen", "Umwälzpumpe")]
    [InlineData("Rotationswärmetauscher", "Riemen", "Bypassklappe", "Umwälzpumpe")]
    [InlineData("Kreislaufverbundsystem (KVS)", "Umwälzpumpe", "Bypassklappe", "Riemen")]
    public void Wartungsarbeiten_PassenZurBauart(string bauart, string dabei, string nicht1, string nicht2)
    {
        var text = Text(new MaintenanceDeviceSelection
        {
            Typ = ApparatTyp.Geraet, Name = "Wärmerückgewinnung", WrgTypBezeichnung = bauart, IsSelected = true,
        });

        Assert.Contains(dabei, text);
        Assert.DoesNotContain(nicht1, text);
        Assert.DoesNotContain(nicht2, text);
    }

    /// <summary>Ein von Hand angefügter Apparat ist keine Wärmerückgewinnung, eine Regelklappe keine Brandschutzklappe.</summary>
    [Fact]
    public void FremdeArbeitenUndHinweise_StehenNichtMehrDabei()
    {
        var hand = Text(new MaintenanceDeviceSelection { Typ = ApparatTyp.Geraet, Name = "Hebebühne", IsSelected = true });
        Assert.DoesNotContain("Tauscherflächen", hand);
        Assert.DoesNotContain("WRG", hand);

        var klappe = Text(new MaintenanceDeviceSelection { Typ = ApparatTyp.Mischbox, Name = "Umluftklappe", IsSelected = true });
        Assert.DoesNotContain("Brandschutz", klappe);

        var brand = Text(new MaintenanceDeviceSelection
        {
            Typ = ApparatTyp.Mischbox, Name = "BSK 1", BrandschutzRelevant = true, IsSelected = true,
        });
        Assert.Contains("BRANDSCHUTZKLAPPE – BSK 1", brand);
        Assert.Contains("Brandschutzrelevante Funktionen", brand);
    }

    /// <summary>
    /// Der PDF-Block folgt dem Bereich: nur angekreuzte Apparate, mit Zusatzangaben und Kopf.
    /// Früher druckte er immer alle Apparate, mit einer eigenen, kürzeren Arbeitsliste.
    /// </summary>
    [Fact]
    public void PdfBlock_FolgtAuswahlUndAngabenDesBereichs()
    {
        var anlage = new AnlageViewModel { Name = "Anlage 1" };
        anlage.Schema.ApplyAnlagenArt(AnlagenArt.ZuUndAbluft);
        anlage.Schema.ApplyAnlageTemplate(new AnlageTemplateOptions
        {
            Wrg = WrgTyp.Rotationswaermetauscher, Heizen = true, ReplaceExisting = true,
        });
        using var tab = Reiter(anlage);
        var vm = tab.MaintenanceDocument;
        vm.VerantwortlicheStelle = "Technischer Dienst";
        vm.DatumRevisionsstand = "Rev. B";
        foreach (var d in vm.AvailableDevices.Where(d => d.Typ == ApparatTyp.Ventilator)) d.IsSelected = false;
        var filter = vm.AvailableDevices.First(d => d.Typ == ApparatTyp.Filter);
        Assert.Contains(filter.Medium, new[] { "AUL", "ZUL" });
        filter.Einbauort = "Dachzentrale";

        var text = Pdf(tab);

        Assert.Contains("Technischer Dienst", text);
        Assert.Contains("Rev. B", text);
        Assert.Contains($"[Filter] - {filter.Medium}", text);
        Assert.Contains("Einbauort: Dachzentrale", text);
        Assert.Contains("Wärmerückgewinnung [Rotationswärmetauscher]", text);
        Assert.Contains("Riemen", text);
        Assert.DoesNotContain("[Ventilator]", text);

        foreach (var d in vm.AvailableDevices) d.IsSelected = false;
        Assert.Contains("Keine Apparate gewählt", Pdf(tab));
    }

    /// <summary>Die Textschrift kennt ☐ nicht und druckte ein «?»; das Kästchen braucht die Symbolschrift.</summary>
    [Fact]
    public void Ankreuzkaestchen_StehtInDerSymbolschrift()
    {
        var absatz = MigraDocReportComposer.AddZeileMitKaestchen(
            new MigraDoc.DocumentObjectModel.Document().AddSection(), "Ergebnis: ☐ Bestanden  ☐ Nicht bestanden");

        var kaestchen = absatz.Elements.OfType<MigraDoc.DocumentObjectModel.FormattedText>().ToList();
        Assert.Equal(2, kaestchen.Count);
        Assert.All(kaestchen, k => Assert.Equal("Segoe UI Symbol", k.Font.Name));
        Assert.All(absatz.Elements.OfType<MigraDoc.DocumentObjectModel.Text>(), t => Assert.DoesNotContain("☐", t.Content));
        Assert.Equal("seguisym.ttf",
            new Lueftungstool.Wpf.Utilities.WindowsFontResolver().ResolveTypeface("Segoe UI Symbol", false, false)!.FaceName);
    }

    private static string Pdf(AnlageContentVm tab) => Reporting.ReportTextCollector.CollectText(
        MigraDocReportComposer.Build(
            ReportContextFactory.CreateForAnlage(tab, new AnlagenInfoViewModel { ProjektName = "Test" }, new RoomsViewModel()),
            new[] { new ReportBlockSpec(ReportBlockId.Wartungsdokument, "Wartungsdokument") },
            includeToc: false));

    private static string Text(MaintenanceDeviceSelection apparat)
    {
        var text = MaintenanceDocumentBuilder.Build(
            "Projekt", "", "", "", "", "Jährlich", "", "", [apparat]).FullText;
        var von = text.IndexOf("3.1", StringComparison.Ordinal);
        Assert.True(von >= 0);
        return text[von..];
    }
}
