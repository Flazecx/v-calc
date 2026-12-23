using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Lueftungstool.Wpf.Persistence;

/// <summary>Eine vom Anwender hinterlegte Klimastation mit Auslegungswerten für Sommer und Winter.</summary>
public sealed class KlimaStationDto
{
    public string Land { get; set; } = "";
    public string Name { get; set; } = "";
    public double? HoeheM { get; set; }
    public double? TempSommer_C { get; set; }
    public double? FeuchteSommer_Pct { get; set; }
    public double? TempWinter_C { get; set; }
    public double? FeuchteWinter_Pct { get; set; }
    public double? Heizgradtage_Kd { get; set; }

    /// <summary>Freie Notiz des Anwenders, woher er die Werte hat.</summary>
    public string? Quelle { get; set; }
}

public sealed class KlimadatenDto
{
    public string FileType { get; set; } = "Klimadaten";
    public List<KlimaStationDto> Stationen { get; set; } = new();
}

/// <summary>
/// Eigene Klimadaten des Anwenders. Das Programm liefert keine Klimatabellen mit: Die
/// Auslegungswerte trägt der Anwender einmal selbst ein, danach stehen sie auf diesem
/// Rechner in allen Projekten zur Verfügung. Ablage im Benutzerprofil.
/// </summary>
public static class KlimadatenStore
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
            return Path.Combine(dir, "klimadaten.json");
        }
    }

    /// <summary>Liest die hinterlegten Stationen; leere Liste, wenn noch nichts gespeichert ist.</summary>
    public static List<KlimaStationDto> LoadAll()
    {
        try
        {
            var file = FilePath;
            if (!File.Exists(file)) return new();
            var json = File.ReadAllText(file);
            return JsonSerializer.Deserialize<KlimadatenDto>(json, _json)?.Stationen ?? new();
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            return new();
        }
    }

    public static void SaveAll(IEnumerable<KlimaStationDto> stationen)
    {
        var file = FilePath;
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        var json = JsonSerializer.Serialize(new KlimadatenDto { Stationen = stationen.ToList() }, _json);
        AtomicFile.WriteAllText(file, json);
    }
}
