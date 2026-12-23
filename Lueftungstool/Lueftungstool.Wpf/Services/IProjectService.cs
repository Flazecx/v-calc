using Lueftungstool.Wpf.Persistence;

namespace Lueftungstool.Wpf.Services;

public interface IProjectService
{
    /// <summary>Speichert das Projekt am angegebenen Pfad.</summary>
    void Save(string path, ProjectDto dto);

    /// <summary>Lädt ein Projekt vom angegebenen Pfad.</summary>
    ProjectDto Load(string path);

    /// <summary>Prüft ob die Datei eine Nutzungsdaten-Datei ist (kein Projekt).</summary>
    bool IsNutzungsdatenFile(string path);

    /// <summary>Speichert das Projekt asynchron am angegebenen Pfad.</summary>
    Task SaveAsync(string path, ProjectDto dto);

    /// <summary>Lädt ein Projekt asynchron vom angegebenen Pfad.</summary>
    Task<ProjectDto> LoadAsync(string path);
}
