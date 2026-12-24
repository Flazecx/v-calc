using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.ViewModels;
using System.Collections.Generic;

namespace Lueftungstool.Wpf.Services;

/// <summary>
/// Maps the device inventory of a <see cref="SchemaViewModel"/> to a list of
/// <see cref="PlantComponentEntry"/> instances representing the main apparatus
/// that are directly visible in the ventilation schema.
/// <para>
/// Only device types that carry document relevance (maintenance, commissioning,
/// functional description) are emitted; layout-only types such as
/// <see cref="ApparatTyp.Leerteil"/> are silently skipped.
/// </para>
/// </summary>
public static class SchemaToPlantComponentsMapper
{
    /// <summary>
    /// Converts every mappable device in <paramref name="devices"/> to a
    /// <see cref="PlantComponentEntry"/> with
    /// <see cref="PlantComponentSource.SchemaDerived"/> as origin.
    /// </summary>
    /// <param name="devices">The device collection from <see cref="SchemaViewModel.Devices"/>.</param>
    /// <returns>
    /// An ordered, read-only list containing one entry per mappable device.
    /// </returns>
    public static IReadOnlyList<PlantComponentEntry> Map(IEnumerable<DeviceViewModel> devices)
    {
        var result = new List<PlantComponentEntry>();

        foreach (var device in devices)
        {
            var typ = MapTyp(device.Typ);
            if (typ is null)
                continue; // skip non-document-relevant types (e.g. Leerteil)

            result.Add(new PlantComponentEntry
            {
                Name                         = BuildName(device),
                Bezeichnung                  = BuildName(device),
                Typ                          = typ.Value,
                Source                       = PlantComponentSource.SchemaDerived,
                SchemaApparatId              = device.Id,
                Luftstrang                   = device.Medium switch
                {
                    Medium.Aussenluft => "AUL",
                    Medium.Zuluft     => "ZUL",
                    Medium.Abluft     => "ABL",
                    _                 => "FOL",
                },
                IsAutoSuggested              = true,
                Herkunft                     = "Abgeleitet aus Schemaapparat",
                RelevantForFunktionsbeschrieb = true,
                RelevantForWartungsdokument  = IsWartungsrelevant(device.Typ),
                RelevantForInbetriebnahme    = IsInbetriebnahmeRelevant(device.Typ),
            });
        }

        return result.AsReadOnly();
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    /// <summary>
    /// Maps an <see cref="ApparatTyp"/> to the corresponding
    /// <see cref="PlantComponentType"/>. Returns <c>null</c> for types that
    /// have no document relevance (Leerteil, Geraet generic, Mischbox,
    /// UmluftAbgriff).
    /// </summary>
    private static PlantComponentType? MapTyp(ApparatTyp typ) => typ switch
    {
        ApparatTyp.Ventilator       => PlantComponentType.Ventilator,
        ApparatTyp.Lufterhitzer     => PlantComponentType.Lufterhitzer,
        ApparatTyp.Luftkuehler      => PlantComponentType.Luftkuehler,
        ApparatTyp.Befeuchter       => PlantComponentType.Befeuchter,
        ApparatTyp.Filter           => PlantComponentType.Filter,
        ApparatTyp.Tropfenabscheider => PlantComponentType.Tropfenabscheider,
        ApparatTyp.Schalldaempfer   => PlantComponentType.Schalldaempfer,
        ApparatTyp.Regenhut         => PlantComponentType.Regenhut,
        ApparatTyp.Mischbox         => PlantComponentType.Regelklappe,
        ApparatTyp.UmluftAbgriff    => PlantComponentType.Regelklappe,
        _                           => null,
    };

    /// <summary>
    /// Builds a human-readable component name from the device.
    /// Uses the device's own <c>Name</c> field when set; falls back to a
    /// canonical German type label otherwise.
    /// </summary>
    private static string BuildName(DeviceViewModel device)
    {
        if (!string.IsNullOrWhiteSpace(device.Name))
            return device.Name;

        return device.Typ switch
        {
            ApparatTyp.Ventilator        => device.Medium == Medium.Abluft
                                                ? "Abluftventilator"
                                                : "Zuluftventilator",
            ApparatTyp.Lufterhitzer      => "Lufterhitzer",
            ApparatTyp.Luftkuehler       => "Luftkühler",
            ApparatTyp.Befeuchter        => "Befeuchter",
            ApparatTyp.Filter            => device.Medium == Medium.Abluft
                                                ? "Abluftfilter"
                                                : "Zuluftfilter",
            ApparatTyp.Tropfenabscheider => "Tropfenabscheider",
            ApparatTyp.Schalldaempfer    => "Schalldämpfer",
            ApparatTyp.Mischbox          => "Umluftklappe",
            ApparatTyp.UmluftAbgriff     => "Umluftabgriff",
            _                            => device.Typ.ToString(),
        };
    }

    /// <summary>
    /// Returns <c>true</c> for device types that should be pre-selected as
    /// relevant for the Wartungsdokument.
    /// </summary>
    private static bool IsWartungsrelevant(ApparatTyp typ) => typ switch
    {
        ApparatTyp.Ventilator        => true,
        ApparatTyp.Lufterhitzer      => true,
        ApparatTyp.Luftkuehler       => true,
        ApparatTyp.Befeuchter        => true,
        ApparatTyp.Filter            => true,
        ApparatTyp.Tropfenabscheider => true,
        _                            => false,
    };

    /// <summary>
    /// Returns <c>true</c> for device types that should be pre-selected as
    /// relevant for the Inbetriebnahme protocol.
    /// </summary>
    private static bool IsInbetriebnahmeRelevant(ApparatTyp typ) => typ switch
    {
        ApparatTyp.Ventilator        => true,
        ApparatTyp.Lufterhitzer      => true,
        ApparatTyp.Luftkuehler       => true,
        ApparatTyp.Befeuchter        => true,
        ApparatTyp.Filter            => true,
        _                            => false,
    };
}
