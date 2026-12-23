using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services;
using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Tests;

/// <summary>
/// Raumanschlüsse im Schema: Lage am Luftweg, Name aus dem Raumbuch und Wirkung im luftseitigen
/// Abgleich. Eine Schaltfläche zum Anlegen gab es früher nicht, und nach dem Öffnen eines Projekts
/// hiess jeder Anschluss «(Raum)».
/// </summary>
public class RaumanschlussTests
{
    private const double Breite = SchemaViewModel.RoomLinkWidth;

    private static SchemaViewModel Anlage(WrgTyp wrg = WrgTyp.Plattentauscher)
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

    private static bool Liegen(SchemaViewModel vm, RoomLinkViewModel link)
        => vm.Devices.Where(d => d.Medium == link.Medium)
               .All(d => link.X + Breite <= d.X || link.X >= d.X + d.Width)
           && vm.RoomLinks.Where(l => l != link && l.Medium == link.Medium)
               .All(l => link.X + Breite <= l.X || link.X >= l.X + Breite);

    [Theory]
    [InlineData(Medium.Zuluft)]
    [InlineData(Medium.Abluft)]
    public void NeueAnschluesse_BeginnenAmRaumende_UndLiegenFrei(Medium medium)
    {
        var vm = Anlage();

        vm.AddRoomLink("a", medium, "Halle");
        vm.AddRoomLink("b", medium, "Büro");

        Assert.Equal(vm.GetLimit(medium).XMax - Breite, vm.RoomLinks[0].X, 6);
        Assert.True(vm.RoomLinks[1].X < vm.RoomLinks[0].X, "Der zweite liegt näher beim Gerät.");
        Assert.All(vm.RoomLinks, l => Assert.True(Liegen(vm, l), $"{l.DisplayName} liegt auf etwas anderem."));
    }

    /// <summary>Bei «nur Abluft» liegt der Raum links – dort beginnen auch die Anschlüsse.</summary>
    [Fact]
    public void NurAbluft_RaumendeIstLinks()
    {
        var vm = new SchemaViewModel();
        Assert.True(vm.ApplyAnlagenArt(AnlagenArt.NurAbluft));

        vm.AddRoomLink("a", Medium.Abluft, "Halle");

        Assert.Equal(vm.GetLimit(Medium.Abluft).XMin, vm.RoomLinks[0].X, 6);
    }

    /// <summary>Am Raumende zählen alle Apparate des Luftwegs; ein Anschluss vor ihnen spart ihren Druckverlust.</summary>
    [Fact]
    public void Abgleich_WirdBeimAnlegenVerschiebenUndEntfernenNachgefuehrt()
    {
        var vm = Anlage();
        vm.Recalculate();

        vm.AddRoomLink("a", Medium.Zuluft, "Halle");
        var amEnde = Assert.Single(vm.HydraulicBranches);
        Assert.True(amEnde.DpStrang_Pa > 0, "Zwischen Gerät und Raumende liegen Register und Schalldämpfer.");

        vm.ApplyRoomLinkDrag(vm.RoomLinks[0], -10_000);
        vm.RecalcHydraulicBalance();
        Assert.True(Assert.Single(vm.HydraulicBranches).DpStrang_Pa < amEnde.DpStrang_Pa);

        vm.RemoveRoomLink(vm.RoomLinks[0]);
        Assert.Empty(vm.HydraulicBranches);
    }

    /// <summary>
    /// Beim Wechsel vom Platten- auf den Rotationswärmetauscher tauschen Zu- und Abluft die Höhe.
    /// Die Marken blieben früher auf der alten – also am falschen Luftweg.
    /// </summary>
    [Fact]
    public void WechselDerWaermerueckgewinnung_MarkeBleibtAnIhremLuftweg()
    {
        var vm = Anlage();
        vm.AddRoomLink("a", Medium.Zuluft, "Halle");
        var vorher = vm.RoomLinks[0].Y;

        vm.SelectedWrgTyp = WrgTyp.Rotationswaermetauscher;
        vm.Recalculate();

        Assert.NotEqual(vorher, vm.RoomLinks[0].Y);
        Assert.Equal(vm.GetLimit(Medium.Zuluft).YLine, vm.RoomLinks[0].Y, 6);
    }

    [Fact]
    public void Name_KommtNachDemLadenAusDemRaumbuch_UndFolgtDemUmbenennen()
    {
        var rooms = new RoomsViewModel();
        var sizing = new SystemSizingViewModel(rooms);
        var room = new RoomRowViewModel { Name = "Sitzungszimmer" };
        rooms.Rooms.Add(room);

        var quelle = new SchemaViewModel();
        quelle.AddRoomLink(room.RoomId, Medium.Zuluft, room.Name);
        var schema = sizing.Anlagen[0].Schema;
        schema.ApplyRoomLinksFromDto(quelle.RoomLinksToDto());

        Assert.Equal("Sitzungszimmer", Assert.Single(schema.RoomLinks).DisplayName);

        room.Name = "Aula";
        Assert.Equal("Aula", schema.RoomLinks[0].DisplayName);
        Assert.Equal("Aula", Assert.Single(schema.HydraulicBranches).RoomName);
    }
}
