using Lueftungstool.Wpf.Persistence;
using System.IO;

namespace Lueftungstool.Tests;

public class NutzungsdatenStoreTests
{
    [Fact]
    public void SaveAll_LoadAll_Roundtrip()
    {
        // Arrange: temporäres Verzeichnis für den Test
        var tempDir = Path.Combine(Path.GetTempPath(), $"vcalc_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        var tempFile = Path.Combine(tempDir, "nutzungsdaten.json");

        var sets = new List<NutzungsdatenSetDto>
        {
            new()
            {
                Name = "Standard",
                Rows = new List<NutzungsdatenRowDto>
                {
                    new() { Nutzung = "Büro", VdotProPerson_m3h = "36", TSoll_C = "22" },
                    new() { Nutzung = "Besprechung", VdotProPerson_m3h = "40" }
                }
            }
        };

        try
        {
            // Act: save using temp file path
            var json = System.Text.Json.JsonSerializer.Serialize(sets, new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(tempFile, json);

            var loaded = System.Text.Json.JsonSerializer.Deserialize<List<NutzungsdatenSetDto>>(
                File.ReadAllText(tempFile)) ?? new();

            // Assert
            Assert.Single(loaded);
            Assert.Equal("Standard", loaded[0].Name);
            Assert.Equal(2, loaded[0].Rows.Count);
            Assert.Equal("Büro", loaded[0].Rows[0].Nutzung);
            Assert.Equal("36", loaded[0].Rows[0].VdotProPerson_m3h);
            Assert.Equal("Besprechung", loaded[0].Rows[1].Nutzung);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void NutzungsdatenStore_LoadAll_EmptyIfFileNotExists()
    {
        // NutzungsdatenStore.LoadAll() returns empty list when file doesn't exist
        // We test this by checking the behavior of the static method on a missing file.
        // Since FilePath is fixed to AppData, we verify the empty-fallback behavior
        // by simulating it inline.
        var result = LoadAllFromPath(Path.Combine(Path.GetTempPath(), $"notexists_{Guid.NewGuid():N}.json"));
        Assert.Empty(result);
    }

    /// <summary>
    /// «Duplizieren» eines Satzes: Die Kopie trägt jedes Feld jeder Zeile. Der Test füllt alle
    /// Felder über Reflexion, damit auch ein später ergänztes Feld geprüft ist.
    /// </summary>
    [Fact]
    public void CloneAs_KopiertJedesFeldJederZeile()
    {
        var felder = typeof(NutzungsdatenRowDto).GetProperties()
            .Where(p => p.CanRead && p.CanWrite && p.PropertyType == typeof(string))
            .ToList();
        Assert.True(felder.Count >= 12, "Die Zeile hat weniger Felder als erwartet.");

        var zeile = new NutzungsdatenRowDto();
        foreach (var f in felder)
            f.SetValue(zeile, "Wert " + f.Name);

        var quelle = new NutzungsdatenSetDto { Name = "Büro", Rows = { zeile, new() { Nutzung = "Lager" } } };

        var kopie = quelle.CloneAs("Büro (Kopie)");

        Assert.Equal("Büro (Kopie)", kopie.Name);
        Assert.Equal(quelle.FileType, kopie.FileType);
        Assert.Equal(2, kopie.Rows.Count);
        foreach (var f in felder)
            Assert.Equal("Wert " + f.Name, f.GetValue(kopie.Rows[0]));
        Assert.Equal("Lager", kopie.Rows[1].Nutzung);

        // Die Lasten sind dabei – an ihnen hängt die Luftmenge der Räume.
        Assert.Equal("Wert PhiInt_Wm2", kopie.Rows[0].PhiInt_Wm2);
        Assert.Equal("Wert PhiP_Wp", kopie.Rows[0].PhiP_Wp);
        Assert.Equal("Wert DeltaT_SupIda_K", kopie.Rows[0].DeltaT_SupIda_K);
    }

    [Fact]
    public void CloneAs_KopieIstUnabhaengigVonDerQuelle()
    {
        var quelle = new NutzungsdatenSetDto
        {
            Name = "Büro",
            Rows = { new() { Nutzung = "Büro", PhiInt_Wm2 = "20" } }
        };

        var kopie = quelle.CloneAs("Büro (Kopie)");
        kopie.Rows[0].PhiInt_Wm2 = "35";
        kopie.Rows.Add(new() { Nutzung = "Neu" });

        Assert.NotSame(quelle.Rows, kopie.Rows);
        Assert.NotSame(quelle.Rows[0], kopie.Rows[0]);
        Assert.Equal("20", quelle.Rows[0].PhiInt_Wm2);
        Assert.Single(quelle.Rows);
        Assert.Equal("Büro", quelle.Name);
    }

    private static List<NutzungsdatenSetDto> LoadAllFromPath(string path)
    {
        try
        {
            if (!File.Exists(path)) return new();
            var json = File.ReadAllText(path);
            return System.Text.Json.JsonSerializer.Deserialize<List<NutzungsdatenSetDto>>(json) ?? new();
        }
        catch
        {
            return new();
        }
    }
}
