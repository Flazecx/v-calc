using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Lueftungstool.Wpf.Persistence.Tender;

/// <summary>
/// Local JSON-backed store for project-independent Vorblatt templates
/// (Struktur + Standardtexte der Vorblätter zur Ausschreibung).
/// Template file is stored at %AppData%\v-calc\VorblattVorlagen\vorblatt_vorlagen.json.
/// </summary>
public sealed class VorblattTemplateStore
{
    private static readonly JsonSerializerOptions _json = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    /// <summary>Full path to the template JSON file.</summary>
    public string TemplateFilePath { get; }

    /// <summary>
    /// Initializes a new instance using the default application-data path:
    /// <c>%AppData%\v-calc\VorblattVorlagen\vorblatt_vorlagen.json</c>.
    /// </summary>
    public VorblattTemplateStore()
        : this(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "v-calc",
            "VorblattVorlagen",
            "vorblatt_vorlagen.json"))
    {
    }

    /// <summary>
    /// Initializes a new instance using a custom file path. Primarily for testing.
    /// </summary>
    public VorblattTemplateStore(string templateFilePath)
    {
        TemplateFilePath = templateFilePath;
    }

    /// <summary>
    /// Loads all templates. Returns an empty list if the file does not exist.
    /// On malformed JSON, renames the corrupt file (backup) and returns an empty list.
    /// </summary>
    public async Task<IReadOnlyList<VorblattVorlageDto>> LoadAsync(CancellationToken cancellationToken = default)
    {
        var path = TemplateFilePath;
        if (!File.Exists(path))
            return Array.Empty<VorblattVorlageDto>();

        string json;
        try
        {
            json = await File.ReadAllTextAsync(path, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            return Array.Empty<VorblattVorlageDto>();
        }

        try
        {
            var file = JsonSerializer.Deserialize<VorblattVorlagenFileDto>(json, _json);
            return (IReadOnlyList<VorblattVorlageDto>?)file?.Vorlagen ?? Array.Empty<VorblattVorlageDto>();
        }
        catch (JsonException)
        {
            TryBackupCorruptFile(path);
            return Array.Empty<VorblattVorlageDto>();
        }
    }

    /// <summary>
    /// Overwrites the template file with <paramref name="vorlagen"/> (atomic write).
    /// </summary>
    public async Task SaveAsync(IEnumerable<VorblattVorlageDto> vorlagen, CancellationToken cancellationToken = default)
    {
        var fileDto = new VorblattVorlagenFileDto { Vorlagen = vorlagen.ToList() };
        var json = JsonSerializer.Serialize(fileDto, _json);
        await AtomicFile.WriteAllTextAsync(TemplateFilePath, json, cancellationToken: cancellationToken);
    }

    /// <summary>
    /// Adds a template or overwrites the existing one with the same name
    /// (case-insensitive). Stamps Created/Modified timestamps.
    /// </summary>
    public async Task<VorblattVorlageDto> AddOrUpdateAsync(VorblattVorlageDto vorlage, CancellationToken cancellationToken = default)
    {
        if (vorlage.Id == Guid.Empty)
            vorlage.Id = Guid.NewGuid();

        var list = (await LoadAsync(cancellationToken)).ToList();
        var existing = list.FirstOrDefault(v =>
            string.Equals(v.Name?.Trim(), vorlage.Name?.Trim(), StringComparison.OrdinalIgnoreCase));

        var now = DateTime.UtcNow;
        if (existing != null)
        {
            vorlage.Id = existing.Id;
            vorlage.CreatedUtc = existing.CreatedUtc;
            vorlage.ModifiedUtc = now;
            list[list.IndexOf(existing)] = vorlage;
        }
        else
        {
            vorlage.CreatedUtc = now;
            vorlage.ModifiedUtc = now;
            list.Add(vorlage);
        }

        await SaveAsync(list, cancellationToken);
        return vorlage;
    }

    /// <summary>Deletes the template with the given id. Returns true if one was removed.</summary>
    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var list = (await LoadAsync(cancellationToken)).ToList();
        int removed = list.RemoveAll(v => v.Id == id);
        if (removed == 0)
            return false;

        await SaveAsync(list, cancellationToken);
        return true;
    }

    private static void TryBackupCorruptFile(string path)
    {
        try
        {
            var backup = Path.Combine(
                Path.GetDirectoryName(path) ?? "",
                $"vorblatt_vorlagen_corrupt_{DateTime.Now:yyyyMMdd_HHmmss}.json");
            File.Move(path, backup, overwrite: true);
        }
        catch
        {
            // Backup ist best effort — Laden liefert ohnehin eine leere Liste.
        }
    }
}
