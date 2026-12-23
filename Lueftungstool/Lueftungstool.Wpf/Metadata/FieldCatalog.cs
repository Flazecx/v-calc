using System.Collections.Generic;
using System.Linq;

namespace Lueftungstool.Wpf.Metadata;

/// <summary>
/// Central field catalog: the single authoritative source for field metadata (labels,
/// units, ownership, editability, and scope).
/// <para>
/// <b>How to add a new field:</b>
/// <list type="number">
///   <item>Add a value to <see cref="FieldId"/>.</item>
///   <item>Register a <see cref="FieldDefinition"/> in the <c>_fields</c> array below.</item>
///   <item>
///     Mark <see cref="FieldDefinition.SourceType"/> as <see cref="FieldSourceType.ManualInput"/>
///     for user-entered fields, or <see cref="FieldSourceType.Derived"/> for computed values.
///   </item>
///   <item>Use <see cref="Get"/> or <see cref="ReportLabel"/> wherever the metadata is consumed.</item>
/// </list>
/// </para>
/// <para>
/// <b>Field ownership rules:</b>
/// <list type="bullet">
///   <item>
///     <see cref="FieldSourceType.ManualInput"/> fields are owned by the ViewModel property
///     documented in <see cref="FieldDefinition.OwnerNotes"/>.
///   </item>
///   <item>
///     <see cref="FieldSourceType.Derived"/> fields must <b>not</b> be edited directly;
///     change their upstream inputs instead.
///   </item>
///   <item>
///     <see cref="FieldSourceType.Legacy"/> fields have unclear ownership and should be
///     refactored toward one of the above categories.
///   </item>
/// </list>
/// </para>
/// </summary>
public static class FieldCatalog
{
    private static readonly IReadOnlyDictionary<FieldId, FieldDefinition> _fields =
        new[]
        {
            // ── Project-wide manual fields ───────────────────────────────────
            new FieldDefinition(
                Id: FieldId.ProjektName,
                DisplayLabel: "Projektname",
                Scope: FieldScope.Project,
                SourceType: FieldSourceType.ManualInput,
                Visibility: FieldVisibility.Both,
                IsEditable: true,
                OwnerNotes: "Editable in AnlagenInfoViewModel.ProjektName."),

            new FieldDefinition(
                Id: FieldId.AnlagenStandort,
                DisplayLabel: "Anlagenstandort",
                Scope: FieldScope.Project,
                SourceType: FieldSourceType.ManualInput,
                Visibility: FieldVisibility.Both,
                IsEditable: true,
                OwnerNotes: "Editable in AnlagenInfoViewModel.AnlagenStandort."),

            new FieldDefinition(
                Id: FieldId.KlimaStation,
                DisplayLabel: "Klimastation",
                Scope: FieldScope.Project,
                SourceType: FieldSourceType.ManualInput,
                Visibility: FieldVisibility.Both,
                IsEditable: true,
                OwnerNotes: "Editable in AnlagenInfoViewModel.KlimaStation."),

            new FieldDefinition(
                Id: FieldId.AnlagenHoehe,
                DisplayLabel: "Anlagenhöhe",
                Scope: FieldScope.Project,
                SourceType: FieldSourceType.ManualInput,
                Visibility: FieldVisibility.Both,
                IsEditable: true,
                Unit: "m",
                OwnerNotes: "Editable in AnlagenInfoViewModel.AnlagenHoehe_m. " +
                            "Parsed value stored in AnlagenInfoViewModel.Hoehe_m_Parsed."),

            // ── Per-Anlage manual fields ─────────────────────────────────────
            new FieldDefinition(
                Id: FieldId.AnlagenNummer,
                DisplayLabel: "Anlagennummer",
                Scope: FieldScope.Anlage,
                SourceType: FieldSourceType.ManualInput,
                Visibility: FieldVisibility.Both,
                IsEditable: true,
                OwnerNotes: "Editable in AnlageInfoVm.AnlagenNummer."),

            new FieldDefinition(
                Id: FieldId.AnlagenBezeichnung,
                DisplayLabel: "Anlagenbezeichnung",
                Scope: FieldScope.Anlage,
                SourceType: FieldSourceType.ManualInput,
                Visibility: FieldVisibility.Both,
                IsEditable: true,
                OwnerNotes: "Editable in AnlageInfoVm.AnlagenBezeichnung."),

            new FieldDefinition(
                Id: FieldId.GebaeudeBereich,
                DisplayLabel: "Gebäudebereich",
                Scope: FieldScope.Anlage,
                SourceType: FieldSourceType.ManualInput,
                Visibility: FieldVisibility.Both,
                IsEditable: true,
                OwnerNotes: "Editable in AnlageInfoVm.GebaeudeBereich."),

            // ── Per-Anlage derived field ─────────────────────────────────────
            new FieldDefinition(
                Id: FieldId.DesignVolumeFlow,
                DisplayLabel: "Volumenstrom",
                Scope: FieldScope.Anlage,
                SourceType: FieldSourceType.Derived,
                Visibility: FieldVisibility.Both,
                IsEditable: false,
                Unit: "m³/h",
                OwnerNotes: "Derived: AnlageViewModel.TotalVdot_m3h × Gleichzeitigkeit = DesignVdot_m3h. " +
                            "Falls back to AnlagenInfoViewModel.Volumenstrom_m3h_Parsed when no rooms are assigned. " +
                            "Must not be edited directly; adjust rooms or the simultaneity factor instead."),
        }
        .ToDictionary(f => f.Id);

    /// <summary>
    /// Returns the <see cref="FieldDefinition"/> for the given <paramref name="id"/>.
    /// </summary>
    /// <exception cref="KeyNotFoundException">Thrown when <paramref name="id"/> is not registered.</exception>
    public static FieldDefinition Get(FieldId id) => _fields[id];

    /// <summary>Returns all registered field definitions.</summary>
    public static IEnumerable<FieldDefinition> All => _fields.Values;

    /// <summary>
    /// Returns the effective report label for the given field.
    /// Uses <see cref="FieldDefinition.ReportLabel"/> when set, otherwise
    /// falls back to <see cref="FieldDefinition.DisplayLabel"/>.
    /// </summary>
    public static string ReportLabel(FieldId id) => _fields[id].EffectiveReportLabel;

    /// <summary>
    /// Returns the unit string for the given field, or an empty string when no unit is defined.
    /// </summary>
    public static string Unit(FieldId id) => _fields[id].Unit ?? string.Empty;

    /// <summary>
    /// Validates the catalog for internal consistency:
    /// checks that all <see cref="FieldId"/> values are registered and that no
    /// <see cref="FieldDefinition.DisplayLabel"/> is duplicated.
    /// </summary>
    /// <returns>A list of validation error messages; empty when the catalog is consistent.</returns>
    public static IReadOnlyList<string> Validate()
    {
        var errors = new List<string>();

        // Every FieldId enum value must have a registration
        foreach (FieldId id in System.Enum.GetValues<FieldId>())
        {
            if (!_fields.ContainsKey(id))
                errors.Add($"FieldId.{id} is declared but not registered in FieldCatalog.");
        }

        // DisplayLabel must be unique (duplicate labels indicate conflicting ownership)
        var duplicateLabels = _fields.Values
            .GroupBy(f => f.DisplayLabel, System.StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key);

        foreach (var label in duplicateLabels)
            errors.Add($"DisplayLabel \"{label}\" is used by more than one field definition.");

        return errors;
    }
}
