using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Lueftungstool.Core.Domain.Tender;
using Lueftungstool.Wpf.Persistence.Tender;

namespace Lueftungstool.Tests;

/// <summary>
/// Tests for <see cref="TenderCatalogStore"/> using a temporary directory per test.
/// </summary>
public class TenderCatalogStoreTests : IDisposable
{
    private readonly string _tempDir;
    private readonly TenderCatalogStore _store;

    public TenderCatalogStoreTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"vcalc_tender_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);

        // Create a store whose catalog file lives in the temp directory
        _store = new TenderCatalogStore(Path.Combine(_tempDir, "tender_catalog.json"));
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }

    // ── LoadAsync ────────────────────────────────────────────────────────────

    [Fact]
    public async Task LoadAsync_FileNotExists_ReturnsEmpty()
    {
        var result = await _store.LoadAsync();
        Assert.Empty(result);
    }

    [Fact]
    public async Task LoadAsync_EmptyFileContent_ReturnsEmpty()
    {
        File.WriteAllText(_store.CatalogFilePath, "");
        var result = await _store.LoadAsync();
        Assert.Empty(result);
    }

    [Fact]
    public async Task LoadAsync_MalformedJson_ReturnsEmptyAndCreatesBackup()
    {
        File.WriteAllText(_store.CatalogFilePath, "{ this is not valid json }}}");
        var result = await _store.LoadAsync();
        Assert.Empty(result);

        // A backup file should have been created in the same directory
        var backups = Directory.GetFiles(_tempDir, "tender_catalog_corrupt_*.json");
        Assert.NotEmpty(backups);
    }

    // ── SaveAsync / LoadAsync roundtrip ──────────────────────────────────────

    [Fact]
    public async Task SaveAsync_CreatesFileAndCanBeLoaded()
    {
        var position = MakePosition("101", "BKP 451", "Heat exchanger");
        await _store.SaveAsync(new[] { position });

        Assert.True(File.Exists(_store.CatalogFilePath));

        var loaded = await _store.LoadAsync();
        Assert.Single(loaded);
        AssertEqual(position, loaded[0]);
    }

    [Fact]
    public async Task SaveAsync_PreservesAllFields()
    {
        var position = new TenderCatalogPosition
        {
            Id = Guid.NewGuid(),
            PositionNumber = "42",
            BkpCode = "451",
            NpkChapterHint = "NPK-003",
            Title = "Filter unit",
            TenderText = "Supply and install a G4 filter.",
            InternalRemarks = "Check clearance.",
            PrintRemarks = "Filter class G4.",
            Unit = "St",
            DefaultQuantity = 2.0,
            Tags = new List<string> { "HVAC", "Filter" },
            IsFavorite = true,
            IsArchived = false,
            CreatedUtc = new DateTime(2024, 1, 15, 10, 0, 0, DateTimeKind.Utc),
            ModifiedUtc = new DateTime(2024, 6, 1, 12, 0, 0, DateTimeKind.Utc)
        };

        await _store.SaveAsync(new[] { position });
        var loaded = (await _store.LoadAsync()).Single();

        Assert.Equal(position.Id, loaded.Id);
        Assert.Equal(position.PositionNumber, loaded.PositionNumber);
        Assert.Equal(position.BkpCode, loaded.BkpCode);
        Assert.Equal(position.NpkChapterHint, loaded.NpkChapterHint);
        Assert.Equal(position.Title, loaded.Title);
        Assert.Equal(position.TenderText, loaded.TenderText);
        Assert.Equal(position.InternalRemarks, loaded.InternalRemarks);
        Assert.Equal(position.PrintRemarks, loaded.PrintRemarks);
        Assert.Equal(position.Unit, loaded.Unit);
        Assert.Equal(position.DefaultQuantity, loaded.DefaultQuantity);
        Assert.Equal(position.Tags, loaded.Tags);
        Assert.Equal(position.IsFavorite, loaded.IsFavorite);
        Assert.Equal(position.IsArchived, loaded.IsArchived);
        Assert.Equal(position.CreatedUtc, loaded.CreatedUtc);
        Assert.Equal(position.ModifiedUtc, loaded.ModifiedUtc);
    }

    [Fact]
    public async Task SaveAsync_JsonHasVersionedRoot()
    {
        await _store.SaveAsync(Array.Empty<TenderCatalogPosition>());
        var json = await File.ReadAllTextAsync(_store.CatalogFilePath);
        using var doc = JsonDocument.Parse(json);
        Assert.True(doc.RootElement.TryGetProperty("version", out var ver));
        Assert.Equal(1, ver.GetInt32());
        Assert.True(doc.RootElement.TryGetProperty("positions", out _));
    }

    // ── AddAsync ─────────────────────────────────────────────────────────────

    [Fact]
    public async Task AddAsync_AddsPositionAndPersists()
    {
        var position = MakePosition("1", "451", "Fan unit");
        var added = await _store.AddAsync(position);

        Assert.NotEqual(Guid.Empty, added.Id);
        Assert.NotEqual(default, added.ModifiedUtc);

        var loaded = await _store.LoadAsync();
        Assert.Single(loaded);
        Assert.Equal(added.Id, loaded[0].Id);
    }

    [Fact]
    public async Task AddAsync_SetsModifiedUtc()
    {
        var position = MakePosition("1", "451", "Fan");
        position.ModifiedUtc = default;

        var before = DateTime.UtcNow.AddSeconds(-1);
        var added = await _store.AddAsync(position);
        var after = DateTime.UtcNow.AddSeconds(1);

        Assert.InRange(added.ModifiedUtc, before, after);
    }

    [Fact]
    public async Task AddAsync_EmptyId_GeneratesNewId()
    {
        var position = MakePosition("1", "451", "Fan");
        position.Id = Guid.Empty;

        var added = await _store.AddAsync(position);
        Assert.NotEqual(Guid.Empty, added.Id);
    }

    [Fact]
    public async Task AddAsync_SetsCreatedUtcWhenDefault()
    {
        var position = MakePosition("1", "451", "Fan");
        position.CreatedUtc = default;

        var before = DateTime.UtcNow.AddSeconds(-1);
        var added = await _store.AddAsync(position);
        var after = DateTime.UtcNow.AddSeconds(1);

        Assert.InRange(added.CreatedUtc, before, after);
    }

    // ── UpdateAsync ──────────────────────────────────────────────────────────

    [Fact]
    public async Task UpdateAsync_UpdatesExistingPosition()
    {
        var added = await _store.AddAsync(MakePosition("1", "451", "Old title"));

        added.Title = "New title";
        var updated = await _store.UpdateAsync(added);

        var loaded = (await _store.LoadAsync()).Single();
        Assert.Equal("New title", loaded.Title);
        Assert.Equal(updated.ModifiedUtc, loaded.ModifiedUtc);
    }

    [Fact]
    public async Task UpdateAsync_PreservesCreatedUtc()
    {
        var original = await _store.AddAsync(MakePosition("1", "451", "Title"));
        var originalCreated = original.CreatedUtc;

        original.Title = "Updated";
        var updated = await _store.UpdateAsync(original);

        Assert.Equal(originalCreated, updated.CreatedUtc);
    }

    [Fact]
    public async Task UpdateAsync_NonExistentId_Throws()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _store.UpdateAsync(MakePosition("1", "451", "Missing")));
    }

    // ── ArchiveAsync ─────────────────────────────────────────────────────────

    [Fact]
    public async Task ArchiveAsync_SetsIsArchivedTrue()
    {
        var added = await _store.AddAsync(MakePosition("1", "451", "Title"));
        await _store.ArchiveAsync(added.Id);

        var loaded = (await _store.LoadAsync()).Single();
        Assert.True(loaded.IsArchived);
    }

    [Fact]
    public async Task ArchiveAsync_NonExistentId_Throws()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _store.ArchiveAsync(Guid.NewGuid()));
    }

    // ── DeleteAsync ──────────────────────────────────────────────────────────

    [Fact]
    public async Task DeleteAsync_RemovesPosition()
    {
        var added = await _store.AddAsync(MakePosition("1", "451", "Title"));
        await _store.DeleteAsync(added.Id);

        var loaded = await _store.LoadAsync();
        Assert.Empty(loaded);
    }

    [Fact]
    public async Task DeleteAsync_NonExistentId_Throws()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _store.DeleteAsync(Guid.NewGuid()));
    }

    // ── SearchAsync ──────────────────────────────────────────────────────────

    [Fact]
    public async Task SearchAsync_NullQuery_ReturnsAllNonArchived()
    {
        await _store.AddAsync(MakePosition("1", "451", "Active"));
        var archived = MakePosition("2", "452", "Archived");
        archived.IsArchived = true;
        await _store.AddAsync(archived);

        var result = await _store.SearchAsync(null);
        Assert.Single(result);
        Assert.Equal("Active", result[0].Title);
    }

    [Fact]
    public async Task SearchAsync_IncludeArchived_ReturnsAll()
    {
        await _store.AddAsync(MakePosition("1", "451", "Active"));
        var archived = MakePosition("2", "452", "Archived");
        archived.IsArchived = true;
        await _store.AddAsync(archived);

        var result = await _store.SearchAsync(null, includeArchived: true);
        Assert.Equal(2, result.Count);
    }

    [Fact]
    public async Task SearchAsync_ByPositionNumber_CaseInsensitive()
    {
        await _store.AddAsync(MakePosition("POS-001", "451", "Title"));
        await _store.AddAsync(MakePosition("POS-002", "452", "Other"));

        var result = await _store.SearchAsync("pos-001");
        Assert.Single(result);
        Assert.Equal("POS-001", result[0].PositionNumber);
    }

    [Fact]
    public async Task SearchAsync_ByTitle_ContainsMatch()
    {
        await _store.AddAsync(MakePosition("1", "451", "Heat exchanger unit"));
        await _store.AddAsync(MakePosition("2", "452", "Air filter"));

        var result = await _store.SearchAsync("exchanger");
        Assert.Single(result);
        Assert.Equal("Heat exchanger unit", result[0].Title);
    }

    [Fact]
    public async Task SearchAsync_ByTenderText()
    {
        var p = MakePosition("1", "451", "Title");
        p.TenderText = "Supply and install a recuperator.";
        await _store.AddAsync(p);

        var result = await _store.SearchAsync("recuperator");
        Assert.Single(result);
    }

    [Fact]
    public async Task SearchAsync_ByInternalRemarks()
    {
        var p = MakePosition("1", "451", "Title");
        p.InternalRemarks = "Check manufacturer clearance.";
        await _store.AddAsync(p);

        var result = await _store.SearchAsync("clearance");
        Assert.Single(result);
    }

    [Fact]
    public async Task SearchAsync_ByPrintRemarks()
    {
        var p = MakePosition("1", "451", "Title");
        p.PrintRemarks = "Refer to datasheet.";
        await _store.AddAsync(p);

        var result = await _store.SearchAsync("datasheet");
        Assert.Single(result);
    }

    [Fact]
    public async Task SearchAsync_ByTag()
    {
        var p = MakePosition("1", "451", "Title");
        p.Tags = new List<string> { "HVAC", "Filter" };
        await _store.AddAsync(p);

        var result = await _store.SearchAsync("filter");
        Assert.Single(result);
    }

    [Fact]
    public async Task SearchAsync_ByBkpCode()
    {
        await _store.AddAsync(MakePosition("1", "451.1", "Title A"));
        await _store.AddAsync(MakePosition("2", "452.2", "Title B"));

        var result = await _store.SearchAsync("451");
        Assert.Single(result);
        Assert.Equal("451.1", result[0].BkpCode);
    }

    [Fact]
    public async Task SearchAsync_ResultsOrderedByBkpCodeThenPositionNumberThenTitle()
    {
        await _store.AddAsync(MakePosition("2", "BKP-B", "Title B"));
        await _store.AddAsync(MakePosition("1", "BKP-A", "Title A"));
        await _store.AddAsync(MakePosition("3", "BKP-A", "Title C"));

        var result = await _store.SearchAsync(null);
        Assert.Equal("BKP-A", result[0].BkpCode);
        Assert.Equal("BKP-A", result[1].BkpCode);
        Assert.Equal("BKP-B", result[2].BkpCode);
    }

    // ── FindByIdAsync ────────────────────────────────────────────────────────

    [Fact]
    public async Task FindByIdAsync_ReturnsCorrectPosition()
    {
        var added = await _store.AddAsync(MakePosition("1", "451", "Title"));
        var found = await _store.FindByIdAsync(added.Id);

        Assert.NotNull(found);
        Assert.Equal(added.Id, found!.Id);
    }

    [Fact]
    public async Task FindByIdAsync_NotFound_ReturnsNull()
    {
        var result = await _store.FindByIdAsync(Guid.NewGuid());
        Assert.Null(result);
    }

    // ── GetAllAsync ──────────────────────────────────────────────────────────

    [Fact]
    public async Task GetAllAsync_ExcludesArchivedByDefault()
    {
        await _store.AddAsync(MakePosition("1", "451", "Active"));
        var archived = MakePosition("2", "452", "Archived");
        archived.IsArchived = true;
        await _store.AddAsync(archived);

        var result = await _store.GetAllAsync();
        Assert.Single(result);
    }

    [Fact]
    public async Task GetAllAsync_IncludesArchivedWhenRequested()
    {
        await _store.AddAsync(MakePosition("1", "451", "Active"));
        var archived = MakePosition("2", "452", "Archived");
        archived.IsArchived = true;
        await _store.AddAsync(archived);

        var result = await _store.GetAllAsync(includeArchived: true);
        Assert.Equal(2, result.Count);
    }

    // ── helpers ──────────────────────────────────────────────────────────────

    private static TenderCatalogPosition MakePosition(string posNumber, string bkp, string title)
        => new()
        {
            Id = Guid.NewGuid(),
            PositionNumber = posNumber,
            BkpCode = bkp,
            Title = title,
            TenderText = "Some tender text.",
            Unit = "St"
        };

    private static void AssertEqual(TenderCatalogPosition expected, TenderCatalogPosition actual)
    {
        Assert.Equal(expected.Id, actual.Id);
        Assert.Equal(expected.PositionNumber, actual.PositionNumber);
        Assert.Equal(expected.BkpCode, actual.BkpCode);
        Assert.Equal(expected.Title, actual.Title);
        Assert.Equal(expected.TenderText, actual.TenderText);
        Assert.Equal(expected.Unit, actual.Unit);
    }
}
