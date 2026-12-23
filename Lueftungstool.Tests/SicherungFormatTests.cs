using System.Linq;
using System.Text.Json;
using Lueftungstool.Core.Loads;
using Lueftungstool.Wpf.Persistence;

namespace Lueftungstool.Tests;

/// <summary>
/// Die automatische Sicherung muss sich wieder öffnen lassen. Früher wurde sie in einem anderen
/// Format geschrieben als die Projektdatei (andere Feldnamen): Das Wiederherstellen ergab ein
/// leeres Projekt, und die Sicherung wurde danach gelöscht.
/// </summary>
public class SicherungFormatTests
{
    private static ProjectDto Projekt()
    {
        var p = new ProjectDto { FileType = "Project", ProjektName = "Schulhaus" };
        p.Rooms.Add(new RoomDto
        {
            RoomId = "r1", Name = "Klassenzimmer", Nutzung = "Schule", Area_m2 = 70, Persons = 24,
            SizingMethod = AirflowSizingMethod.Stufe, PhiInt_Wm2 = 8, Wertestand = 1,
        });
        p.Rooms.Add(new RoomDto { RoomId = "r2", Name = "Korridor", Area_m2 = 40 });
        p.Anlagen.Add(new AnlageDto { Name = "Anlage 1" });
        p.Anlagen.Add(new AnlageDto { Name = "Anlage 2" });
        return p;
    }

    [Fact]
    public void Backup_CanBeOpenedAgain_WithRoomsAndPlants()
    {
        var text = ProjectSerializer.ToJson(Projekt());

        var geladen = ProjectSerializer.FromJson(text);

        Assert.Equal("Schulhaus", geladen.ProjektName);
        Assert.Equal(2, geladen.Rooms.Count);
        Assert.Equal("Klassenzimmer", geladen.Rooms[0].Name);
        Assert.Equal(70, geladen.Rooms[0].Area_m2);
        Assert.Equal(24, geladen.Rooms[0].Persons);
        Assert.Equal(8, geladen.Rooms[0].PhiInt_Wm2);
        Assert.Equal(AirflowSizingMethod.Stufe, geladen.Rooms[0].SizingMethod);
        Assert.Equal(new[] { "Anlage 1", "Anlage 2" }, geladen.Anlagen.Select(a => a.Name));
    }

    [Fact]
    public void Backup_IsWrittenInTheFormatOfTheProjectFile()
    {
        var p = Projekt();
        var datei = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"sich_{Guid.NewGuid():N}.json");
        try
        {
            ProjectSerializer.Save(datei, p);
            var alsDatei = JsonDocument.Parse(System.IO.File.ReadAllText(datei)).RootElement;
            var alsSicherung = JsonDocument.Parse(ProjectSerializer.ToJson(p)).RootElement;

            // dieselben Feldnamen wie die Projektdatei
            Assert.Equal(
                alsDatei.EnumerateObject().Select(f => f.Name).OrderBy(n => n),
                alsSicherung.EnumerateObject().Select(f => f.Name).OrderBy(n => n));
            Assert.True(alsSicherung.TryGetProperty("rooms", out var raeume));
            Assert.Equal(2, raeume.GetArrayLength());
            Assert.Equal(alsDatei.GetProperty("version").GetInt32(), alsSicherung.GetProperty("version").GetInt32());
        }
        finally
        {
            if (System.IO.File.Exists(datei)) System.IO.File.Delete(datei);
        }
    }

    [Fact]
    public void TextInAnotherFormat_LosesTheContent_WhichIsWhyTheBackupUsesTheProjectFormat()
    {
        // So schrieb die Sicherung früher: Standard-Einstellungen, also andere Feldnamen.
        var fremd = JsonSerializer.Serialize(Projekt(), new JsonSerializerOptions { WriteIndented = true });

        var geladen = ProjectSerializer.FromJson(fremd);

        Assert.Empty(geladen.Rooms);        // nichts kam an – der Grund für die Umstellung
    }
}
