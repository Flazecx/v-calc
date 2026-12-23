using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services.Import.Models;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Lueftungstool.Wpf.Services.Import;

/// <summary>
/// Service for managing material import sessions.
/// Orchestrates import operations and maintains import session state.
/// </summary>
public interface IImportSessionService
{
    /// <summary>
    /// Imports a CAD material Excel file and creates an import session.
    /// </summary>
    /// <param name="filePath">Path to the Excel file.</param>
    /// <param name="anlageId">Optional Anlage identifier to associate with this import.</param>
    /// <returns>A material import session with all raw data.</returns>
    Task<MaterialImportSession> ImportCadExcelAsync(string filePath, string? anlageId = null);

    /// <summary>
    /// Gets all import sessions currently in memory.
    /// </summary>
    /// <returns>Read-only list of import sessions.</returns>
    IReadOnlyList<MaterialImportSession> GetAllSessions();

    /// <summary>
    /// Gets a specific import session by ID.
    /// </summary>
    /// <param name="sessionId">The session ID.</param>
    /// <returns>The import session if found, otherwise null.</returns>
    MaterialImportSession? GetSession(System.Guid sessionId);

    /// <summary>
    /// Removes an import session from memory.
    /// </summary>
    /// <param name="sessionId">The session ID to remove.</param>
    /// <returns>True if the session was found and removed, false otherwise.</returns>
    bool RemoveSession(System.Guid sessionId);

    /// <summary>
    /// Clears all import sessions from memory.
    /// </summary>
    void ClearAllSessions();

    /// <summary>
    /// Normalizes an import session into ImportedMaterialPosition objects.
    /// Classifies rows and maps them to the internal material position model.
    /// </summary>
    /// <param name="sessionId">The session ID to normalize.</param>
    /// <returns>A list of normalized imported material positions, or empty list if session not found.</returns>
    IReadOnlyList<ImportedMaterialPosition> NormalizeSession(System.Guid sessionId);

    /// <summary>
    /// Gets all normalized imported material positions across all sessions.
    /// Useful for displaying all imported positions for review.
    /// </summary>
    /// <returns>All imported material positions from all sessions.</returns>
    IReadOnlyList<ImportedMaterialPosition> GetAllImportedPositions();

    /// <summary>
    /// Updates the review decision for a specific imported material position.
    /// </summary>
    /// <param name="sessionId">The import session ID.</param>
    /// <param name="sourceRowNumber">The source row number (1-based).</param>
    /// <param name="decision">The new review decision.</param>
    /// <param name="notes">Optional review notes.</param>
    /// <returns>The updated imported material position if found, otherwise null.</returns>
    ImportedMaterialPosition? UpdateReviewDecision(
        System.Guid sessionId,
        int sourceRowNumber,
        MaterialReviewDecision decision,
        string? notes = null);

    /// <summary>
    /// Updates the review decision for multiple imported material positions.
    /// </summary>
    /// <param name="updates">List of review updates to apply.</param>
    void UpdateReviewDecisions(IReadOnlyList<(System.Guid SessionId, int SourceRowNumber, MaterialReviewDecision Decision, string? Notes)> updates);

    /// <summary>
    /// Restores an import session from a DTO (used when loading a project).
    /// </summary>
    /// <param name="session">The import session to restore.</param>
    void RestoreSession(MaterialImportSession session);
}
