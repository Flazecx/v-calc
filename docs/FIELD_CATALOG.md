# Field Catalog

Central authoritative source for field metadata (labels, units, ownership, editability, and scope).

---

## Purpose

Field definitions were previously scattered across XAML labels, ViewModel properties, DTOs, report
mappings, and runtime derivation logic. This led to repeated labels, conflicting ownership, unclear
editability, and inconsistent report/UI behavior.

The field catalog provides **one place** to record:

- field id
- display label (UI)
- report label (PDF output, falls back to display label)
- unit
- scope (project-wide or per-Anlage)
- source type (manual input, derived, or legacy)
- editability
- visibility (report, UI, or both)
- owner notes (developer reference)

---

## Location

```
Lueftungstool/Lueftungstool.Wpf/Metadata/
├── FieldId.cs           – enum of all registered field identifiers
├── FieldScope.cs        – enum: Project | Anlage
├── FieldSourceType.cs   – enum: ManualInput | Derived | Legacy
├── FieldVisibility.cs   – [Flags] enum: Report | Ui | Both
├── FieldDefinition.cs   – immutable record holding all metadata for one field
└── FieldCatalog.cs      – static catalog; use Get()/ReportLabel()/Unit() to consume
```

---

## Critical fields (initial registration)

| FieldId              | Scope   | Source      | Editable | Unit  | Owner                                           |
|----------------------|---------|-------------|----------|-------|-------------------------------------------------|
| `ProjektName`        | Project | ManualInput | ✓        | –     | `AnlagenInfoViewModel.ProjektName`              |
| `AnlagenStandort`    | Project | ManualInput | ✓        | –     | `AnlagenInfoViewModel.AnlagenStandort`          |
| `KlimaStation`       | Project | ManualInput | ✓        | –     | `AnlagenInfoViewModel.KlimaStation`             |
| `AnlagenHoehe`       | Project | ManualInput | ✓        | m     | `AnlagenInfoViewModel.AnlagenHoehe_m`           |
| `AnlagenNummer`      | Anlage  | ManualInput | ✓        | –     | `AnlageInfoVm.AnlagenNummer`                    |
| `AnlagenBezeichnung` | Anlage  | ManualInput | ✓        | –     | `AnlageInfoVm.AnlagenBezeichnung`               |
| `GebaeudeBereich`    | Anlage  | ManualInput | ✓        | –     | `AnlageInfoVm.GebaeudeBereich`                  |
| `DesignVolumeFlow`   | Anlage  | Derived     | ✗        | m³/h  | `AnlageViewModel.DesignVdot_m3h` (TotalVdot × Gleichzeitigkeit) |

---

## How to add a new field

1. **Add a value** to `FieldId` in `FieldId.cs`.

2. **Register a definition** in the `_fields` array inside `FieldCatalog.cs`:

   ```csharp
   new FieldDefinition(
       Id: FieldId.MyNewField,
       DisplayLabel: "My Label",
       Scope: FieldScope.Project,           // or FieldScope.Anlage
       SourceType: FieldSourceType.ManualInput, // or Derived / Legacy
       Visibility: FieldVisibility.Both,
       IsEditable: true,
       Unit: null,                          // or "m", "m³/h", "Pa", …
       OwnerNotes: "Editable in MyViewModel.MyProperty."),
   ```

3. **Set `SourceType` correctly:**

   | SourceType     | When to use                                                    |
   |----------------|----------------------------------------------------------------|
   | `ManualInput`  | User types the value directly into a form field               |
   | `Derived`      | Value is computed from other fields; set `IsEditable = false` |
   | `Legacy`       | Ownership unclear; refactor toward one of the above           |

4. **Consume the catalog** where the label or unit is needed:

   ```csharp
   // Report label (falls back to DisplayLabel if no explicit ReportLabel set)
   string label = FieldCatalog.ReportLabel(FieldId.MyNewField);

   // Unit string (empty string when undefined)
   string unit = FieldCatalog.Unit(FieldId.MyNewField);

   // Full definition
   FieldDefinition def = FieldCatalog.Get(FieldId.MyNewField);
   ```

5. **Run `FieldCatalog.Validate()`** (or let the existing test `FieldCatalogTests.Validate_ReturnsNoErrors` do it) to confirm all `FieldId` values are registered and no `DisplayLabel` is duplicated.

---

## Field ownership rules

- **`ManualInput`** fields are owned by the ViewModel property documented in `OwnerNotes`. The
  UI control binds to that property; no other code should write to it.

- **`Derived`** fields must **not** be edited directly. Change their upstream inputs (e.g. room
  assignments or the simultaneity factor for `DesignVolumeFlow`) instead.

- **`Legacy`** fields have unclear ownership and should be refactored toward one of the above
  categories before their scope grows further.

---

## Production integration

The catalog is currently consumed in **`MigraDocReportComposer`** for all PDF report label lookups:

- `AddProjectOverview` – uses `FieldCatalog.ReportLabel` + `FieldCatalog.Unit` for Standort,
  Klimastation, Höhe, Volumenstrom labels.
- `AddAnlageninfoTable` – uses `FieldCatalog.ReportLabel` for Anlagennummer, Anlagenbezeichnung,
  Gebäudebereich.
- `BuildCombined` (global Projektdaten block) – same labels via catalog.

---

## Validation

```csharp
var errors = FieldCatalog.Validate();
// Returns empty list when the catalog is consistent.
// Reports:
// – FieldId values declared but not registered
// – Duplicate DisplayLabel strings
```

Covered by `Lueftungstool.Tests/FieldCatalogTests.cs` → `Validate_ReturnsNoErrors`.
