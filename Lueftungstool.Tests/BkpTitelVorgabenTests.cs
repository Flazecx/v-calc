using System.IO;
using System.Linq;
using Lueftungstool.Core.Domain.Tender;
using Lueftungstool.Wpf.Factories;
using Lueftungstool.Wpf.Persistence;
using Lueftungstool.Wpf.Services;
using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Tests;

/// <summary>
/// Titel der BKP-Kapitel: Das Programm schlägt eigene Kurztitel vor; der Anwender kann sie
/// unter «Eigene Vorgaben» ändern, ergänzen oder leeren. Die Titel in diesen Tests sind frei
/// erfunden.
/// </summary>
[Collection(EigeneVorgabenCollection.Name)]
public class BkpTitelVorgabenTests : IDisposable
{
    private readonly string _file = Path.Combine(Path.GetTempPath(), $"vcalc-test-bkp-{Guid.NewGuid():N}.json");

    public BkpTitelVorgabenTests()
    {
        VorgabenStore.OverrideFilePath = _file;
        EigeneVorgaben.Zuruecksetzen();
    }

    public void Dispose()
    {
        EigeneVorgaben.Zuruecksetzen();
        VorgabenStore.OverrideFilePath = null;
        if (File.Exists(_file)) File.Delete(_file);
    }

    private static VorgabenDto MitTiteln(params (string code, string titel)[] titel) => new()
    {
        BkpTitel = titel.Select(t => new BkpTitelDto { Code = t.code, Titel = t.titel }).ToList(),
    };

    // ── Nachschlagen ─────────────────────────────────────────────────────────

    [Fact]
    public void OhneEigeneTitel_GiltDerVorschlagDesProgramms()
    {
        Assert.Equal("Kanäle und Leitungen", TenderBkpTitles.GetTitle("244.1"));
        Assert.Equal("Regelung", TenderBkpTitles.GetTitle(" 244.3 "));        // Leerzeichen zählen nicht
        Assert.Equal("BKP 244.1.0", TenderBkpTitles.GetTitle("244.1.0"));      // ohne Eintrag nur die Nummer
        Assert.Equal("Ohne BKP-Zuordnung", TenderBkpTitles.GetTitle(""));
        Assert.Equal("Ohne BKP-Zuordnung", TenderBkpTitles.GetTitle(null));
    }

    [Fact]
    public void EigeneTitel_ErsetzenDenVorschlagGanz()
    {
        EigeneVorgaben.Anwenden(MitTiteln(("244.1", "Luftleitungen"), ("300", "Elektroanlagen")));

        Assert.Equal("Luftleitungen", TenderBkpTitles.GetTitle("244.1"));
        Assert.Equal("Elektroanlagen", TenderBkpTitles.GetTitle("300"));
        Assert.Equal("BKP 244.0", TenderBkpTitles.GetTitle("244.0"));          // nicht mehr in der Liste
    }

    [Fact]
    public void LeereListe_HeisstKeineTitel()
    {
        EigeneVorgaben.Anwenden(new VorgabenDto { BkpTitel = new() });

        Assert.Equal("BKP 244.1", TenderBkpTitles.GetTitle("244.1"));
        Assert.Equal("BKP 244", TenderBkpTitles.GetTitle("244"));
    }

    [Fact]
    public void Zuruecksetzen_StelltDenVorschlagWiederHer()
    {
        EigeneVorgaben.Anwenden(MitTiteln(("244.1", "Luftleitungen")));
        EigeneVorgaben.Zuruecksetzen();

        Assert.Equal("Kanäle und Leitungen", TenderBkpTitles.GetTitle("244.1"));
    }

    [Fact]
    public void UnvollstaendigeUndDoppelteEintraege_WerdenSinnvollGelesen()
    {
        EigeneVorgaben.Anwenden(MitTiteln(
            ("244.1", "Erster Titel"),
            ("244.1", "Zweiter Titel"),      // gleiche Nummer: der spätere gilt
            ("244.2", "   "),                // ohne Titel: kein Eintrag
            ("", "Ohne Nummer")));           // ohne Nummer: kein Eintrag

        Assert.Equal("Zweiter Titel", TenderBkpTitles.GetTitle("244.1"));
        Assert.Equal("BKP 244.2", TenderBkpTitles.GetTitle("244.2"));
        Assert.Equal("Ohne BKP-Zuordnung", TenderBkpTitles.GetTitle(""));
    }

    [Fact]
    public void Ausschreibung_NimmtDenEigenenTitelAlsKapitelueberschrift()
    {
        EigeneVorgaben.Anwenden(MitTiteln(("244.1", "Luftleitungen")));
        var positionen = new[]
        {
            new AssignedTenderPosition
            {
                BkpCode = "244.1", Title = "Rohr", TenderText = "Text", Unit = "m",
                Quantity = 12, IsIncluded = true, SortOrder = 10,
            },
        };

        var kapitel = Assert.Single(
            ReportContextFactory.BuildTenderSnapshotFromPositions(positionen, "Anlage 1").Chapters);

        Assert.Equal("244.1", kapitel.BkpCode);
        Assert.Equal("Luftleitungen", kapitel.Title);
    }

    // ── Dialog ───────────────────────────────────────────────────────────────

    [Fact]
    public void Dialog_ErstesOeffnen_ZeigtDenVorschlag()
    {
        var vm = new VorgabenViewModel();

        Assert.Equal(TenderBkpTitles.Vorschlag.Select(v => v.Code), vm.BkpTitel.Select(z => z.Code));
        Assert.Equal(TenderBkpTitles.Vorschlag.Select(v => v.Title), vm.BkpTitel.Select(z => z.Titel));
        Assert.Null(vm.ToDto().BkpTitel);          // unverändert: nicht als eigene Titel festschreiben
    }

    [Fact]
    public void Dialog_GeaenderterTitel_WirdGespeichertUndGiltSofort()
    {
        var vm = new VorgabenViewModel();
        vm.BkpTitel.Single(z => z.Code == "244.1").Titel = "  Luftleitungen  ";
        vm.BkpTitelHinzufuegenCommand.Execute(null);
        vm.SelectedBkpTitel!.Code = "244.8";
        vm.SelectedBkpTitel!.Titel = "Inbetriebnahme";

        vm.Speichern();

        Assert.Equal("Luftleitungen", TenderBkpTitles.GetTitle("244.1"));
        Assert.Equal("Inbetriebnahme", TenderBkpTitles.GetTitle("244.8"));
        Assert.Equal("Apparate", TenderBkpTitles.GetTitle("244.0"));           // übrige Zeilen bleiben

        var wieder = new VorgabenViewModel();                                  // liest die Datei
        Assert.Equal("Luftleitungen", wieder.BkpTitel.Single(z => z.Code == "244.1").Titel);
        Assert.Contains(wieder.BkpTitel, z => z.Code == "244.8" && z.Titel == "Inbetriebnahme");
    }

    [Fact]
    public void Dialog_AlleTitelGeloescht_BleibtLeerUndKommtNichtAlsVorschlagZurueck()
    {
        var vm = new VorgabenViewModel();
        while (vm.BkpTitel.Count > 0)
        {
            vm.SelectedBkpTitel = vm.BkpTitel[0];
            vm.BkpTitelEntfernenCommand.Execute(null);
        }

        vm.Speichern();

        Assert.Equal("BKP 244.1", TenderBkpTitles.GetTitle("244.1"));
        Assert.Empty(new VorgabenViewModel().BkpTitel);
    }

    [Fact]
    public void Dialog_VorschlagWiederherstellen_SchreibtKeineEigenenTitelMehr()
    {
        VorgabenStore.Save(MitTiteln(("244.1", "Luftleitungen")));
        var vm = new VorgabenViewModel();
        Assert.Equal("Luftleitungen", Assert.Single(vm.BkpTitel).Titel);

        vm.BkpVorschlagWiederherstellenCommand.Execute(null);
        vm.Speichern();

        Assert.Null(VorgabenStore.Load().BkpTitel);
        Assert.Equal("Kanäle und Leitungen", TenderBkpTitles.GetTitle("244.1"));
    }

    [Fact]
    public void Dialog_LeereZeilen_WerdenNichtGespeichert()
    {
        var vm = new VorgabenViewModel();
        vm.BkpTitelHinzufuegenCommand.Execute(null);        // bleibt leer

        Assert.Null(vm.ToDto().BkpTitel);                    // weiterhin der unveränderte Vorschlag
    }

    [Fact]
    public void Dialog_EntfernenOhneAuswahl_IstGesperrt()
    {
        var vm = new VorgabenViewModel();

        Assert.False(vm.BkpTitelEntfernenCommand.CanExecute(null));
        vm.SelectedBkpTitel = vm.BkpTitel[0];
        Assert.True(vm.BkpTitelEntfernenCommand.CanExecute(null));
    }

    [Fact]
    public void AelterVorgabenDatei_OhneBkpTitel_ZeigtDenVorschlag()
    {
        File.WriteAllText(_file, "{ \"FileType\": \"Vorgaben\", \"Luftraten\": [] }");

        Assert.Null(VorgabenStore.Load().BkpTitel);
        Assert.Equal(TenderBkpTitles.Vorschlag.Count, new VorgabenViewModel().BkpTitel.Count);
    }
}
