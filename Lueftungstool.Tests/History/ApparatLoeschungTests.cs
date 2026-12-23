using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services;
using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Tests.History;

/// <summary>
/// «Rückgängig» nach dem Löschen eines Apparats: Er kommt an seinen Platz zurück, mit Werten,
/// IO-Punkten und seiner Stelle in der Schallkette. Früher war «Rückgängig» an einen Verlauf
/// gebunden, in den nie etwas geschrieben wurde.
/// </summary>
public class ApparatLoeschungTests
{
    private static SchemaViewModel Anlage(bool umluft = false)
    {
        var vm = new SchemaViewModel();
        Assert.True(vm.ApplyAnlagenArt(AnlagenArt.ZuUndAbluft));
        vm.ApplyAnlageTemplate(new AnlageTemplateOptions
        {
            Wrg = WrgTyp.Plattentauscher,
            Heizen = true,
            Kuehlen = true,
            Umluft = umluft,
            ReplaceExisting = true,
        });
        return vm;
    }

    private static DeviceViewModel Einziger(SchemaViewModel vm, ApparatTyp typ, Medium medium)
        => Assert.Single(vm.Devices, d => d.Typ == typ && d.Medium == medium);

    [Fact]
    public void NachDemAssistenten_GibtEsNichtsRueckgaengigZuMachen()
    {
        var vm = Anlage();

        Assert.False(vm.UndoCommand.CanExecute(null));
        Assert.Null(vm.UndoBeschreibung);
    }

    [Fact]
    public void LoeschenUndRueckgaengig_ApparatStehtWiederMitSeinenWertenAmPlatz()
    {
        var vm = Anlage();
        var erhitzer = Einziger(vm, ApparatTyp.Lufterhitzer, Medium.Zuluft);
        erhitzer.Params["dp"] = "77";
        erhitzer.Name = "Lufterhitzer Halle";
        var platz = vm.Devices.IndexOf(erhitzer);
        var x = erhitzer.X;
        var anzahl = vm.Devices.Count;

        vm.RemoveCommand.Execute(erhitzer);

        Assert.Equal(anzahl - 1, vm.Devices.Count);
        Assert.True(vm.UndoCommand.CanExecute(null));
        Assert.Contains("Lufterhitzer Halle", vm.UndoBeschreibung);

        vm.UndoCommand.Execute(null);

        Assert.Equal(anzahl, vm.Devices.Count);
        Assert.Same(erhitzer, vm.Devices[platz]);
        Assert.Equal("77", erhitzer.Params["dp"]);
        Assert.Equal(x, erhitzer.X, 3);
        Assert.Same(erhitzer, vm.SelectedDevice);
        Assert.False(vm.UndoCommand.CanExecute(null));
        Assert.True(vm.RedoCommand.CanExecute(null));
    }

    [Fact]
    public void Wiederholen_LoeschtErneut_UndLaesstSichWiederZuruecknehmen()
    {
        var vm = Anlage();
        var filter = Einziger(vm, ApparatTyp.Filter, Medium.Abluft);

        vm.RemoveCommand.Execute(filter);
        vm.UndoCommand.Execute(null);
        vm.RedoCommand.Execute(null);
        Assert.DoesNotContain(filter, vm.Devices);

        vm.UndoCommand.Execute(null);
        Assert.Contains(filter, vm.Devices);
    }

    /// <summary>Rechnung, I/O-Liste und Anpassungen an Datenpunkten sind danach wie vorher.</summary>
    [Fact]
    public void Rueckgaengig_IoListeUndAnpassungenWieVorher()
    {
        var vm = Anlage();
        var ventilator = Einziger(vm, ApparatTyp.Ventilator, Medium.Zuluft);
        var eintrag = vm.IoList.First(e => e.SourceDeviceId == ventilator.Id);
        var schluessel = eintrag.SourceKey!;
        var id = eintrag.Id;

        string Liste() => string.Join("\n", vm.IoList.Select(e => $"{e.SourceKey}|{e.Bezeichnung}|{e.Id}"));
        string Punkte() => string.Join("\n", vm.IoPoints
            .Select(p => $"{p.Name}|{p.AttachedDeviceId}|{p.IoEntryReferenceId}").OrderBy(t => t));
        var (liste, punkte) = (Liste(), Punkte());

        vm.RemoveCommand.Execute(ventilator);
        Assert.DoesNotContain(vm.IoList, e => e.SourceKey == schluessel);

        vm.UndoCommand.Execute(null);

        Assert.Equal(id, vm.IoList.First(e => e.SourceKey == schluessel).Id);
        Assert.Equal(liste, Liste());
        Assert.Equal(punkte, Punkte());
    }

    [Fact]
    public void UmluftPaar_KommtGemeinsamUndVerbundenZurueck()
    {
        var vm = Anlage(umluft: true);
        var klappe = Einziger(vm, ApparatTyp.Mischbox, Medium.Zuluft);
        var abgriff = Einziger(vm, ApparatTyp.UmluftAbgriff, Medium.Abluft);
        var link = klappe.LinkId;

        vm.RemoveCommand.Execute(abgriff);
        Assert.DoesNotContain(vm.Devices, d => d.Typ is ApparatTyp.Mischbox or ApparatTyp.UmluftAbgriff);

        vm.UndoCommand.Execute(null);

        Assert.Contains(klappe, vm.Devices);
        Assert.Contains(abgriff, vm.Devices);
        Assert.Equal(link, klappe.LinkId);
        Assert.Equal(link, abgriff.LinkId);
        Assert.Equal("", vm.UmluftIssuesText);
    }

    /// <summary>
    /// Wurde inzwischen ein neues Paar angelegt, trägt es die Nummer des gelöschten. Das
    /// zurückgeholte bekommt eine freie – sonst wären vier Apparate miteinander verbunden.
    /// </summary>
    [Fact]
    public void UmluftPaar_NummerInzwischenVergeben_BekommtEineFreie()
    {
        var vm = Anlage(umluft: true);
        var alt = Einziger(vm, ApparatTyp.Mischbox, Medium.Zuluft);
        vm.RemoveCommand.Execute(alt);
        vm.AddUmlCommand.Execute(null);

        vm.UndoCommand.Execute(null);

        var klappen = vm.Devices.Where(d => d.Typ == ApparatTyp.Mischbox).ToList();
        Assert.Equal(2, klappen.Count);
        Assert.Equal(2, klappen.Select(k => k.LinkId).Distinct().Count());
        foreach (var k in klappen)
            Assert.Single(vm.Devices, d => d.Typ == ApparatTyp.UmluftAbgriff && d.LinkId == k.LinkId);
    }

    /// <summary>Nach dem Laden eines anderen Standes gehört der Verlauf zu Apparaten, die es nicht mehr gibt.</summary>
    [Fact]
    public void AnderesProjekt_VerwirftDenVerlauf()
    {
        var vm = Anlage();
        vm.RemoveCommand.Execute(Einziger(vm, ApparatTyp.Filter, Medium.Abluft));
        Assert.True(vm.UndoCommand.CanExecute(null));

        vm.ApplySchemaDto(Anlage().ToSchemaDto());

        Assert.False(vm.UndoCommand.CanExecute(null));
        Assert.False(vm.RedoCommand.CanExecute(null));
    }

    [Fact]
    public void AndereAnlagenart_VerwirftDenVerlauf()
    {
        var vm = new SchemaViewModel();
        Assert.True(vm.ApplyAnlagenArt(AnlagenArt.ZuUndAbluft));
        vm.AddZulCommand.Execute(null);
        vm.RemoveCommand.Execute(vm.Devices[0]);
        Assert.True(vm.UndoCommand.CanExecute(null));

        Assert.True(vm.ApplyAnlagenArt(AnlagenArt.NurAbluft));

        Assert.False(vm.UndoCommand.CanExecute(null));
    }
}
