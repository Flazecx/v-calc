# Material Domain Architecture

## Overview

This document describes the material domain model introduced to decouple Materialauszug from the Druckverlust (pressure-loss) calculation system.

## Problem Statement

Previously, the Materialauszug was directly derived from pressure-loss segments, creating tight coupling between:
- Aerodynamic modeling (Druckverlust)
- Material documentation (Materialauszug)
- Future imports (CAD/Excel)
- Manual additions

This coupling prevented the system from handling multiple material sources and made future extensions difficult.

## Solution: Provider-Based Architecture

The new architecture introduces a dedicated material domain with explicit source tracking and a provider-based generation pipeline.

### Core Domain Model

#### MaterialPosition (`Models/MaterialPosition.cs`)

The central domain entity representing a single material position. Key properties:

- **Identity & Source**
  - `Id`: Unique identifier (Guid)
  - `SourceType`: Enum indicating material origin (see MaterialSourceType)
  - `SourceReference`: Optional reference to source entity

- **Classification**
  - `Category`: Material category (e.g., "Gerät", "Kanal")
  - `SubCategory`: Optional finer classification
  - `Designation`: Human-readable description

- **Quantity**
  - `Quantity`: Numeric amount
  - `Unit`: Unit of measurement (e.g., "Stk.", "m", "m²")
  - `DimensionText`: Optional dimension specification (e.g., "Ø 250 mm")

- **Metadata**
  - `Medium`: Air medium (Zuluft, Abluft, etc.)
  - `Manufacturer`: Optional manufacturer name
  - `TypeCode`: Optional type/model code
  - `ArticleNumber`: Optional article number
  - `Remarks`: Additional notes
  - `AnlageId`: Plant/installation identifier
  - `RoomId`: Optional room association

- **Helper Properties**
  - `IsImported`: True if from CAD/Excel import
  - `IsManual`: True if manually added
  - `IsAutoDerived`: True if derived from schema/pressure-loss/registry

#### MaterialSourceType (`Models/MaterialSourceType.cs`)

Enum defining the provenance of material positions:

- `DerivedFromSchema`: From schema apparatus/devices
- `DerivedFromPressureLoss`: Proposed from pressure-loss calculations (PROPOSAL ONLY)
- `DerivedFromPlantRegistry`: From plant component registry
- `ImportedFromCad`: From CAD material list import (future)
- `ImportedFromExcel`: From Excel import (future)
- `Manual`: Manually added by user (future)

**Important**: Pressure-loss-derived materials are now explicitly marked as PROPOSALS, not the single source of truth.

### Provider Infrastructure

#### IMaterialPositionProvider (`Services/Material/IMaterialPositionProvider.cs`)

Interface for material providers:

```csharp
public interface IMaterialPositionProvider
{
    IReadOnlyList<MaterialPosition> GenerateMaterialPositions(MaterialGenerationContext context);
}
```

#### MaterialGenerationContext

Context record passed to providers:

```csharp
public sealed record MaterialGenerationContext(
    SchemaViewModel Schema,
    string? AnlageId,
    string? AnlageName
);
```

### Implemented Providers

#### SchemaMaterialProvider (`Services/Material/SchemaMaterialProvider.cs`)

Generates material positions from schema apparatus (devices).

**Source**: `SchemaViewModel.Devices`

**Output**: Device positions grouped by (Type, Medium)
- Category: "Gerät"
- SubCategory: Medium (Zuluft, Abluft)
- Quantity: Count of devices
- Unit: "Stk." (pieces)
- Remarks: Device names

#### PressureLossMaterialProposalProvider (`Services/Material/PressureLossMaterialProposalProvider.cs`)

Generates material position PROPOSALS from pressure-loss calculation data.

**Source**: `DuctLoss.SupplySegments` + `DuctLoss.ExhaustSegments`

**Output**:
1. Duct segments grouped by (Material, IsRound, Diameter/Width/Height)
   - Category: "Kanal"
   - SubCategory: Material name
   - Quantity: Total length (m)
   - Remarks: Total surface area

2. Total duct surface aggregate
   - Category: "Kanal"
   - SubCategory: "Gesamt"
   - Designation: "Kanaloberfläche gesamt"
   - Quantity: Total area (m²)

**Critical Note**: These are marked as `DerivedFromPressureLoss`, making it explicit that they are proposals, not definitive material requirements.

#### PlantRegistryMaterialProvider (`Services/Material/PlantRegistryMaterialProvider.cs`)

**Status**: STUB for future implementation

Will generate materials from plant component registry (outlets, dampers, sensors, etc.) when implemented.

### MaterialauszugService Refactoring

The service now uses the provider-based architecture internally while maintaining backward compatibility.

#### Generation Pipeline

```
MaterialGenerationContext
        ↓
DefaultProviders (SchemaMaterialProvider, PressureLossMaterialProposalProvider, PlantRegistryMaterialProvider)
        ↓
GenerateMaterialPositions() → List<MaterialPosition>
        ↓
ConvertPositionsToItems() → List<MaterialauszugItem>
        ↓
MaterialauszugSnapshot
```

#### Backward Compatibility

The existing `MaterialauszugItem` and `MaterialauszugSnapshot` records are maintained:

```csharp
public sealed record MaterialauszugItem(
    int Pos,
    string Kategorie,
    string Bezeichnung,
    double Menge,
    string Einheit,
    string? Bemerkung
);

public sealed record MaterialauszugSnapshot(
    string AnlageName,
    IReadOnlyList<MaterialauszugItem> Items
);
```

All existing exports (Excel, CSV, PDF) continue to work without modification because they consume these snapshot types.

## Benefits of New Architecture

### 1. Source Separation
- Material positions explicitly track their origin
- Pressure-loss data is now a proposal source, not master data
- Schema, registry, imports, and manual additions are distinct

### 2. Extensibility
- New providers can be added without modifying existing code
- Future CAD/Excel imports plug into the same infrastructure
- Manual material additions fit naturally into the model

### 3. Provenance Tracking
- Every material position knows where it came from
- Foundation for merge logic and conflict resolution
- Enables source-aware filtering and reporting

### 4. Maintainability
- Clear separation of concerns
- Provider logic is isolated and testable
- Conversion layer preserves existing functionality

### 5. Future-Ready
- Prepared for CAD material list imports
- Ready for manual material entry UI
- Foundation for component templates
- Supports multi-source merge strategies

## Integration Points

### Report Generation
- **ReportContext**: Contains `IReadOnlyList<MaterialauszugSnapshot>`
- **MigraDocReportComposer**: Consumes snapshots unchanged
- **PDF output**: No modifications required

### Excel/CSV Export
- **ExcelExportService**: Uses `MaterialauszugSnapshot` format
- **Export methods**: No modifications required

### MainViewModel
- **ExportMaterialauszugCommand**: Calls `MaterialauszugService.Build()`
- **Interface**: Unchanged

## Migration Notes

### What Changed
- MaterialauszugService now uses provider architecture internally
- Material generation goes through MaterialPosition domain model
- Source tracking is explicit via MaterialSourceType

### What Stayed the Same
- MaterialauszugItem and MaterialauszugSnapshot public API
- All report and export functionality
- User-facing behavior

### What's Ready for Future
- CAD import provider (just implement IMaterialPositionProvider)
- Excel import provider (just implement IMaterialPositionProvider)
- Manual additions (just implement IMaterialPositionProvider)
- Component template provider (extend PlantRegistryMaterialProvider)

## Testing Considerations

The refactoring maintains existing behavior by design. To verify:

1. **Build**: Ensure solution compiles ✓
2. **Export**: Generate Excel/CSV material exports
3. **Report**: Generate PDF reports with Materialauszug section
4. **Content**: Verify material lists match previous behavior
5. **Source Tracking**: Verify MaterialPosition.SourceType is set correctly

## Future Work

### Phase 2: CAD/Excel Import
- Implement import parsing logic
- Create ImportedMaterialProvider
- Add import UI workflow
- Handle imported material merging

### Phase 3: Manual Additions
- Add manual material entry UI
- Implement ManualMaterialProvider
- Store manual entries in project data

### Phase 4: Merge Logic
- Detect duplicate positions from different sources
- Implement conflict resolution strategies
- Add user-facing merge/override UI

### Phase 5: Component Templates
- Implement PlantRegistryMaterialProvider fully
- Extract materials from component library
- Support template-based material generation

## File Reference

### New Files
- `Models/MaterialPosition.cs` - Core domain model
- `Models/MaterialSourceType.cs` - Source provenance enum
- `Services/Material/IMaterialPositionProvider.cs` - Provider interface
- `Services/Material/SchemaMaterialProvider.cs` - Schema device provider
- `Services/Material/PressureLossMaterialProposalProvider.cs` - Duct proposal provider
- `Services/Material/PlantRegistryMaterialProvider.cs` - Registry provider stub

### Modified Files
- `Services/MaterialauszugService.cs` - Refactored to use providers

### Unchanged Integration Points
- `ViewModels/Reporting/ReportContext.cs`
- `Services/ExcelExportService.cs`
- `ViewModels/Reporting/MigraDocReportComposer.cs`
- `ViewModels/MainViewModel.cs`

---

**Last Updated**: 2026-03-19
**Issue**: #1 - Decouple Materialauszug from Druckverlust
