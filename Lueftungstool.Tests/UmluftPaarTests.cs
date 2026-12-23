using System.Linq;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Persistence;
using Lueftungstool.Wpf.ViewModels;
using Psy = Lueftungstool.Core.Psychrometrics.Psychrometrics;

namespace Lueftungstool.Tests;

/// <summary>
/// Umluft entsteht als Paar: Umluft-Abgriff in der Abluft, Umluftklappe in der Zuluft, beide über
/// dieselbe Kennung verbunden. Gemischt wird nur in einem verbundenen Paar. Assistent und
/// Vorlagen müssen das Paar deshalb verbinden; ein Projekt, in dem die Verbindung fehlt, wird
/// nicht stillschweigend umgebaut, sondern meldet es.
/// </summary>
public class UmluftPaarTests
{
    private const double HoeheM = 400;

    private static SchemaViewModel NeueAnlage()
    {
        var vm = new SchemaViewModel();
        Assert.True(vm.ApplyAnlagenArt(AnlagenArt.ZuUndAbluft));
        vm.Anlagenhoehe_m = HoeheM;
        vm.UseWinter = true;
        vm.SupplyVdot_m3h = 5000;
        vm.ExtractVdot_m3h = 5000;
        // Ohne Wärmerückgewinnung: Die Zuluft beginnt mit dem Zustand der Aussenluft. Der
        // Assistent und die Vorlagen stellen die Wärmerückgewinnung selbst ein.
        vm.WrgEnabled = false;
        vm.StartAussenluft = Psy.StateFromTRh(-8, 80, HoeheM);
        vm.StartAbluft = Psy.StateFromTRh(22, 40, HoeheM);
        return vm;
    }

    private static (DeviceViewModel Klappe, DeviceViewModel Abgriff) Paar(SchemaViewModel vm)
        => (Assert.Single(vm.Devices, d => d.Typ == ApparatTyp.Mischbox),
            Assert.Single(vm.Devices, d => d.Typ == ApparatTyp.UmluftAbgriff));

    private static void AssertVerbunden(SchemaViewModel vm)
    {
        var (klappe, abgriff) = Paar(vm);
        Assert.False(string.IsNullOrWhiteSpace(klappe.LinkId), "Die Umluftklappe trägt keine Verbindung.");
        Assert.Equal(klappe.LinkId, abgriff.LinkId);
        Assert.Equal(Medium.Zuluft, klappe.Medium);
        Assert.Equal(Medium.Abluft, abgriff.Medium);
    }

    // ── Assistent ──────────────────────────────────────────────────────────

    [Theory]
    [InlineData(null)]
    [InlineData(WrgTyp.Plattentauscher)]
    [InlineData(WrgTyp.Rotationswaermetauscher)]
    [InlineData(WrgTyp.KVS)]
    public void Assistent_MitUmluft_VerbindetAbgriffUndUmluftklappe(WrgTyp? wrg)
    {
        var vm = NeueAnlage();

        vm.ApplyAnlageTemplate(new AnlageTemplateOptions
        {
            Wrg = wrg, Heizen = true, Kuehlen = true, Umluft = true, ReplaceExisting = true,
        });

        AssertVerbunden(vm);
    }

    [Fact]
    public void Assistent_MitUmluft_MischtVorDenRegistern_AbgriffNachFilterUndVentilator()
    {
        var vm = NeueAnlage();

        vm.ApplyAnlageTemplate(new AnlageTemplateOptions
        {
            Heizen = true, Kuehlen = true, Umluft = true, ReplaceExisting = true,
        });
        vm.Recalculate();

        var (klappe, abgriff) = Paar(vm);

        // Zuluft: Die Umluftklappe ist der erste Apparat – Erhitzer und Kühler sehen die Mischluft.
        Assert.Same(klappe, vm.DevicesInFlowOrder(Medium.Zuluft).First());
        // Abluft: Der Abgriff ist der letzte Apparat vor dem Gerät, nach Filter und Ventilator.
        Assert.Same(abgriff, vm.DevicesInFlowOrder(Medium.Abluft).Last());
    }

    [Fact]
    public void Assistent_MitUmluft_MischtWirklich_UndMeldetNichts()
    {
        var vm = NeueAnlage();

        vm.ApplyAnlageTemplate(new AnlageTemplateOptions { Umluft = true, ReplaceExisting = true });
        vm.Recalculate();

        var (klappe, _) = Paar(vm);

        // Startwert 50 % Umluft: Die Mischung liegt zwischen −8 °C Aussenluft und 22 °C Abluft.
        Assert.True(klappe.UmluftTapState.HasValue, "Die Umluftklappe hat keinen Zustand des Abgriffs erhalten.");
        Assert.StartsWith("MIX UML 50%", klappe.StatusText);
        Assert.InRange(klappe.OutletState!.Value.T_C, 6.0, 8.5);
        Assert.Equal("", vm.UmluftIssuesText);
    }

    [Fact]
    public void Assistent_OhneUmluft_LegtKeinPaarAn()
    {
        var vm = NeueAnlage();

        vm.ApplyAnlageTemplate(new AnlageTemplateOptions { Heizen = true, ReplaceExisting = true });
        vm.Recalculate();

        Assert.DoesNotContain(vm.Devices, d => d.Typ is ApparatTyp.Mischbox or ApparatTyp.UmluftAbgriff);
        Assert.Equal("", vm.UmluftIssuesText);
    }

    // ── Vorlagen ───────────────────────────────────────────────────────────

    [Theory]
    [InlineData(-2000.0, true)]   // Umluftklappe ganz an den Anfang der Zuluft geschoben
    [InlineData(2000.0, false)]   // … und ganz ans Ende
    public void Vorlage_BehaeltVerbindungUndLageDesPaars(double verschiebung, bool klappeZuerst)
    {
        var quelle = NeueAnlage();
        quelle.ApplyAnlageTemplate(new AnlageTemplateOptions { Heizen = true, ReplaceExisting = true });
        quelle.AddUmlCommand.Execute(null);
        quelle.ApplyDrag(Paar(quelle).Klappe, verschiebung);
        var zuluftQuelle = quelle.DevicesInFlowOrder(Medium.Zuluft).Select(d => d.Typ).ToList();
        var abluftQuelle = quelle.DevicesInFlowOrder(Medium.Abluft).Select(d => d.Typ).ToList();

        var vorlage = quelle.CaptureTemplate("Mit Umluft");
        var ziel = NeueAnlage();
        ziel.ApplySchemaTemplate(vorlage, replaceExisting: true);
        ziel.Recalculate();

        AssertVerbunden(ziel);

        var zuluftZiel = ziel.DevicesInFlowOrder(Medium.Zuluft).Select(d => d.Typ).ToList();
        Assert.Equal(zuluftQuelle, zuluftZiel);
        Assert.Equal(abluftQuelle, ziel.DevicesInFlowOrder(Medium.Abluft).Select(d => d.Typ).ToList());
        Assert.Equal(klappeZuerst, zuluftZiel.First() == ApparatTyp.Mischbox);
        Assert.Equal(!klappeZuerst, zuluftZiel.Last() == ApparatTyp.Mischbox);

        Assert.StartsWith("MIX UML", Paar(ziel).Klappe.StatusText);
        Assert.Equal("", ziel.UmluftIssuesText);
    }

    [Fact]
    public void Vorlage_ZweimalAngewendet_GibtJedemPaarEineEigeneKennung()
    {
        var quelle = NeueAnlage();
        quelle.AddUmlCommand.Execute(null);
        var vorlage = quelle.CaptureTemplate("Nur Umluft");

        var ziel = NeueAnlage();
        ziel.ApplySchemaTemplate(vorlage, replaceExisting: true);
        ziel.ApplySchemaTemplate(vorlage, replaceExisting: false);

        var kennungen = ziel.Devices
            .Where(d => d.Typ is ApparatTyp.Mischbox or ApparatTyp.UmluftAbgriff)
            .GroupBy(d => d.LinkId ?? "")
            .ToList();

        Assert.Equal(2, kennungen.Count);
        Assert.All(kennungen, g =>
        {
            Assert.False(string.IsNullOrWhiteSpace(g.Key));
            Assert.Equal(2, g.Count());
            Assert.Single(g, d => d.Typ == ApparatTyp.Mischbox);
            Assert.Single(g, d => d.Typ == ApparatTyp.UmluftAbgriff);
        });
    }

    /// <summary>Vorlagen älterer Stände kennen die Verbindung nicht.</summary>
    [Fact]
    public void Vorlage_OhneGespeicherteVerbindung_WirdBeimAnwendenVerbunden()
    {
        var vorlage = new SchemaTemplateDto
        {
            Name = "Alt",
            AnlagenArt = AnlagenArt.ZuUndAbluft,
            Devices =
            {
                new DeviceDto { Medium = Medium.Zuluft, Typ = ApparatTyp.Lufterhitzer },
                new DeviceDto { Medium = Medium.Abluft, Typ = ApparatTyp.UmluftAbgriff },
                new DeviceDto { Medium = Medium.Zuluft, Typ = ApparatTyp.Mischbox },
            },
        };

        var ziel = NeueAnlage();
        ziel.ApplySchemaTemplate(vorlage, replaceExisting: true);
        ziel.Recalculate();

        AssertVerbunden(ziel);
        Assert.StartsWith("MIX UML", Paar(ziel).Klappe.StatusText);
        Assert.Equal("", ziel.UmluftIssuesText);
    }

    // ── Bestehendes Projekt ohne Verbindung ────────────────────────────────

    private static DeviceViewModel Einzeln(SchemaViewModel vm, int id, Medium medium, ApparatTyp typ, double x)
    {
        var dev = new DeviceViewModel(id, medium, $"{typ} {id}", x, 0)
        {
            Typ = typ, Width = 40, Height = 40, IncludePressure = false,
        };
        if (typ == ApparatTyp.Mischbox) dev.Params["uml_pct"] = "50";
        vm.Devices.Add(dev);
        return dev;
    }

    [Fact]
    public void OhneVerbindung_WirdGemeldet_NichtGemischt_UndNichtStillVerbunden()
    {
        var vm = NeueAnlage();
        var abgriff = Einzeln(vm, 1, Medium.Abluft, ApparatTyp.UmluftAbgriff, 900);
        var klappe = Einzeln(vm, 2, Medium.Zuluft, ApparatTyp.Mischbox, 900);

        vm.Recalculate();

        // Der Hinweis steht da, obwohl die Anlage normal gerechnet wird.
        Assert.StartsWith("⚠ Umluft-Hinweise:", vm.UmluftIssuesText);
        Assert.Contains("nicht miteinander verbunden", vm.UmluftIssuesText);
        Assert.Contains("«Paar verbinden»", vm.UmluftIssuesText);

        // Gerechnet wird ohne Umluft – und das steht am Apparat.
        Assert.False(klappe.UmluftTapState.HasValue);
        Assert.StartsWith("KEINE UMLUFT", klappe.StatusText);
        Assert.Equal(-8.0, klappe.OutletState!.Value.T_C, 1);

        // Kein stilles Umbauen: Die Ergebnisse eines geöffneten Projekts ändern sich nicht von selbst.
        Assert.True(string.IsNullOrWhiteSpace(klappe.LinkId));
        Assert.True(string.IsNullOrWhiteSpace(abgriff.LinkId));
    }

    [Theory]
    [InlineData(ApparatTyp.Mischbox, Medium.Zuluft, "mit keinem Umluft-Abgriff verbunden")]
    [InlineData(ApparatTyp.UmluftAbgriff, Medium.Abluft, "mit keiner Umluftklappe verbunden")]
    public void EinzelnerApparatOhnePartner_WirdGemeldet(ApparatTyp typ, Medium medium, string erwartet)
    {
        var vm = NeueAnlage();
        Einzeln(vm, 1, medium, typ, 900);

        vm.Recalculate();

        Assert.Contains(erwartet, vm.UmluftIssuesText);
    }

    [Fact]
    public void Hinweis_Verschwindet_SobaldDasPaarVerbundenIst()
    {
        var vm = NeueAnlage();
        Einzeln(vm, 1, Medium.Abluft, ApparatTyp.UmluftAbgriff, 900);
        var klappe = Einzeln(vm, 2, Medium.Zuluft, ApparatTyp.Mischbox, 900);
        vm.Recalculate();
        Assert.NotEqual("", vm.UmluftIssuesText);

        Assert.Equal(1, vm.PairUnlinkedUmluft());
        vm.Recalculate();

        Assert.Equal("", vm.UmluftIssuesText);
        Assert.StartsWith("MIX UML", klappe.StatusText);
        Assert.InRange(klappe.OutletState!.Value.T_C, 6.0, 8.5);
    }

    /// <summary>
    /// «Paar verbinden» neben dem Umluft-Hinweis: Früher blieb nur, beide Apparate zu löschen und
    /// samt ihren Werten neu einzugeben.
    /// </summary>
    [Fact]
    public void PaarVerbinden_NurAngeboten_WennBeideHaelftenDaSind()
    {
        var vm = NeueAnlage();
        var klappe = Einzeln(vm, 2, Medium.Zuluft, ApparatTyp.Mischbox, 900);
        vm.Recalculate();
        Assert.False(vm.UmluftVerbindbar);
        Assert.Contains("neu anlegen", vm.UmluftIssuesText);

        Einzeln(vm, 1, Medium.Abluft, ApparatTyp.UmluftAbgriff, 900);
        vm.Recalculate();
        Assert.True(vm.UmluftVerbindbar);
        Assert.Contains("«Paar verbinden»", vm.UmluftIssuesText);

        vm.VerbindeUmluftCommand.Execute(null);
        vm.Recalculate();

        Assert.False(vm.UmluftVerbindbar);
        Assert.Equal("", vm.UmluftIssuesText);
        Assert.StartsWith("MIX UML", klappe.StatusText);
    }

    [Fact]
    public void UmlPlus_LegtWeiterhinEinVerbundenesPaarAn()
    {
        var vm = NeueAnlage();

        vm.AddUmlCommand.Execute(null);
        vm.Recalculate();

        AssertVerbunden(vm);
        Assert.Equal(0, vm.PairUnlinkedUmluft());
        Assert.Equal("", vm.UmluftIssuesText);
    }
}
