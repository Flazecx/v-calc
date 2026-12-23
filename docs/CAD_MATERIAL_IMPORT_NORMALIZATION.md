# CAD Material Import Normalization Architecture

## Overview

This document describes the normalization layer for CAD material imports. The normalization pipeline transforms raw CAD Excel import rows into classified, mapped `ImportedMaterialPosition` objects with full source traceability and mapping quality assessment.

This builds on Issue #2 (raw import sessions) and integrates with Issue #1 (material domain model).

## Architecture

### Design Principles

1. **Classify First, Map Second**: Determine row type before mapping to material fields
2. **Preserve Traceability**: Maintain full linkage to source session and row
3. **Assess Quality**: Track mapping confidence and completeness
4. **Fail Safely**: Preserve unclear/unmapped rows for manual review
5. **Non-Destructive**: Imported positions remain separate from authoritative materials

### Component Structure

```
Models/
├── CadRowCategory.cs                # Classification enum
├── MaterialMappingStatus.cs         # Mapping quality enum
└── ImportedMaterialPosition.cs      # Normalized position with metadata

Services/Import/
├── ICadRowClassifier.cs             # Classification interface
├── CadRowClassifier.cs              # Pattern-based classifier
├── ICadRowMapper.cs                 # Mapping interface
├── CadRowMapper.cs                  # Field mapper
├── ICadImportNormalizer.cs          # Orchestration interface
├── CadImportNormalizer.cs           # Normalization orchestrator
└── ImportSessionService.cs          # Extended with NormalizeSession()
```

## Core Models

### CadRowCategory (enum)

Normalized classification for imported CAD rows:

```csharp
public enum CadRowCategory
{
    DuctRound,              // Circular ventilation ducts
    DuctRectangular,        // Rectangular ventilation ducts
    FittingRound,           // Round duct fittings (elbows, reducers)
    FittingRectangular,     // Rectangular duct fittings
    Silencer,               // Sound attenuators
    FlexibleConnector,      // Flexible ducts, textile ducts
    Grille,                 // Air grilles, diffusers
    Damper,                 // Fire/control/backdraft dampers
    DeviceComponent,        // Major equipment (fans, filters, AHUs)
    Accessory,              // Supports, brackets, insulation
    WeatherLouvre,          // External air intake/exhaust protection
    Unknown                 // Unclassifiable
}
```

**Classification Priority:**
1. Device components (fans, filters, AHUs)
2. Specialized components (silencers, dampers, grilles, louvres)
3. Flexible connectors
4. Ducts and fittings (shape-dependent)
5. Accessories
6. Unknown fallback

### MaterialMappingStatus (enum)

Indicates mapping quality/confidence:

```csharp
public enum MaterialMappingStatus
{
    Mapped,             // All key fields populated, high confidence
    PartiallyMapped,    // Some fields missing, medium confidence
    NeedsReview,        // Classification uncertain, manual review recommended
    Unmapped            // Could not map meaningfully
}
```

**Status Assessment:**
- **Mapped**: Complete data + manufacturer/article info
- **PartiallyMapped**: 1 missing field or complete data without detail
- **NeedsReview**: 2 missing fields or Unknown category
- **Unmapped**: 3+ missing fields

### ImportedMaterialPosition (record)

Wraps `MaterialPosition` with import-specific metadata:

```csharp
public sealed record ImportedMaterialPosition
{
    public required MaterialPosition Position { get; init; }
    public required Guid ImportSessionId { get; init; }
    public required int SourceRowNumber { get; init; }
    public required CadRowCategory CadCategory { get; init; }
    public required MaterialMappingStatus MappingStatus { get; init; }
    public string? MappingNotes { get; init; }
    public bool IsAuthoritative { get; init; } = false;
}
```

**Key Properties:**
- `Position`: The normalized `MaterialPosition` with all standard fields
- `ImportSessionId`: Links back to `MaterialImportSession.Id`
- `SourceRowNumber`: Links back to `MaterialImportRow.RowNumber`
- `CadCategory`: The classified category from normalization
- `MappingStatus`: Quality assessment
- `MappingNotes`: Issues encountered (e.g., "Missing manufacturer data")
- `IsAuthoritative`: Default `false` - imported positions are non-authoritative

## Classification Pipeline

### ICadRowClassifier

```csharp
public interface ICadRowClassifier
{
    CadRowCategory Classify(MaterialImportRow row, IReadOnlyList<string> columnNames);
}
```

### CadRowClassifier Implementation

Pattern-based classification using:
- **Designation keywords**: "kanal", "bogen", "ventilator", "schalldämpfer", etc.
- **Category fields**: Explicit category column values
- **Dimension patterns**: Round (Ø, DN, single number) vs. rectangular (×, x, width×height)
- **Remarks**: Additional context for classification

**Classification Logic:**

```
1. Check for device keywords → DeviceComponent
2. Check for silencer keywords → Silencer
3. Check for damper keywords → Damper
4. Check for grille keywords → Grille
5. Check for weather louvre keywords → WeatherLouvre
6. Check for flexible connector keywords → FlexibleConnector
7. Check for duct/fitting keywords:
   - If duct keywords + round dimension → DuctRound
   - If duct keywords + rectangular dimension → DuctRectangular
   - If fitting keywords + round dimension → FittingRound
   - If fitting keywords + rectangular dimension → FittingRectangular
8. Check for accessory keywords → Accessory
9. If dimension present but unclear → guess shape-based category
10. Fallback → Unknown
```

**Keyword Examples:**
- **Ducts**: "kanal", "duct", "rohr", "leitung", "wickelfalz"
- **Fittings**: "bogen", "elbow", "reduktion", "t-stück", "abzweig", "winkel"
- **Silencers**: "schalldämpfer", "silencer", "akustik"
- **Dampers**: "brandschutzklappe", "fire damper", "klappe", "regelklappe"
- **Grilles**: "gitter", "grille", "diffusor", "auslass", "luftdurchlass"
- **Devices**: "ventilator", "lüfter", "filter", "wärmetauscher", "ahu"

## Mapping Pipeline

### ICadRowMapper

```csharp
public interface ICadRowMapper
{
    ImportedMaterialPosition MapToMaterialPosition(
        MaterialImportRow row,
        Guid sessionId,
        CadRowCategory category,
        string? anlageId = null);
}
```

### CadRowMapper Implementation

Maps raw row fields to `MaterialPosition` properties:

**Column Name Variants:**
The mapper tries multiple column name variants (German/English):
- Designation: "Bezeichnung", "Designation", "Description", "Name"
- Quantity: "Menge", "Quantity", "Anzahl", "Amount"
- Unit: "Einheit", "Unit", "Maßeinheit"
- Dimension: "Durchmesser", "Dimension", "Abmessung", "Größe"
- Manufacturer: "Hersteller", "Manufacturer", "Fabrikat"
- Article: "Artikelnummer", "Article Number", "Part Number"

**Mapping Rules:**

1. **Quantity**: Parse German (comma) and English (dot) decimal formats
   - Missing → default to 1.0

2. **Unit**: Use explicit value if present
   - Missing → infer from category (ducts: "m", fittings: "Stk.", etc.)

3. **Designation**: Use explicit value if present
   - Missing → build from category + dimension (e.g., "Lüftungskanal rund Ø 250 mm")

4. **Category/SubCategory**:
   - Category: Map `CadRowCategory` to German category (e.g., DuctRound → "Kanal")
   - SubCategory: Use explicit subcategory or fallback to medium

5. **Source Reference**: Format as `{sessionId:N}:{rowNumber}`
   - Example: `"12345678123412341234123456789abc:42"`

6. **Remarks**: Combine original remarks + original category context

**Mapping Status Assessment:**

```csharp
Missing Fields Count:
- designation (if empty)
- quantity (if empty)
- unit (if not inferred)
- dimension (if category needs it)

Status:
- Unknown category: NeedsReview or Unmapped
- 0 missing + detail (manufacturer/article): Mapped
- 0 missing, no detail: PartiallyMapped
- 1 missing: PartiallyMapped
- 2 missing: NeedsReview
- 3+ missing: Unmapped
```

**Mapping Notes Examples:**
- "Kategorie konnte nicht eindeutig klassifiziert werden"
- "Bezeichnung fehlt oder ist leer"
- "Menge fehlt (Standard: 1 angenommen)"
- "Abmessung fehlt"

## Normalization Orchestration

### ICadImportNormalizer

```csharp
public interface ICadImportNormalizer
{
    IReadOnlyList<ImportedMaterialPosition> NormalizeSession(MaterialImportSession session);
}
```

### CadImportNormalizer Implementation

Orchestrates classification and mapping:

```csharp
foreach (var row in session.Rows)
{
    try
    {
        // Step 1: Classify
        var category = _classifier.Classify(row, session.ColumnNames);

        // Step 2: Map
        var position = _mapper.MapToMaterialPosition(row, session.Id, category, session.AnlageId);

        positions.Add(position);
    }
    catch (Exception ex)
    {
        // Create fallback position to preserve row
        var fallbackPosition = CreateFallbackPosition(row, session, ex);
        positions.Add(fallbackPosition);
    }
}
```

**Fallback Handling:**
If normalization fails for a row, a minimal `ImportedMaterialPosition` is created:
- Category: "Fehler"
- Designation: "Fehler beim Normalisieren von Zeile {rowNumber}"
- MappingStatus: Unmapped
- MappingNotes: Exception details

This ensures **no rows are silently dropped**.

## Integration with ImportSessionService

### Extended Interface

```csharp
public interface IImportSessionService
{
    // ... existing methods ...

    IReadOnlyList<ImportedMaterialPosition> NormalizeSession(Guid sessionId);
}
```

### Usage

```csharp
var importService = new ImportSessionService();

// Step 1: Import raw CAD Excel
var session = await importService.ImportCadExcelAsync("material_export.xlsx");

// Step 2: Normalize the session
var positions = importService.NormalizeSession(session.Id);

// Step 3: Review positions
foreach (var pos in positions)
{
    Console.WriteLine($"[{pos.CadCategory}] {pos.Position.Designation}");
    Console.WriteLine($"  Quantity: {pos.Position.Quantity} {pos.Position.Unit}");
    Console.WriteLine($"  Status: {pos.MappingStatus}");
    if (pos.MappingNotes != null)
    {
        Console.WriteLine($"  Notes: {pos.MappingNotes}");
    }
    Console.WriteLine($"  Source: Row {pos.SourceRowNumber} in session {pos.ImportSessionId:N}");
    Console.WriteLine();
}
```

## Source Traceability

Every `ImportedMaterialPosition` maintains full traceability:

```
MaterialImportSession (Guid: session.Id)
  └─ MaterialImportRow (rowNumber: 42)
       └─ ImportedMaterialPosition
            ├─ ImportSessionId: session.Id
            ├─ SourceRowNumber: 42
            └─ Position.SourceReference: "{sessionId:N}:42"
```

**Traceability Benefits:**
- Identify source for any normalized position
- Re-inspect original row data
- Track which import session contributed which materials
- Audit trail for imported data

## Mapping Quality Examples

### Example 1: Fully Mapped Duct

**Input Row:**
```
Bezeichnung: Lüftungskanal rund
Menge: 10.5
Einheit: m
Durchmesser: Ø 250 mm
Hersteller: Hersteller C
Artikelnummer: ART-250
Bemerkung: Zuluft
```

**Output:**
- Category: `DuctRound`
- MappingStatus: `Mapped`
- Position.Designation: "Lüftungskanal rund"
- Position.Quantity: 10.5 m
- Position.DimensionText: "Ø 250 mm"
- Position.Manufacturer: "Hersteller C"
- Position.ArticleNumber: "ART-250"

### Example 2: Partially Mapped Fitting

**Input Row:**
```
Bezeichnung: Bogen 90°
Menge: 4
Durchmesser: Ø 200 mm
```

**Output:**
- Category: `FittingRound`
- MappingStatus: `PartiallyMapped`
- MappingNotes: null (unit inferred, no critical missing fields)
- Position.Unit: "Stk." (inferred)

### Example 3: Needs Review

**Input Row:**
```
Bezeichnung: Spezialformstück
Menge: 1
```

**Output:**
- Category: `FittingRound` (guessed from "formstück")
- MappingStatus: `NeedsReview`
- MappingNotes: "Abmessung fehlt"
- Position.Unit: "Stk." (inferred)

### Example 4: Unknown Category

**Input Row:**
```
Bezeichnung: Sonstige Komponente
Menge: 3
Bemerkung: Klären
```

**Output:**
- Category: `Unknown`
- MappingStatus: `NeedsReview`
- MappingNotes: "Kategorie konnte nicht eindeutig klassifiziert werden"
- Position.Category: "Sonstiges"

## Separation from Authoritative Materials

**Critical Design Principle:**

`ImportedMaterialPosition` objects remain **non-authoritative** by default:

```csharp
public bool IsAuthoritative { get; init; } = false;
```

**Why?**
- Imported positions are **proposals**, not single source of truth
- May conflict with schema-derived materials or pressure-loss calculations
- Require user review/approval before becoming authoritative
- Enable explicit merge logic (future issue)

**Future Integration:**

Phase 1 (this issue): Normalization ✅
- Raw session → ImportedMaterialPosition
- Classification + mapping + traceability
- Mapping status assessment

Phase 2 (future issue): Material Provider
- Implement `ImportedMaterialPositionProvider : IMaterialPositionProvider`
- Integrate with `MaterialauszugService`
- Filter: only authoritative positions

Phase 3 (future issue): Merge Logic
- Compare imported vs. existing materials
- Detect duplicates
- User-facing merge/override UI
- Mark selected positions as authoritative

## Testing

### Test Coverage

`CadRowNormalizationTests.cs` provides comprehensive coverage:

**Classification Tests (12 tests):**
- ✓ DuctRound (round dimension)
- ✓ DuctRectangular (rectangular dimension)
- ✓ FittingRound (elbow with round dimension)
- ✓ FittingRectangular (T-piece with rectangular dimension)
- ✓ Silencer
- ✓ Damper
- ✓ Grille
- ✓ FlexibleConnector
- ✓ DeviceComponent (fan)
- ✓ Accessory
- ✓ WeatherLouvre

**Mapping Tests (10 tests):**
- ✓ Basic duct row maps correctly
- ✓ Missing quantity defaults to 1
- ✓ Missing designation builds from category
- ✓ Missing unit infers from category
- ✓ German decimal format parses correctly
- ✓ Full details → Mapped status
- ✓ Partial data → PartiallyMapped status
- ✓ Unknown category → NeedsReview status
- ✓ Source reference format is correct

**Integration Tests (3 tests):**
- ✓ Full session normalizes all rows
- ✓ Row numbers are preserved
- ✓ ImportSessionService.NormalizeSession works end-to-end

### Manual Test Plan

#### Test 1: Normalize the Provided Import

1. Import a CAD Excel file with mixed row types
2. Call `NormalizeSession(sessionId)`
3. Verify:
   - All rows are normalized (no silent drops)
   - Positions have `CadCategory` assigned
   - Positions have `MappingStatus` populated
   - Source linkage is intact (`ImportSessionId`, `SourceRowNumber`)

#### Test 2: Mixed Row Types

1. Import Excel with ducts, fittings, and devices
2. Normalize the session
3. Verify:
   - Ducts classified as DuctRound/DuctRectangular
   - Fittings classified as FittingRound/FittingRectangular
   - Devices classified as DeviceComponent
   - Unknown rows retained with Unknown category

#### Test 3: Traceability

1. Normalize a session
2. Pick a random normalized position
3. Use `ImportSessionId` and `SourceRowNumber` to retrieve original row
4. Verify:
   - Original row data matches normalized designation/quantity
   - Source reference format is `{sessionId:N}:{rowNumber}`

#### Test 4: Mapping Status Distribution

1. Create Excel with:
   - Complete rows (all fields)
   - Partial rows (some fields missing)
   - Minimal rows (only designation)
2. Normalize and verify status distribution:
   - Complete → Mapped or PartiallyMapped
   - Partial → PartiallyMapped or NeedsReview
   - Minimal → NeedsReview or Unmapped

## Design Rationale

### Why Two-Step Normalization (Classify + Map)?

**Problem:**
Mapping CAD rows directly to `MaterialPosition` is ambiguous without knowing the component type.

**Solution:**
1. **Classify**: Determine what the row represents
2. **Map**: Use classification to inform field mapping

**Benefits:**
- Explicit classification makes debugging easier
- Different categories can have different mapping rules
- Future: User can override classification before mapping

### Why Composition (ImportedMaterialPosition wraps MaterialPosition)?

**Problem:**
`MaterialPosition` is sealed (cannot inherit).

**Solution:**
Use composition: `ImportedMaterialPosition.Position` holds the `MaterialPosition`.

**Benefits:**
- Respects existing sealed design
- Separates domain model (`MaterialPosition`) from import metadata
- Clear distinction: `Position` is the material, metadata is the import context

### Why Keep Non-Authoritative by Default?

**Problem:**
Imported CAD data may conflict with existing materials.

**Solution:**
Mark all imported positions as `IsAuthoritative = false` until user approves.

**Benefits:**
- Prevents automatic overwrite of existing data
- Enables explicit merge workflows
- Clear separation of "imported proposals" vs. "approved materials"

### Why Preserve Unmapped/Unknown Rows?

**Problem:**
Dropping unclear rows loses data and creates "silent failures".

**Solution:**
Retain all rows with `Unknown` category and `Unmapped` status.

**Benefits:**
- Full audit trail
- User can manually review/classify unclear rows
- No data loss

## Future Work

### Phase 2: Imported Material Position Provider

Implement `IMaterialPositionProvider` for imported materials:

```csharp
public class ImportedMaterialPositionProvider : IMaterialPositionProvider
{
    public IReadOnlyList<MaterialPosition> GenerateMaterialPositions(MaterialGenerationContext context)
    {
        var sessions = _importService.GetAllSessions();
        var allPositions = new List<MaterialPosition>();

        foreach (var session in sessions)
        {
            var imported = _normalizer.NormalizeSession(session);
            var authoritative = imported.Where(p => p.IsAuthoritative);
            allPositions.AddRange(authoritative.Select(p => p.Position));
        }

        return allPositions;
    }
}
```

### Phase 3: Classification Overrides

Allow users to manually override classification:

```csharp
public interface ICadImportNormalizer
{
    // Existing method
    IReadOnlyList<ImportedMaterialPosition> NormalizeSession(MaterialImportSession session);

    // New method for manual override
    ImportedMaterialPosition ReclassifyAndRemap(
        MaterialImportRow row,
        Guid sessionId,
        CadRowCategory manualCategory);
}
```

### Phase 4: Merge Logic & Conflict Resolution

Detect duplicates and resolve conflicts:

```csharp
public interface IMaterialMergeStrategy
{
    IReadOnlyList<MaterialPosition> MergePositions(
        IReadOnlyList<ImportedMaterialPosition> imported,
        IReadOnlyList<MaterialPosition> existing);
}
```

Possible strategies:
- **Import Wins**: Imported position overrides existing
- **Existing Wins**: Keep existing, ignore imported
- **Manual Review**: Flag conflicts for user decision
- **Aggregate**: Sum quantities if same designation+dimension

### Phase 5: Persistent Normalized Positions

Store normalized positions in project:

```csharp
public class ProjectDto
{
    // Existing fields...

    public List<MaterialImportSessionDto> MaterialImportSessions { get; set; } = new();
    public List<ImportedMaterialPositionDto> ImportedMaterialPositions { get; set; } = new(); // NEW
}
```

---

**Issue:** #3 - Normalize imported CAD rows into internal material positions
**Status:** ✅ Completed
**Last Updated:** 2026-03-19
