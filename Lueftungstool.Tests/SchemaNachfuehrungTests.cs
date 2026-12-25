using System;
using System.Linq;
using Lueftungstool.Wpf.Config;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Tests;

/// <summary>
/// Das Schema führt nach, was sich ändert: Der wasserseitige Frostschutzfühler sitzt am
/// Lufterhitzer, jeder Datenpunkt hat ein Kürzel, ein Apparat nimmt nach dem Typwechsel die Masse
/// seines Symbols an, und ein abgebrochener neuer Apparat hinterlässt keine Spur. Die Überwachung
/// eines Filters bleibt bei ihm, ein zurückgeholter Apparat findet Platz, und der Rahmen des
/// Geräts wächst mit, wenn rechts ein Apparat dazukommt.
/// </summary>
public class SchemaNachfuehrungTests
{
    private static SchemaViewModel Anlage(AnlagenArt art = AnlagenArt.ZuUndAbluft, bool heizen = true,
        WrgTyp wrg = WrgTyp.Plattentauscher)
    {
        var vm = new SchemaViewModel();
        Assert.True(vm.ApplyAnlagenArt(art));
        vm.ApplyAnlageTemplate(new AnlageTemplateOptions
        {
            Wrg = wrg,
            Heizen = heizen,
            Kuehlen = true,
            Frostschutz = true,
            ReplaceExisting = true,
        });
        vm.ReglFrostschutzSteuerung = true;
        vm.UpdateIoList();
        return vm;
    }

    private static IoPointViewModel Wasserfuehler(SchemaViewModel vm)
        => vm.IoPoints.Single(p => p.Name == IoListGenerator.FrostwaechterWasser);

    private static void KeineUeberlappung(SchemaViewModel vm)
    {
        foreach (var spur in vm.Devices.GroupBy(d => d.Medium))
        {
            var reihe = spur.OrderBy(d => d.X).ToList();
            for (int i = 1; i < reihe.Count; i++)
                Assert.True(reihe[i].X >= reihe[i - 1].X + reihe[i - 1].Width + SchemaLayout.DeviceGap - 0.01,
                    $"{reihe[i - 1].Name} und {reihe[i].Name} stehen zu nah");
        }
    }

    // ── Frostschutzwächter Wasser ────────────────────────────────────────────

    [Theory]
    [InlineData(AnlagenArt.ZuUndAbluft)]
    [InlineData(AnlagenArt.NurZuluft)]
    public void Wasserfuehler_HaengtUnterDemLufterhitzer(AnlagenArt art)
    {
        var vm = Anlage(art);
        var erhitzer = vm.Devices.Single(d => d.Typ == ApparatTyp.Lufterhitzer);
        var fuehler = Wasserfuehler(vm);

        Assert.True(fuehler.AmApparat);
        Assert.True(fuehler.StielOben);
        Assert.Equal(erhitzer.Y + erhitzer.Height, fuehler.CanvasTop, 1);
        Assert.Equal(erhitzer.X + erhitzer.Width / 2, fuehler.CanvasLeft + fuehler.RenderWidth / 2, 1);
        // Der Kopf liegt unten: Dort schliessen Signallinien an.
        Assert.True(fuehler.ConnectionAnchor().Y > fuehler.CanvasTop + fuehler.RenderHeight / 2);

        // Der Zulufttemperaturfühler bleibt im Kanal.
        var zuluft = vm.IoPoints.Single(p => p.Funktion == "Zulufttemperaturfühler");
        Assert.False(zuluft.AmApparat);
        Assert.Equal(vm.GetLimit(Medium.Zuluft).YLine, zuluft.CanvasTop + zuluft.RenderHeight, 1);
    }

    /// <summary>Liegt die Zuluft oben, ist unter dem Erhitzer die Abluft: Der Fühler steht dann darüber.</summary>
    [Theory]
    [InlineData(WrgTyp.Rotationswaermetauscher)]
    [InlineData(WrgTyp.KVS)]
    public void Wasserfuehler_ZuluftOben_StehtAufDemLufterhitzer(WrgTyp wrg)
    {
        var vm = Anlage(wrg: wrg);
        var erhitzer = vm.Devices.Single(d => d.Typ == ApparatTyp.Lufterhitzer);
        var fuehler = Wasserfuehler(vm);

        Assert.True(fuehler.AmApparat);
        Assert.False(fuehler.StielOben);
        Assert.Equal(erhitzer.Y, fuehler.CanvasTop + fuehler.RenderHeight, 1);          // Stiel endet auf dem Erhitzer
        double stiel = fuehler.CanvasLeft + fuehler.RenderWidth / 2;
        Assert.InRange(stiel, erhitzer.X, erhitzer.X + erhitzer.Width);
        Assert.True(fuehler.ConnectionAnchor().Y < fuehler.CanvasTop + fuehler.RenderHeight / 2); // Kopf oben

        // Der Stiel läuft am Ventilantrieb vorbei, der Kopf liegt über ihm – und auf keinem anderen Symbol.
        var kopf = new System.Windows.Rect(fuehler.CanvasLeft, fuehler.CanvasTop, fuehler.RenderWidth, IoPointViewModel.SensorDiameter);
        foreach (var p in vm.IoPoints.Where(p => p != fuehler && !p.IsSchaltschrankFunktion))
        {
            var flaeche = new System.Windows.Rect(p.CanvasLeft, p.CanvasTop, p.RenderWidth, p.RenderHeight);
            Assert.False(kopf.IntersectsWith(flaeche), $"Kopf liegt auf {p.Name}");
            if (!p.IsSpanning)
                Assert.False(stiel > flaeche.Left && stiel < flaeche.Right
                    && flaeche.Top < erhitzer.Y && flaeche.Bottom > fuehler.CanvasTop, $"Stiel läuft durch {p.Name}");
        }
        Assert.DoesNotContain(vm.Devices, d => kopf.IntersectsWith(new System.Windows.Rect(d.X, d.Y, d.Width, d.Height)));
    }

    [Fact]
    public void Wasserfuehler_GehtMitDemLufterhitzerMit()
    {
        var vm = Anlage();
        var erhitzer = vm.Devices.Single(d => d.Typ == ApparatTyp.Lufterhitzer);
        var kuehler = vm.Devices.Single(d => d.Typ == ApparatTyp.Luftkuehler);
        (erhitzer.X, kuehler.X) = (kuehler.X, erhitzer.X);

        var fuehler = Wasserfuehler(vm);
        Assert.Equal(erhitzer.X + erhitzer.Width / 2, fuehler.CanvasLeft + fuehler.RenderWidth / 2, 1);

        var geladen = new SchemaViewModel();
        geladen.ApplySchemaDto(vm.ToSchemaDto());
        Assert.Equal(fuehler.CanvasLeft, Wasserfuehler(geladen).CanvasLeft, 1);
        Assert.Equal(fuehler.CanvasTop, Wasserfuehler(geladen).CanvasTop, 1);
    }

    /// <summary>Ohne Lufterhitzer gibt es keinen Rücklauf: Der Wächter entfällt, der übrige Frostschutz bleibt.</summary>
    [Fact]
    public void Wasserfuehler_OhneLufterhitzer_Entfaellt()
    {
        var vm = Anlage(heizen: false);

        Assert.DoesNotContain(vm.IoList, e => e.Tag == IoListGenerator.FrostwaechterWasser);
        Assert.DoesNotContain(vm.IoPoints, p => p.Name == IoListGenerator.FrostwaechterWasser);
        foreach (var kennung in new[] { "B-FT", "A-FSM", "A-FVL" })
            Assert.Contains(vm.IoList, e => e.Tag == kennung);
    }

    /// <summary>Ein Elektro-Lufterhitzer führt kein Wasser; mit Wasser kommt der Wächter zurück.</summary>
    [Fact]
    public void Wasserfuehler_FolgtDemMediumDesLufterhitzers()
    {
        var vm = Anlage();
        Assert.Contains(vm.IoList, e => e.Tag == IoListGenerator.FrostwaechterWasser);

        vm.HeaterSeqMedium = "Elektrisch";
        Assert.DoesNotContain(vm.IoList, e => e.Tag == IoListGenerator.FrostwaechterWasser);
        Assert.DoesNotContain(vm.IoPoints, p => p.Name == IoListGenerator.FrostwaechterWasser);
        Assert.Contains(vm.IoList, e => e.Tag == "B-FT");

        vm.HeaterSeqMedium = "Wasser";
        Assert.True(Wasserfuehler(vm).AmApparat);
    }

    /// <summary>Der Wächter kommt und geht mit dem Lufterhitzer im Schema.</summary>
    [Fact]
    public void Wasserfuehler_VerschwindetMitDemLufterhitzer()
    {
        var vm = Anlage();
        var erhitzer = vm.Devices.Single(d => d.Typ == ApparatTyp.Lufterhitzer);

        vm.Devices.Remove(erhitzer);
        vm.UpdateIoList();

        Assert.DoesNotContain(vm.IoList, e => e.Tag == IoListGenerator.FrostwaechterWasser);
        Assert.DoesNotContain(vm.IoPoints, p => p.Name == IoListGenerator.FrostwaechterWasser);
    }

    [Theory]
    [InlineData(WrgTyp.Plattentauscher)]
    [InlineData(WrgTyp.Rotationswaermetauscher)]
    public void Wasserfuehler_VonHandVerschoben_BleibtVerschoben(WrgTyp wrg)
    {
        var vm = Anlage(wrg: wrg);
        var fuehler = Wasserfuehler(vm);
        var (x, y) = (fuehler.CanvasLeft, fuehler.CanvasTop);

        vm.ApplyIoPointDrag(fuehler, 15, 10);
        Assert.Equal((x + 15, y + 10), (fuehler.CanvasLeft, fuehler.CanvasTop));

        vm.ResetIoPointPosition(fuehler);
        Assert.Equal((x, y), (fuehler.CanvasLeft, fuehler.CanvasTop));
    }

    // ── Kürzel ──────────────────────────────────────────────────────────────

    [Fact]
    public void JederDatenpunktTyp_HatEinKuerzel()
    {
        Assert.All(Enum.GetValues<IoPointType>(), typ => Assert.NotEqual("?", IoPointViewModel.GetSymbol(typ)));
    }

    // ── Typwechsel ──────────────────────────────────────────────────────────

    [Theory]
    [InlineData(Medium.Zuluft, ApparatTyp.Schalldaempfer, ApparatTyp.Befeuchter)]
    [InlineData(Medium.Zuluft, ApparatTyp.Lufterhitzer, ApparatTyp.Befeuchter)]
    [InlineData(Medium.Aussenluft, ApparatTyp.Schalldaempfer, ApparatTyp.Befeuchter)]
    [InlineData(Medium.Aussenluft, ApparatTyp.Filter, ApparatTyp.Schalldaempfer)]
    [InlineData(Medium.Fortluft, ApparatTyp.Schalldaempfer, ApparatTyp.Filter)]
    public void Typwechsel_ApparatNimmtDieMasseDesNeuenSymbolsAn(Medium luftweg, ApparatTyp alt, ApparatTyp neu)
    {
        var vm = Anlage();
        var apparat = vm.Devices.Single(d => d.Medium == luftweg && d.Typ == alt);
        var reihenfolge = vm.Devices.OrderBy(d => d.Medium).ThenBy(d => d.X).Select(d => d.Id).ToList();
        bool linksDesGeraets = luftweg is Medium.Aussenluft or Medium.Fortluft;
        double festeKante = linksDesGeraets ? apparat.X + apparat.Width : apparat.X;

        apparat.Typ = neu;

        Assert.Equal(SchemaLayout.GetDeviceWidth(neu), apparat.Width);
        Assert.Equal(SchemaLayout.GetDeviceHeight(neu), apparat.Height);
        Assert.Equal(festeKante, linksDesGeraets ? apparat.X + apparat.Width : apparat.X, 1); // Kante am Gerät steht
        Assert.Equal(vm.GetLimit(luftweg).YLine, apparat.Y + apparat.Height / 2, 1);          // mittig auf der Spur
        KeineUeberlappung(vm);
        Assert.Equal(reihenfolge, vm.Devices.OrderBy(d => d.Medium).ThenBy(d => d.X).Select(d => d.Id).ToList());
        Assert.True(vm.GeraetX <= vm.Devices.Min(d => d.X));
        Assert.True(vm.GeraetX + vm.GeraetWidth >= vm.Devices.Max(d => d.X + d.Width));

        // Wie nach dem Öffnen: dieselben Masse, dieselbe Lage.
        var geladen = new SchemaViewModel();
        geladen.ApplySchemaDto(vm.ToSchemaDto());
        Assert.Equal(
            vm.Devices.Select(d => (d.Id, d.X, d.Y, d.Width, d.Height)),
            geladen.Devices.Select(d => (d.Id, d.X, d.Y, d.Width, d.Height)));
    }

    // ── Abbrechen nach «+» ──────────────────────────────────────────────────

    [Theory]
    [InlineData(Medium.Aussenluft)]
    [InlineData(Medium.Zuluft)]
    [InlineData(Medium.Abluft)]
    [InlineData(Medium.Fortluft)]
    public void NeuerApparatAbgebrochen_SchemaStehtWieVorher(Medium luftweg)
    {
        var vm = Anlage();
        var lagen = vm.Devices.Select(d => (d.Id, d.X, d.Y)).ToList();
        var rahmen = (vm.GeraetX, vm.GeraetWidth);
        int punkte = vm.IoPoints.Count;

        (luftweg switch
        {
            Medium.Aussenluft => vm.AddAulCommand,
            Medium.Zuluft => vm.AddZulCommand,
            Medium.Abluft => vm.AddAblCommand,
            _ => vm.AddFolCommand,
        }).Execute(null);
        var neu = vm.LastAddedDevice!;
        Assert.Equal(lagen.Count + 1, vm.Devices.Count);
        if (luftweg is Medium.Aussenluft or Medium.Fortluft)
            Assert.NotEqual(lagen, vm.Devices.Where(d => d != neu).Select(d => (d.Id, d.X, d.Y)).ToList()); // die Kette hat Platz gemacht

        vm.VerwirfNeuenApparat(neu);

        Assert.Equal(lagen, vm.Devices.Select(d => (d.Id, d.X, d.Y)).ToList());
        Assert.Equal(rahmen, (vm.GeraetX, vm.GeraetWidth));
        Assert.Equal(punkte, vm.IoPoints.Count);
        Assert.False(vm.UndoCommand.CanExecute(null)); // nichts, was sich zurückholen liesse
    }

    private static DeviceViewModel Plus(SchemaViewModel vm, Medium luftweg)
    {
        (luftweg switch
        {
            Medium.Aussenluft => vm.AddAulCommand,
            Medium.Zuluft => vm.AddZulCommand,
            Medium.Abluft => vm.AddAblCommand,
            _ => vm.AddFolCommand,
        }).Execute(null);
        return vm.LastAddedDevice!;
    }

    private static void Loesche(SchemaViewModel vm, DeviceViewModel apparat)
    {
        vm.SelectedDevice = apparat;
        vm.RemoveSelectedCommand.Execute(null);
        Assert.DoesNotContain(apparat, vm.Devices);
    }

    private static void RahmenUmschliesst(SchemaViewModel vm)
    {
        Assert.True(vm.GeraetX <= vm.Devices.Min(d => d.X), "Ein Apparat steht links ausserhalb des Geräts");
        Assert.True(vm.GeraetX + vm.GeraetWidth >= vm.Devices.Max(d => d.X + d.Width),
            "Ein Apparat steht rechts ausserhalb des Geräts");
    }

    // ── Überwachung des Filters ─────────────────────────────────────────────

    private static DeviceViewModel Filter(SchemaViewModel vm, Medium luftweg)
        => vm.Devices.Single(d => d.Medium == luftweg && d.Typ == ApparatTyp.Filter);

    /// <summary>Das Symbol des Differenzdruckwächters am Filter – genau eines, zum Eintrag der Liste passend.</summary>
    private static IoPointViewModel Filterwaechter(SchemaViewModel vm, DeviceViewModel filter)
    {
        var eintrag = Assert.Single(vm.IoList, e => e.SourceDeviceId == filter.Id);
        var symbol = Assert.Single(vm.IoPoints, p => p.AttachedDeviceId == filter.Id);
        Assert.Equal(eintrag.Id, symbol.IoEntryReferenceId);
        Assert.Equal(eintrag.Tag, symbol.Name);
        Assert.True(symbol.IsSpanning, "Der Wächter greift nicht als Bügel über den Filter");
        return symbol;
    }

    [Fact]
    public void Filterwaechter_BleibtBeimFilter_WennEinAndererFilterDenTypWechselt()
    {
        var vm = Anlage();
        var aussen = Filter(vm, Medium.Aussenluft);
        var abluft = Filter(vm, Medium.Abluft);
        var symbol = Filterwaechter(vm, abluft);
        var eintrag = symbol.IoEntryReferenceId;
        Assert.Equal("Filt-2-PD", symbol.Name);

        aussen.Typ = ApparatTyp.Schalldaempfer; // «Filter 2» wird zu «Filter 1»

        Assert.Same(symbol, Filterwaechter(vm, abluft));
        Assert.Equal(eintrag, symbol.IoEntryReferenceId); // derselbe Eintrag, samt Anpassungen des Anwenders
        Assert.Equal("Filt-1-PD", symbol.Name);
        Assert.DoesNotContain(vm.IoPoints, p => p.AttachedDeviceId == aussen.Id); // am Schalldämpfer hängt nichts
    }

    [Fact]
    public void Filterwaechter_NachLoeschenUndRueckgaengig_HatJederFilterSeinen()
    {
        var vm = Anlage();
        var aussen = Filter(vm, Medium.Aussenluft);
        var abluft = Filter(vm, Medium.Abluft);
        var symbolAussen = Filterwaechter(vm, aussen);
        var symbolAbluft = Filterwaechter(vm, abluft);

        Loesche(vm, aussen);
        Assert.Same(symbolAbluft, Filterwaechter(vm, abluft));

        vm.UndoCommand.Execute(null);

        Assert.Same(symbolAussen, Filterwaechter(vm, aussen));
        Assert.Same(symbolAbluft, Filterwaechter(vm, abluft));
        Assert.Equal(new[] { "Filt-1-PD", "Filt-2-PD" }, new[] { symbolAussen.Name, symbolAbluft.Name });
    }

    [Fact]
    public void Filterwaechter_AmFalschenApparatGespeichert_FindetNachDemOeffnenZurueck()
    {
        var vm = Anlage();
        var abluft = Filter(vm, Medium.Abluft);
        var schalldaempfer = vm.Devices.Single(d => d.Medium == Medium.Aussenluft && d.Typ == ApparatTyp.Schalldaempfer);
        Filterwaechter(vm, abluft).AttachedDeviceId = schalldaempfer.Id; // Stand aus einer früheren Version

        var geladen = new SchemaViewModel();
        geladen.ApplySchemaDto(vm.ToSchemaDto());
        geladen.UpdateIoList();

        Filterwaechter(geladen, Filter(geladen, Medium.Abluft));
        Assert.DoesNotContain(geladen.IoPoints, p => p.AttachedDeviceId == schalldaempfer.Id);
    }

    // ── «Rückgängig», wenn der Platz inzwischen besetzt ist ─────────────────

    [Theory]
    [InlineData(Medium.Aussenluft, ApparatTyp.Filter)]
    [InlineData(Medium.Zuluft, ApparatTyp.Schalldaempfer)]
    [InlineData(Medium.Abluft, ApparatTyp.Filter)]
    [InlineData(Medium.Fortluft, ApparatTyp.Schalldaempfer)]
    public void Rueckgaengig_PlatzInzwischenBesetzt_DerNeueRuecktZurSeite(Medium luftweg, ApparatTyp typ)
    {
        var vm = Anlage();
        var alt = vm.Devices.Single(d => d.Medium == luftweg && d.Typ == typ);
        double platz = alt.X;
        Loesche(vm, alt);
        var neu = Plus(vm, luftweg);
        Assert.Equal(platz, neu.X, 1); // der Neue steht dort, wo der Gelöschte stand

        vm.UndoCommand.Execute(null);

        Assert.Contains(alt, vm.Devices);
        Assert.Contains(neu, vm.Devices);
        Assert.Equal(platz, alt.X, 1); // der Zurückgeholte steht wieder am Gerät
        KeineUeberlappung(vm);
        RahmenUmschliesst(vm);
    }

    [Fact]
    public void Rueckgaengig_NachbarInzwischenBreiter_ReihenfolgeBleibt()
    {
        var vm = Anlage();
        var gitter = vm.Devices.Single(d => d.Typ == ApparatTyp.Wetterschutzgitter);
        var nachbar = vm.Devices.Single(d => d.Medium == Medium.Aussenluft && d.Typ == ApparatTyp.Schalldaempfer);
        Loesche(vm, gitter);
        nachbar.Typ = ApparatTyp.Befeuchter; // breiter, wächst in den freien Platz
        Assert.True(nachbar.X < gitter.X + gitter.Width);

        vm.UndoCommand.Execute(null);

        KeineUeberlappung(vm);
        Assert.True(gitter.X < nachbar.X, "Das Wetterschutzgitter steht nicht mehr aussen");
        RahmenUmschliesst(vm);
    }

    [Fact]
    public void Rueckgaengig_PlatzFrei_AllesStehtWieVorDemLoeschen()
    {
        var vm = Anlage();
        var lagen = vm.Devices.Select(d => (d.Id, d.X, d.Y)).OrderBy(l => l.Id).ToList();
        var rahmen = (vm.GeraetX, vm.GeraetWidth);

        Loesche(vm, vm.Devices.Single(d => d.Typ == ApparatTyp.Luftkuehler));
        vm.UndoCommand.Execute(null);

        Assert.Equal(lagen, vm.Devices.Select(d => (d.Id, d.X, d.Y)).OrderBy(l => l.Id).ToList());
        Assert.Equal(rahmen, (vm.GeraetX, vm.GeraetWidth));
    }

    // ── «+» rechts des Geräts ───────────────────────────────────────────────

    [Theory]
    [InlineData(Medium.Zuluft)]
    [InlineData(Medium.Abluft)]
    public void NeuerApparatRechts_RahmenWaechstMit_FuehlerBleibenImKanal(Medium luftweg)
    {
        var vm = Anlage();
        for (int i = 0; i < 4; i++)
        {
            Plus(vm, luftweg);
            vm.UpdateIoList();

            RahmenUmschliesst(vm);
            KeineUeberlappung(vm);
            double rechts = vm.GeraetX + vm.GeraetWidth;
            foreach (var p in vm.IoPoints.Where(p => p.IsDuctSensor && !p.AmApparat))
                Assert.True(p.CanvasLeft + p.RenderWidth <= vm.GeraetX || p.CanvasLeft >= rechts,
                    $"{p.Name} steht nach dem {i + 1}. «+» im Gerät");
        }
    }
}
