# CAD Material Import Architecture

## Overview

This document describes the raw material import infrastructure for importing CAD-based Excel material lists. The import pipeline preserves all original data without automatic normalization, providing a safe layer for later mapping and integration.

## Architecture

### Design Principles

1. **Preserve First, Normalize Later**: All original Excel data is preserved exactly as imported
2. **Safe Import Sessions**: Imports are stored as separate sessions, not immediately merged
3. **Full Traceability**: Every import maintains complete metadata and audit trail
4. **Extensible Provider Pattern**: Import logic is decoupled through provider interfaces

### Component Structure

```
Services/Import/
├── Models/
│   ├── MaterialImportSession.cs      # Core session model
│   ├── MaterialImportRow.cs          # Raw row preservation
│   ├── ImportSessionStatus.cs        # Session state enum
│   └── ImportValidationMessage.cs    # Warning/error messages
├── IExcelImportProvider.cs           # Excel reader interface
├── ExcelImportProvider.cs            # ClosedXML implementation
├── IImportSessionService.cs          # Orchestration interface
└── ImportSessionService.cs           # Session management
```

## Core Models

### MaterialImportSession

The central model representing a complete import operation:

```csharp
public sealed record MaterialImportSession
{
    public Guid Id { get; init; }
    public required string SourceFileName { get; init; }
    public DateTime ImportedAt { get; init; }
    public required string SourceType { get; init; }
    public string? WorksheetName { get; init; }
    public required IReadOnlyList<string> ColumnNames { get; init; }
    public required IReadOnlyList<MaterialImportRow> Rows { get; init; }
    public IReadOnlyList<ImportValidationMessage> ValidationMessages { get; init; }
    public ImportSessionStatus Status { get; init; }
    public string? AnlageId { get; init; }

    // Computed properties
    public int TotalRowCount { get; }
    public int ErrorRowCount { get; }
    public int WarningRowCount { get; }
    public int ValidRowCount { get; }
    public bool HasErrors { get; }
    public bool HasWarnings { get; }
}
```

**Key Features:**
- Immutable record type for safety
- Preserves all column names from header row
- Stores all data rows with original values
- Tracks validation messages at session and row level
- Maintains association with Anlage (optional)

### MaterialImportRow

Represents a single imported data row:

```csharp
public sealed record MaterialImportRow
{
    public required int RowNumber { get; init; }
    public required IReadOnlyDictionary<string, string> ValuesByColumn { get; init; }
    public string? RawTextPreview { get; init; }
    public IReadOnlyList<ImportValidationMessage> ValidationMessages { get; init; }
    public bool HasErrors { get; }
    public bool HasWarnings { get; }
}
```

**Key Features:**
- Preserves row number from source Excel (1-based)
- Stores all column values as key-value pairs (column name → value)
- Maintains raw text preview for debugging
- Tracks row-specific validation issues

### ImportValidationMessage

Records warnings and errors during import:

```csharp
public sealed record ImportValidationMessage
{
    public required ImportMessageSeverity Severity { get; init; }
    public required string Message { get; init; }
    public int? RowNumber { get; init; }
    public string? ColumnName { get; init; }
    public string? Source { get; init; }
}

public enum ImportMessageSeverity
{
    Info,
    Warning,
    Error
}
```

### ImportSessionStatus

Tracks the overall state of an import:

```csharp
public enum ImportSessionStatus
{
    InProgress,
    Completed,
    CompletedWithWarnings,
    Failed
}
```

## Import Pipeline

### 1. Excel Import Provider (IExcelImportProvider)

Interface for reading Excel files:

```csharp
public interface IExcelImportProvider
{
    Task<MaterialImportSession> ImportFromExcelAsync(
        string filePath,
        string sourceType,
        string? anlageId = null);
}
```

### 2. ExcelImportProvider Implementation

Uses **ClosedXML** to read Excel files with the following behavior:

**Header Detection:**
- Reads first non-empty row as header
- Preserves all column names exactly as they appear
- Handles duplicate column names by appending suffixes (`_1`, `_2`, etc.)
- Generates warnings for empty or duplicate headers

**Data Extraction:**
- Reads all rows after the header
- Skips completely empty rows
- Preserves empty cells as empty strings
- Handles formula cells by reading cached values
- Extracts cell values safely with error handling

**Validation:**
- Collects warnings instead of failing
- Reports row-level issues without stopping import
- Provides detailed error context (row, column, source)

**Error Handling:**
- File not found → Failed session with error message
- Empty workbook → Failed session
- Partially corrupt rows → Warnings, continue import
- Cell read errors → Warning per cell, empty value

### 3. Import Session Service (IImportSessionService)

Orchestrates import operations and manages sessions in memory:

```csharp
public interface IImportSessionService
{
    Task<MaterialImportSession> ImportCadExcelAsync(string filePath, string? anlageId = null);
    IReadOnlyList<MaterialImportSession> GetAllSessions();
    MaterialImportSession? GetSession(Guid sessionId);
    bool RemoveSession(Guid sessionId);
    void ClearAllSessions();
}
```

**Session Lifecycle:**
1. User initiates import via `ImportCadExcelAsync()`
2. Service delegates to `IExcelImportProvider`
3. Session is created with unique ID
4. Session is stored in memory
5. User can retrieve, inspect, or remove sessions

**Important:** Sessions are **ephemeral** (in-memory only). They serve as temporary staging for review before potential persistence or mapping to `MaterialPosition` objects.

## Persistence

### MaterialImportSessionDto

For projects that need to persist import sessions as audit trails:

```csharp
public class MaterialImportSessionDto
{
    public Guid Id { get; set; }
    public string SourceFileName { get; set; }
    public DateTime ImportedAt { get; set; }
    public string SourceType { get; set; }
    public List<string> ColumnNames { get; set; }
    public List<MaterialImportRowDto> Rows { get; set; }
    public List<ImportValidationMessageDto> ValidationMessages { get; set; }
    public string Status { get; set; }
    public string? AnlageId { get; set; }
}
```

**Integration with ProjectDto:**

```csharp
public sealed class ProjectDto
{
    // ... existing fields ...

    /// <summary>Material import sessions (audit trail).</summary>
    public List<MaterialImportSessionDto> MaterialImportSessions { get; set; } = new();
}
```

Sessions can be persisted to project files for:
- Audit trail of what was imported and when
- Re-inspection of import data
- Debugging import issues
- Historical comparison

## Usage Examples

### Basic Import

```csharp
var importService = new ImportSessionService();

// Import a CAD Excel file
var session = await importService.ImportCadExcelAsync(
    filePath: @"C:\Projects\Material_Export_CAD.xlsx",
    anlageId: "Anlage-01"
);

// Check status
if (session.Status == ImportSessionStatus.Failed)
{
    Console.WriteLine("Import failed:");
    foreach (var msg in session.ValidationMessages)
    {
        Console.WriteLine($"  [{msg.Severity}] {msg.Message}");
    }
    return;
}

// Inspect imported data
Console.WriteLine($"Imported {session.TotalRowCount} rows");
Console.WriteLine($"Columns: {string.Join(", ", session.ColumnNames)}");

foreach (var row in session.Rows)
{
    Console.WriteLine($"Row {row.RowNumber}: {row.RawTextPreview}");

    if (row.HasErrors)
    {
        foreach (var msg in row.ValidationMessages)
        {
            Console.WriteLine($"  Error: {msg.Message}");
        }
    }
}
```

### Session Management

```csharp
var importService = new ImportSessionService();

// Import multiple files
var session1 = await importService.ImportCadExcelAsync("file1.xlsx");
var session2 = await importService.ImportCadExcelAsync("file2.xlsx");

// List all sessions
var allSessions = importService.GetAllSessions();
Console.WriteLine($"Total sessions: {allSessions.Count}");

// Retrieve specific session
var session = importService.GetSession(session1.Id);

// Remove a session
importService.RemoveSession(session1.Id);

// Clear all
importService.ClearAllSessions();
```

### Accessing Row Data

```csharp
foreach (var row in session.Rows)
{
    // Access by column name
    var bezeichnung = row.ValuesByColumn["Bezeichnung"];
    var menge = row.ValuesByColumn["Menge"];
    var einheit = row.ValuesByColumn["Einheit"];

    // Check for specific column
    if (row.ValuesByColumn.TryGetValue("Durchmesser", out var diameter))
    {
        Console.WriteLine($"Diameter: {diameter}");
    }

    // Get all values
    foreach (var kvp in row.ValuesByColumn)
    {
        Console.WriteLine($"{kvp.Key}: {kvp.Value}");
    }
}
```

## Integration with Material Domain

### Current State (Issues #2 and #3)

The import infrastructure now includes both raw import sessions (Issue #2) and normalization (Issue #3):

**Issue #2 - Raw Import Sessions:**
- Import sessions remain separate from `MaterialPosition` objects
- No automatic merge into Materialauszug happens
- Import data is preserved exactly as imported

**Issue #3 - Normalization (✅ Completed):**
- Raw import rows are classified and mapped to `ImportedMaterialPosition` objects
- Classification determines component type (duct, fitting, damper, etc.)
- Mapping extracts fields and assesses mapping quality
- Full source traceability to original row
- Normalized positions remain non-authoritative by default

See [`CAD_MATERIAL_IMPORT_NORMALIZATION.md`](./CAD_MATERIAL_IMPORT_NORMALIZATION.md) for detailed normalization architecture.

### Future Integration (Later Issues)

Future work will connect normalized imports to the material provider system:

1. **CAD Import Material Provider** (Issue #4 or later):
   ```csharp
   public class ImportedMaterialPositionProvider : IMaterialPositionProvider
   {
       public IReadOnlyList<MaterialPosition> GenerateMaterialPositions(
           MaterialGenerationContext context)
       {
           // Return only authoritative imported positions
           var sessions = _importService.GetAllSessions();
           var normalized = sessions.SelectMany(s => _normalizer.NormalizeSession(s));
           return normalized.Where(p => p.IsAuthoritative).Select(p => p.Position).ToList();
       }
   }
   ```

2. **Merge Logic** (Issue #5 or later):
   - Detect duplicates across sources
   - Handle conflicts (CAD import vs. pressure-loss proposals)
   - User-facing merge/override UI
   - Mark selected positions as authoritative

## Design Rationale

### Why Raw Import Sessions?

**Problem:**
- Direct import into `MaterialPosition` would require immediate normalization
- Early normalization risks data loss
- Hard to debug what was actually in the CAD export
- Difficult to compare against original data

**Solution:**
- Raw import session preserves everything
- Normalization is a separate, later step
- Original data always available for inspection
- Clear separation between import and domain model

### Why In-Memory Sessions?

Import sessions are **ephemeral staging areas**:
- User imports file
- Reviews import result (rows, warnings, errors)
- Approves/rejects import
- If approved, mapping creates `MaterialPosition` objects
- Session can be discarded or persisted as audit trail

Benefits:
- Fast import without immediate DB/file writes
- Easy to retry failed imports
- Clear distinction between "imported data" and "project data"

### Why Not Immediate Merge?

Immediate merge would create **source-of-truth conflicts**:
- What if CAD export has different quantity than pressure-loss calculation?
- What if same component appears in both schema and CAD import?
- How to handle later re-imports from updated CAD exports?

The raw import layer allows these conflicts to be **resolved explicitly** in future issues.

## Testing

### Test Coverage

- `MaterialImportSessionTests.cs` provides comprehensive coverage:
  - ✓ Basic import creates valid session
  - ✓ All columns are preserved
  - ✓ All row data is preserved correctly
  - ✓ Sessions are stored and retrievable
  - ✓ Sessions can be removed
  - ✓ Non-existent files return failed session
  - ✓ Error and warning detection works

### Test Data

Tests use programmatically-generated Excel files via ClosedXML:
- Header: Bezeichnung, Menge, Einheit, Durchmesser, Bemerkung
- 3 data rows with typical CAD material data
- Tests clean up temporary files automatically

## Dependencies

- **ClosedXML 0.105.0** - Excel file reading/writing
- **System.Text.Json** - Serialization (via existing project infrastructure)

## File Reference

### New Files

- `Services/Import/Models/MaterialImportSession.cs` - Core session model
- `Services/Import/Models/MaterialImportRow.cs` - Row preservation model
- `Services/Import/Models/ImportSessionStatus.cs` - Status enum
- `Services/Import/Models/ImportValidationMessage.cs` - Validation messages
- `Services/Import/IExcelImportProvider.cs` - Provider interface
- `Services/Import/ExcelImportProvider.cs` - ClosedXML implementation
- `Services/Import/IImportSessionService.cs` - Service interface
- `Services/Import/ImportSessionService.cs` - Service implementation
- `Persistence/MaterialImportSessionDto.cs` - Persistence DTOs
- `Tests/MaterialImportSessionTests.cs` - Test suite

### Modified Files

- `Persistence/ProjectDto.cs` - Added `MaterialImportSessions` field

### Related Files (Unchanged)

- `Models/MaterialPosition.cs` - Material domain model (future integration point)
- `Models/MaterialSourceType.cs` - Already has `ImportedFromCad` enum value
- `Services/Material/IMaterialPositionProvider.cs` - Future provider pattern integration

### Normalization Files (Issue #3)

- `Models/CadRowCategory.cs` - Classification enum
- `Models/MaterialMappingStatus.cs` - Mapping quality enum
- `Models/ImportedMaterialPosition.cs` - Normalized position model
- `Services/Import/ICadRowClassifier.cs` - Classification interface
- `Services/Import/CadRowClassifier.cs` - Pattern-based classifier
- `Services/Import/ICadRowMapper.cs` - Mapping interface
- `Services/Import/CadRowMapper.cs` - Field mapper
- `Services/Import/CadImportNormalizer.cs` - Normalization orchestrator
- `Tests/CadRowNormalizationTests.cs` - Comprehensive test suite

## Future Work

### Phase 3: Semantic Mapping (Issue #3 - ✅ Completed)

✅ Implemented row classification and field mapping
✅ Created `ImportedMaterialPosition` model with metadata
✅ Full source traceability and mapping quality assessment
✅ Comprehensive test coverage

See [`CAD_MATERIAL_IMPORT_NORMALIZATION.md`](./CAD_MATERIAL_IMPORT_NORMALIZATION.md) for details.

### Phase 4: Material Provider Integration (Future Issue)

- Implement `ImportedMaterialPositionProvider : IMaterialPositionProvider`
- Integrate with `MaterialauszugService.DefaultProviders`
- Return only authoritative imported positions

### Phase 5: Merge Logic & Conflict Resolution (Future Issue)

- Detect duplicates across providers
- Implement merge strategies
- User-facing conflict resolution UI

### Phase 6: Incremental Updates (Future Issue)

- Compare new imports against previous imports
- Detect what changed in CAD export
- Update only modified materials

---

**Issues:**
- #2 - Implement CAD Excel material import as raw import session ✅ Completed
- #3 - Normalize imported CAD rows into internal material positions ✅ Completed
**Status:** ✅ Both Completed
**Last Updated:** 2026-03-19
