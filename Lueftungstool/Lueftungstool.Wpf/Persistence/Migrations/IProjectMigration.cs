using System.Text.Json.Nodes;

namespace Lueftungstool.Wpf.Persistence.Migrations;

/// <summary>
/// Eine einzelne Schema-Migration für .vcalc-Projektdateien.
/// Migrationen arbeiten auf dem rohen JSON (<see cref="JsonObject"/>),
/// damit alte Strukturen umgeformt werden können, bevor das Dokument in den
/// aktuellen <see cref="ProjectDto"/> deserialisiert wird.
/// </summary>
public interface IProjectMigration
{
    /// <summary>
    /// Dateiversion, auf die diese Migration anwendbar ist.
    /// Nach <see cref="Apply"/> gilt das Dokument als <c>FromVersion + 1</c>.
    /// </summary>
    int FromVersion { get; }

    /// <summary>
    /// Formt das rohe JSON-Dokument von <see cref="FromVersion"/> auf
    /// <see cref="FromVersion"/>+1 um. Muss idempotent gegenüber fehlenden
    /// optionalen Feldern sein (alte Dateien enthalten nicht alle Properties).
    /// </summary>
    void Apply(JsonObject root);
}
