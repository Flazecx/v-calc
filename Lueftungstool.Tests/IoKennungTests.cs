using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Tests;

/// <summary>
/// Jeder Datenpunkt der I/O-Liste trägt eine eigene Kennung. Das Kürzel eines Apparats ist auf
/// zehn Zeichen begrenzt; zwei Apparate derselben Spur können dabei auf dasselbe Kürzel fallen.
/// Früher trugen ihre Datenpunkte dann dieselbe Kennung, und die nächste Aktualisierung der Liste
/// brach ab.
/// </summary>
public class IoKennungTests
{
    private static List<IoEntry> Erzeuge(params (string, int, ApparatTyp, string)[] rows) =>
        IoListGenerator.Generate(rows, hasFrostschutz: false, hasBrandfall: false,
            hasFreigabeNachlauf: false, hasCo2Steuerung: false, hasAnwesenheit: false);

    private static string Regelung(ApparatTyp typ) => RegelTypDefaults.For(typ) ?? "";

    /// <summary>
    /// «Lufterhitzer (ZUL12)» und «Luftkühler (ZUL13)» kürzen beide auf «Luft-(ZUL1». Der erste
    /// behält dieses Kürzel, der zweite trägt das ungekürzte.
    /// </summary>
    [Fact]
    public void GleichGekuerzteApparate_TragenVerschiedeneKennungen()
    {
        var e = Erzeuge(
            ("Lufterhitzer (ZUL12)", 12, ApparatTyp.Lufterhitzer, Regelung(ApparatTyp.Lufterhitzer)),
            ("Luftkühler (ZUL13)", 13, ApparatTyp.Luftkuehler, Regelung(ApparatTyp.Luftkuehler)));

        Assert.Equal(e.Count, e.Select(x => x.Tag).Distinct().Count());

        var erster = e.Where(x => x.SourceDeviceId == 12 && x.Tag.StartsWith("Luft-")).ToList();
        var zweiter = e.Where(x => x.SourceDeviceId == 13 && x.Tag.StartsWith("Luft-")).ToList();
        Assert.NotEmpty(erster);
        Assert.NotEmpty(zweiter);
        Assert.All(erster, x => Assert.StartsWith("Luft-(ZUL1-", x.Tag));
        Assert.All(zweiter, x => Assert.StartsWith("Luft-(ZUL13)-", x.Tag));
    }

    [Fact]
    public void DreiGleichGekuerzteVentilatoren_TragenVerschiedeneKennungen()
    {
        var regelung = Regelung(ApparatTyp.Ventilator);
        var e = Erzeuge(
            ("Ventilator (ZUL1)", 1, ApparatTyp.Ventilator, regelung),
            ("Ventilator #2 (ZUL10)", 10, ApparatTyp.Ventilator, regelung),
            ("Ventilator #3 (ZUL11)", 11, ApparatTyp.Ventilator, regelung));

        Assert.Equal(e.Count, e.Select(x => x.Tag).Distinct().Count());
        Assert.Contains(e, x => x.SourceDeviceId == 1 && x.Tag.StartsWith("Vent-(ZUL1-"));
        Assert.Contains(e, x => x.SourceDeviceId == 10 && x.Tag.StartsWith("Vent-(ZUL10)-"));
        Assert.Contains(e, x => x.SourceDeviceId == 11 && x.Tag.StartsWith("Vent-(ZUL11)-"));
    }

    /// <summary>
    /// Wo nichts zusammenfällt, bleibt die Kennung, wie sie war – bestehende Projekte behalten
    /// ihre Kennungen und damit alles, was der Anwender an einem Datenpunkt geändert hat.
    /// </summary>
    [Fact]
    public void EinzelnerApparat_BehaeltSeineBisherigeKennung()
    {
        var allein = Erzeuge(("Ventilator (ZUL7)", 7, ApparatTyp.Ventilator, Regelung(ApparatTyp.Ventilator)));
        var mitNachbar = Erzeuge(
            ("Filter (ZUL3)", 3, ApparatTyp.Filter, ""),
            ("Ventilator (ZUL7)", 7, ApparatTyp.Ventilator, Regelung(ApparatTyp.Ventilator)),
            ("Ventilator (ABL8)", 8, ApparatTyp.Ventilator, Regelung(ApparatTyp.Ventilator)));

        Assert.Contains(allein, x => x.Tag == "Vent-(ZUL7-PD");
        Assert.Equal(
            allein.Where(x => x.SourceDeviceId == 7).Select(x => x.Tag).OrderBy(t => t),
            mitNachbar.Where(x => x.SourceDeviceId == 7).Select(x => x.Tag).OrderBy(t => t));
    }

    /// <summary>Der Fall aus dem Programm: viele gleiche Apparate in einer Spur.</summary>
    [Fact]
    public void VieleVentilatorenInEinerSpur_ListeBleibtAufbaubar()
    {
        var vm = new SchemaViewModel();
        Assert.True(vm.ApplyAnlagenArt(AnlagenArt.ZuUndAbluft));

        for (int i = 0; i < 14; i++)
            vm.AddZulCommand.Execute(null);

        var erzeugt = vm.IoList.Where(x => x.Origin != IoEntryOrigin.ManuallyAdded).ToList();
        Assert.NotEmpty(erzeugt);
        Assert.Equal(erzeugt.Count, erzeugt.Select(x => x.SourceKey ?? x.Tag).Distinct().Count());
    }

    /// <summary>
    /// Zwei von Hand erfasste Datenpunkte dürfen dieselbe Kennung tragen. Die Liste muss sich
    /// danach weiter aktualisieren lassen.
    /// </summary>
    [Fact]
    public void ZweiHandeintraegeMitGleicherKennung_ListeBleibtAufbaubar()
    {
        var vm = new SchemaViewModel();
        Assert.True(vm.ApplyAnlagenArt(AnlagenArt.ZuUndAbluft));

        vm.AddManualIoEntry(new IoEntry { Tag = "X-01", Bezeichnung = "Erster" });
        vm.AddManualIoEntry(new IoEntry { Tag = "X-01", Bezeichnung = "Zweiter" });
        vm.AddZulCommand.Execute(null);
        vm.AddManualIoEntry(new IoEntry { Tag = "X-02", Bezeichnung = "Dritter" });

        Assert.Equal(2, vm.IoList.Count(x => x.Tag == "X-01"));
        Assert.Contains(vm.IoList, x => x.Tag == "X-02");
    }
}
