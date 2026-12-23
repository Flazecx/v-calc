using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services;
using System.IO;
using System.Text.Json;

namespace Lueftungstool.Tests;

public class ComponentLibraryServiceTests
{
    [Fact]
    public void GetEntries_Filter_ReturnsBuiltInEntries()
    {
        var entries = ComponentLibraryService.Instance.GetEntries(ApparatTyp.Filter);

        Assert.NotEmpty(entries);
        Assert.All(entries, e => Assert.Equal(ApparatTyp.Filter, e.ComponentType));
    }

    [Fact]
    public void GetEntries_AllBuiltInTypes_HaveEntries()
    {
        var typesWithEntries = new[]
        {
            ApparatTyp.Filter,
            ApparatTyp.Schalldaempfer,
            ApparatTyp.Tropfenabscheider,
            ApparatTyp.Ventilator,
            ApparatTyp.Lufterhitzer,
            ApparatTyp.Luftkuehler,
            ApparatTyp.Befeuchter,
            ApparatTyp.Geraet
        };

        foreach (var typ in typesWithEntries)
        {
            var entries = ComponentLibraryService.Instance.GetEntries(typ);
            Assert.True(entries.Count > 0, $"Expected at least one library entry for {typ}");
        }
    }

    [Fact]
    public void GetEntries_BuiltInEntries_AreGeneric()
    {
        var all = ComponentLibraryService.Instance.GetAllEntries();
        Assert.All(all, e => Assert.True(e.IsGeneric));
    }

    [Fact]
    public void GetEntries_BuiltInEntries_HaveUniqueIds()
    {
        var all = ComponentLibraryService.Instance.GetAllEntries();
        var ids = all.Select(e => e.Id).ToList();
        Assert.Equal(ids.Distinct().Count(), ids.Count);
    }

    [Fact]
    public void GetEntries_BuiltInEntries_HaveNonEmptyNames()
    {
        var all = ComponentLibraryService.Instance.GetAllEntries();
        Assert.All(all, e => Assert.False(string.IsNullOrWhiteSpace(e.Name)));
    }

    [Fact]
    public void GetEntries_FilterEntries_HaveDpPaParam()
    {
        var entries = ComponentLibraryService.Instance.GetEntries(ApparatTyp.Filter);
        Assert.All(entries, e => Assert.True(e.Params.ContainsKey("dp_Pa"),
            $"Entry '{e.Id}' should have a dp_Pa parameter"));
    }

    [Fact]
    public void GetEntries_VentilatorEntries_HaveEtaParam()
    {
        var entries = ComponentLibraryService.Instance.GetEntries(ApparatTyp.Ventilator);
        Assert.All(entries, e => Assert.True(e.Params.ContainsKey("eta"),
            $"Entry '{e.Id}' should have an eta parameter"));
    }

    [Fact]
    public void SaveLoadJson_Roundtrip_PreservesEntries()
    {
        var tempFile = Path.Combine(Path.GetTempPath(), $"lib_test_{Guid.NewGuid():N}.json");
        try
        {
            ComponentLibraryService.Instance.SaveToJson(tempFile);
            Assert.True(File.Exists(tempFile));

            var json = File.ReadAllText(tempFile);
            var dto = JsonSerializer.Deserialize<ComponentLibraryDto>(json,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

            Assert.NotNull(dto);
            Assert.NotEmpty(dto!.Entries);
            Assert.Equal(
                ComponentLibraryService.Instance.GetAllEntries().Count,
                dto.Entries.Count);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    [Fact]
    public void LoadFromJson_InvalidEntries_AreFiltered()
    {
        var tempFile = Path.Combine(Path.GetTempPath(), $"lib_invalid_{Guid.NewGuid():N}.json");
        try
        {
            // Write JSON with one valid and one invalid entry (empty Id)
            var json = """
                {
                  "Entries": [
                    { "Id": "valid-1", "Name": "Valid Filter", "ComponentType": 5, "Params": {} },
                    { "Id": "",        "Name": "No Id",        "ComponentType": 5, "Params": {} },
                    { "Id": "no-name", "Name": "",             "ComponentType": 5, "Params": {} }
                  ]
                }
                """;
            File.WriteAllText(tempFile, json);

            var svc = new ComponentLibraryServiceForTest();
            svc.LoadFromJson(tempFile);

            var loaded = svc.GetAllEntries();
            Assert.Single(loaded, e => e.Id == "valid-1");
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    [Fact]
    public void ComponentLibraryEntry_ToString_ShowsNameOnly_WhenNoManufacturer()
    {
        var entry = new ComponentLibraryEntry { Id = "test", Name = "Testfilter", ComponentType = ApparatTyp.Filter };
        Assert.Equal("Testfilter", entry.ToString());
    }

    [Fact]
    public void ComponentLibraryEntry_ToString_ShowsManufacturer_WhenSet()
    {
        var entry = new ComponentLibraryEntry
        {
            Id = "test",
            Name = "Testfilter",
            Manufacturer = "Acme",
            ComponentType = ApparatTyp.Filter
        };
        Assert.Equal("Testfilter (Acme)", entry.ToString());
    }
}

/// <summary>
/// Test-only subclass to create isolated instances of ComponentLibraryService
/// (avoids mutating the shared singleton).
/// </summary>
file sealed class ComponentLibraryServiceForTest : ComponentLibraryService
{
    public ComponentLibraryServiceForTest() { }
}
