using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Utilities;
using Lueftungstool.Wpf.ViewModels;
using System.Collections.Generic;
using System.Linq;

namespace Lueftungstool.Wpf.Services.Material;

/// <summary>
/// Generates material positions from schema apparatus (devices).
/// This provider extracts devices from SchemaViewModel and creates material positions
/// for each device type/medium combination, plus the heat recovery unit of the plant.
/// </summary>
public sealed class SchemaMaterialProvider : IMaterialPositionProvider
{
    public IReadOnlyList<MaterialPosition> GenerateMaterialPositions(MaterialGenerationContext context)
    {
        var positions = new List<MaterialPosition>();

        // Group devices by (Typ, Medium) to aggregate identical device types.
        // Der Umluft-Abgriff ist die interne Gegenstelle der Umluftklappe im Schema und kein
        // eigenes Bauteil: Eine Umluftklappe ist eine Position.
        var deviceGroups = context.Schema.Devices
            .Where(d => d.Typ != ApparatTyp.UmluftAbgriff)
            .GroupBy(d => new { d.Typ, d.Medium })
            .OrderBy(g => g.Key.Medium.ToString())
            .ThenBy(g => g.Key.Typ.ToString());

        foreach (var grp in deviceGroups)
        {
            var typLabel = ApparatUtilities.GetLabel(grp.Key.Typ);
            var mediumLabel = grp.Key.Medium == Medium.Zuluft ? "Zuluft"
                            : grp.Key.Medium == Medium.Abluft ? "Abluft"
                            : grp.Key.Medium.ToString();

            // Collect device names for remarks
            var names = grp.Select(d => d.Name)
                          .Where(n => !string.IsNullOrWhiteSpace(n))
                          .Distinct()
                          .ToList();

            var remarks = names.Count > 0 ? string.Join(", ", names) : null;

            // Get the first device ID as source reference (representative of the group)
            var sourceRef = grp.FirstOrDefault()?.Id.ToString();

            positions.Add(new MaterialPosition
            {
                SourceType = MaterialSourceType.DerivedFromSchema,
                SourceReference = sourceRef,
                Category = "Gerät",
                SubCategory = mediumLabel,
                Designation = $"{typLabel} ({mediumLabel})",
                Quantity = grp.Count(),
                Unit = "Stk.",
                Medium = mediumLabel,
                Remarks = remarks,
                AnlageId = context.AnlageId
            });
        }

        // Die Wärmerückgewinnung ist im Schema kein Apparat der Liste, sondern eine Eigenschaft
        // der Anlage – im Material ist sie ein Bauteil.
        if (context.Schema.WrgEnabled)
        {
            positions.Add(new MaterialPosition
            {
                SourceType = MaterialSourceType.DerivedFromSchema,
                SourceReference = "wrg",
                Category = "Gerät",
                SubCategory = "Wärmerückgewinnung",
                Designation = $"Wärmerückgewinnung {ApparatUtilities.GetLabel(context.Schema.SelectedWrgTyp)}",
                Quantity = 1,
                Unit = "Stk.",
                AnlageId = context.AnlageId
            });
        }

        return positions;
    }
}
