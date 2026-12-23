using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services.Import.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Lueftungstool.Wpf.Services.Import;

/// <summary>
/// Default implementation of the import session service.
/// Manages import sessions in memory (sessions are ephemeral, not persisted).
/// </summary>
public class ImportSessionService : IImportSessionService
{
    private readonly IExcelImportProvider _excelImportProvider;
    private readonly ICadImportNormalizer _normalizer;
    private readonly Dictionary<Guid, MaterialImportSession> _sessions = new();
    private readonly Dictionary<(Guid SessionId, int SourceRowNumber), ImportedMaterialPosition> _normalizedPositions = new();
    private readonly object _lock = new();

    public ImportSessionService(IExcelImportProvider excelImportProvider, ICadImportNormalizer normalizer)
    {
        _excelImportProvider = excelImportProvider ?? throw new ArgumentNullException(nameof(excelImportProvider));
        _normalizer = normalizer ?? throw new ArgumentNullException(nameof(normalizer));
    }

    /// <summary>
    /// Creates a default instance with the standard Excel import provider and normalizer.
    /// </summary>
    public ImportSessionService() : this(new ExcelImportProvider(), new CadImportNormalizer())
    {
    }

    public async Task<MaterialImportSession> ImportCadExcelAsync(string filePath, string? anlageId = null)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            throw new ArgumentException("File path cannot be null or empty.", nameof(filePath));
        }

        // Perform the import
        var session = await _excelImportProvider.ImportFromExcelAsync(
            filePath,
            sourceType: "CAD Excel",
            anlageId: anlageId);

        // Store the session in memory
        lock (_lock)
        {
            _sessions[session.Id] = session;
        }

        return session;
    }

    public IReadOnlyList<MaterialImportSession> GetAllSessions()
    {
        lock (_lock)
        {
            return _sessions.Values.ToList();
        }
    }

    public MaterialImportSession? GetSession(Guid sessionId)
    {
        lock (_lock)
        {
            return _sessions.TryGetValue(sessionId, out var session) ? session : null;
        }
    }

    public bool RemoveSession(Guid sessionId)
    {
        lock (_lock)
        {
            return _sessions.Remove(sessionId);
        }
    }

    public void ClearAllSessions()
    {
        lock (_lock)
        {
            _sessions.Clear();
        }
    }

    public IReadOnlyList<ImportedMaterialPosition> NormalizeSession(Guid sessionId)
    {
        MaterialImportSession? session;
        lock (_lock)
        {
            if (!_sessions.TryGetValue(sessionId, out session))
            {
                return Array.Empty<ImportedMaterialPosition>();
            }
        }

        var positions = _normalizer.NormalizeSession(session);

        // Store normalized positions for review workflow
        lock (_lock)
        {
            foreach (var position in positions)
            {
                var key = (position.ImportSessionId, position.SourceRowNumber);
                _normalizedPositions[key] = position;
            }
        }

        return positions;
    }

    public IReadOnlyList<ImportedMaterialPosition> GetAllImportedPositions()
    {
        lock (_lock)
        {
            return _normalizedPositions.Values.ToList();
        }
    }

    public ImportedMaterialPosition? UpdateReviewDecision(
        Guid sessionId,
        int sourceRowNumber,
        MaterialReviewDecision decision,
        string? notes = null)
    {
        lock (_lock)
        {
            var key = (sessionId, sourceRowNumber);
            if (!_normalizedPositions.TryGetValue(key, out var position))
            {
                return null;
            }

            // Create updated position with new review state (records are immutable)
            var updatedPosition = position with
            {
                ReviewDecision = decision,
                ReviewedAt = DateTime.UtcNow,
                ReviewNotes = notes
            };

            _normalizedPositions[key] = updatedPosition;
            return updatedPosition;
        }
    }

    public void UpdateReviewDecisions(
        IReadOnlyList<(Guid SessionId, int SourceRowNumber, MaterialReviewDecision Decision, string? Notes)> updates)
    {
        lock (_lock)
        {
            foreach (var update in updates)
            {
                var key = (update.SessionId, update.SourceRowNumber);
                if (_normalizedPositions.TryGetValue(key, out var position))
                {
                    var updatedPosition = position with
                    {
                        ReviewDecision = update.Decision,
                        ReviewedAt = DateTime.UtcNow,
                        ReviewNotes = update.Notes
                    };

                    _normalizedPositions[key] = updatedPosition;
                }
            }
        }
    }

    public void RestoreSession(MaterialImportSession session)
    {
        if (session == null)
            throw new ArgumentNullException(nameof(session));

        lock (_lock)
        {
            _sessions[session.Id] = session;
        }
    }
}
