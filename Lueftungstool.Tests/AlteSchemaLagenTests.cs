using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Persistence;
using Lueftungstool.Wpf.Services;
using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Tests;

/// <summary>
/// Projekte aus der Zeit des schmaleren Schemas: Zu- und Abluft begannen bei x = 540, heute bei
/// x = 810. Unverändert übernommen stünden ihre Apparate links der Wärmerückgewinnung.
/// </summary>
public class AlteSchemaLagenTests
{
    private static DeviceDto Apparat(int id, Medium medium, ApparatTyp typ, double x, string? linkId = null)
        => new() { Id = id, Medium = medium, Typ = typ, Name = $"{typ} {id}", X = x, LinkId = linkId };

    private static SchemaDto Schema(params DeviceDto[] apparate) => new()
    {
        WrgEnabled = true,
        SelectedWrgTyp = WrgTyp.Plattentauscher,
        Devices = [.. apparate],
    };

    private static SchemaViewModel Lade(SchemaDto dto)
    {
        var vm = new SchemaViewModel();
        vm.ApplySchemaDto(dto, recalc: false);
        return vm;
    }

    private static double X(SchemaViewModel vm, int id) => vm.Devices.Single(d => d.Id == id).X;

    [Fact]
    public void AlteLagen_ZuUndAbluftStehenRechtsDerWaermerueckgewinnung()
    {
        var vm = Lade(Schema(
            Apparat(1, Medium.Aussenluft, ApparatTyp.Filter, 52),
            Apparat(2, Medium.Zuluft, ApparatTyp.Lufterhitzer, 552),
            Apparat(3, Medium.Zuluft, ApparatTyp.Ventilator, 640),
            Apparat(4, Medium.Abluft, ApparatTyp.Ventilator, 552),
            Apparat(5, Medium.Fortluft, ApparatTyp.Wetterschutzgitter, 52)));

        Assert.All(vm.Devices.Where(d => d.Medium is Medium.Zuluft or Medium.Abluft),
            d => Assert.True(d.X >= vm.WrgXRight, $"{d.Name} steht bei {d.X}"));

        // Abstände bleiben, links des Geräts ändert sich nichts
        Assert.Equal(88, X(vm, 3) - X(vm, 2));
        Assert.Equal(X(vm, 2), X(vm, 4));
        Assert.Equal(52, X(vm, 1));
        Assert.Equal(52, X(vm, 5));
    }

    [Fact]
    public void HeutigeLagen_BleibenWieGespeichert()
    {
        var vm = Lade(Schema(
            Apparat(1, Medium.Zuluft, ApparatTyp.Lufterhitzer, 810),
            Apparat(2, Medium.Zuluft, ApparatTyp.Ventilator, 1100)));

        Assert.Equal(810, X(vm, 1));
        Assert.Equal(1100, X(vm, 2));
    }

    [Theory]
    [InlineData(AnlagenArt.NurZuluft, Medium.Zuluft)]
    [InlineData(AnlagenArt.NurAbluft, Medium.Abluft)]
    public void ReineZuOderAbluftanlage_BleibtWieGespeichert(AnlagenArt art, Medium medium)
    {
        // Diese Anlagen haben eigene Spuren, in denen kleinere Werte richtig sind.
        var x = art == AnlagenArt.NurZuluft ? 700.0 : 300.0;
        var dto = Schema(Apparat(1, medium, ApparatTyp.Ventilator, x));
        dto.AnlagenArt = art;
        dto.WrgEnabled = false;

        Assert.Equal(x, X(Lade(dto), 1));
    }

    [Fact]
    public void AltesProjektSpaeterErgaenzt_BehaeltReihenfolgeUndBleibtInDerSpur()
    {
        // Die ersten zwei Lagen sind alt, die dritte kam im breiteren Schema am rechten Ende dazu.
        var vm = Lade(Schema(
            Apparat(1, Medium.Zuluft, ApparatTyp.Lufterhitzer, 552),
            Apparat(2, Medium.Zuluft, ApparatTyp.Ventilator, 700),
            Apparat(3, Medium.Zuluft, ApparatTyp.Schalldaempfer, 1200)));

        Assert.Equal([1, 2, 3], vm.Devices.OrderBy(d => d.X).Select(d => d.Id));
        var spur = vm.GetLimit(Medium.Zuluft);
        Assert.All(vm.Devices, d => Assert.InRange(d.X, spur.XMin, spur.XMax - d.Width));
    }

    [Fact]
    public void UmluftPaar_BleibtUebereinander()
    {
        var vm = Lade(Schema(
            Apparat(1, Medium.Zuluft, ApparatTyp.Mischbox, 560, "UML1"),
            Apparat(2, Medium.Abluft, ApparatTyp.UmluftAbgriff, 560, "UML1"),
            Apparat(3, Medium.Zuluft, ApparatTyp.Ventilator, 660)));

        Assert.Equal(X(vm, 1), X(vm, 2));
        Assert.True(X(vm, 1) >= vm.WrgXRight);
    }

    [Fact]
    public void Raumanschluesse_RueckenMitDenApparaten()
    {
        // Der hydraulische Abgleich zählt die Apparate zwischen Anschluss und Gerät: Der erste
        // Anschluss liegt vor dem Schalldämpfer, der zweite dahinter.
        var dto = Schema(
            Apparat(1, Medium.Zuluft, ApparatTyp.Lufterhitzer, 552),
            Apparat(2, Medium.Zuluft, ApparatTyp.Schalldaempfer, 700));
        dto.RoomLinks =
        [
            new() { Id = "a", RoomId = "r1", Medium = Medium.Zuluft, X = 630 },
            new() { Id = "b", RoomId = "r2", Medium = Medium.Zuluft, X = 780 },
        ];

        var vm = Lade(dto);
        double Anschluss(string id) => vm.RoomLinks.Single(l => l.Id == id).X;

        Assert.Equal(78, Anschluss("a") - X(vm, 1));
        Assert.Equal(80, Anschluss("b") - X(vm, 2));

        vm.RecalcHydraulicBalance();
        var straenge = vm.HydraulicBranches.Select(b => b.DpStrang_Pa).ToList();
        Assert.Equal(2, straenge.Count);
        Assert.True(straenge[0] < straenge[1], "Der Schalldämpfer zählt nur für den Anschluss dahinter");
    }

    [Fact]
    public void GespeicherterRahmen_WirdUmDieUmgerechnetenApparateGelegt()
    {
        var dto = Schema(
            Apparat(1, Medium.Aussenluft, ApparatTyp.Filter, 52),
            Apparat(2, Medium.Zuluft, ApparatTyp.Ventilator, 552));
        dto.GeraetX = 28;
        dto.GeraetWidth = 760;
        dto.GeraetHeight = 168;

        var vm = Lade(dto);

        Assert.True(vm.GeraetX + vm.GeraetWidth >= X(vm, 2) + vm.Devices.Single(d => d.Id == 2).Width);
    }

    [Fact]
    public void ErneutesSpeichernUndLaden_VerschiebtNichtsMehr()
    {
        var einmal = Lade(Schema(Apparat(1, Medium.Zuluft, ApparatTyp.Ventilator, 552)));
        var zweimal = Lade(einmal.ToSchemaDto());

        Assert.Equal(X(einmal, 1), X(zweimal, 1));
        Assert.Equal(einmal.GeraetWidth, zweimal.GeraetWidth);
    }

    [Fact]
    public void Betriebsart_BleibtBeimSpeichernUndLadenErhalten()
    {
        var vm = new SchemaViewModel { ReglBetriebsart = "Betriebsprogramm" };

        Assert.Equal("Betriebsprogramm", Lade(vm.ToSchemaDto()).ReglBetriebsart);
        Assert.Equal("", Lade(new SchemaViewModel().ToSchemaDto()).ReglBetriebsart);
    }

    /// <summary>Der Assistent setzt je Luftweg genau einen Ventilator, in Zu- und in Abluft.</summary>
    [Fact]
    public void Assistent_SetztJeLuftwegGenauEinenVentilator()
    {
        for (var i = 0; i < 32; i++)
        {
            var plan = AnlageTemplateBuilder.Build(new AnlageTemplateOptions
            {
                Wrg = (i & 1) != 0 ? WrgTyp.Rotationswaermetauscher : null,
                Heizen = (i & 2) != 0,
                Kuehlen = (i & 4) != 0,
                Befeuchten = (i & 8) != 0,
                Umluft = (i & 16) != 0,
            });

            Assert.Equal([Medium.Zuluft, Medium.Abluft],
                plan.Devices.Where(d => d.Typ == ApparatTyp.Ventilator).Select(d => d.Medium));
        }
    }
}
