# Manual Material Position Entry System

## Overview

The manual material position entry system provides a structured, template-based workflow for adding material positions manually to the Materialauszug (bill of materials). This system was implemented as part of Issue #4.

## Architecture

### Component Templates

The system is based on **component templates** that define:
- Display name and category
- Default unit of measurement
- Template-specific field visibility (dimensions, medium, fire rating, etc.)

Available templates (defined in `MaterialComponentTemplateRegistry`):
1. **AirOutlet** (Luftauslass) - Air outlets/diffusers with volume flow and sound fields
2. **Damper** (Regelklappe) - Control dampers with actuation type
3. **WeatherGrille** (Aussengitter) - Weather grilles with installation context
4. **Silencer** (Schalldämpfer) - Silencers with pressure drop and sound attenuation
5. **FireDamper** (Brandschutzklappe) - Fire dampers with fire rating and actuation
6. **FlexibleConnector** (Flexibler Verbinder) - Flexible duct connectors
7. **Filter** (Filter) - Air filters with pressure drop
8. **Other** (Sonstiges) - Generic components with customizable fields

### Key Components

#### Models
- **`MaterialComponentTemplateType`**: Enum of available template types
- **`MaterialComponentTemplate`**: Template definition record
- **`MaterialComponentTemplateRegistry`**: Central registry for all templates
- **`ManualMaterialEntryData`**: Data model for manual entry with template-specific fields
- **`MaterialPosition`**: Domain model with `SourceType.Manual` for manual entries

#### ViewModels
- **`ManualMaterialEntryViewModel`**:
  - Manages template selection
  - Controls field visibility based on selected template
  - Validates input
  - Creates `MaterialPosition` from entry data

#### Views
- **`ManualMaterialEntryDialog`**: WPF dialog with:
  - Template selection ComboBox
  - Dynamic field visibility based on template
  - Common fields (designation, manufacturer, type, quantity)
  - Template-specific fields (dimensions, medium, location, technical parameters)

#### Services
- **`ManualMaterialProvider`**: IMaterialPositionProvider implementation
  - Returns manual positions from AnlageContentVm.ManualMaterialPositions
  - Integrates with MaterialauszugService

#### Storage
- **`AnlageContentVm.ManualMaterialPositions`**: ObservableCollection<MaterialPosition>
- **`MaterialPositionDto`**: Persistence DTO in ProjectDto
- **`AnlageDto.ManualMaterialPositions`**: Per-Anlage manual position storage

## Usage Pattern

### Adding a Manual Material Position

```csharp
// Create and show dialog
var viewModel = new ManualMaterialEntryViewModel
{
    AnlageId = currentAnlageId,
    RoomId = currentRoomId
};

var dialog = new ManualMaterialEntryDialog(viewModel)
{
    Owner = Application.Current.MainWindow
};

if (dialog.ShowDialog() == true)
{
    var position = viewModel.CreateMaterialPosition();
    anlageContentVm.ManualMaterialPositions.Add(position);
}
```

### Generating Materialauszug with Manual Positions

```csharp
// Create manual material provider
var manualProvider = new ManualMaterialProvider(
    anlageContentVm.ManualMaterialPositions
);

// Build material extraction with manual positions
var materialauszug = MaterialauszugService.Build(
    mainViewModel,
    additionalProviders: new[] { manualProvider }
);
```

## Template-Specific Field Examples

### Air Outlet (Luftauslass)
- Designation, Manufacturer, Type, Article Number
- **Dimension**: "Ø 125 mm"
- **Medium**: "Zuluft" / "Abluft"
- **Location**: "Raum 101"
- **Volume Flow**: 150 m³/h
- **Pressure Drop**: 25 Pa
- **Sound Level**: 35.5 dB(A)

### Fire Damper (Brandschutzklappe)
- Designation, Manufacturer, Type, Article Number
- **Dimension**: "300×200 mm"
- **Fire Rating**: free text, e.g. "90 min"
- **Actuation Type**: "Thermisch" / "Elektrisch"
- **Installation Context**: "Wand" / "Decke"

## Persistence

Manual material positions are persisted per-Anlage:

1. **Save**: `AnlageContentVm.ManualMaterialPositionsToDto()` → `AnlageDto.ManualMaterialPositions`
2. **Load**: `AnlageDto.ManualMaterialPositions` → `AnlageContentVm.RestoreManualMaterialPositions()`

Old project files without manual positions field will deserialize cleanly (null → empty collection).

## Source Tracking

All manual positions are tagged with:
- `SourceType = MaterialSourceType.Manual`
- `SourceReference = null` (no external source)
- Helper properties: `IsManual = true`, `IsAutoDerived = false`, `IsImported = false`

## Extensibility

### Adding a New Template

1. Add new value to `MaterialComponentTemplateType` enum
2. Add template definition to `MaterialComponentTemplateRegistry`
3. Define which fields are visible for the template
4. Template-specific validation logic (if needed) in `ManualMaterialEntryViewModel.Validate()`

Example:
```csharp
[MaterialComponentTemplateType.MyNewComponent] = new MaterialComponentTemplate
{
    Type = MaterialComponentTemplateType.MyNewComponent,
    DisplayName = "My Component",
    Category = "Custom Category",
    DefaultUnit = "Stk.",
    HasDimensionFields = true,
    HasMediumField = false,
    // ... configure other field visibility flags
}
```

No changes needed to:
- Dialog XAML (field visibility is data-bound)
- ViewModel (field visibility is template-driven)
- Persistence layer (all fields already supported)

## Testing

Comprehensive test coverage in `ManualMaterialEntryTests`:
- Template registry validation
- Template configuration verification
- MaterialPosition creation from entry data
- ViewModel initialization and template switching
- Field visibility updates
- Input validation rules

## Future Enhancements

Possible future work (out of scope for Issue #4):
- UI integration point (menu item, toolbar button)
- Material position editing dialog
- Manufacturer/article catalog integration
- Bulk import of manual positions
- Material position grouping and filtering in UI
- Integration with CAD import review workflow
