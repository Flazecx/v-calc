using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Lueftungstool.Wpf.Services.Schema;

namespace Lueftungstool.Wpf.Persistence;

/// <summary>
/// Ein importiertes Schema-Symbol (DXF-Block aus einem CAD-Export).
/// Die konvertierte Geometrie (<see cref="HvacSymbolData"/>) wird direkt
/// serialisiert; der volle Blockname bleibt als eindeutiger Import-Schlüssel
/// erhalten (Klarnamen wiederholen sich).
/// </summary>
public sealed class SchemaSymbolDto
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";       // Anzeigename (lesbarer Teil des Blocknamens)
    public string BlockName { get; set; } = "";  // voller DXF-Blockname inkl. ID-Suffix
    public HvacSymbolData? Symbol { get; set; }
}

/// <summary>
/// App-weite Symbol-Bibliothek: %AppData%\v-calc\schema-symbole.json
/// (Muster <see cref="NutzungsdatenStore"/>).
/// </summary>
public static class SchemaSymbolStore
{
    private static readonly JsonSerializerOptions _json = new() { WriteIndented = true };

    /// <summary>Nur für Tests: Speicherpfad umbiegen (null = Standard).</summary>
    public static string? OverrideFilePath { get; set; }

    public static string FilePath
    {
        get
        {
            if (OverrideFilePath is { } o) return o;
            var dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "v-calc");
            return Path.Combine(dir, "schema-symbole.json");
        }
    }

    public static List<SchemaSymbolDto> LoadAll()
    {
        try
        {
            var file = FilePath;
            if (!File.Exists(file)) return new();

            var json = File.ReadAllText(file);
            return JsonSerializer.Deserialize<List<SchemaSymbolDto>>(json, _json) ?? new();
        }
        catch
        {
            return new();
        }
    }

    public static void SaveAll(List<SchemaSymbolDto> symbols)
    {
        var file = FilePath;
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);

        var json = JsonSerializer.Serialize(symbols, _json);
        File.WriteAllText(file, json);
    }
}
