using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Lueftungstool.Wpf.Persistence.Migrations;

namespace Lueftungstool.Wpf.Persistence;

public static class ProjectSerializer
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters =
        {
            new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)
        }
    };

    private static readonly ProjectMigrationRunner Migrations = new();

    public static void Save(string path, ProjectDto dto)
    {
        dto.SavedUtc = DateTime.UtcNow;
        dto.Version = ProjectMigrationRunner.CurrentVersion;
        var json = JsonSerializer.Serialize(dto, Options);
        AtomicFile.WriteAllText(path, json);
    }

    /// <summary>
    /// Der Projektstand als Text im Format der Projektdatei – für die automatische Sicherung,
    /// die denselben Inhalt schreibt wie das Speichern und sich darum wieder öffnen lässt.
    /// </summary>
    public static string ToJson(ProjectDto dto)
    {
        dto.SavedUtc = DateTime.UtcNow;
        dto.Version = ProjectMigrationRunner.CurrentVersion;
        return JsonSerializer.Serialize(dto, Options);
    }

    /// <summary>Liest einen Projektstand aus Text im Format der Projektdatei.</summary>
    public static ProjectDto FromJson(string json) => Deserialize(json);

    public static ProjectDto Load(string path)
    {
        var json = File.ReadAllText(path);
        return Deserialize(json);
    }

    public static async Task SaveAsync(string path, ProjectDto dto)
    {
        dto.SavedUtc = DateTime.UtcNow;
        dto.Version = ProjectMigrationRunner.CurrentVersion;
        var json = JsonSerializer.Serialize(dto, Options);
        await AtomicFile.WriteAllTextAsync(path, json);
    }

    public static async Task<ProjectDto> LoadAsync(string path)
    {
        var json = await File.ReadAllTextAsync(path);
        return Deserialize(json);
    }

    /// <summary>
    /// Parst das rohe JSON, hebt ältere Dateiversionen über die
    /// Migrationskette auf den aktuellen Stand und deserialisiert erst dann.
    /// </summary>
    private static ProjectDto Deserialize(string json)
    {
        if (JsonNode.Parse(json) is not JsonObject root)
            throw new InvalidDataException("Projektdatei konnte nicht gelesen werden.");

        Migrations.MigrateToCurrent(root);

        var dto = root.Deserialize<ProjectDto>(Options);
        return dto ?? throw new InvalidDataException("Projektdatei konnte nicht gelesen werden.");
    }
}
