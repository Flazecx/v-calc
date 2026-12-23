using System.Collections.ObjectModel;
using System.IO;
using Lueftungstool.Core.Loads;
using Lueftungstool.Wpf.Persistence;
using Lueftungstool.Wpf.ViewModels;
using Xunit;

namespace Lueftungstool.Tests;

/// <summary>
/// Issue #424: Kopplung der Personendaten-Bibliothek (Aktivität + sensible/latente Wärme +
/// Bemerkung) an die Räume im Raumbuch. Verifiziert Wertübernahme, Override-Schutz,
/// Leitwert-Verhalten, No-Hit-Robustheit und Serialisierungs-Round-Trip.
/// </summary>
public class RoomPersonenAktivitaetTests
{
    private static ObservableCollection<PersonendatenRowViewModel> Library() => new()
    {
        new PersonendatenRowViewModel
        {
            Aktivitaet = "Büro", WaermelastSens_W = "120", Feuchtelast_gh = "80", Bemerkung = "Büro-Notiz"
        },
        new PersonendatenRowViewModel
        {
            Aktivitaet = "Schwere Arbeit", WaermelastSens_W = "200", Feuchtelast_gh = "170", Bemerkung = "Werkstatt"
        },
    };

    // ── 1) Row-Methode direkt ─────────────────────────────────────────────────

    [Fact]
    public void ApplyPersonenAktivitaet_SetsValues_WithoutMarkingOverride()
    {
        var room = new RoomRowViewModel();

        room.ApplyPersonenAktivitaet(120, 80, "Hinweis",
            applyPhiP: true, applyGP: true, applyNotiz: true);

        Assert.Equal(120.0, room.PhiP_Wp);
        Assert.Equal(80.0, room.GP_ghp);
        Assert.Equal("Hinweis", room.Notiz);
        Assert.False(room.OverridePhiP);
        Assert.False(room.OverrideGP);
    }

    // ── 2) Integration: Aktivität wählen überträgt ΦP/gP/Notiz ────────────────

    [Fact]
    public void SettingPersonenAktivitaet_AppliesLibraryValues_ToRoom()
    {
        var vm = new RoomsViewModel();
        vm.BindPersonendaten(Library());
        var room = vm.Rooms[0]; // vom Konstruktor angelegter "Raum 1"

        room.PersonenAktivitaet = "Büro";

        Assert.Equal(120.0, room.PhiP_Wp);
        Assert.Equal(80.0, room.GP_ghp);
        Assert.Equal("Büro-Notiz", room.Notiz);
        Assert.False(room.OverridePhiP);
    }

    // ── 3) Override-Schutz: manueller ΦP übersteht beiläufigen Reapply ────────

    [Fact]
    public void ManualPhiPOverride_SurvivesIncidentalReapply()
    {
        var vm = new RoomsViewModel();
        vm.BindPersonendaten(Library());
        var room = vm.Rooms[0];

        room.PersonenAktivitaet = "Büro";   // ΦP = 120
        room.PhiP_Wp = 999;                 // manueller Override
        Assert.True(room.OverridePhiP);

        vm.ReapplyPersonendatenToRooms();   // beiläufig (forceDefaults:false)

        Assert.Equal(999.0, room.PhiP_Wp);  // Override geschützt
        Assert.Equal("Büro-Notiz", room.Notiz); // Notiz nicht beiläufig überschrieben
    }

    // ── 4) Aktivität ist Leitwert: expliziter Wechsel leitet neu ab ───────────

    [Fact]
    public void ExplicitActivityChange_IsLeitwert_OverridingManualValue()
    {
        var vm = new RoomsViewModel();
        vm.BindPersonendaten(Library());
        var room = vm.Rooms[0];

        room.PersonenAktivitaet = "Büro";
        room.PhiP_Wp = 999;                 // Override setzen
        Assert.True(room.OverridePhiP);

        room.PersonenAktivitaet = "Schwere Arbeit"; // expliziter Wechsel = Leitwert

        Assert.Equal(200.0, room.PhiP_Wp);
        Assert.Equal(170.0, room.GP_ghp);
        Assert.Equal("Werkstatt", room.Notiz);
        Assert.False(room.OverridePhiP);
    }

    // ── 5) No-Hit: unbekannte Aktivität lässt Snapshot unangetastet ───────────

    [Fact]
    public void UnknownActivity_LeavesSnapshotUntouched_NoCrash()
    {
        var vm = new RoomsViewModel();
        vm.BindPersonendaten(Library());
        var room = vm.Rooms[0];

        room.PersonenAktivitaet = "Büro"; // bekannter Snapshot: ΦP=120, Notiz gesetzt

        room.PersonenAktivitaet = "Gibt es nicht"; // nicht in Bibliothek

        Assert.Equal(120.0, room.PhiP_Wp);       // Snapshot bleibt
        Assert.Equal(80.0, room.GP_ghp);
        Assert.Equal("Büro-Notiz", room.Notiz);
        Assert.Equal("Gibt es nicht", room.PersonenAktivitaet); // Name bleibt als Freitext erhalten
    }

    // ── 6) Serialisierungs-Round-Trip (DTO/JSON-Ebene) ────────────────────────

    [Fact]
    public void RoomDto_PersonenAktivitaetAndNotiz_RoundTrip()
    {
        var project = new ProjectDto
        {
            FileType = "Project",
            Version = 1,
            Rooms = new List<RoomDto>
            {
                new() { Name = "Raum 1", PersonenAktivitaet = "Büro", Notiz = "Büro-Notiz" }
            }
        };

        var tempFile = Path.Combine(Path.GetTempPath(), $"test_pa_{Guid.NewGuid():N}.json");
        try
        {
            ProjectSerializer.Save(tempFile, project);
            var loaded = ProjectSerializer.Load(tempFile);

            Assert.Single(loaded.Rooms);
            Assert.Equal("Büro", loaded.Rooms[0].PersonenAktivitaet);
            Assert.Equal("Büro-Notiz", loaded.Rooms[0].Notiz);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    // ── 7) Backward-Compat: Altprojekt ohne die neuen Felder lädt als null ────

    [Fact]
    public void OldProjectWithoutPersonenAktivitaet_LoadsAsNull()
    {
        var json = """
            {
              "fileType": "Project",
              "version": 1,
              "rooms": [
                { "name": "Alter Raum" }
              ]
            }
            """;

        var tempFile = Path.Combine(Path.GetTempPath(), $"test_old_pa_{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(tempFile, json);
            var loaded = ProjectSerializer.Load(tempFile);

            Assert.Single(loaded.Rooms);
            Assert.Null(loaded.Rooms[0].PersonenAktivitaet);
            Assert.Null(loaded.Rooms[0].Notiz);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }
}
