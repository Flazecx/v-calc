# Manual Material Position Edit Fix

## Problem Summary

Manual material positions could be added via the "Manuelle Position hinzufügen" button in the Material-Tab, but could not be edited afterwards. This made it impossible to correct mistakes or update quantities/specifications after creation.

## Root Cause

The issue had multiple causes:

1. **Immutable Data Model**: `MaterialPosition` is an immutable `record` type with `init`-only properties. Once created, instances cannot be modified directly.

2. **No Edit Command**: `MaterialWorkspaceViewModel` had `AddManualPositionCommand` and `RemoveManualPositionCommand`, but no `EditManualPositionCommand`.

3. **One-way Dialog**: `ManualMaterialEntryDialog` and `ManualMaterialEntryViewModel` were designed only for creating new positions, not for editing existing ones.

4. **Missing UI Button**: The DataGrid in `MaterialWorkspaceView.xaml` only had a "Löschen" (Delete) button, no "Bearbeiten" (Edit) button.

## Solution Architecture

The solution follows the immutable record pattern correctly: instead of trying to mutate the `MaterialPosition`, we create a new instance with updated values while preserving the stable `Id`.

### Data Flow

#### Create Flow (Existing)
```
User clicks "Hinzufügen"
  → ManualMaterialEntryViewModel (empty)
  → User fills ManualMaterialEntryData
  → ToMaterialPosition(newId)
  → Add to ManualMaterialPositions collection
```

#### Edit Flow (New)
```
User clicks "Bearbeiten" on existing position
  → ManualMaterialEntryViewModel.LoadExistingPosition(position)
  → FromMaterialPosition(position) → ManualMaterialEntryData
  → User modifies data
  → ToMaterialPosition(existingId)
  → Replace at same index in collection
```

## Implementation Details

### 1. ManualMaterialEntryData.cs

**New Method: `FromMaterialPosition()`**
- Static factory method to create `ManualMaterialEntryData` from `MaterialPosition`
- Infers template type from category/subcategory
- Parses remarks to extract user-provided text (removing auto-generated technical data)

**Enhanced: `ToMaterialPosition()`**
- Added optional `existingId` parameter
- If provided, uses existing ID instead of generating new one
- Preserves ID stability during edit operations

**Helper: `InferTemplateType()`**
- Matches category/subcategory to appropriate `MaterialComponentTemplateType`
- First tries exact match (category + subcategory)
- Falls back to category-only match
- Defaults to `Other` if no match found

**Helper: `ParseRemarksField()`**
- Splits remarks by pipe separator
- Filters out auto-generated technical data (Volumenstrom, Druckverlust, etc.)
- Returns only user-provided remarks

### 2. ManualMaterialEntryViewModel.cs

**New Properties:**
- `ExistingPositionId`: Tracks the ID when editing (null in create mode)
- `IsEditMode`: Computed property returning `ExistingPositionId.HasValue`

**New Method: `LoadExistingPosition()`**
- Accepts existing `MaterialPosition`
- Extracts AnlageId, RoomId, and Id
- Converts position to `ManualMaterialEntryData` via `FromMaterialPosition()`
- Selects appropriate template based on inferred type
- Notifies UI of edit mode

**Updated: `CreateMaterialPosition()`**
- Now passes `ExistingPositionId` to `ToMaterialPosition()`
- In create mode: generates new ID
- In edit mode: preserves existing ID

### 3. MaterialWorkspaceViewModel.cs

**New Command: `EditManualPositionCommand`**
```csharp
[RelayCommand]
private void EditManualPosition(MaterialPosition position)
{
    // Create ViewModel and load existing position
    var entryViewModel = new ManualMaterialEntryViewModel { AnlageId = ... };
    entryViewModel.LoadExistingPosition(position);

    // Show dialog
    var entryDialog = new ManualMaterialEntryDialog { DataContext = entryViewModel };
    var result = entryDialog.ShowDialog();

    // If confirmed and valid, replace in collection
    if (result == true && entryViewModel.IsConfirmed && entryViewModel.Validate())
    {
        var updatedPosition = entryViewModel.CreateMaterialPosition();
        var index = _anlageContent.ManualMaterialPositions.IndexOf(position);
        _anlageContent.ManualMaterialPositions[index] = updatedPosition;
    }
}
```

**Key Points:**
- Uses `IndexOf()` to find position by reference equality
- Replaces at same index (triggers `CollectionChanged` event)
- Preserves stable ID via `ExistingPositionId` mechanism

### 4. MaterialWorkspaceView.xaml

**Updated DataGrid Column:**
```xaml
<DataGridTemplateColumn Header="Aktion" Width="140">
    <DataGridTemplateColumn.CellTemplate>
        <DataTemplate>
            <StackPanel Orientation="Horizontal">
                <Button Content="Bearbeiten"
                        Command="{Binding DataContext.EditManualPositionCommand, ...}"
                        CommandParameter="{Binding}"
                        Margin="0,0,4,0"/>
                <Button Content="Löschen"
                        Command="{Binding DataContext.RemoveManualPositionCommand, ...}"/>
            </StackPanel>
        </DataTemplate>
    </DataGridTemplateColumn.CellTemplate>
</DataGridTemplateColumn>
```

**Changes:**
- Added "Bearbeiten" button before "Löschen"
- Wrapped buttons in horizontal `StackPanel`
- Increased column width from 80 to 140
- Added 4px margin between buttons

## Template Type Inference

The system infers the original template type from the stored position:

| Category | SubCategory | Inferred Template |
|----------|-------------|-------------------|
| Luftauslass | - | AirOutlet |
| Regelklappe | - | Damper |
| Wetterschutzgitter | - | WeatherGrille |
| Schalldämpfer | - | Silencer |
| Brandschutzklappe | - | FireDamper |
| Flexibler Verbinder | - | FlexibleConnector |
| Filter | - | Filter |
| (any other) | - | Other |

This ensures the correct template-specific fields are shown when editing.

## ID Preservation

The stable `Guid` ID is critical for:
- Tracking positions across save/load cycles
- Maintaining references in persistence layer
- Identifying positions uniquely even if designation changes

**Create Mode:**
```csharp
var position = ToMaterialPosition();
// Id = Guid.NewGuid()
```

**Edit Mode:**
```csharp
var position = ToMaterialPosition(existingId: originalPosition.Id);
// Id = originalPosition.Id (preserved)
```

## Testing

Added 5 comprehensive tests in `ManualMaterialEntryTests.cs`:

1. **`FromMaterialPosition_LoadsDataCorrectly`**: Verifies all fields are loaded correctly, including remarks parsing
2. **`FromMaterialPosition_InfersTemplateType`**: Tests template inference for various categories
3. **`LoadExistingPosition_EntersEditMode`**: Verifies edit mode is activated and data populated
4. **`EditMode_PreservesIdOnSave`**: Ensures ID is preserved during edit
5. **`CreateMode_GeneratesNewId`**: Ensures new IDs are generated in create mode

All tests pass during build phase.

## User Workflow

### Adding a Manual Position (Unchanged)
1. User clicks "Manuelle Position hinzufügen"
2. Dialog opens with empty fields
3. User selects template and fills fields
4. User clicks OK
5. Position appears in "Manuelle Positionen" tab

### Editing a Manual Position (New)
1. User navigates to "Manuelle Positionen" tab
2. User clicks "Bearbeiten" button on desired row
3. Dialog opens with existing data pre-filled
4. User modifies fields as needed
5. User clicks OK
6. Position updates in-place in the table
7. Changes persist on project save

### Benefits
- Positions remain editable after creation
- No need to delete and re-create for small changes
- ID remains stable for traceability
- Template inference ensures correct field visibility

## Backward Compatibility

The changes are fully backward compatible:

- **Existing projects**: Manual positions created before this fix have valid IDs and can now be edited
- **Add workflow**: Unchanged, continues to work as before
- **Persistence**: No changes to serialization format
- **API**: `ToMaterialPosition()` maintains default behavior (generates new ID) when `existingId` is not provided

## Integration Points

The edit functionality integrates seamlessly with:

- **Persistence**: IDs preserved across save/load via `ManualMaterialPositionsToDto()` / `RestoreManualMaterialPositions()`
- **Authoritative List**: Edited positions appear correctly in "Autoritative Materialliste" tab
- **PDF Export**: Changes reflected in material extract reports via `ManualMaterialProvider`
- **Collection Change Events**: UI updates automatically via `ObservableCollection<MaterialPosition>`

## Known Limitations

1. **Remarks Parsing**: Technical data auto-appended by `BuildRemarks()` is filtered out during edit. If user manually entered text matching the technical data patterns (e.g., "Volumenstrom: 123"), it will be removed during edit.

2. **Template Inference**: If a position was created with a custom category not matching any template, it defaults to "Other" template. The original template selection is not persisted.

3. **Concurrent Edits**: No locking mechanism. If the same position is edited in multiple places simultaneously (not possible in current UI), last write wins.

## Future Enhancements

Potential improvements (out of scope for this fix):

1. Store original template type in `MaterialPosition.SourceReference` for perfect restoration
2. Add "Edit" button also in "Autoritative Materialliste" tab (currently read-only)
3. Support inline editing directly in DataGrid (more complex UX)
4. Add undo/redo functionality for edit operations
5. Track edit history with timestamps and user information

## Related Files

### Modified
- `Lueftungstool.Wpf/Models/ManualMaterialEntryData.cs`
- `Lueftungstool.Wpf/ViewModels/ManualMaterialEntryViewModel.cs`
- `Lueftungstool.Wpf/ViewModels/MaterialWorkspaceViewModel.cs`
- `Lueftungstool.Wpf/Views/MaterialWorkspaceView.xaml`

### Test Coverage
- `Lueftungstool.Tests/Material/ManualMaterialEntryTests.cs` (5 new tests)

### Referenced (Unchanged)
- `Lueftungstool.Wpf/Models/MaterialPosition.cs` (immutable record)
- `Lueftungstool.Wpf/Models/MaterialComponentTemplateRegistry.cs`
- `Lueftungstool.Wpf/ViewModels/AnlageContentVm.cs` (ManualMaterialPositions collection)
- `Lueftungstool.Wpf/Views/ManualMaterialEntryDialog.xaml`

## Conclusion

This fix completes the manual material position workflow by adding edit capability while respecting the immutable `MaterialPosition` design. The solution is clean, well-tested, and follows existing architectural patterns in the codebase.

The key insight is that immutability doesn't prevent editing—it just requires replacing the old instance with a new one that preserves the stable identifier.
