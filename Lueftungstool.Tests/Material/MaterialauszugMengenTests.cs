using Lueftungstool.Core.DuctNetwork;
using Lueftungstool.Core.PressureLoss;
using Lueftungstool.Wpf.Factories;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services;
using Lueftungstool.Wpf.Services.Import;
using Lueftungstool.Wpf.Services.Import.Models;
using Lueftungstool.Wpf.Services.Material;
using Lueftungstool.Wpf.ViewModels;
using Lueftungstool.Wpf.ViewModels.Leitungsnetz;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Lueftungstool.Tests.Material;

/// <summary>
/// Mengen des Materialauszugs: Oberfläche = Umfang × Länge, Rohre und Kanäle, keine
/// Doppelzählung zwischen Druckverlusttabelle und Leitungsnetz, Stückzahlen aus dem Schema,
/// Reihenfolge und Herkunft der Zeilen.
/// </summary>
public class MaterialauszugMengenTests
{
    private static SchemaViewModel LeeresSchema()
    {
        var schema = new SchemaViewModel();
        schema.DuctLoss.SupplySegments.Clear();
        schema.DuctLoss.ExhaustSegments.Clear();
        return schema;
    }

    private static MaterialGenerationContext Kontext(SchemaViewModel schema)
        => new(schema, null, "Anlage 1");

    private static DuctSegmentViewModel Kanal(double b, double h, double laenge, string material = "Blech")
        => new() { ItemType = DuctItemType.Kanal, WidthM = b, HeightM = h, LengthM = laenge, Material = material };

    private static DuctSegmentViewModel Rohr(double d, double laenge, string material = "Blech")
        => new() { ItemType = DuctItemType.Rohr, DiameterM = d, LengthM = laenge, Material = material };

    // ── Oberfläche ───────────────────────────────────────────────────────────

    [Fact]
    public void Oberflaeche_Kanal_IstUmfangMalLaenge()
    {
        // 2 · (0.6 + 0.4) m · 12 m = 24 m² (nicht Querschnitt × Länge = 2.88)
        var a = PressureLossMaterialProposalProvider.OberflaecheM2(DuctItemType.Kanal, 0, 0.6, 0.4, 12);
        Assert.Equal(24.0, a, 6);
    }

    [Fact]
    public void Oberflaeche_Rohr_IstPiMalDurchmesserMalLaenge()
    {
        // π · 0.315 m · 20 m = 19.792 m²
        var a = PressureLossMaterialProposalProvider.OberflaecheM2(DuctItemType.Rohr, 0.315, 0, 0, 20);
        Assert.Equal(19.792, a, 3);
    }

    [Fact]
    public void Oberflaeche_OhneDimensionOderLaenge_IstNull()
    {
        Assert.Equal(0.0, PressureLossMaterialProposalProvider.OberflaecheM2(DuctItemType.Rohr, 0, 0, 0, 20));
        Assert.Equal(0.0, PressureLossMaterialProposalProvider.OberflaecheM2(DuctItemType.Kanal, 0, 0.6, 0, 20));
        Assert.Equal(0.0, PressureLossMaterialProposalProvider.OberflaecheM2(DuctItemType.Kanal, 0, 0.6, 0.4, 0));
        Assert.Equal(0.0, PressureLossMaterialProposalProvider.OberflaecheM2(DuctItemType.Geraet, 0.3, 0.6, 0.4, 5));
    }

    // ── Leitungen der Druckverlusttabelle ────────────────────────────────────

    [Fact]
    public void Druckverlusttabelle_RohrZeilen_WerdenAufgefuehrt()
    {
        var schema = LeeresSchema();
        schema.DuctLoss.SupplySegments.Add(Rohr(0.315, 20, "Wickelfalzrohr"));

        var positions = new PressureLossMaterialProposalProvider().GenerateMaterialPositions(Kontext(schema));

        var rohr = Assert.Single(positions, p => p.Unit == "m");
        Assert.Equal("Wickelfalzrohr Ø 315 mm", rohr.Designation);
        Assert.Equal(20.0, rohr.Quantity, 6);
        Assert.Equal("Oberfläche: 19.79 m²", rohr.Remarks);
    }

    [Fact]
    public void Druckverlusttabelle_KanalMitAltemDurchmesser_BleibtKanal()
    {
        // Das Durchmesserfeld ist bei einer Kanalzeile gesperrt und kann einen alten Wert tragen.
        var schema = LeeresSchema();
        var zeile = Kanal(0.6, 0.4, 12);
        zeile.DiameterM = 0.2;
        schema.DuctLoss.SupplySegments.Add(zeile);

        var positions = new PressureLossMaterialProposalProvider().GenerateMaterialPositions(Kontext(schema));

        var kanal = Assert.Single(positions, p => p.Unit == "m");
        Assert.Equal("Blech 600×400 mm", kanal.Designation);
        Assert.Equal("Oberfläche: 24.00 m²", kanal.Remarks);
    }

    [Fact]
    public void Druckverlusttabelle_GleicheDimension_WirdZusammengezaehlt()
    {
        var schema = LeeresSchema();
        schema.DuctLoss.SupplySegments.Add(Kanal(0.6, 0.4, 12));
        schema.DuctLoss.ExhaustSegments.Add(Kanal(0.6, 0.4, 8));
        schema.DuctLoss.ExhaustSegments.Add(Rohr(0.2, 5));

        var positions = new PressureLossMaterialProposalProvider().GenerateMaterialPositions(Kontext(schema));

        var kanal = Assert.Single(positions, p => p.Designation == "Blech 600×400 mm");
        Assert.Equal(20.0, kanal.Quantity, 6);
        Assert.Equal("Oberfläche: 40.00 m²", kanal.Remarks);

        // Summe: 40 m² Kanal + π · 0.2 · 5 = 3.142 m² Rohr
        var summe = Assert.Single(positions, p => p.Unit == "m²");
        Assert.Equal(43.142, summe.Quantity, 3);
        Assert.Equal(PressureLossMaterialProposalProvider.SummenReferenz, summe.SourceReference);
    }

    [Fact]
    public void Druckverlusttabelle_GeraeteUndZeilenOhneLaenge_SindKeineLeitungen()
    {
        var schema = LeeresSchema();
        schema.DuctLoss.SupplySegments.Add(new DuctSegmentViewModel
        {
            ItemType = DuctItemType.Geraet, DeviceDpPa = 80, LengthM = 2, WidthM = 0.6, HeightM = 0.4,
        });
        schema.DuctLoss.SupplySegments.Add(Kanal(0.6, 0.4, 0));

        var positions = new PressureLossMaterialProposalProvider().GenerateMaterialPositions(Kontext(schema));

        Assert.Empty(positions);
    }

    [Fact]
    public void Druckverlusttabelle_LeitungOhneDimension_BehaeltIhreLaenge()
    {
        var schema = LeeresSchema();
        schema.DuctLoss.SupplySegments.Add(Rohr(0, 7.5));

        var positions = new PressureLossMaterialProposalProvider().GenerateMaterialPositions(Kontext(schema));

        var zeile = Assert.Single(positions);
        Assert.Equal("Blech ohne Dimension", zeile.Designation);
        Assert.Equal(7.5, zeile.Quantity, 6);
        Assert.Null(zeile.Remarks);                    // ohne Dimension keine Oberfläche
    }

    [Fact]
    public void Druckverlusttabelle_NurZuluftAnlage_ZaehltDieAbluftseiteNicht()
    {
        var schema = LeeresSchema();
        schema.DuctLoss.SupplySegments.Add(Kanal(0.6, 0.4, 12));
        schema.DuctLoss.ExhaustSegments.Add(Kanal(0.5, 0.3, 9));
        schema.AnlagenArt = AnlagenArt.NurZuluft;

        var positions = new PressureLossMaterialProposalProvider().GenerateMaterialPositions(Kontext(schema));

        Assert.Contains(positions, p => p.Designation == "Blech 600×400 mm");
        Assert.DoesNotContain(positions, p => p.Designation == "Blech 500×300 mm");
    }

    [Fact]
    public void Druckverlusttabelle_UebernommeneZeilen_ZaehlenNurOhneLeitungsnetzAufmass()
    {
        var schema = LeeresSchema();
        var uebernommen = Rohr(0.224, 30);
        uebernommen.IsFromLeitungsnetz = true;
        schema.DuctLoss.SupplySegments.Add(uebernommen);
        schema.DuctLoss.SupplySegments.Add(Kanal(0.6, 0.4, 12));
        var provider = new PressureLossMaterialProposalProvider();

        var ohneNetz = provider.GenerateMaterialPositions(Kontext(schema));
        var mitNetz = provider.GenerateMaterialPositions(Kontext(schema) with { ZuluftAusLeitungsnetz = true });
        var nurAbluftAusNetz = provider.GenerateMaterialPositions(Kontext(schema) with { AbluftAusLeitungsnetz = true });

        Assert.Contains(ohneNetz, p => p.Designation == "Blech Ø 224 mm");
        Assert.DoesNotContain(mitNetz, p => p.Designation == "Blech Ø 224 mm");
        Assert.Contains(mitNetz, p => p.Designation == "Blech 600×400 mm");      // eigene Zeile bleibt
        Assert.Contains(nurAbluftAusNetz, p => p.Designation == "Blech Ø 224 mm");
    }

    // ── Apparate aus dem Schema ──────────────────────────────────────────────

    [Fact]
    public void Schema_UmluftAbgriff_IstKeineEigenePosition()
    {
        var schema = new SchemaViewModel();
        schema.Devices.Add(new DeviceViewModel(901, Medium.Zuluft, "Umluftklappe", 0, 0) { Typ = ApparatTyp.Mischbox });
        if (schema.Devices.All(d => d.Typ != ApparatTyp.UmluftAbgriff))
            schema.Devices.Add(new DeviceViewModel(902, Medium.Abluft, "Abgriff", 0, 0) { Typ = ApparatTyp.UmluftAbgriff });

        var positions = new SchemaMaterialProvider().GenerateMaterialPositions(Kontext(schema));

        var klappe = Assert.Single(positions, p => p.Designation.Contains("Umluft"));
        Assert.Equal("Umluftklappe (Zuluft)", klappe.Designation);
        Assert.Equal(1.0, klappe.Quantity);
        Assert.DoesNotContain(positions, p => p.Designation.Contains("Abgriff"));
    }

    [Fact]
    public void Schema_Apparate_TragenDeutscheBezeichnungUndEinheitlicheEinheit()
    {
        var schema = new SchemaViewModel();
        schema.Devices.Add(new DeviceViewModel(901, Medium.Zuluft, "SD 1", 0, 0) { Typ = ApparatTyp.Schalldaempfer });
        schema.Devices.Add(new DeviceViewModel(902, Medium.Zuluft, "SD 2", 0, 0) { Typ = ApparatTyp.Schalldaempfer });
        schema.Devices.Add(new DeviceViewModel(903, Medium.Abluft, "GK", 0, 0) { Typ = ApparatTyp.GliederklappeGegenlauf });

        var positions = new SchemaMaterialProvider().GenerateMaterialPositions(Kontext(schema));

        var sd = Assert.Single(positions, p => p.Designation == "Schalldämpfer (Zuluft)");
        Assert.Equal(2.0, sd.Quantity);
        Assert.Equal("SD 1, SD 2", sd.Remarks);
        Assert.Contains(positions, p => p.Designation == "Gliederklappe gegenläufig (Abluft)");
        Assert.All(positions, p => Assert.Equal("Stk.", p.Unit));
    }

    [Fact]
    public void ApparatTypen_HabenAlleEineAnzeigeBezeichnung()
    {
        // Kein Typ darf mit seinem internen Namen in Liste oder Bericht erscheinen.
        foreach (var typ in Enum.GetValues<ApparatTyp>())
        {
            var label = Lueftungstool.Wpf.Utilities.ApparatUtilities.GetLabel(typ);
            Assert.False(string.IsNullOrWhiteSpace(label));
            Assert.DoesNotMatch("ae|oe|ue", label);                                // «Schalldaempfer»
            Assert.DoesNotMatch("[a-zäöü][A-ZÄÖÜ]", label);                        // «GliederklappeGleichlauf»
            Assert.Equal(label, SchemaViewModel.ApparatTypLabel(typ));             // eine Quelle
        }
        Assert.Equal("Gliederklappe gleichläufig",
            Lueftungstool.Wpf.Utilities.ApparatUtilities.GetLabel(ApparatTyp.GliederklappeGleichlauf));
    }

    [Fact]
    public void Schema_Waermerueckgewinnung_IstEinePosition()
    {
        var schema = new SchemaViewModel { WrgEnabled = true, SelectedWrgTyp = WrgTyp.Rotationswaermetauscher };

        var mit = new SchemaMaterialProvider().GenerateMaterialPositions(Kontext(schema));
        schema.WrgEnabled = false;
        var ohne = new SchemaMaterialProvider().GenerateMaterialPositions(Kontext(schema));

        var wrg = Assert.Single(mit, p => p.Designation.StartsWith("Wärmerückgewinnung"));
        Assert.Equal("Wärmerückgewinnung Rotationswärmetauscher", wrg.Designation);
        Assert.Equal(1.0, wrg.Quantity);
        Assert.Equal("Stk.", wrg.Unit);
        Assert.DoesNotContain(ohne, p => p.Designation.StartsWith("Wärmerückgewinnung"));
    }

    // ── Leitungsnetz-Aufmass ─────────────────────────────────────────────────

    /// <summary>Festpunkt → 10 m → Abzweig; gerade weiter 10 m (300 m³/h), abbiegend 8 m (200 m³/h).</summary>
    private static LeitungsnetzViewModel NetzMitAbzweig(bool abluft = false)
    {
        var vm = new LeitungsnetzViewModel(null, null);
        var netz = abluft ? vm.AbluftNetz : vm.ZuluftNetz;
        var fp = new DuctNode { X_m = 0, Y_m = 0, Z_m = 3, Kind = DuctNodeKind.Festpunkt };
        var abzweig = new DuctNode { X_m = 10, Y_m = 0, Z_m = 3 };
        var a = new DuctNode { X_m = 20, Y_m = 0, Z_m = 3, Kind = DuctNodeKind.Auslass, Vdot_m3h = 300 };
        var b = new DuctNode { X_m = 10, Y_m = 8, Z_m = 3, Kind = DuctNodeKind.Auslass, Vdot_m3h = 200 };
        netz.Nodes.AddRange(new[] { fp, abzweig, a, b });
        netz.Edges.Add(new DuctEdge { FromNodeId = fp.Id, ToNodeId = abzweig.Id });
        netz.Edges.Add(new DuctEdge { FromNodeId = abzweig.Id, ToNodeId = a.Id });
        netz.Edges.Add(new DuctEdge { FromNodeId = abzweig.Id, ToNodeId = b.Id });
        vm.RunAnalyze();
        return vm;
    }

    [Fact]
    public void Leitungsnetz_Abzweig_ZaehltEinTStueck()
    {
        var vm = NetzMitAbzweig();

        var zusatz = Assert.Single(vm.BuildAufmassZusatz());
        Assert.Equal("ZUL", zusatz.Medium);
        Assert.Equal(1, zusatz.TStuecke);
        Assert.Equal(0.0, zusatz.NichtBerechnetM, 6);

        var positions = new LeitungsnetzMaterialProvider(vm).GenerateMaterialPositions(Kontext(new SchemaViewModel()));

        var t = Assert.Single(positions, p => p.Designation == "T-Stück (Zuluft)");
        Assert.Equal(1.0, t.Quantity);
        Assert.Equal("Stk.", t.Unit);
        Assert.Equal(28.0, positions.Where(p => p.Unit == "m").Sum(p => p.Quantity), 1);   // 10 + 10 + 8
        Assert.Contains(positions, p => p.Designation == "Luftauslass (Zuluft)" && p.Quantity == 2 && p.Unit == "Stk.");
        Assert.DoesNotContain(positions, p => p.Designation.StartsWith("Bogen"));          // der Abzweig ist kein Bogen
    }

    [Fact]
    public void Leitungsnetz_DreiAbgaengeAnEinemKnoten_SindZweiTStuecke()
    {
        var vm = NetzMitAbzweig();
        var abzweig = vm.ZuluftNetz.Nodes.Single(n => n.Kind == DuctNodeKind.Punkt);
        var c = new DuctNode { X_m = 10, Y_m = -6, Z_m = 3, Kind = DuctNodeKind.Auslass, Vdot_m3h = 150 };
        vm.ZuluftNetz.Nodes.Add(c);
        vm.ZuluftNetz.Edges.Add(new DuctEdge { FromNodeId = abzweig.Id, ToNodeId = c.Id });
        vm.RunAnalyze();

        Assert.Equal(2, Assert.Single(vm.BuildAufmassZusatz()).TStuecke);
    }

    [Fact]
    public void Leitungsnetz_Rohr_TraegtDimensionMitEinheitUndOberflaeche()
    {
        var vm = NetzMitAbzweig();

        var positions = new LeitungsnetzMaterialProvider(vm).GenerateMaterialPositions(Kontext(new SchemaViewModel()));

        var rohr = Assert.Single(positions, p => p.Designation == "Wickelfalzrohr Ø 224 mm (Zuluft)");   // 300 m³/h
        Assert.Equal(10.0, rohr.Quantity, 1);
        Assert.Equal("Ø 224 mm", rohr.DimensionText);
        Assert.Equal("Oberfläche: 7.04 m²", rohr.Remarks);                                                 // π · 0.224 · 10
    }

    [Fact]
    public void Leitungsnetz_OhneFestpunkt_WeistDieLaengeAlsNichtBerechnetAus()
    {
        var vm = new LeitungsnetzViewModel(null, null);
        var p = new DuctNode { X_m = 0, Y_m = 0, Z_m = 3 };
        var a = new DuctNode { X_m = 12, Y_m = 0, Z_m = 3, Kind = DuctNodeKind.Auslass, Vdot_m3h = 300 };
        vm.ZuluftNetz.Nodes.AddRange(new[] { p, a });
        vm.ZuluftNetz.Edges.Add(new DuctEdge { FromNodeId = p.Id, ToNodeId = a.Id });
        vm.RunAnalyze();

        var provider = new LeitungsnetzMaterialProvider(vm);
        var positions = provider.GenerateMaterialPositions(Kontext(new SchemaViewModel()));

        var offen = Assert.Single(positions, x => x.Designation == "Luftleitung nicht berechnet (Zuluft)");
        Assert.Equal(12.0, offen.Quantity, 1);
        Assert.Equal("m", offen.Unit);
        Assert.Equal((false, false), provider.LiefertLeitungen());      // nichts Gerechnetes
    }

    [Fact]
    public void Leitungsnetz_GeleertesNetz_TraegtKeinAltesAufmass()
    {
        var vm = NetzMitAbzweig();
        vm.ZuluftNetz.Nodes.Clear();
        vm.ZuluftNetz.Edges.Clear();
        vm.RunAnalyze();

        var (rohre, _, _) = vm.BuildAufmass();

        Assert.Empty(rohre);
        Assert.Empty(vm.BuildAufmassZusatz());
    }

    [Fact]
    public void Leitungsnetz_NurZuluftAnlage_ListetKeinAbluftnetz()
    {
        var vm = NetzMitAbzweig(abluft: true);
        var provider = new LeitungsnetzMaterialProvider(vm);
        var beide = new SchemaViewModel();
        var nurZuluft = new SchemaViewModel { AnlagenArt = AnlagenArt.NurZuluft };

        Assert.NotEmpty(provider.GenerateMaterialPositions(Kontext(beide)));
        Assert.Empty(provider.GenerateMaterialPositions(Kontext(nurZuluft)));
        Assert.Equal((false, true), provider.LiefertLeitungen());
    }

    // ── Zusammenbau: Reihenfolge, Herkunft, keine Doppelzählung ─────────────

    [Fact]
    public void Auszug_UebernommeneZeilen_WerdenNichtDoppeltGezaehlt()
    {
        var vm = NetzMitAbzweig();
        var schema = LeeresSchema();
        var uebernommen = Rohr(0.224, 30);
        uebernommen.IsFromLeitungsnetz = true;
        schema.DuctLoss.SupplySegments.Add(uebernommen);
        schema.DuctLoss.SupplySegments.Add(Kanal(0.6, 0.4, 12));

        var mitNetz = MaterialauszugService.BuildForAnlage("Anlage 1", schema,
            new IMaterialPositionProvider[] { new LeitungsnetzMaterialProvider(vm) }).Single().Items;
        var ohneNetz = MaterialauszugService.BuildForAnlage("Anlage 1", schema).Single().Items;

        var ausTabelleMit = mitNetz.Where(i => i.Quelle == "Druckverlusttabelle" && i.Einheit == "m").ToList();
        Assert.Equal("Blech 600×400 mm", Assert.Single(ausTabelleMit).Bezeichnung);
        Assert.Equal(28.0, mitNetz.Where(i => i.Quelle == "Leitungsnetz" && i.Einheit == "m").Sum(i => i.Menge), 1);

        Assert.Equal(2, ohneNetz.Count(i => i.Quelle == "Druckverlusttabelle" && i.Einheit == "m"));
        Assert.DoesNotContain(ohneNetz, i => i.Quelle == "Leitungsnetz");
    }

    [Fact]
    public void Auszug_Dimensionen_StehenInZahlenfolgeUndDieSummeAmSchluss()
    {
        var schema = LeeresSchema();
        foreach (var d in new[] { 1.0, 0.1, 0.08 })
            schema.DuctLoss.SupplySegments.Add(Rohr(d, 5));
        schema.DuctLoss.SupplySegments.Add(Kanal(1.0, 0.5, 5));
        schema.DuctLoss.SupplySegments.Add(Kanal(0.4, 0.3, 5));

        var kanal = MaterialauszugService.BuildForAnlage("Anlage 1", schema).Single().Items
            .Where(i => i.Kategorie == "Kanal")
            .Select(i => i.Bezeichnung)
            .ToList();

        Assert.Equal(new[]
        {
            "Blech 400×300 mm", "Blech 1000×500 mm",
            "Blech Ø 80 mm", "Blech Ø 100 mm", "Blech Ø 1000 mm",
            "Oberfläche Luftleitungen gesamt",
        }, kanal);
    }

    [Fact]
    public void Auszug_PositionenSindFortlaufendNummeriert()
    {
        var schema = LeeresSchema();
        schema.DuctLoss.SupplySegments.Add(Rohr(0.2, 5));
        schema.DuctLoss.SupplySegments.Add(Kanal(0.4, 0.3, 5));

        var items = MaterialauszugService.BuildForAnlage("Anlage 1", schema).Single().Items;

        Assert.Equal(Enumerable.Range(1, items.Count), items.Select(i => i.Pos));
    }

    [Theory]
    [InlineData("Ø 80 mm", "Ø 100 mm", -1)]
    [InlineData("400×300", "1000×500", -1)]
    [InlineData("Kanal 10", "Kanal 9", 1)]
    [InlineData("Kanal 007", "Kanal 7", 0)]
    [InlineData("Kanal", "Kanal 1", -1)]
    [InlineData("", "", 0)]
    public void NatuerlicheReihenfolge_VergleichtZiffernfolgenNachWert(string a, string b, int erwartet)
    {
        var c = MaterialauszugService.NatuerlicheReihenfolge.Instanz.Compare(a, b);
        Assert.Equal(erwartet, Math.Sign(c));
    }

    /// <summary>Position mit den Pflichtfeldern; die Prüfungen setzen nur, was sie betrifft.</summary>
    private static MaterialPosition Position(string designation, MaterialSourceType typ = MaterialSourceType.Manual)
        => new() { SourceType = typ, Category = "Test", Designation = designation, Quantity = 1, Unit = "Stk." };

    [Fact]
    public void Bezeichnung_DimensionAusEigenemFeld_WirdAngehaengt()
    {
        var ohne = Position("Brandschutzklappe") with { DimensionText = "Ø 250 mm" };
        var schonDrin = Position("Rohr Ø250 mm verzinkt") with { DimensionText = "Ø 250 mm" };
        var keine = Position("Revisionsdeckel");

        Assert.Equal("Brandschutzklappe Ø 250 mm", MaterialauszugService.BezeichnungMitDimension(ohne));
        Assert.Equal("Rohr Ø250 mm verzinkt", MaterialauszugService.BezeichnungMitDimension(schonDrin));
        Assert.Equal("Revisionsdeckel", MaterialauszugService.BezeichnungMitDimension(keine));
    }

    [Fact]
    public void Bemerkung_NenntHerstellerTypUndArtikelnummerEinmal()
    {
        var position = Position("Volumenstromregler VR-200") with
        {
            Remarks = "Zone Nord",
            Manufacturer = "Muster AG",
            TypeCode = "VR-200",           // steht schon in der Bezeichnung
            ArticleNumber = "4711",
        };

        Assert.Equal("Zone Nord | Hersteller: Muster AG | Art.-Nr.: 4711",
            MaterialauszugService.BemerkungMitKennwerten(position));
        Assert.Null(MaterialauszugService.BemerkungMitKennwerten(Position("x")));
    }

    [Theory]
    [InlineData(MaterialSourceType.DerivedFromSchema, null, "Schema")]
    [InlineData(MaterialSourceType.DerivedFromPressureLoss, "Zeile 1", "Druckverlusttabelle")]
    [InlineData(MaterialSourceType.DerivedFromPressureLoss, "Leitungsnetz", "Leitungsnetz")]
    [InlineData(MaterialSourceType.Manual, null, "Manuell")]
    [InlineData(MaterialSourceType.ImportedFromCad, null, "Import")]
    [InlineData(MaterialSourceType.ImportedFromExcel, null, "Import")]
    public void Quelle_NenntDieHerkunftInWorten(MaterialSourceType typ, string? referenz, string erwartet)
    {
        var position = Position("x", typ) with { SourceReference = referenz };
        Assert.Equal(erwartet, MaterialauszugService.QuelleText(position));
    }

    // ── Export ───────────────────────────────────────────────────────────────

    [Fact]
    public void Export_EinerAnlage_RechnetDasLeitungsnetzVorDemAufmass()
    {
        var factory = new AnlageModuleFactory(new AnlagenInfoViewModel());
        var (fd, maint, ibn) = factory.CreateModules();
        using var anlage = new AnlageContentVm(
            new AnlageViewModel(), new SystemSizingViewModel(new RoomsViewModel()),
            new TemperaturenViewModel(), fd, maint, ibn);

        // Netz zeichnen, ohne die Berechnung auszulösen – der Export muss selbst rechnen.
        var netz = anlage.Leitungsnetz.ZuluftNetz;
        var fp = new DuctNode { X_m = 0, Y_m = 0, Z_m = 3, Kind = DuctNodeKind.Festpunkt };
        var a = new DuctNode { X_m = 15, Y_m = 0, Z_m = 3, Kind = DuctNodeKind.Auslass, Vdot_m3h = 300 };
        netz.Nodes.AddRange(new[] { fp, a });
        netz.Edges.Add(new DuctEdge { FromNodeId = fp.Id, ToNodeId = a.Id });

        var snapshot = Assert.Single(MainViewModel.MaterialauszugFuerExport(anlage));

        Assert.Equal(anlage.Title, snapshot.AnlageName);
        var rohr = Assert.Single(snapshot.Items, i => i.Quelle == "Leitungsnetz" && i.Einheit == "m");
        Assert.Equal(15.0, rohr.Menge, 1);
    }

    [Fact]
    public void Csv_TraegtDieQuelleJeZeile()
    {
        var snapshots = new[]
        {
            new MaterialauszugSnapshot("Anlage 1", new[]
            {
                new MaterialauszugItem(1, "Kanal", "Blech Ø 200 mm", 5, "m", "Oberfläche: 3.14 m²", "Druckverlusttabelle"),
                new MaterialauszugItem(2, "Gerät", "Filter (Zuluft)", 1, "Stk.", null, "Schema"),
            }),
        };
        var pfad = Path.Combine(Path.GetTempPath(), $"vcalc-mat-{Guid.NewGuid():N}.csv");
        try
        {
            new ExcelExportService().ExportMaterialauszugCsv(pfad, snapshots);
            var zeilen = File.ReadAllLines(pfad);

            Assert.Contains("Pos.;Kategorie;Bezeichnung;Menge;Einheit;Bemerkung;Quelle", zeilen);
            Assert.Contains(zeilen, z => z.StartsWith("1;Kanal;Blech Ø 200 mm;5;m;") && z.EndsWith(";Druckverlusttabelle"));
            Assert.Contains(zeilen, z => z.StartsWith("2;Gerät;Filter (Zuluft);1;Stk.;") && z.EndsWith(";Schema"));
        }
        finally
        {
            File.Delete(pfad);
        }
    }

    [Fact]
    public void Excel_MehrereAnlagen_ErgebenJeEinBlattMitQuelle()
    {
        var snapshots = new[]
        {
            new MaterialauszugSnapshot("Anlage 1", new[] { new MaterialauszugItem(1, "Kanal", "A", 5, "m", null, "Schema") }),
            new MaterialauszugSnapshot("Anlage 1", new[] { new MaterialauszugItem(1, "Kanal", "B", 7, "m", null, "Manuell") }),
            new MaterialauszugSnapshot("Küche: Zu-/Abluft", new[] { new MaterialauszugItem(1, "Kanal", "C", 9, "m") }),
        };
        var pfad = Path.Combine(Path.GetTempPath(), $"vcalc-mat-{Guid.NewGuid():N}.xlsx");
        try
        {
            new ExcelExportService().ExportMaterialauszugExcel(pfad, snapshots);

            using var mappe = new ClosedXML.Excel.XLWorkbook(pfad);
            Assert.Equal(new[] { "Anlage 1", "Anlage 1 (2)", "Küche- Zu--Abluft" },
                mappe.Worksheets.Select(w => w.Name).ToArray());
            var blatt = mappe.Worksheet("Anlage 1 (2)");
            Assert.Equal("Quelle", blatt.Cell(1, 7).GetString());
            Assert.Equal("B", blatt.Cell(2, 3).GetString());
            Assert.Equal("Manuell", blatt.Cell(2, 7).GetString());
        }
        finally
        {
            File.Delete(pfad);
        }
    }

    [Fact]
    public void BlattName_IstKurzZulaessigUndEindeutig()
    {
        var vergeben = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var lang = new string('A', 40);

        Assert.Equal("Materialauszug", ExcelExportService.BlattName("  ", vergeben));
        Assert.Equal("Materialauszug (2)", ExcelExportService.BlattName(null, vergeben));
        Assert.Equal(new string('A', 31), ExcelExportService.BlattName(lang, vergeben));
        var zweiter = ExcelExportService.BlattName(lang, vergeben);
        Assert.Equal(31, zweiter.Length);
        Assert.EndsWith(" (2)", zweiter);
        Assert.Equal("a-b-c", ExcelExportService.BlattName("a/b:c", vergeben));
        Assert.Equal("A-B-C (2)", ExcelExportService.BlattName("A/B:C", vergeben));     // Excel unterscheidet Gross/Klein nicht
    }

    // ── Import: Menge ────────────────────────────────────────────────────────

    private static MaterialImportRow Zeile(string menge) => new()
    {
        RowNumber = 1,
        ValuesByColumn = new Dictionary<string, string> { ["Bezeichnung"] = "Kanal", ["Menge"] = menge },
    };

    [Theory]
    [InlineData("12 Stk", 12.0)]
    [InlineData("1'250", 1250.0)]
    [InlineData("12,75", 12.75)]
    [InlineData("7.5 m", 7.5)]
    public void Import_Menge_WirdWieInDenEingabefeldernGelesen(string menge, double erwartet)
    {
        var position = new CadRowMapper().MapToMaterialPosition(Zeile(menge), Guid.NewGuid(), CadRowCategory.DuctRound);

        Assert.Equal(erwartet, position.Position.Quantity, 6);
        Assert.DoesNotContain("nicht lesbar", position.MappingNotes ?? "");
    }

    [Theory]
    [InlineData("ca. 12")]
    [InlineData("1.234,5")]
    [InlineData("zwölf")]
    public void Import_UnlesbareMenge_WirdGemeldetStattStillAufEinsGesetzt(string menge)
    {
        var position = new CadRowMapper().MapToMaterialPosition(Zeile(menge), Guid.NewGuid(), CadRowCategory.DuctRound);

        Assert.Equal(1.0, position.Position.Quantity);
        Assert.Contains($"Menge «{menge}» nicht lesbar", position.MappingNotes ?? "");
    }
}
