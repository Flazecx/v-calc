using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using Serilog;

namespace Lueftungstool.Wpf.Persistence.Migrations;

/// <summary>
/// Führt die Migrationskette für .vcalc-Projektdateien aus:
/// Datei-Version lesen → alle registrierten Migrationen von der Datei-Version
/// bis <see cref="CurrentVersion"/> der Reihe nach anwenden.
/// <para>
/// Neue Migrationen werden in <see cref="DefaultMigrations"/> registriert und
/// <see cref="CurrentVersion"/> wird erhöht. Die Kette muss lückenlos sein
/// (1→2, 2→3, …); das wird beim Konstruieren validiert.
/// </para>
/// </summary>
public sealed class ProjectMigrationRunner
{
    /// <summary>
    /// Aktuelle Schema-Version der .vcalc-Dateien. Beim nächsten Breaking
    /// Change erhöhen und eine passende Migration registrieren.
    /// </summary>
    public const int CurrentVersion = 1;

    /// <summary>Alle produktiven Migrationen (aktuell keine — Version 1 ist die erste).</summary>
    private static readonly IProjectMigration[] DefaultMigrations = Array.Empty<IProjectMigration>();

    private readonly Dictionary<int, IProjectMigration> _byFromVersion;
    private readonly int _targetVersion;

    /// <summary>Runner mit den produktiven Migrationen.</summary>
    public ProjectMigrationRunner() : this(DefaultMigrations, CurrentVersion) { }

    /// <summary>Runner mit expliziten Migrationen (für Tests).</summary>
    public ProjectMigrationRunner(IEnumerable<IProjectMigration> migrations, int targetVersion)
    {
        _byFromVersion = migrations.ToDictionary(m => m.FromVersion);
        _targetVersion = targetVersion;

        for (var v = 1; v < _targetVersion; v++)
        {
            if (!_byFromVersion.ContainsKey(v))
                throw new InvalidOperationException(
                    $"Migrationskette ist lückenhaft: keine Migration von Version {v} auf {v + 1} registriert.");
        }
    }

    /// <summary>
    /// Migriert das rohe JSON-Dokument auf <see cref="CurrentVersion"/>.
    /// Eine fehlende <c>version</c>-Property wird als Version 1 behandelt
    /// (älteste Dateien). Neuere Versionen als die der App werden abgelehnt,
    /// statt still Daten zu verlieren.
    /// </summary>
    /// <exception cref="InvalidDataException">
    /// Wenn die Datei von einer neueren App-Version stammt.
    /// </exception>
    public void MigrateToCurrent(JsonObject root)
    {
        var version = ReadVersion(root);

        if (version > _targetVersion)
            throw new InvalidDataException(
                $"Die Projektdatei wurde mit einer neueren Version von v-calc gespeichert " +
                $"(Dateiversion {version}, unterstützt bis {_targetVersion}). " +
                "Bitte aktualisieren Sie v-calc, um diese Datei zu öffnen.");

        while (version < _targetVersion)
        {
            var migration = _byFromVersion[version];
            migration.Apply(root);
            version++;
            root["version"] = version;
            Log.Information("Projektdatei auf Version {Version} migriert", version);
        }
    }

    private static int ReadVersion(JsonObject root)
    {
        // ProjectSerializer schreibt camelCase; sehr alte/handeditierte Dateien
        // könnten PascalCase enthalten.
        var node = root["version"] ?? root["Version"];
        return node?.GetValue<int>() ?? 1;
    }
}
