using Lueftungstool.Core.DuctNetwork;
using Lueftungstool.Wpf.ViewModels;
using Lueftungstool.Wpf.ViewModels.Leitungsnetz;
using System.Linq;

namespace Lueftungstool.Tests.DuctNetwork;

/// <summary>
/// Leitungsnetz-Tab Phase 2: Werkzeug-Klicklogik (Auslass/Festpunkt setzen,
/// Zeichnen mit Ortho-Snap, Löschen), Analyse-Anzeige und Persistenz-Round-Trip.
/// Ohne Grundriss gilt die Identitäts-Transformation: Canvas-Koordinaten == Meter.
/// </summary>
public class LeitungsnetzViewModelTests
{
    private static LeitungsnetzViewModel Vm() => new(null, null);

    [Fact]
    public void FestpunktUndAuslass_Setzen_ErzeugtKnotenMitHoehe()
    {
        var vm = Vm();
        vm.MontagehoeheM = 3.1;

        vm.ActiveTool = LeitungsnetzTool.Festpunkt;
        vm.CanvasClick(0, 0);
        vm.ActiveTool = LeitungsnetzTool.Auslass;
        vm.CanvasClick(50, 0);

        Assert.Equal(2, vm.ZuluftNetz.Nodes.Count);
        var fest = vm.ZuluftNetz.Nodes[0];
        var aus = vm.ZuluftNetz.Nodes[1];
        Assert.Equal(DuctNodeKind.Festpunkt, fest.Kind);
        Assert.Equal(DuctNodeKind.Auslass, aus.Kind);
        Assert.Equal(50, aus.X_m, 3);
        Assert.Equal(3.1, aus.Z_m, 3);
        Assert.Empty(vm.AbluftNetz.Nodes); // ZUL aktiv
    }

    [Fact]
    public void AbluftToggle_SetztInsAbluftNetz()
    {
        var vm = Vm();
        vm.IsAbluftAktiv = true;
        vm.ActiveTool = LeitungsnetzTool.Festpunkt;
        vm.CanvasClick(0, 0);

        Assert.Empty(vm.ZuluftNetz.Nodes);
        Assert.Single(vm.AbluftNetz.Nodes);
    }

    [Fact]
    public void Zeichnen_MitOrthoSnap_ErzeugtOrthogonaleLeitung()
    {
        var vm = Vm();
        vm.ActiveTool = LeitungsnetzTool.Festpunkt;
        vm.CanvasClick(0, 0);

        vm.ActiveTool = LeitungsnetzTool.Zeichnen;
        vm.CanvasClick(0, 0);      // Kette am Festpunkt beginnen
        Assert.True(vm.IsDrawingChain);

        vm.CanvasClick(40, 3);     // dx > dy → horizontal gesnappt auf (40, 0)

        Assert.Equal(2, vm.ZuluftNetz.Nodes.Count);
        var punkt = vm.ZuluftNetz.Nodes[1];
        Assert.Equal(DuctNodeKind.Punkt, punkt.Kind);
        Assert.Equal(40, punkt.X_m, 3);
        Assert.Equal(0, punkt.Y_m, 3);
        Assert.Single(vm.ZuluftNetz.Edges);
    }

    [Fact]
    public void Zeichnen_KlickAufBestehendenKnoten_VerbindetOhneNeuenKnoten()
    {
        var vm = Vm();
        vm.ActiveTool = LeitungsnetzTool.Festpunkt;
        vm.CanvasClick(0, 0);
        vm.ActiveTool = LeitungsnetzTool.Auslass;
        vm.CanvasClick(60, 0);

        vm.ActiveTool = LeitungsnetzTool.Zeichnen;
        vm.CanvasClick(0, 0);      // Start am Festpunkt
        vm.CanvasClick(60, 0);     // trifft den Auslass (Hit-Radius)

        Assert.Equal(2, vm.ZuluftNetz.Nodes.Count); // kein Zusatzknoten
        var edge = Assert.Single(vm.ZuluftNetz.Edges);
        Assert.NotEqual(edge.FromNodeId, edge.ToNodeId);
    }

    [Fact]
    public void Zeichnen_OhneStartknoten_TutNichts()
    {
        var vm = Vm();
        vm.ActiveTool = LeitungsnetzTool.Zeichnen;
        vm.CanvasClick(30, 30);

        Assert.Empty(vm.ZuluftNetz.Nodes);
        Assert.False(vm.IsDrawingChain);
    }

    [Fact]
    public void Loeschen_EntferntKnotenMitAnhaengendenLeitungen()
    {
        var vm = Vm();
        vm.ActiveTool = LeitungsnetzTool.Festpunkt;
        vm.CanvasClick(0, 0);
        vm.ActiveTool = LeitungsnetzTool.Auslass;
        vm.CanvasClick(60, 0);
        vm.ActiveTool = LeitungsnetzTool.Zeichnen;
        vm.CanvasClick(0, 0);
        vm.CanvasClick(60, 0);

        vm.ActiveTool = LeitungsnetzTool.Loeschen;
        vm.CanvasClick(60, 0); // Auslass löschen

        Assert.Single(vm.ZuluftNetz.Nodes);
        Assert.Empty(vm.ZuluftNetz.Edges);
    }

    [Fact]
    public void Analyse_ZeigtTeilstreckenUndIssues()
    {
        var vm = Vm();
        vm.ActiveTool = LeitungsnetzTool.Festpunkt;
        vm.CanvasClick(0, 0);
        vm.ActiveTool = LeitungsnetzTool.Auslass;
        vm.CanvasClick(60, 0);   // ohne Raum → V̇ = 0 → Issue
        vm.ActiveTool = LeitungsnetzTool.Zeichnen;
        vm.CanvasClick(0, 0);
        vm.CanvasClick(60, 0);

        var ts = Assert.Single(vm.Teilstrecken);
        Assert.Equal(60, ts.LengthM, 3);
        Assert.Contains(vm.IssueTexts, t => t.Contains("Volumenstrom"));
        Assert.Contains("Teilstrecken", vm.SummaryText);
    }

    [Fact]
    public void Auswahl_UndNodeEdit_AendertVdotUndLabel()
    {
        var vm = Vm();
        vm.ActiveTool = LeitungsnetzTool.Auslass;
        vm.CanvasClick(20, 20);

        vm.ActiveTool = LeitungsnetzTool.Auswahl;
        vm.CanvasClick(20, 20);
        Assert.NotNull(vm.SelectedNode);

        vm.EditVdotText = "250";
        vm.EditLabel = "Drallauslass Büro";
        vm.EditZText = "2.5";
        vm.ApplyNodeEditCommand.Execute(null);

        var node = vm.ZuluftNetz.Nodes.Single();
        Assert.Equal(250, node.Vdot_m3h, 3);
        Assert.Equal("Drallauslass Büro", node.Label);
        Assert.Equal(2.5, node.Z_m, 3);
    }

    [Fact]
    public void Persistenz_RoundTrip_BeideNetze()
    {
        var vm1 = Vm();
        vm1.ActiveTool = LeitungsnetzTool.Festpunkt;
        vm1.CanvasClick(0, 0);
        vm1.ActiveTool = LeitungsnetzTool.Auslass;
        vm1.CanvasClick(60, 0);
        vm1.ActiveTool = LeitungsnetzTool.Zeichnen;
        vm1.CanvasClick(0, 0);
        vm1.CanvasClick(60, 0);
        vm1.IsAbluftAktiv = true;
        vm1.ActiveTool = LeitungsnetzTool.Festpunkt;
        vm1.CanvasClick(0, 40);

        var dto = vm1.ToDto();
        var vm2 = Vm();
        vm2.ApplyDto(dto);

        Assert.Equal(2, vm2.ZuluftNetz.Nodes.Count);
        Assert.Single(vm2.ZuluftNetz.Edges);
        Assert.Single(vm2.AbluftNetz.Nodes);
        Assert.Equal(DuctNodeKind.Festpunkt, vm2.AbluftNetz.Nodes[0].Kind);
        Assert.Equal(60, vm2.ZuluftNetz.Nodes[1].X_m, 3);
        Assert.Single(vm2.Teilstrecken); // Analyse lief nach ApplyDto
    }

    [Fact]
    public void ApplyDto_Null_LeertDieNetze()
    {
        var vm = Vm();
        vm.ActiveTool = LeitungsnetzTool.Festpunkt;
        vm.CanvasClick(0, 0);

        vm.ApplyDto(null);

        Assert.Empty(vm.ZuluftNetz.Nodes);
        Assert.Empty(vm.Teilstrecken);
    }

    [Fact]
    public void BuildSceneJson_EnthaeltLeitungenKnotenUndDimension()
    {
        var vm = Vm();
        vm.ActiveTool = LeitungsnetzTool.Festpunkt;
        vm.CanvasClick(0, 0);
        vm.ActiveTool = LeitungsnetzTool.Auslass;
        vm.CanvasClick(60, 0);
        vm.ActiveTool = LeitungsnetzTool.Auswahl;
        vm.CanvasClick(60, 0);
        vm.EditVdotText = "300";
        vm.ApplyNodeEditCommand.Execute(null);
        vm.ActiveTool = LeitungsnetzTool.Zeichnen;
        vm.CanvasClick(0, 0);
        vm.CanvasClick(60, 0);

        var json = vm.BuildSceneJson();
        using var doc = System.Text.Json.JsonDocument.Parse(json); // wohlgeformt

        var root = doc.RootElement;
        var duct = Assert.Single(root.GetProperty("ducts").EnumerateArray());
        Assert.True(duct.GetProperty("zul").GetBoolean());
        Assert.True(duct.GetProperty("crit").GetBoolean());          // einziger Strang = massgebend
        Assert.Equal(0.224, duct.GetProperty("d").GetDouble(), 3);   // Rohr-Vorschlag Ø224
        Assert.Equal(2, duct.GetProperty("pts").GetArrayLength());

        var nodes = root.GetProperty("nodes").EnumerateArray().ToList();
        Assert.Equal(2, nodes.Count); // Festpunkt + Auslass (Punkt-Knoten nicht als Symbole)
        Assert.Contains(nodes, n => n.GetProperty("kind").GetString() == "Festpunkt");
        Assert.Contains(nodes, n => n.GetProperty("kind").GetString() == "Auslass");
        // Z-Koordinate (Montagehöhe) ist in der Szene enthalten (3D).
        Assert.All(nodes, n => Assert.True(n.GetProperty("z").GetDouble() > 0));
    }

    [Fact]
    public void RaumLoeschen_EntferntZugehoerigeAuslaesse()
    {
        var rooms = new RoomsViewModel();
        var room = new RoomRowViewModel { Name = "Büro 1" };
        rooms.Rooms.Add(room);

        var vm = new LeitungsnetzViewModel(null, rooms);
        vm.ZuluftNetz.Nodes.Add(new DuctNode
        {
            Kind = DuctNodeKind.Auslass,
            RoomId = room.RoomId,
            Vdot_m3h = 120,
            X_m = 5,
            Y_m = 5,
        });
        vm.ZuluftNetz.Nodes.Add(new DuctNode { Kind = DuctNodeKind.Festpunkt });
        vm.ZuluftNetz.Edges.Add(new DuctEdge
        {
            FromNodeId = vm.ZuluftNetz.Nodes[1].Id,
            ToNodeId = vm.ZuluftNetz.Nodes[0].Id,
        });
        vm.RebuildVisuals();

        rooms.Rooms.Remove(room);

        Assert.DoesNotContain(vm.ZuluftNetz.Nodes, n => n.RoomId == room.RoomId);
        Assert.Empty(vm.ZuluftNetz.Edges); // anhängende Leitung mit entfernt
    }
}
