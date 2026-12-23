using Lueftungstool.Wpf.Persistence;
using Lueftungstool.Wpf.Persistence.Migrations;
using System.IO;
using System.Text.Json.Nodes;

namespace Lueftungstool.Tests;

/// <summary>
/// Tests for the .vcalc schema-migration infrastructure
/// (<see cref="ProjectMigrationRunner"/> and its integration in
/// <see cref="ProjectSerializer"/>).
/// </summary>
public class ProjectMigrationTests
{
    // ── Helpers ───────────────────────────────────────────────────────────────

    /// <summary>Simple test migration that records its execution in the JSON.</summary>
    private sealed class RecordingMigration : IProjectMigration
    {
        public RecordingMigration(int fromVersion) => FromVersion = fromVersion;
        public int FromVersion { get; }
        public void Apply(JsonObject root) => root[$"migrated_{FromVersion}"] = true;
    }

    private static JsonObject Doc(int? version = null)
    {
        var root = new JsonObject();
        if (version is not null)
            root["version"] = version.Value;
        return root;
    }

    // ── Chain validation ──────────────────────────────────────────────────────

    [Fact]
    public void Runner_GapInChain_ThrowsOnConstruction()
    {
        // Target 3 needs migrations 1→2 and 2→3; only 1→2 is provided.
        Assert.Throws<InvalidOperationException>(() =>
            new ProjectMigrationRunner(new[] { new RecordingMigration(1) }, targetVersion: 3));
    }

    [Fact]
    public void Runner_CompleteChain_ConstructsSuccessfully()
    {
        var runner = new ProjectMigrationRunner(
            new[] { new RecordingMigration(1), new RecordingMigration(2) }, targetVersion: 3);
        Assert.NotNull(runner);
    }

    // ── Migration execution ───────────────────────────────────────────────────

    [Fact]
    public void Migrate_OldVersion_AppliesAllMigrationsInOrder()
    {
        var runner = new ProjectMigrationRunner(
            new[] { new RecordingMigration(1), new RecordingMigration(2) }, targetVersion: 3);
        var doc = Doc(version: 1);

        runner.MigrateToCurrent(doc);

        Assert.True((bool)doc["migrated_1"]!);
        Assert.True((bool)doc["migrated_2"]!);
        Assert.Equal(3, (int)doc["version"]!);
    }

    [Fact]
    public void Migrate_IntermediateVersion_AppliesOnlyRemainingMigrations()
    {
        var runner = new ProjectMigrationRunner(
            new[] { new RecordingMigration(1), new RecordingMigration(2) }, targetVersion: 3);
        var doc = Doc(version: 2);

        runner.MigrateToCurrent(doc);

        Assert.Null(doc["migrated_1"]);
        Assert.True((bool)doc["migrated_2"]!);
        Assert.Equal(3, (int)doc["version"]!);
    }

    [Fact]
    public void Migrate_CurrentVersion_IsNoOp()
    {
        var runner = new ProjectMigrationRunner(
            new[] { new RecordingMigration(1) }, targetVersion: 2);
        var doc = Doc(version: 2);

        runner.MigrateToCurrent(doc);

        Assert.Null(doc["migrated_1"]);
        Assert.Equal(2, (int)doc["version"]!);
    }

    [Fact]
    public void Migrate_MissingVersionProperty_TreatedAsVersion1()
    {
        var runner = new ProjectMigrationRunner(
            new[] { new RecordingMigration(1) }, targetVersion: 2);
        var doc = Doc(version: null);

        runner.MigrateToCurrent(doc);

        Assert.True((bool)doc["migrated_1"]!);
        Assert.Equal(2, (int)doc["version"]!);
    }

    [Fact]
    public void Migrate_NewerVersionThanApp_ThrowsInvalidData()
    {
        var runner = new ProjectMigrationRunner(
            Array.Empty<IProjectMigration>(), targetVersion: 1);
        var doc = Doc(version: 99);

        var ex = Assert.Throws<InvalidDataException>(() => runner.MigrateToCurrent(doc));
        Assert.Contains("neueren Version", ex.Message);
    }

    // ── ProjectSerializer integration ─────────────────────────────────────────

    [Fact]
    public void Serializer_Save_StampsCurrentVersion()
    {
        var dto = new ProjectDto { Version = 0 }; // deliberately wrong
        var tempFile = Path.Combine(Path.GetTempPath(), $"test_mig_{Guid.NewGuid():N}.json");
        try
        {
            ProjectSerializer.Save(tempFile, dto);
            var loaded = ProjectSerializer.Load(tempFile);
            Assert.Equal(ProjectMigrationRunner.CurrentVersion, loaded.Version);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    [Fact]
    public void Serializer_Load_FileWithoutVersion_LoadsAsCurrentVersion()
    {
        // Very old files may predate the version field entirely.
        const string json = """
            {
              "fileType": "Project",
              "anlagen": []
            }
            """;
        var tempFile = Path.Combine(Path.GetTempPath(), $"test_mig_nover_{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(tempFile, json);
            var loaded = ProjectSerializer.Load(tempFile);
            Assert.Equal(ProjectMigrationRunner.CurrentVersion, loaded.Version);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    [Fact]
    public void Serializer_Load_NewerFileVersion_ThrowsWithHelpfulMessage()
    {
        const string json = """
            {
              "fileType": "Project",
              "version": 999,
              "anlagen": []
            }
            """;
        var tempFile = Path.Combine(Path.GetTempPath(), $"test_mig_newer_{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(tempFile, json);
            var ex = Assert.Throws<InvalidDataException>(() => ProjectSerializer.Load(tempFile));
            Assert.Contains("aktualisieren", ex.Message);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    [Fact]
    public void Serializer_RoundTrip_PreservesData()
    {
        var dto = new ProjectDto
        {
            Anlagen = new List<AnlageDto> { new() { Name = "Anlage RT" } }
        };
        var tempFile = Path.Combine(Path.GetTempPath(), $"test_mig_rt_{Guid.NewGuid():N}.json");
        try
        {
            ProjectSerializer.Save(tempFile, dto);
            var loaded = ProjectSerializer.Load(tempFile);
            Assert.Single(loaded.Anlagen);
            Assert.Equal("Anlage RT", loaded.Anlagen[0].Name);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }
}
