using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Lueftungstool.Core.Domain.Tender;
using Lueftungstool.Wpf.Services.Tender;

namespace Lueftungstool.Wpf.Persistence.Tender;

/// <summary>
/// Local JSON-backed store for global tender catalog positions.
/// Catalog file is stored at %AppData%\v-calc\TenderCatalog\tender_catalog.json.
/// </summary>
public sealed class TenderCatalogStore
{
    private static readonly JsonSerializerOptions _json = new()
    {
        WriteIndented = true,
        // camelCase wie beim .vcalc-Projektformat; Lesen bleibt dank
        // CaseInsensitive kompatibel mit bestehenden PascalCase-Dateien.
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    /// <summary>Full path to the catalog JSON file.</summary>
    public string CatalogFilePath { get; }

    /// <summary>
    /// Initializes a new instance using the default application-data path:
    /// <c>%AppData%\v-calc\TenderCatalog\tender_catalog.json</c>.
    /// </summary>
    public TenderCatalogStore()
        : this(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "v-calc",
            "TenderCatalog",
            "tender_catalog.json"))
    {
    }

    /// <summary>
    /// Initializes a new instance using a custom catalog file path.
    /// Primarily intended for testing.
    /// </summary>
    public TenderCatalogStore(string catalogFilePath)
    {
        CatalogFilePath = catalogFilePath;
    }

    /// <summary>
    /// Loads all catalog positions (including archived) from the JSON file.
    /// Returns an empty list if the file does not exist.
    /// On malformed JSON, renames the corrupt file and returns an empty list.
    /// </summary>
    public async Task<IReadOnlyList<TenderCatalogPosition>> LoadAsync(CancellationToken cancellationToken = default)
    {
        var path = CatalogFilePath;
        if (!File.Exists(path))
            return Array.Empty<TenderCatalogPosition>();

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
            return Array.Empty<TenderCatalogPosition>();
        }

        try
        {
            var file = JsonSerializer.Deserialize<TenderCatalogFileDto>(json, _json);
            if (file?.Positions is null)
                return Array.Empty<TenderCatalogPosition>();

            return file.Positions
                .Select(TenderPositionMapper.FromDto)
                .ToList();
        }
        catch (JsonException)
        {
            TryBackupCorruptFile(path);
            return Array.Empty<TenderCatalogPosition>();
        }
    }

    /// <summary>
    /// Overwrites the catalog file with <paramref name="positions"/>.
    /// Creates the target folder if it does not exist.
    /// Uses an atomic write pattern to avoid data loss.
    /// </summary>
    public async Task SaveAsync(IEnumerable<TenderCatalogPosition> positions, CancellationToken cancellationToken = default)
    {
        var fileDto = new TenderCatalogFileDto
        {
            Positions = positions.Select(TenderPositionMapper.ToDto).ToList()
        };

        var json = JsonSerializer.Serialize(fileDto, _json);
        await AtomicFile.WriteAllTextAsync(CatalogFilePath, json, cancellationToken: cancellationToken);
    }

    /// <summary>
    /// Adds a new position to the catalog and persists it.
    /// Ensures <see cref="TenderCatalogPosition.Id"/> is not empty.
    /// Sets <see cref="TenderCatalogPosition.CreatedUtc"/> and <see cref="TenderCatalogPosition.ModifiedUtc"/>.
    /// </summary>
    public async Task<TenderCatalogPosition> AddAsync(TenderCatalogPosition position, CancellationToken cancellationToken = default)
    {
        if (position.Id == Guid.Empty)
            position.Id = Guid.NewGuid();

        var now = DateTime.UtcNow;
        if (position.CreatedUtc == default)
            position.CreatedUtc = now;
        position.ModifiedUtc = now;

        var catalog = (await LoadAsync(cancellationToken)).ToList();
        catalog.Add(position);
        await SaveAsync(catalog, cancellationToken);
        return position;
    }

    /// <summary>
    /// Updates an existing catalog position matched by <see cref="TenderCatalogPosition.Id"/>.
    /// Preserves original <see cref="TenderCatalogPosition.CreatedUtc"/>.
    /// Throws <see cref="InvalidOperationException"/> if the position does not exist.
    /// </summary>
    public async Task<TenderCatalogPosition> UpdateAsync(TenderCatalogPosition position, CancellationToken cancellationToken = default)
    {
        var catalog = (await LoadAsync(cancellationToken)).ToList();
        var index = catalog.FindIndex(p => p.Id == position.Id);

        if (index < 0)
            throw new InvalidOperationException($"TenderCatalogPosition with Id '{position.Id}' was not found in the catalog.");

        position.CreatedUtc = catalog[index].CreatedUtc;
        position.ModifiedUtc = DateTime.UtcNow;

        catalog[index] = position;
        await SaveAsync(catalog, cancellationToken);
        return position;
    }

    /// <summary>
    /// Sets <see cref="TenderCatalogPosition.IsArchived"/> to <c>true</c> for the position with the given <paramref name="id"/>.
    /// </summary>
    public async Task ArchiveAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var catalog = (await LoadAsync(cancellationToken)).ToList();
        var index = catalog.FindIndex(p => p.Id == id);

        if (index < 0)
            throw new InvalidOperationException($"TenderCatalogPosition with Id '{id}' was not found in the catalog.");

        catalog[index].IsArchived = true;
        catalog[index].ModifiedUtc = DateTime.UtcNow;

        await SaveAsync(catalog, cancellationToken);
    }

    /// <summary>
    /// Permanently removes a position from the catalog.
    /// </summary>
    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var catalog = (await LoadAsync(cancellationToken)).ToList();
        var removed = catalog.RemoveAll(p => p.Id == id);

        if (removed == 0)
            throw new InvalidOperationException($"TenderCatalogPosition with Id '{id}' was not found in the catalog.");

        await SaveAsync(catalog, cancellationToken);
    }

    /// <summary>
    /// Searches catalog positions across all text fields.
    /// Case-insensitive contains match. Empty/null query returns all non-archived positions by default.
    /// Results are ordered by BkpCode, then PositionNumber, then Title.
    /// </summary>
    public async Task<IReadOnlyList<TenderCatalogPosition>> SearchAsync(
        string? query,
        bool includeArchived = false,
        CancellationToken cancellationToken = default)
    {
        var all = await LoadAsync(cancellationToken);

        IEnumerable<TenderCatalogPosition> result = includeArchived
            ? all
            : all.Where(p => !p.IsArchived);

        var trimmed = query?.Trim();
        if (!string.IsNullOrEmpty(trimmed))
        {
            result = result.Where(p => MatchesQuery(p, trimmed));
        }

        return result
            .OrderBy(p => p.BkpCode, StringComparer.OrdinalIgnoreCase)
            .ThenBy(p => p.PositionNumber, StringComparer.OrdinalIgnoreCase)
            .ThenBy(p => p.Title, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>
    /// Returns the position with the given <paramref name="id"/>, or <c>null</c> if not found.
    /// </summary>
    public async Task<TenderCatalogPosition?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var all = await LoadAsync(cancellationToken);
        return all.FirstOrDefault(p => p.Id == id);
    }

    /// <summary>
    /// Returns all catalog positions, optionally including archived ones.
    /// </summary>
    public async Task<IReadOnlyList<TenderCatalogPosition>> GetAllAsync(bool includeArchived = false, CancellationToken cancellationToken = default)
    {
        var all = await LoadAsync(cancellationToken);
        return includeArchived ? all : all.Where(p => !p.IsArchived).ToList();
    }

    // ── private helpers ──────────────────────────────────────────────────────

    private static bool MatchesQuery(TenderCatalogPosition p, string query)
    {
        return Contains(p.PositionNumber, query)
            || Contains(p.BkpCode, query)
            || Contains(p.NpkChapterHint, query)
            || Contains(p.Title, query)
            || Contains(p.TenderText, query)
            || Contains(p.InternalRemarks, query)
            || Contains(p.PrintRemarks, query)
            || Contains(p.Unit, query)
            || p.Tags.Any(t => Contains(t, query));
    }

    private static bool Contains(string? value, string query)
        => value != null && value.Contains(query, StringComparison.OrdinalIgnoreCase);

    private static void TryBackupCorruptFile(string path)
    {
        try
        {
            var timestamp = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss");
            var dir = Path.GetDirectoryName(path) ?? string.Empty;
            var backupName = $"tender_catalog_corrupt_{timestamp}.json";
            var backupPath = Path.Combine(dir, backupName);
            File.Copy(path, backupPath, overwrite: false);
        }
        catch
        {
            // Best effort — don't crash if backup also fails
        }
    }
}
