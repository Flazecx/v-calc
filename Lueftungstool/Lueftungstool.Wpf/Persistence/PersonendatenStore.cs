using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace Lueftungstool.Wpf.Persistence;

public sealed class PersonendatenSetDto
{
    public string FileType { get; set; } = "PersonendatenSet";
    public string Name { get; set; } = "Standard";
    public List<PersonendatenRowDto> Rows { get; set; } = new();
}

public sealed class PersonendatenRowDto
{
    public string Aktivitaet { get; set; } = "";
    public string? WaermelastSens_W { get; set; }    // sensible Wärmelast [W/Pers]
    public string? Feuchtelast_gh { get; set; }      // Feuchtelast [g/h·Pers]
    public string? CloWert { get; set; }             // Bekleidungswiderstand [clo]
    public string? Metabolisch_W { get; set; }       // metabolische Rate M [W]
    public string? Bemerkung { get; set; }
}

public static class PersonendatenStore
{
    private static readonly JsonSerializerOptions _json = new() { WriteIndented = true };

    public static string FilePath
    {
        get
        {
            var dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "v-calc"
            );
            return Path.Combine(dir, "personendaten.json");
        }
    }

    public static List<PersonendatenSetDto> LoadAll()
    {
        try
        {
            var file = FilePath;
            if (!File.Exists(file)) return new();
            var json = File.ReadAllText(file);
            return JsonSerializer.Deserialize<List<PersonendatenSetDto>>(json, _json) ?? new();
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            return new();
        }
    }

    public static void SaveAll(List<PersonendatenSetDto> sets)
    {
        var file = FilePath;
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        var json = JsonSerializer.Serialize(sets, _json);
        File.WriteAllText(file, json);
    }
}
