using Lueftungstool.Wpf.Persistence.Tender;
using System.IO;

namespace Lueftungstool.Tests;

/// <summary>
/// Projektübergreifender Vorlagen-Store der Vorblätter: JSON-Roundtrip,
/// Überschreiben per Name, Löschen und Corrupt-File-Backup.
/// </summary>
public class VorblattTemplateStoreTests
{
    private static string TempPath()
        => Path.Combine(Path.GetTempPath(), "vcalc-tests",
            Guid.NewGuid().ToString("N"), "vorblatt_vorlagen.json");

    private static VorblattVorlageDto MakeVorlage(string name = "Standard")
        => new()
        {
            Name = name,
            Kapitel =
            {
                new VorblattKapitelDto
                {
                    Key = "vb-apparate",
                    IsFixed = true,
                    Felder = { new VorblattFeldDto { Key = "VAP.Gehaeuse", Text = "Spezifikation" } }
                }
            }
        };

    [Fact]
    public async Task SaveLoad_Roundtrip()
    {
        var store = new VorblattTemplateStore(TempPath());

        await store.AddOrUpdateAsync(MakeVorlage());
        var loaded = await store.LoadAsync();

        var vorlage = Assert.Single(loaded);
        Assert.Equal("Standard", vorlage.Name);
        Assert.NotEqual(Guid.Empty, vorlage.Id);
        Assert.Equal("Spezifikation",
            vorlage.Kapitel.Single().Felder.Single().Text);
    }

    [Fact]
    public async Task AddOrUpdate_UeberschreibtPerName_CaseInsensitive()
    {
        var store = new VorblattTemplateStore(TempPath());

        var first = await store.AddOrUpdateAsync(MakeVorlage("Standard"));
        var update = MakeVorlage("STANDARD");
        update.Kapitel[0].Felder[0].Text = "Neu";
        await store.AddOrUpdateAsync(update);

        var loaded = await store.LoadAsync();
        var vorlage = Assert.Single(loaded);
        Assert.Equal(first.Id, vorlage.Id);                 // Identität bleibt
        Assert.Equal(first.CreatedUtc, vorlage.CreatedUtc); // Erstellzeit bleibt
        Assert.Equal("Neu", vorlage.Kapitel.Single().Felder.Single().Text);
    }

    [Fact]
    public async Task Delete_EntferntVorlage()
    {
        var store = new VorblattTemplateStore(TempPath());
        var a = await store.AddOrUpdateAsync(MakeVorlage("A"));
        await store.AddOrUpdateAsync(MakeVorlage("B"));

        Assert.True(await store.DeleteAsync(a.Id));
        Assert.False(await store.DeleteAsync(a.Id)); // schon weg

        var loaded = await store.LoadAsync();
        Assert.Equal("B", Assert.Single(loaded).Name);
    }

    [Fact]
    public async Task Load_FehlendeDatei_LiefertLeereListe()
    {
        var store = new VorblattTemplateStore(TempPath());

        Assert.Empty(await store.LoadAsync());
    }

    [Fact]
    public async Task Load_KorrupteDatei_BackupUndLeereListe()
    {
        var path = TempPath();
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllTextAsync(path, "{ kaputt !!");
        var store = new VorblattTemplateStore(path);

        var loaded = await store.LoadAsync();

        Assert.Empty(loaded);
        Assert.False(File.Exists(path)); // weggesichert
        Assert.NotEmpty(Directory.GetFiles(Path.GetDirectoryName(path)!, "vorblatt_vorlagen_corrupt_*.json"));
    }
}
