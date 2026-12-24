using System.Linq;
using Lueftungstool.Core.Psychrometrics;
using Lueftungstool.Wpf.Config;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Persistence;
using Lueftungstool.Wpf.Services;
using Lueftungstool.Wpf.Services.Schema;
using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Tests.Anlage;

/// <summary>
/// Der Assistent baut die Anlage im Schema so auf, wie die Luft strömt: Abluft und Fortluft
/// laufen im Schema von rechts nach links, die Apparate stehen dort also in umgekehrter
/// Reihenfolge. Jeder Apparat hat eine sichtbare Grösse und einen eigenen Platz.
/// </summary>
public class AssistentAnordnungTests
{
    private static SchemaViewModel Anlage(WrgTyp? wrg, bool befeuchten = false)
    {
        var vm = new SchemaViewModel();
        Assert.True(vm.ApplyAnlagenArt(AnlagenArt.ZuUndAbluft));
        vm.ApplyAnlageTemplate(new AnlageTemplateOptions
        {
            Wrg = wrg,
            Heizen = true,
            Kuehlen = true,
            Befeuchten = befeuchten,
            Umluft = true,
            ReplaceExisting = true,
        });
        return vm;
    }

    private static ApparatTyp[] InLuftrichtung(SchemaViewModel vm, Medium medium)
        => vm.DevicesInFlowOrder(medium).Select(d => d.Typ).ToArray();

    [Theory]
    [InlineData(null)]
    [InlineData(WrgTyp.Plattentauscher)]
    [InlineData(WrgTyp.Rotationswaermetauscher)]
    [InlineData(WrgTyp.KVS)]
    public void Abluft_FilterStehtInLuftrichtungVorDemVentilator(WrgTyp? wrg)
    {
        var vm = Anlage(wrg);

        Assert.Equal(
            new[] { ApparatTyp.Filter, ApparatTyp.Ventilator, ApparatTyp.UmluftAbgriff },
            InLuftrichtung(vm, Medium.Abluft));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(WrgTyp.Plattentauscher)]
    [InlineData(WrgTyp.Rotationswaermetauscher)]
    [InlineData(WrgTyp.KVS)]
    public void AussenluftUndZuluft_StehenInLuftrichtungWieGeplant(WrgTyp? wrg)
    {
        var vm = Anlage(wrg);

        Assert.Equal(
            new[] { ApparatTyp.Wetterschutzgitter, ApparatTyp.Schalldaempfer, ApparatTyp.Filter },
            InLuftrichtung(vm, Medium.Aussenluft));

        // Fortluft: Der Regenhut ist der Austritt ins Freie, also der letzte Apparat.
        Assert.Equal(
            new[] { ApparatTyp.Schalldaempfer, ApparatTyp.Regenhut },
            InLuftrichtung(vm, Medium.Fortluft));

        Assert.Equal(
            new[]
            {
                ApparatTyp.Mischbox,
                ApparatTyp.Ventilator,
                ApparatTyp.Lufterhitzer,
                ApparatTyp.Luftkuehler,
                ApparatTyp.Schalldaempfer,
            },
            InLuftrichtung(vm, Medium.Zuluft));
    }

    /// <summary>
    /// Zu- und Abluftventilator stehen übereinander. Die MSRL-Symbole des unteren dürfen den oberen
    /// nicht berühren, und an jedem Ventilator liegen Revisionsschalter und Δp-Wächter getrennt.
    /// </summary>
    [Theory]
    [InlineData(WrgTyp.Plattentauscher, false)]
    [InlineData(WrgTyp.Rotationswaermetauscher, false)]
    [InlineData(WrgTyp.KVS, false)]
    [InlineData(WrgTyp.Plattentauscher, true)]
    public void MsrlSymbole_LiegenWederAufeinanderNochAufDemVentilatorDerAnderenSpur(WrgTyp wrg, bool umluft)
    {
        // Mehrmals: Die Kennungen der Punkte sind zufällig und dürfen die Lage nicht bestimmen.
        for (int lauf = 0; lauf < 5; lauf++)
        {
            var vm = umluft ? Anlage(wrg) : AnlageOhneUmluft(wrg);
            vm.UpdateIoList();

            var ventilatoren = vm.Devices.Where(d => d.Typ == ApparatTyp.Ventilator).ToList();
            Assert.Equal(2, ventilatoren.Count);
            foreach (var v in ventilatoren)
            {
                var rev = Assert.Single(vm.IoPoints, p => p.AttachedDeviceId == v.Id && p.Type == IoPointType.RepairSwitch);
                var dp = Assert.Single(vm.IoPoints, p => p.AttachedDeviceId == v.Id && p.IsSpanning);
                double kastenUnten = dp.CanvasTop + HvacSchemaSymbols.SpannKastenMax;

                Assert.True(rev.CanvasTop + rev.RenderHeight <= v.Y, "REV sitzt über dem Ventilator");
                Assert.True(kastenUnten <= rev.CanvasTop, $"Δp ({kastenUnten:0}) liegt auf REV ({rev.CanvasTop:0})");

                var anderer = ventilatoren.Single(x => x != v);
                if (anderer.Y < v.Y)
                    Assert.True(dp.CanvasTop >= anderer.Y + anderer.Height,
                        $"Δp ({dp.CanvasTop:0}) ragt in den oberen Ventilator (bis {anderer.Y + anderer.Height:0})");
            }
        }
    }

    // ── «AUL +», «ZUL +», «ABL +», «FOL +» ─────────────────────────────────────────────────

    /// <summary>
    /// Die Knöpfe schlagen den nächsten fehlenden Apparat der Grundkette vor. Wer sie der Reihe
    /// nach drückt, bekommt dieselbe Anlage wie vom Assistenten – mit einem Ventilator je Luftseite.
    /// </summary>
    [Theory]
    [InlineData(AnlagenArt.ZuUndAbluft)]
    [InlineData(AnlagenArt.NurZuluft)]
    [InlineData(AnlagenArt.NurAbluft)]
    public void HinzufuegenKnoepfe_BauenDieGrundketteInLuftrichtungAuf(AnlagenArt art)
    {
        var vm = new SchemaViewModel();
        Assert.True(vm.ApplyAnlagenArt(art));

        var knoepfe = new[]
        {
            (Medium.Aussenluft, vm.AddAulCommand),
            (Medium.Zuluft,     vm.AddZulCommand),
            (Medium.Abluft,     vm.AddAblCommand),
            (Medium.Fortluft,   vm.AddFolCommand),
        };
        foreach (var (medium, knopf) in knoepfe)
        {
            bool zuluftseite = medium is Medium.Aussenluft or Medium.Zuluft;
            if (art == AnlagenArt.NurZuluft && !zuluftseite || art == AnlagenArt.NurAbluft && zuluftseite)
                continue;

            var kette = AnlageTemplateBuilder.Grundkette(medium);
            foreach (var _ in kette)
                knopf.Execute(null);

            Assert.Equal(kette, InLuftrichtung(vm, medium));
        }

        AssertKeineUeberdeckung(vm);
    }

    [Fact]
    public void HinzufuegenKnoepfe_SchlagenNieEinenZweitenVentilatorVor()
    {
        var vm = new SchemaViewModel();

        for (int i = 0; i < 4; i++)
        {
            vm.AddAulCommand.Execute(null);
            vm.AddZulCommand.Execute(null);
            vm.AddAblCommand.Execute(null);
            vm.AddFolCommand.Execute(null);
        }

        Assert.Equal(
            new[] { Medium.Zuluft, Medium.Abluft },
            vm.Devices.Where(d => d.Typ == ApparatTyp.Ventilator).Select(d => d.Medium));
    }

    /// <summary>Steht der Zuluftventilator in der Aussenluft, braucht die Zuluft keinen weiteren.</summary>
    [Fact]
    public void HinzufuegenKnoepfe_ZaehlenDenVentilatorDerGanzenLuftseite()
    {
        var vm = new SchemaViewModel();
        vm.AddAulCommand.Execute(null);
        vm.Devices.Single().Typ = ApparatTyp.Ventilator;

        Assert.Equal(ApparatTyp.Schalldaempfer, vm.VorschlagFuer(Medium.Zuluft));
        Assert.Equal(ApparatTyp.Ventilator, vm.VorschlagFuer(Medium.Abluft));
    }

    /// <summary>
    /// Der Regenhut ändert den Luftzustand nicht, sein Druckverlust zählt zur Abluftseite, und in
    /// der Komponentenliste steht er einmal – nicht zusätzlich als abgeleiteter Eintrag.
    /// </summary>
    [Fact]
    public void Regenhut_ZaehltImDruckUndStehtEinmalInDerKomponentenliste()
    {
        var vm = AnlageOhneUmluft(WrgTyp.Plattentauscher);
        vm.StartAussenluft = Psychrometrics.StateFromTRh(-8, 90, 400);
        vm.StartAbluft = Psychrometrics.StateFromTRh(22, 30, 400);
        var hut = Assert.Single(vm.Devices, d => d.Typ == ApparatTyp.Regenhut);
        vm.Recalculate();

        Assert.NotNull(hut.InletState);
        Assert.Equal(hut.InletState, hut.OutletState);
        var vorher = vm.DuctLoss.TotalExhaustPa;
        hut.Params["dp_Pa"] = "50";
        vm.Recalculate();
        Assert.Equal(30, vm.DuctLoss.TotalExhaustPa - vorher, 3);

        var liste = PlantComponentRegistryBuilder.Build(vm.Devices, vm.DerivedControlConcept);
        var eintrag = Assert.Single(liste, e => e.Typ == PlantComponentType.Regenhut);
        Assert.Equal("FOL", eintrag.Luftstrang);
    }

    // ── «UML +» ───────────────────────────────────────────────────────────────────────────

    private static SchemaViewModel AnlageOhneUmluft(WrgTyp? wrg)
    {
        var vm = new SchemaViewModel();
        Assert.True(vm.ApplyAnlagenArt(AnlagenArt.ZuUndAbluft));
        vm.ApplyAnlageTemplate(new AnlageTemplateOptions
        {
            Wrg = wrg,
            Heizen = true,
            Kuehlen = true,
            ReplaceExisting = true,
        });
        return vm;
    }

    private static void AssertKeineUeberdeckung(SchemaViewModel vm)
    {
        foreach (var spur in vm.Devices.GroupBy(d => d.Medium))
        {
            var apparate = spur.OrderBy(d => d.X).ToList();
            for (int i = 1; i < apparate.Count; i++)
                Assert.True(
                    apparate[i].X >= apparate[i - 1].X + apparate[i - 1].Width - 0.5,
                    $"{spur.Key}: «{apparate[i].Name}» liegt auf «{apparate[i - 1].Name}».");
        }
    }

    /// <summary>
    /// «UML +» setzt die Umluftklappe an den Anfang der Zuluft, vor die Register: Gemischt wird,
    /// bevor die Luft behandelt wird. Die vorhandenen Apparate rücken nach rechts und behalten
    /// ihre Reihenfolge.
    /// </summary>
    [Theory]
    [InlineData(null)]
    [InlineData(WrgTyp.Plattentauscher)]
    [InlineData(WrgTyp.Rotationswaermetauscher)]
    [InlineData(WrgTyp.KVS)]
    public void UmlPlus_SetztDieKlappeVorDieRegister(WrgTyp? wrg)
    {
        var vm = AnlageOhneUmluft(wrg);

        vm.AddUmlCommand.Execute(null);

        Assert.Equal(
            new[]
            {
                ApparatTyp.Mischbox,
                ApparatTyp.Ventilator,
                ApparatTyp.Lufterhitzer,
                ApparatTyp.Luftkuehler,
                ApparatTyp.Schalldaempfer,
            },
            InLuftrichtung(vm, Medium.Zuluft));
        Assert.Equal(
            new[] { ApparatTyp.Filter, ApparatTyp.Ventilator, ApparatTyp.UmluftAbgriff },
            InLuftrichtung(vm, Medium.Abluft));

        var klappe = Assert.Single(vm.Devices, d => d.Typ == ApparatTyp.Mischbox);
        var abgriff = Assert.Single(vm.Devices, d => d.Typ == ApparatTyp.UmluftAbgriff);
        Assert.Equal(klappe.LinkId, abgriff.LinkId);
        Assert.Equal(klappe.X + klappe.Width / 2, abgriff.X + abgriff.Width / 2, 1.5);
        Assert.Equal(SchemaLayout.GetDeviceWidth(ApparatTyp.Mischbox), klappe.Width);

        AssertKeineUeberdeckung(vm);
    }

    /// <summary>
    /// Das Gehäuse umschliesst nach dem Assistenten alle Apparate. Rücken sie für die Umluftklappe
    /// nach rechts, wächst es mit – der letzte Apparat darf nicht aus dem Gerät ragen.
    /// </summary>
    [Fact]
    public void UmlPlus_GehaeuseWaechstMitDenNachgeruecktenApparaten()
    {
        var vm = AnlageOhneUmluft(WrgTyp.Plattentauscher);
        double Rechts() => vm.Devices.Max(d => d.X + d.Width);
        double rand = vm.GeraetX + vm.GeraetWidth - Rechts();
        Assert.True(rand >= 0, "Das Gehäuse umschliesst die Apparate des Assistenten.");
        var (links, oben, hoehe) = (vm.GeraetX, vm.GeraetY, vm.GeraetHeight);

        vm.AddUmlCommand.Execute(null);

        Assert.Equal(rand, vm.GeraetX + vm.GeraetWidth - Rechts(), 3);
        Assert.Equal(links, vm.GeraetX, 3);
        Assert.Equal(oben, vm.GeraetY, 3);
        Assert.Equal(hoehe, vm.GeraetHeight, 3);
    }

    /// <summary>Ein eng gezogenes Gehäuse, das die Apparate nicht umschloss, bleibt, wie es ist.</summary>
    [Fact]
    public void UmlPlus_EngGezogenesGehaeuse_BleibtWieEsIst()
    {
        var vm = AnlageOhneUmluft(WrgTyp.Plattentauscher);
        vm.GeraetWidth = 300;

        vm.AddUmlCommand.Execute(null);

        Assert.Equal(300, vm.GeraetWidth, 3);
    }

    [Fact]
    public void UmlPlus_ZweitesPaar_StehtHinterDemErstenUndVerschiebtEsNicht()
    {
        var vm = AnlageOhneUmluft(WrgTyp.Plattentauscher);

        vm.AddUmlCommand.Execute(null);
        var erste = Assert.Single(vm.Devices, d => d.Typ == ApparatTyp.Mischbox);
        var ersterAbgriff = Assert.Single(vm.Devices, d => d.Typ == ApparatTyp.UmluftAbgriff);
        var (x1, xa1) = (erste.X, ersterAbgriff.X);

        vm.AddUmlCommand.Execute(null);

        Assert.Equal(x1, erste.X, 3);
        Assert.Equal(xa1, ersterAbgriff.X, 3);

        var zweite = Assert.Single(vm.Devices, d => d.Typ == ApparatTyp.Mischbox && d != erste);
        var zweiterAbgriff = Assert.Single(vm.Devices, d => d.Typ == ApparatTyp.UmluftAbgriff && d != ersterAbgriff);
        Assert.True(zweite.X > erste.X + erste.Width);
        Assert.Equal(zweite.LinkId, zweiterAbgriff.LinkId);
        Assert.NotEqual(erste.LinkId, zweite.LinkId);
        Assert.Equal(zweite.X + zweite.Width / 2, zweiterAbgriff.X + zweiterAbgriff.Width / 2, 1.5);

        // Ventilator und Register stehen weiter hinter beiden Klappen.
        Assert.Equal(
            new[] { ApparatTyp.Mischbox, ApparatTyp.Mischbox, ApparatTyp.Ventilator },
            InLuftrichtung(vm, Medium.Zuluft).Take(3).ToArray());

        AssertKeineUeberdeckung(vm);
    }

    /// <summary>Ist die Zuluft voll, entsteht das Paar trotzdem – verbunden, am nächsten freien Platz.</summary>
    [Fact]
    public void UmlPlus_VolleSpur_LegtDasPaarTrotzdemVerbundenAn()
    {
        var vm = AnlageOhneUmluft(WrgTyp.Plattentauscher);
        for (int i = 0; i < 12; i++)
            vm.AddZulCommand.Execute(null);
        var lagenVorher = vm.Devices.ToDictionary(d => d.Id, d => d.X);

        vm.AddUmlCommand.Execute(null);

        var klappe = Assert.Single(vm.Devices, d => d.Typ == ApparatTyp.Mischbox);
        var abgriff = Assert.Single(vm.Devices, d => d.Typ == ApparatTyp.UmluftAbgriff);
        Assert.False(string.IsNullOrWhiteSpace(klappe.LinkId));
        Assert.Equal(klappe.LinkId, abgriff.LinkId);

        // Nichts wurde halb verschoben.
        foreach (var d in vm.Devices.Where(d => lagenVorher.ContainsKey(d.Id)))
            Assert.Equal(lagenVorher[d.Id], d.X, 3);
    }

    /// <summary>
    /// Umluftklappe und Umluft-Abgriff stehen übereinander: Beide belegen den ersten Platz ihrer
    /// Spur, obwohl der Abgriff in Luftrichtung der letzte Apparat der Abluft ist.
    /// </summary>
    [Theory]
    [InlineData(WrgTyp.Plattentauscher)]
    [InlineData(WrgTyp.Rotationswaermetauscher)]
    [InlineData(WrgTyp.KVS)]
    public void Umluft_AbgriffUndKlappeStehenUebereinander(WrgTyp wrg)
    {
        var vm = Anlage(wrg);

        var klappe = Assert.Single(vm.Devices, d => d.Typ == ApparatTyp.Mischbox);
        var abgriff = Assert.Single(vm.Devices, d => d.Typ == ApparatTyp.UmluftAbgriff);

        Assert.Equal(klappe.X + klappe.Width / 2, abgriff.X + abgriff.Width / 2, 1.5);
    }

    /// <summary>
    /// Kein Apparat liegt auf einem anderen derselben Spur. Früher zählte beim Platzieren die
    /// Breite des neuen Apparats statt der des vorhandenen – ein schmaler Apparat landete so auf
    /// einem breiten davor.
    /// </summary>
    [Theory]
    [InlineData(null, false)]
    [InlineData(WrgTyp.Plattentauscher, false)]
    [InlineData(WrgTyp.Rotationswaermetauscher, false)]
    [InlineData(WrgTyp.KVS, false)]
    [InlineData(WrgTyp.Plattentauscher, true)]
    [InlineData(WrgTyp.KVS, true)]
    public void KeinApparatLiegtAufEinemAnderen(WrgTyp? wrg, bool befeuchten)
    {
        var vm = Anlage(wrg, befeuchten);

        foreach (var spur in vm.Devices.GroupBy(d => d.Medium))
        {
            var apparate = spur.OrderBy(d => d.X).ToList();
            for (int i = 1; i < apparate.Count; i++)
            {
                var links = apparate[i - 1];
                var rechts = apparate[i];
                Assert.True(
                    rechts.X >= links.X + links.Width + SchemaLayout.DeviceGap - 0.5,
                    $"{spur.Key}: «{rechts.Name}» (X {rechts.X:0}) liegt auf «{links.Name}» " +
                    $"(X {links.X:0}, Breite {links.Width:0}).");
            }
        }
    }

    /// <summary>Ein Apparat ohne Breite oder Höhe wäre im Schema unsichtbar.</summary>
    [Fact]
    public void JederApparatHatEineSichtbareGroesse()
    {
        foreach (var typ in System.Enum.GetValues<ApparatTyp>())
        {
            Assert.True(SchemaLayout.GetDeviceWidth(typ) > 0, $"{typ} hat keine Breite.");
            Assert.True(SchemaLayout.GetDeviceHeight(typ) > 0, $"{typ} hat keine Höhe.");
        }
    }

    // ── Projekte älterer Stände ───────────────────────────────────────────────────────────

    /// <summary>
    /// Speichert eine Anlage aus dem Assistenten und stellt in der Zuluft die Lage her, die
    /// ältere Stände vergeben haben: Der Schalldämpfer hatte keine Breite und sass deshalb
    /// einen Abstand rechts von der linken Kante des Kühlers, also auf ihm.
    /// </summary>
    private static (SchemaDto Dto, DeviceDto Kuehler, DeviceDto Daempfer, DeviceDto Ventilator) AlterStand()
    {
        var dto = Anlage(WrgTyp.Plattentauscher).ToSchemaDto();

        DeviceDto Zuluft(ApparatTyp typ)
            => Assert.Single(dto.Devices, d => d.Medium == Medium.Zuluft && d.Typ == typ);

        var kuehler = Zuluft(ApparatTyp.Luftkuehler);
        var daempfer = Zuluft(ApparatTyp.Schalldaempfer);
        var ventilator = Zuluft(ApparatTyp.Ventilator);

        daempfer.X = kuehler.X + SchemaLayout.DeviceGap;
        ventilator.X = daempfer.X + SchemaLayout.GetDeviceWidth(ApparatTyp.Ventilator) + SchemaLayout.DeviceGap;

        return (dto, kuehler, daempfer, ventilator);
    }

    private static SchemaViewModel Geladen(SchemaDto dto)
    {
        var vm = new SchemaViewModel();
        vm.ApplySchemaDto(dto);
        return vm;
    }

    private static DeviceViewModel Apparat(SchemaViewModel vm, DeviceDto dto)
        => Assert.Single(vm.Devices, d => d.Id == dto.Id);

    [Fact]
    public void AelteresProjekt_VerdeckterSchalldaempfer_RuecktNebenSeinenNachbarn()
    {
        var (dto, kuehlerDto, daempferDto, ventilatorDto) = AlterStand();
        var lagenVorher = dto.Devices.ToDictionary(d => d.Id, d => d.X);

        var vm = Geladen(dto);

        var kuehler = Apparat(vm, kuehlerDto);
        var daempfer = Apparat(vm, daempferDto);
        var ventilator = Apparat(vm, ventilatorDto);

        Assert.Equal(kuehler.X + kuehler.Width + SchemaLayout.DeviceGap, daempfer.X, 3);
        Assert.True(ventilator.X >= daempfer.X + daempfer.Width + SchemaLayout.DeviceGap - 0.5,
            "Der Ventilator ist nicht nachgerückt.");

        // Die Reihenfolge – und damit die Rechnung – bleibt gleich.
        Assert.Equal(
            new[]
            {
                ApparatTyp.Mischbox,
                ApparatTyp.Lufterhitzer,
                ApparatTyp.Luftkuehler,
                ApparatTyp.Schalldaempfer,
                ApparatTyp.Ventilator,
            },
            InLuftrichtung(vm, Medium.Zuluft));

        // Alle anderen Apparate stehen, wo sie gespeichert sind.
        foreach (var d in vm.Devices.Where(d => d.Id != daempfer.Id && d.Id != ventilator.Id))
            Assert.Equal(lagenVorher[d.Id], d.X, 3);
    }

    [Fact]
    public void Projekt_FreistehenderSchalldaempfer_BleibtWoErIst()
    {
        var dto = Anlage(WrgTyp.Plattentauscher).ToSchemaDto();
        var lagenVorher = dto.Devices.ToDictionary(d => d.Id, d => d.X);

        var vm = Geladen(dto);

        foreach (var d in vm.Devices)
            Assert.Equal(lagenVorher[d.Id], d.X, 3);
    }

    /// <summary>Reicht die Spur nicht, wird nichts verschoben – auch nicht teilweise.</summary>
    [Fact]
    public void AelteresProjekt_SpurZuKurz_BleibtWieGespeichert()
    {
        var (dto, kuehlerDto, daempferDto, ventilatorDto) = AlterStand();

        // Den Ventilator ans Ende der Spur, Kühler und Schalldämpfer direkt davor.
        var spur = Anlage(WrgTyp.Plattentauscher).GetLimit(Medium.Zuluft);
        ventilatorDto.X = spur.XMax - SchemaLayout.GetDeviceWidth(ApparatTyp.Ventilator) - SchemaLayout.DeviceGap;
        kuehlerDto.X = ventilatorDto.X - SchemaLayout.GetDeviceWidth(ApparatTyp.Luftkuehler) - 14;
        daempferDto.X = kuehlerDto.X + SchemaLayout.DeviceGap;
        var lagenVorher = dto.Devices.ToDictionary(d => d.Id, d => d.X);

        var vm = Geladen(dto);

        foreach (var d in vm.Devices)
            Assert.Equal(lagenVorher[d.Id], d.X, 3);
    }
}
