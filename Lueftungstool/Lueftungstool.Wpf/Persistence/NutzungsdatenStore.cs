using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Lueftungstool.Wpf.Persistence;

public sealed class NutzungsdatenSetDto
{
    public string FileType { get; set; } = "NutzungsdatenSet";
    public string Name { get; set; } = "Standard";
    public List<NutzungsdatenRowDto> Rows { get; set; } = new();

    /// <summary>
    /// Unabhängige Kopie des Satzes unter neuem Namen – jede Zeile mit allen Feldern, also
    /// auch mit Lasten, ΔT und Schallanforderung.
    /// </summary>
    public NutzungsdatenSetDto CloneAs(string name) => new()
    {
        FileType = FileType,
        Name = name,
        Rows = Rows.Select(r => r.Clone()).ToList()
    };
}

public sealed class NutzungsdatenRowDto
{
    public string Nutzung { get; set; } = "";
    public string? VdotProPerson_m3h { get; set; }
    public string? VdotProFlaeche_m3hm2 { get; set; }
    public string? TSoll_C { get; set; }
    public string? RhSoll_pct { get; set; }

    public string? Lh_dB { get; set; }           // LH [dB(A)] Anforderung

    public string? PhiInt_Wm2 { get; set; }      // Φint [W/m²] interne sensible Lastdichte
    public string? GInt_ghm2 { get; set; }       // gint [g/(h·m²)] interne latente Quelle als Feuchte

    public string? PhiP_Wp { get; set; }         // ΦP [W/Pers] sensible Personenlast
    public string? GP_ghp { get; set; }          // gP [g/h·Pers] latente Personenquelle als Feuchte

    public string? DeltaT_SupIda_K { get; set; } // ΔT (SUP–IDA) [K] für thermische V̇-Berechnung

    public string? Bemerkung { get; set; }

    /// <summary>
    /// Unabhängige Kopie der Zeile mit allen Feldern. Bewusst feldweise unabhängig von dieser
    /// Liste: Ein später ergänztes Feld wird ohne weiteres Zutun mitkopiert.
    /// </summary>
    public NutzungsdatenRowDto Clone() => (NutzungsdatenRowDto)MemberwiseClone();
}

public static class NutzungsdatenStore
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
            return Path.Combine(dir, "nutzungsdaten.json");
        }
    }

    public static List<NutzungsdatenSetDto> LoadAll()
    {
        try
        {
            var file = FilePath;
            if (!File.Exists(file)) return new();

            var json = File.ReadAllText(file);
            return JsonSerializer.Deserialize<List<NutzungsdatenSetDto>>(json, _json) ?? new();
        }
        catch
        {
            return new();
        }
    }

    public static void SaveAll(List<NutzungsdatenSetDto> sets)
    {
        var file = FilePath;
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);

        var json = JsonSerializer.Serialize(sets, _json);
        File.WriteAllText(file, json);
    }

    public static async Task<List<NutzungsdatenSetDto>> LoadAllAsync()
    {
        try
        {
            var file = FilePath;
            if (!File.Exists(file)) return new();

            var json = await File.ReadAllTextAsync(file);
            return JsonSerializer.Deserialize<List<NutzungsdatenSetDto>>(json, _json) ?? new();
        }
        catch
        {
            return new();
        }
    }

    public static async Task SaveAllAsync(List<NutzungsdatenSetDto> sets)
    {
        var file = FilePath;
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);

        var json = JsonSerializer.Serialize(sets, _json);
        await File.WriteAllTextAsync(file, json);
    }
}
