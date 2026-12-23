using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Lueftungstool.Wpf.Persistence;

public sealed class ProjectRegistryItem
{
    public string Path { get; set; } = "";
    public string? Name { get; set; }
    public DateTime LastOpenedUtc { get; set; }
    public DateTime LastSavedUtc { get; set; }
    public string? Note { get; set; }
}

public static class ProjectRegistry
{
    private static readonly JsonSerializerOptions _jsonOpts = new()
    {
        WriteIndented = true
    };

    public static string RegistryFilePath
    {
        get
        {
            var dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "v-calc"
            );
            return Path.Combine(dir, "projects.json");
        }
    }

    public static List<ProjectRegistryItem> Load()
    {
        try
        {
            var file = RegistryFilePath;
            if (!File.Exists(file)) return new List<ProjectRegistryItem>();

            var json = File.ReadAllText(file);
            return JsonSerializer.Deserialize<List<ProjectRegistryItem>>(json, _jsonOpts)
                   ?? new List<ProjectRegistryItem>();
        }
        catch
        {
            return new List<ProjectRegistryItem>();
        }
    }

    public static void Save(List<ProjectRegistryItem> items)
    {
        var file = RegistryFilePath;
        var dir = Path.GetDirectoryName(file)!;
        Directory.CreateDirectory(dir);

        var json = JsonSerializer.Serialize(items, _jsonOpts);
        File.WriteAllText(file, json);
    }

    public static void TouchOpened(string projectPath)
    {
        if (string.IsNullOrWhiteSpace(projectPath)) return;

        var items = Load();
        var norm = Normalize(projectPath);

        var it = items.FirstOrDefault(x => Normalize(x.Path) == norm);
        if (it == null)
        {
            it = new ProjectRegistryItem
            {
                Path = projectPath,
                Name = System.IO.Path.GetFileNameWithoutExtension(projectPath),
            };
            items.Add(it);
        }

        it.LastOpenedUtc = DateTime.UtcNow;
        it.Name ??= System.IO.Path.GetFileNameWithoutExtension(projectPath);

        Save(Sort(items));
    }

    public static void TouchSaved(string projectPath)
    {
        if (string.IsNullOrWhiteSpace(projectPath)) return;

        var items = Load();
        var norm = Normalize(projectPath);

        var it = items.FirstOrDefault(x => Normalize(x.Path) == norm);
        if (it == null)
        {
            it = new ProjectRegistryItem
            {
                Path = projectPath,
                Name = System.IO.Path.GetFileNameWithoutExtension(projectPath),
            };
            items.Add(it);
        }

        it.LastSavedUtc = DateTime.UtcNow;
        it.Name ??= System.IO.Path.GetFileNameWithoutExtension(projectPath);

        Save(Sort(items));
    }

    public static void Remove(string projectPath)
    {
        var items = Load();
        var norm = Normalize(projectPath);

        items.RemoveAll(x => Normalize(x.Path) == norm);
        Save(Sort(items));
    }

    private static List<ProjectRegistryItem> Sort(List<ProjectRegistryItem> items)
        => items.OrderByDescending(x => x.LastOpenedUtc == default ? x.LastSavedUtc : x.LastOpenedUtc)
                .ThenBy(x => x.Name)
                .ToList();

    private static string Normalize(string p) => p.Trim().Replace('/', '\\');
}
