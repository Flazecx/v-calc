using Lueftungstool.Wpf.Persistence;
using System.IO;
using System.Text.Json;

namespace Lueftungstool.Wpf.Services;

public class ProjectService : IProjectService
{
    public void Save(string path, ProjectDto dto)
    {
        ProjectSerializer.Save(path, dto);
    }

    public ProjectDto Load(string path)
    {
        return ProjectSerializer.Load(path);
    }

    public bool IsNutzungsdatenFile(string path)
    {
        try
        {
            var rawJson = File.ReadAllText(path);
            using var doc = JsonDocument.Parse(rawJson);
            var root = doc.RootElement;
            if (root.TryGetProperty("FileType", out var ft) && ft.GetString() == "NutzungsdatenSet")
                return true;
            if (root.ValueKind == JsonValueKind.Array)
                return true;
            return false;
        }
        catch
        {
            return false;
        }
    }

    public Task SaveAsync(string path, ProjectDto dto)
    {
        return ProjectSerializer.SaveAsync(path, dto);
    }

    public Task<ProjectDto> LoadAsync(string path)
    {
        return ProjectSerializer.LoadAsync(path);
    }
}
