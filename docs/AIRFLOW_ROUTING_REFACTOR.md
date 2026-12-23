# Airflow Routing Refactor: Per-System Design Airflow as Single Source of Truth

## Summary

This refactor makes `AnlageViewModel.DesignVdot_m3h` the authoritative source for airflow throughout the application, eliminating competing sources and ensuring consistent behavior across schema calculations and report generation.

## Problem Statement

The application had multiple competing sources for airflow values:
- **Manual global airflow**: `AnlagenInfoViewModel.Volumenstrom_m3h_Parsed` (user input)
- **Per-Anlage design airflow**: `AnlageViewModel.DesignVdot_m3h` (calculated from rooms)
- **Schema runtime airflow**: `SchemaViewModel.Volumenstrom_m3h` (used in calculations)
- **Report airflow**: Value shown in PDF reports

This created silent divergence where:
- Schema calculations used per-Anlage design airflow
- Reports used the global manual airflow
- Multi-Anlage projects showed incorrect airflow in reports

## Solution

### Single Source of Truth

**Primary Source**: `AnlageViewModel.DesignVdot_m3h`
- Calculated as: `TotalVdot_m3h × Gleichzeitigkeit`
- `TotalVdot_m3h` = sum of assigned rooms' required airflow
- Updated automatically when:
  - Room assignments change
  - Room airflow requirements change
  - Simultaneity factor changes

**Fallback**: `AnlagenInfoViewModel.Volumenstrom_m3h_Parsed`
- Used only when `DesignVdot_m3h` is zero (no rooms assigned)
- Preserved for backward compatibility with legacy projects

### Implementation

#### 1. Schema Airflow Routing (Already Correct)

**Location**: `MainViewModel.cs` lines 933-938

```csharp
// Use per-anlage design volume flow; fall back to global input if no rooms assigned
var anlage = Anlagenauslegung.SelectedAnlage;
var vdot = (anlage != null && anlage.DesignVdot_m3h > 0)
    ? anlage.DesignVdot_m3h
    : AnlagenInfo.Volumenstrom_m3h_Parsed;
Schema.Volumenstrom_m3h = vdot;
```

**Behavior**:
- Schema calculations already used per-Anlage design airflow
- Automatically updates when switching between Anlagen
- Falls back to global manual input only when necessary

#### 2. Report Airflow Routing (Fixed)

**Location**: `ReportContextFactory.cs` lines 154-167

**Before**:
```csharp
Volumenstrom_m3h: projectInfo.Volumenstrom_m3h_Parsed,
```

**After**:
```csharp
// Use per-Anlage design airflow; fall back to global input if no rooms assigned
var volumenstrom = (anlage.Anlage.DesignVdot_m3h > 0)
    ? anlage.Anlage.DesignVdot_m3h
    : projectInfo.Volumenstrom_m3h_Parsed;

// ... in ReportContext constructor:
Volumenstrom_m3h: volumenstrom,
```

**Behavior**:
- Reports now use the same logic as schema calculations
- Each Anlage's report shows its own calculated design airflow
- Consistent with schema calculations and pressure loss analysis

## Data Flow

```
┌────────────────────────────────────────────────────────┐
│  Room-Based Calculation (Per-Anlage)                   │
├────────────────────────────────────────────────────────┤
│                                                         │
│  RoomRowViewModel.VdotRequired_m3h                     │
│    ↓ (sum for assigned rooms)                          │
│  AnlageViewModel.TotalVdot_m3h                         │
│    ↓ (× Gleichzeitigkeit)                              │
│  AnlageViewModel.DesignVdot_m3h  ← SINGLE SOURCE       │
│                                                         │
└─────────────────┬──────────────────────────────────────┘
                  │
                  ├──→ SchemaViewModel.Volumenstrom_m3h
                  │    (schema calculations, pressure, sound, energy)
                  │
                  └──→ ReportContext.Volumenstrom_m3h
                       (PDF reports, material lists)

                  ↓ (if DesignVdot_m3h == 0)

┌────────────────────────────────────────────────────────┐
│  Legacy Fallback (Global Manual Input)                 │
├────────────────────────────────────────────────────────┤
│                                                         │
│  AnlagenInfoViewModel.Volumenstrom_m3h                 │
│    ↓ (parsing)                                         │
│  AnlagenInfoViewModel.Volumenstrom_m3h_Parsed          │
│    • Used ONLY when DesignVdot_m3h is zero             │
│    • Preserved for legacy projects                     │
│    • Not actively managed by users in room-based flow  │
│                                                         │
└────────────────────────────────────────────────────────┘
```

## Backward Compatibility

### Legacy Project Loading

**Preserved Fields**:
- `ProjectDto.Volumenstrom_m3h_text`: Still loaded from old projects
- `AnlagenInfoViewModel.Volumenstrom_m3h_Parsed`: Still calculated and available

**Behavior**:
- Old projects without room assignments: Continue to use global manual airflow
- Old projects with room assignments: Automatically use per-Anlage design airflow
- No breaking changes to project file format

### Edge Cases

1. **No rooms assigned to Anlage**
   - `DesignVdot_m3h` = 0
   - Falls back to `Volumenstrom_m3h_Parsed`
   - Same behavior as before

2. **Rooms assigned but zero airflow**
   - `DesignVdot_m3h` = 0
   - Falls back to `Volumenstrom_m3h_Parsed`
   - Prevents division by zero / invalid calculations

3. **Multiple Anlagen with different rooms**
   - Each Anlage has independent `DesignVdot_m3h`
   - Switching between Anlagen updates schema airflow
   - Reports show correct per-Anlage airflow

## Testing

### Automated Tests

**Location**: `ReportContextFactoryTests.cs`

Added 6 comprehensive tests:

1. **CreateForAnlage_WithAssignedRooms_UsesPerAnlageDesignVdot**
   - Verifies report uses per-Anlage design airflow instead of global
   - Ensures global manual airflow is ignored when rooms are assigned

2. **CreateForAnlage_TwoAnlagenWithDifferentRooms_HaveDifferentVolumeFlows**
   - Verifies each Anlage has independent airflow calculation
   - Ensures reports for different Anlagen show different values

3. **CreateForAnlage_WithSimultaneityFactor_AppliesItToDesignVdot**
   - Verifies simultaneity factor is correctly applied
   - Ensures `DesignVdot_m3h = TotalVdot_m3h × Gleichzeitigkeit`

4. **CreateForAnlage_NoAssignedRooms_FallsBackToGlobalVolumenstrom**
   - Verifies legacy fallback behavior
   - Ensures backward compatibility

5. **CreateForAnlage_ZeroDesignVdot_FallsBackToGlobalVolumenstrom**
   - Verifies fallback when rooms exist but have zero airflow
   - Prevents invalid calculations

6. **Existing tests**: All previous tests continue to pass

### Manual Validation

To manually verify the fix:

1. Create 2 Anlagen with different room assignments
2. Assign different rooms to each Anlage
3. Set different simultaneity factors
4. Verify:
   - Each Anlage shows different `DesignVdot_m3h` in the UI
   - Switching between Anlagen updates schema airflow display
   - Generating reports for each Anlage shows correct airflow
   - PDF reports show different airflow values for each Anlage

## Benefits

### Consistency
- Schema calculations and reports now use the same airflow source
- No more silent divergence between runtime and report values
- Predictable behavior across the entire application

### Correctness
- Multi-Anlage projects now show correct per-Anlage airflow
- Reports accurately reflect the design airflow for each system
- Simultaneity factor correctly applied everywhere

### Maintainability
- Single source of truth reduces code complexity
- Clear fallback logic for edge cases
- Explicit documentation of legacy compatibility

## Future Considerations

### Potential UI Changes (Out of Scope)

The global manual airflow input (`AnlagenInfoViewModel.Volumenstrom_m3h`) could be:
- Made read-only to show derived value
- Hidden from UI when rooms are assigned
- Shown only for legacy projects or as a hint

**Not implemented** in this refactor to minimize scope.

### Complete Removal (Not Recommended)

Fully removing `Volumenstrom_m3h_Parsed` would require:
- Migration strategy for all existing projects
- UI changes to remove manual input field
- Handling of projects with no rooms (force room creation?)

**Not recommended** due to backward compatibility concerns.

## References

### Key Files Changed

- `Lueftungstool.Wpf/Factories/ReportContextFactory.cs` (lines 154-167)
- `Lueftungstool.Tests/ReportContextFactoryTests.cs` (added 6 tests)

### Key Files Referenced

- `Lueftungstool.Wpf/ViewModels/AnlageViewModel.cs` (lines 28-34: DesignVdot_m3h calculation)
- `Lueftungstool.Wpf/ViewModels/MainViewModel.cs` (lines 933-938: schema airflow routing)
- `Lueftungstool.Wpf/ViewModels/AnlagenInfoViewModel.cs` (lines 74-86: legacy manual airflow)
- `Lueftungstool.Wpf/ViewModels/SchemaViewModel.cs` (lines 115-121: schema airflow property)

### Related Issues

- Original Issue: "Refactor: Make per-system design airflow the single source of truth"
- Acceptance Criteria: ✅ All met
  - No active runtime path uses manual project-level airflow as authoritative source
  - Schema runtime airflow uses `SelectedAnlage.DesignVdot_m3h`
  - Report airflow uses selected/current Anlage design airflow
  - Legacy project files still load successfully
  - Automated tests cover runtime + report + legacy load behavior
