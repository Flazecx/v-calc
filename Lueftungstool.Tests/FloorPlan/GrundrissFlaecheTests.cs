using System.Collections.Generic;
using System.Windows;
using Lueftungstool.Wpf.Services.Schema;
using Lueftungstool.Wpf.ViewModels;
using Lueftungstool.Wpf.ViewModels.FloorPlan;
using Xunit;

namespace Lueftungstool.Tests.FloorPlan;

/// <summary>
/// Die Fläche eines Raums im Grundriss muss mit dem Massstab des Plans gerechnet sein –
/// gleich, ob der Raum gezeichnet, bearbeitet oder geteilt wurde. Ein Raum von 5 m × 4 m
/// hat 20 m², in welcher Einheit der Plan auch gezeichnet ist.
/// </summary>
public class GrundrissFlaecheTests
{
    /// <summary>Leerer Plan mit Rahmen, Breite × Höhe in Zeichnungseinheiten.</summary>
    private static GrundrissViewModel Grundriss(double breite, double hoehe, double unitScaleToMm)
    {
        var plan = new ImportedFloorPlan(
            new List<FloorPlanLine>
            {
                new(0, 0, breite, 0, "0"),
                new(breite, 0, breite, hoehe, "0"),
                new(breite, hoehe, 0, hoehe, "0"),
                new(0, hoehe, 0, 0, "0"),
            },
            new List<FloorPlanText>(),
            breite,
            hoehe);

        var vm = new GrundrissViewModel(new RoomsViewModel());
        vm.RestoreFromData(
            plan,
            new List<(string RoomId, string Name, string? Nutzung, double AreaM2, List<(double X, double Y)> Polygon)>(),
            unitScaleToMm);
        return vm;
    }

    /// <summary>Rechteck in Zeichnungseinheiten, linke untere Ecke (x, y).</summary>
    private static List<(double X, double Y)> Rechteck(double x, double y, double b, double h)
        => new() { (x, y), (x + b, y), (x + b, y + h), (x, y + h) };

    /// <summary>Zeichnungspunkt → Bildschirmpunkt, wie ihn ein Mausklick liefert.</summary>
    private static Point Bildschirm(GrundrissViewModel vm, (double X, double Y) roh)
    {
        var t = vm.CanvasTransform;
        return new Point((roh.X - t.MinX) * t.Scale, t.CanvasH - (roh.Y - t.MinY) * t.Scale);
    }

    /// <summary>Löschen fragt nach; ein Nein lässt Plan und Raumbuch, wie sie sind.</summary>
    [Fact]
    public void Loeschen_FragtNach_UndEntferntAlleUmrisseDesRaums()
    {
        var raeume = new RoomsViewModel();
        var raum = raeume.Rooms[0];
        var vm = new GrundrissViewModel(raeume);
        vm.RestoreFromData(
            new ImportedFloorPlan(
                new List<FloorPlanLine> { new(0, 0, 100, 0, "0"), new(100, 0, 100, 100, "0") },
                new List<FloorPlanText>(), 100, 100),
            new List<(string RoomId, string Name, string? Nutzung, double AreaM2, List<(double X, double Y)> Polygon)>
            {
                (raum.RoomId, raum.Name, null, 20, Rechteck(0, 0, 10, 10)),
                (raum.RoomId, raum.Name, null, 20, Rechteck(10, 0, 10, 10)), // verschmolzen: zwei Umrisse, ein Raum
            });
        Assert.Equal(2, vm.Rooms.Count);

        var fragen = new List<string>();
        var antwort = false;
        vm.Rueckfrage = (text, _) => { fragen.Add(text); return antwort; };
        vm.SelectedRoom = vm.Rooms[0];

        vm.DeleteSelectedRoomCommand.Execute(null);
        vm.RemoveFloorPlanCommand.Execute(null);
        Assert.Equal(2, vm.Rooms.Count);
        Assert.Contains(raum, raeume.Rooms);
        Assert.Contains($"«{raum.Name}»", fragen[0]);
        Assert.Contains("2 Raumumrisse", fragen[1]);

        antwort = true;
        vm.DeleteSelectedRoomCommand.Execute(null);
        Assert.Empty(vm.Rooms);
        Assert.DoesNotContain(raum, raeume.Rooms);
    }

    [Theory]
    [InlineData(1.0, 20000, 10000)]       // Plan in Millimetern
    [InlineData(10.0, 2000, 1000)]        // Plan in Zentimetern
    [InlineData(1000.0, 20, 10)]          // Plan in Metern
    [InlineData(25.0, 800, 400)]          // Papierplan: 1 Einheit = 25 mm in Wirklichkeit
    public void AreaOfRawPolygon_UsesThePlanScale(double unitScaleToMm, double planBreite, double planHoehe)
    {
        var vm = Grundriss(planBreite, planHoehe, unitScaleToMm);

        // 5 m × 4 m in Zeichnungseinheiten
        var b = 5000.0 / unitScaleToMm;
        var h = 4000.0 / unitScaleToMm;

        Assert.Equal(20.0, vm.AreaOfRawPolygon_m2(Rechteck(b / 2, h / 2, b, h)), 2);
    }

    [Theory]
    [InlineData(1.0, 20000, 10000)]
    [InlineData(10.0, 2000, 1000)]
    [InlineData(1000.0, 20, 10)]
    [InlineData(25.0, 800, 400)]
    public void DrawnRoom_HasTheAreaOfTheRealRoom_WhateverTheDrawingUnit(
        double unitScaleToMm, double planBreite, double planHoehe)
    {
        var vm = Grundriss(planBreite, planHoehe, unitScaleToMm);
        var b = 5000.0 / unitScaleToMm;
        var h = 4000.0 / unitScaleToMm;
        // Raum mitten im Plan, weit weg von den Rahmenlinien (kein Fang).
        var raum = Rechteck(planBreite * 0.3, planHoehe * 0.3, b, h);

        vm.StartDrawRoomCommand.Execute(null);
        foreach (var ecke in raum)
            vm.AddDrawingPoint(Bildschirm(vm, ecke));

        var gezeichnet = vm.DrawnRawPolygon();
        Assert.Equal(4, gezeichnet.Count);
        for (int i = 0; i < 4; i++)
        {
            Assert.Equal(raum[i].X, gezeichnet[i].X, 6);
            Assert.Equal(raum[i].Y, gezeichnet[i].Y, 6);
        }

        Assert.Equal(20.0, vm.AreaOfRawPolygon_m2(gezeichnet), 2);
    }

    [Fact]
    public void DrawnAndEditedRoom_AgreeOnTheArea()
    {
        // Plan in Metern: früher ergab das Zeichnen 0.00002 m², das Bearbeiten 20 m².
        var vm = Grundriss(20, 10, unitScaleToMm: 1000.0);
        var raum = Rechteck(6, 3, 5, 4);

        var beimZeichnen = vm.AreaOfRawPolygon_m2(raum);

        Assert.Equal(20.0, beimZeichnen, 2);
        Assert.True(beimZeichnen > 1.0, "Die Fläche eines gezeichneten Raums darf nicht ohne Massstab gerechnet sein.");
    }

    [Fact]
    public void Area_IsIndependentOfTheDrawingDirection()
    {
        var vm = Grundriss(20, 10, unitScaleToMm: 1000.0);
        var imUhrzeigersinn = new List<(double X, double Y)> { (6, 3), (6, 7), (11, 7), (11, 3) };

        Assert.Equal(20.0, vm.AreaOfRawPolygon_m2(imUhrzeigersinn), 2);
    }

    [Fact]
    public void Area_OfAnLShapedRoom_IsTheSumOfItsRectangles()
    {
        var vm = Grundriss(20, 10, unitScaleToMm: 1000.0);
        // L-Form: 6 × 2 + 2 × 3 = 18 m²
        var l = new List<(double X, double Y)> { (2, 2), (8, 2), (8, 4), (4, 4), (4, 7), (2, 7) };

        Assert.Equal(18.0, vm.AreaOfRawPolygon_m2(l), 2);
    }
}
