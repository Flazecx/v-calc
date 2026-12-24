using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using IxMilia.Dxf;
using IxMilia.Dxf.Entities;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services.Schema;
using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Tests;

/// <summary>
/// Die MSRL-Symbole der Wärmerückgewinnung stehen an der Wärmerückgewinnung – nicht als Reihe
/// oben links auf der Aussenluft – und überdecken keine Apparate.
/// </summary>
public class WrgMsrlAnordnungTests
{
    private static SchemaViewModel Anlage(WrgTyp typ)
    {
        var vm = new SchemaViewModel();
        vm.ApplyAnlageTemplate(new AnlageTemplateOptions
        {
            Wrg = typ,
            Heizen = true,
            Kuehlen = true,
            Befeuchten = true,
            Frostschutz = true,
            ReplaceExisting = true,
        });
        vm.ReglWrgSteuerung = true;
        vm.UpdateIoList();
        return vm;
    }

    private static IoPointViewModel Punkt(SchemaViewModel vm, string kennung)
    {
        var eintrag = Assert.Single(vm.IoList, e => e.SourceKey == kennung);
        return Assert.Single(vm.IoPoints, p => p.IoEntryReferenceId == eintrag.Id);
    }

    private static Rect Box(IoPointViewModel p) => p.IsSpanning
        // Beim Bügel zählt der Kasten; die Schenkel laufen neben dem Apparat.
        ? new Rect(p.CanvasLeft + p.RenderWidth / 2 - 11, p.CanvasTop, 22, 22)
        : new Rect(p.CanvasLeft, p.CanvasTop, p.RenderWidth, p.RenderHeight);

    private static bool Ueberdeckt(Rect a, Rect b)
        => a.Left < b.Right - 0.01 && b.Left < a.Right - 0.01 && a.Top < b.Bottom - 0.01 && b.Top < a.Bottom - 0.01;

    [Fact]
    public void Plattentauscher_KlappenantriebDarueber_DruckwaechterAnAbluftUndFortluft()
    {
        var vm = Anlage(WrgTyp.Plattentauscher);
        double mitte = vm.WrgX + vm.WrgWidth / 2;

        var klappe = Punkt(vm, "A-WRG-YB");
        Assert.Equal(mitte, klappe.ConnectionAnchor().X, 3);
        Assert.True(klappe.CanvasTop + klappe.RenderHeight <= vm.WrgY);
        Assert.Equal((mitte, vm.WrgY), (klappe.ConnectorX2, klappe.ConnectorY2));

        var druck = Punkt(vm, "B-WRG-PD");
        Assert.True(druck.IsSpanning);
        Assert.True(druck.CanvasTop + 22 <= klappe.CanvasTop, "Kasten sitzt über dem Klappenantrieb");
        Assert.True(druck.CanvasLeft < vm.WrgX && druck.CanvasLeft + druck.RenderWidth > vm.WrgX + vm.WrgWidth);

        // Linker Schenkel bis auf die Fortluft (unten), rechter nur bis auf die Abluft (oben).
        double rechts = druck.RenderWidth;
        double Fuss(double x) => druck.CanvasTop + druck.SpanningSymbol!.Lines
            .Where(l => Math.Abs(l.Start.X - x) < 0.01 && Math.Abs(l.End.X - x) < 0.01)
            .Max(l => Math.Max(l.Start.Y, l.End.Y));
        Assert.Equal(vm.GetLimit(Medium.Fortluft).YLine, Fuss(0), 3);
        Assert.Equal(vm.GetLimit(Medium.Abluft).YLine, Fuss(rechts), 3);
        Assert.True(vm.GetLimit(Medium.Abluft).XMin >= vm.WrgX + vm.WrgWidth - 0.01, "Abluft tritt rechts ein");
    }

    [Fact]
    public void Rotor_AntriebDarueber_BetriebsmeldungIstKeinFrostschutzthermostat()
    {
        var vm = Anlage(WrgTyp.Rotationswaermetauscher);

        var antrieb = Punkt(vm, "A-WRG-YR");
        Assert.Equal(vm.WrgX + vm.WrgWidth / 2, antrieb.ConnectionAnchor().X, 3);
        Assert.True(antrieb.CanvasTop + antrieb.RenderHeight <= vm.WrgY);

        var meldung = Punkt(vm, "B-WRG-XQ");
        Assert.Equal(IoPointType.OperatingIndicator, meldung.Type);
        Assert.True(meldung.IsSchaltschrankFunktion);
    }

    [Fact]
    public void Rotor_BetriebsmeldungAusAelteremStand_WirdBerichtigt()
    {
        var vm = Anlage(WrgTyp.Rotationswaermetauscher);
        Punkt(vm, "B-WRG-XQ").Type = IoPointType.FrostProtectionThermostat;

        vm.UpdateIoList();

        Assert.Equal(IoPointType.OperatingIndicator, Punkt(vm, "B-WRG-XQ").Type);
    }

    /// <summary>Meldungen ohne Messgrösse sind kein Frostschutzthermostat – auch nicht in älteren Projekten.</summary>
    [Theory]
    [InlineData("B-BFR", IoPointType.FireDamperFeedback)]
    [InlineData("B-PRES", IoPointType.PresenceDetector)]
    public void BrandfallklappenUndPraesenzmelder_StehenNichtAlsThermostatAufDerZuluft(string kennung, IoPointType typ)
    {
        var vm = Anlage(WrgTyp.Plattentauscher);
        vm.ReglBrandfall = true;
        vm.ReglAnwesenheit = true;
        vm.ReglFrostschutzSteuerung = true;
        vm.UpdateIoList();

        var punkt = Punkt(vm, kennung);
        Assert.Equal(typ, punkt.Type);
        Assert.False(punkt.IsDuctSensor);
        Assert.NotEqual("?", punkt.Symbol);
        Assert.Contains(new IoPointEditViewModel().TypeChoices, c => c.Type == typ);

        punkt.Type = IoPointType.FrostProtectionThermostat;
        vm.UpdateIoList();
        Assert.Equal(typ, Punkt(vm, kennung).Type);

        // Das echte Frostschutzthermostat bleibt eines.
        Assert.Equal(IoPointType.FrostProtectionThermostat, Punkt(vm, "B-FT").Type);
    }

    [Fact]
    public void Kreislaufverbund_RegelventilNebenDemZwischenkreis()
    {
        var vm = Anlage(WrgTyp.KVS);
        var ventil = Punkt(vm, "A-WRG-YV");

        Assert.True(ventil.CanvasLeft >= vm.WrgX + vm.WrgWidth);
        Assert.True(ventil.CanvasLeft < vm.WrgX + vm.WrgWidth + 10);
        double oben = vm.WrgY + vm.WrgHeight / 3, unten = vm.WrgY + 2 * vm.WrgHeight / 3;
        Assert.InRange(ventil.ConnectorY2, oben, unten);
        Assert.InRange(ventil.ConnectorX2, vm.WrgX, vm.WrgX + vm.WrgWidth);
    }

    [Theory]
    [InlineData(WrgTyp.Plattentauscher)]
    [InlineData(WrgTyp.Rotationswaermetauscher)]
    [InlineData(WrgTyp.KVS)]
    public void Symbole_UeberdeckenWederEinanderNochApparate(WrgTyp typ)
    {
        var vm = Anlage(typ);
        var punkte = vm.IoPoints.Where(p => !p.IsSchaltschrankFunktion).ToList();
        // Gezeichnet werden drei Viertel der Apparatebox (Filter: 54 von 72); der Rest ist Klickfläche.
        var apparate = vm.Devices
            .Select(d => (Name: d.Typ.ToString(),
                Box: new Rect(d.X + d.Width / 8, d.Y + d.Height / 8, d.Width * 0.75, d.Height * 0.75)))
            .Append(("WRG", new Rect(vm.WrgX, vm.WrgY, vm.WrgWidth, vm.WrgHeight)))
            .ToList();

        var fehler = new List<string>();
        for (int i = 0; i < punkte.Count; i++)
        {
            foreach (var (name, box) in apparate)
                if (Ueberdeckt(Box(punkte[i]), box)) fehler.Add($"{punkte[i].Name} auf {name}");
            for (int j = i + 1; j < punkte.Count; j++)
                if (Ueberdeckt(Box(punkte[i]), Box(punkte[j]))) fehler.Add($"{punkte[i].Name} auf {punkte[j].Name}");
        }
        Assert.Empty(fehler);
    }

    [Fact]
    public void BauartUmschalten_ErgibtDieselbeLageWieFrischAufgebaut()
    {
        var vm = Anlage(WrgTyp.Plattentauscher);
        foreach (var typ in new[] { WrgTyp.KVS, WrgTyp.Rotationswaermetauscher, WrgTyp.Plattentauscher })
        {
            vm.SelectedWrgTyp = typ;
            vm.UpdateIoList();

            var frisch = Anlage(typ);
            // Ohne die Fühler auf dem Kanal: Deren Reihenfolge folgt der zufälligen Kennung des Punkts.
            string[] Lage(SchemaViewModel s) => s.IoPoints.Where(p => !p.IsSchaltschrankFunktion && !p.IsDuctSensor)
                .Select(p => $"{p.Name} {p.CanvasLeft:F1}/{p.CanvasTop:F1} {p.RenderWidth:F1}x{p.RenderHeight:F1}")
                .OrderBy(s => s, StringComparer.Ordinal).ToArray();
            Assert.Equal(Lage(frisch), Lage(vm));
        }
    }

    [Fact]
    public void VonHandVerschoben_BleibtBeimNeuaufbau_UndAutoPositionSetztZurueck()
    {
        var vm = Anlage(WrgTyp.Plattentauscher);
        var klappe = Punkt(vm, "A-WRG-YB");
        var vorher = new Point(klappe.CanvasLeft, klappe.CanvasTop);

        vm.ApplyIoPointDrag(klappe, -120, 15);
        Assert.Equal(new Point(vorher.X - 120, vorher.Y + 15), new Point(klappe.CanvasLeft, klappe.CanvasTop));
        Assert.Equal(vm.WrgY, klappe.ConnectorY2, 3); // die Linie führt weiter zur WRG

        vm.UpdateIoList();
        Assert.Equal(vorher.X - 120, klappe.CanvasLeft, 3);

        vm.ResetIoPointPosition(klappe);
        Assert.Equal(vorher, new Point(klappe.CanvasLeft, klappe.CanvasTop));
    }

    [Fact]
    public void SpeichernUndLaden_PunkteStehenSofortAnDerWrg()
    {
        var vm = Anlage(WrgTyp.Plattentauscher);
        var klappe = Punkt(vm, "A-WRG-YB");
        var druck = Punkt(vm, "B-WRG-PD");

        var geladen = new SchemaViewModel();
        geladen.ApplySchemaDto(vm.ToSchemaDto());

        var klappe2 = Punkt(geladen, "A-WRG-YB");
        var druck2 = Punkt(geladen, "B-WRG-PD");
        Assert.Equal((klappe.CanvasLeft, klappe.CanvasTop), (klappe2.CanvasLeft, klappe2.CanvasTop));
        Assert.Equal((druck.CanvasLeft, druck.CanvasTop, true), (druck2.CanvasLeft, druck2.CanvasTop, druck2.IsSpanning));
    }

    [Fact]
    public void GehaeuseUmschliesstDieSymboleDerWrg_AuchOhneVentilatoren()
    {
        var vm = Anlage(WrgTyp.Plattentauscher);
        foreach (var d in vm.Devices.Where(d => d.Typ is ApparatTyp.Ventilator or ApparatTyp.Filter).ToList())
            vm.Devices.Remove(d);
        vm.InitGeraetRahmenDefault(force: true);

        foreach (var p in new[] { Punkt(vm, "A-WRG-YB"), Punkt(vm, "B-WRG-PD") })
            Assert.True(p.CanvasTop >= vm.GeraetY, $"{p.Name} ragt oben aus dem Gehäuse");
    }

    [Fact]
    public void DxfExport_TitelDerWrgLiegtNichtAufDenSymbolen()
    {
        var vm = Anlage(WrgTyp.Plattentauscher);
        vm.DisplayMode = SchemaDisplayMode.SchemaAndIo;
        var pfad = Path.Combine(Path.GetTempPath(), $"vcalc_wrg_{Guid.NewGuid():N}.dxf");
        try
        {
            new DxfExportService().Export(vm, pfad);
            var dxf = DxfFile.Load(pfad);

            var titel = Assert.Single(dxf.Entities.OfType<DxfText>(), t => t.Value == vm.WrgTitle);
            Assert.True(200.0 - titel.Location.Y > vm.WrgY + vm.WrgHeight, "Titel steht unter dem Tauscher");

            // Der Bügel reicht im DXF links bis auf die Fortluft.
            double x = Punkt(vm, "B-WRG-PD").CanvasLeft;
            var schenkel = dxf.Entities.OfType<DxfLine>().Where(l => l.Layer == "IO_POINTS"
                && Math.Abs(l.P1.X - x) < 0.5 && Math.Abs(l.P2.X - x) < 0.5).ToList();
            Assert.NotEmpty(schenkel);
            Assert.Equal(200.0 - vm.GetLimit(Medium.Fortluft).YLine, schenkel.Min(l => Math.Min(l.P1.Y, l.P2.Y)), 1);
        }
        finally
        {
            if (File.Exists(pfad)) File.Delete(pfad);
        }
    }
}
