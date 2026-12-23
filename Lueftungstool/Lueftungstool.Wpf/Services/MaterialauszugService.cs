using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services.Material;
using Lueftungstool.Wpf.ViewModels;
using System.Collections.Generic;
using System.Linq;

namespace Lueftungstool.Wpf.Services;

/// <summary>A single position in the material extraction list.</summary>
public sealed record MaterialauszugItem(
    int Pos,
    string Kategorie,
    string Bezeichnung,
    double Menge,
    string Einheit,
    string? Bemerkung = null,
    /// <summary>Woher die Position stammt (Schema, Druckverlusttabelle, Leitungsnetz, Manuell, Import).</summary>
    string? Quelle = null
);

/// <summary>Grouped material list for one Anlage.</summary>
public sealed record MaterialauszugSnapshot(
    string AnlageName,
    IReadOnlyList<MaterialauszugItem> Items
);

/// <summary>
/// Generates a Materialauszug (bill of materials / quantity take-off)
/// from the current schema and duct data.
///
/// This service now uses a provider-based architecture to decouple material generation
/// from specific data sources. Material positions can come from multiple sources:
/// - Schema devices (SchemaMaterialProvider)
/// - Pressure-loss calculations (PressureLossMaterialProposalProvider)
/// - Plant component registry (PlantRegistryMaterialProvider)
/// - Future: CAD imports, Excel imports, manual additions
/// </summary>
public static class MaterialauszugService
{
    // Default providers for material generation
    private static readonly IReadOnlyList<IMaterialPositionProvider> DefaultProviders = new List<IMaterialPositionProvider>
    {
        new SchemaMaterialProvider(),
        new PressureLossMaterialProposalProvider(),
        new PlantRegistryMaterialProvider() // Currently a stub
    };

    /// <summary>
    /// Builds a Materialauszug for an explicitly provided Anlage.
    /// Use this overload to generate the material list for a specific plant
    /// without relying on the currently active schema in the global ViewModel.
    /// </summary>
    /// <param name="anlageName">The name of the Anlage.</param>
    /// <param name="schema">The schema view model for this Anlage.</param>
    /// <param name="additionalProviders">Optional additional material providers (e.g., for manual positions).</param>
    public static IReadOnlyList<MaterialauszugSnapshot> BuildForAnlage(
        string anlageName,
        SchemaViewModel schema,
        IReadOnlyList<IMaterialPositionProvider>? additionalProviders = null)
    {
        // Liefert das Leitungsnetz die Leitungen einer Luftseite, zählen die von dort in die
        // Druckverlusttabelle übernommenen Zeilen nicht noch einmal.
        var (zuluftAusNetz, abluftAusNetz) = additionalProviders?
            .OfType<LeitungsnetzMaterialProvider>()
            .FirstOrDefault()?
            .LiefertLeitungen() ?? (false, false);

        var context = new MaterialGenerationContext(
            Schema: schema,
            AnlageId: null,
            AnlageName: anlageName
        )
        {
            ZuluftAusLeitungsnetz = zuluftAusNetz,
            AbluftAusLeitungsnetz = abluftAusNetz,
        };

        var providers = CombineProviders(additionalProviders);
        var positions = GenerateMaterialPositions(context, providers);
        var items = ConvertPositionsToItems(positions);

        return new List<MaterialauszugSnapshot> { new MaterialauszugSnapshot(anlageName, items) };
    }

    /// <summary>
    /// Builds an authoritative Materialauszug for PDF reports using only explicitly provided material providers.
    /// This method does NOT include DefaultProviders (schema-derived, pressure loss, plant registry).
    /// </summary>
    /// <param name="anlageName">The name of the Anlage.</param>
    /// <param name="schema">The schema view model for this Anlage (used for context only, not for material extraction).</param>
    /// <param name="authoritativeProviders">
    /// Explicit material providers for authoritative material sources.
    /// Typically: ManualMaterialProvider and ImportedMaterialProviderFromCollection.
    /// If null or empty, the resulting material list will be empty.
    /// </param>
    /// <returns>
    /// A material list snapshot containing only positions from the explicitly provided providers.
    /// No automatic schema-derived or pressure-loss-derived positions are included.
    /// </returns>
    /// <remarks>
    /// This method is intended for PDF report generation where only authoritative material positions
    /// (manual entries and accepted imports) should appear in the material extract.
    ///
    /// Unlike <see cref="BuildForAnlage"/>, this method does NOT mix in DefaultProviders.
    /// The material extract will be empty if no authoritative providers are provided.
    /// </remarks>
    public static IReadOnlyList<MaterialauszugSnapshot> BuildAuthoritativeForAnlage(
        string anlageName,
        SchemaViewModel schema,
        IReadOnlyList<IMaterialPositionProvider>? authoritativeProviders = null)
    {
        var context = new MaterialGenerationContext(
            Schema: schema,
            AnlageId: null,
            AnlageName: anlageName
        );

        // Use ONLY the explicitly provided providers - no DefaultProviders
        var providers = authoritativeProviders ?? new List<IMaterialPositionProvider>();
        var positions = GenerateMaterialPositions(context, providers);
        var items = ConvertPositionsToItems(positions);

        return new List<MaterialauszugSnapshot> { new MaterialauszugSnapshot(anlageName, items) };
    }

    /// <summary>
    /// Legacy method: Builds a Materialauszug from the main view model using the global active schema.
    /// </summary>
    /// <param name="vm">The main view model containing schema and Anlage data.</param>
    /// <returns>A material list based on the currently active schema.</returns>
    /// <remarks>
    /// <para>
    /// <b>DEPRECATED:</b> This method uses the global MainViewModel.Schema proxy, which makes
    /// output dependent on the currently selected UI tab. This can lead to inconsistent results
    /// in multi-Anlage projects.
    /// </para>
    /// <para>
    /// <b>Migration:</b> Use <see cref="BuildForAnlage(string, SchemaViewModel, IReadOnlyList{IMaterialPositionProvider}?)"/> instead,
    /// passing an explicit <c>anlage.Schema</c> parameter for reproducible per-Anlage output.
    /// </para>
    /// <para>
    /// <b>Reason:</b> This method was kept for backward compatibility but should no longer be used.
    /// It may be removed in a future version.
    /// </para>
    /// </remarks>
    [Obsolete("Use BuildForAnlage() with explicit schema parameter for reproducible per-Anlage output. " +
              "This method uses the global MainViewModel.Schema proxy and may produce inconsistent results.",
              error: false)]
    public static IReadOnlyList<MaterialauszugSnapshot> Build(MainViewModel vm)
    {
        return Build(vm, null);
    }

    /// <summary>
    /// Legacy method: Builds a Materialauszug from the main view model using the global active schema.
    /// </summary>
    /// <param name="vm">The main view model containing schema and Anlage data.</param>
    /// <param name="additionalProviders">Optional additional material providers (e.g., for manual positions).</param>
    /// <returns>A material list based on the currently active schema.</returns>
    /// <remarks>
    /// <para>
    /// <b>DEPRECATED:</b> This method uses the global MainViewModel.Schema proxy, which makes
    /// output dependent on the currently selected UI tab. This can lead to inconsistent results
    /// in multi-Anlage projects.
    /// </para>
    /// <para>
    /// <b>Migration:</b> Use <see cref="BuildForAnlage(string, SchemaViewModel, IReadOnlyList{IMaterialPositionProvider}?)"/> instead,
    /// passing an explicit <c>anlage.Schema</c> parameter for reproducible per-Anlage output.
    /// </para>
    /// <para>
    /// <b>Example:</b>
    /// <code>
    /// // Old (deprecated):
    /// var snapshots = MaterialauszugService.Build(mainViewModel, additionalProviders);
    ///
    /// // New (recommended):
    /// var snapshots = MaterialauszugService.BuildForAnlage(
    ///     anlageName: currentAnlage.Title,
    ///     schema: currentAnlage.Schema,
    ///     additionalProviders: additionalProviders);
    /// </code>
    /// </para>
    /// </remarks>
    [Obsolete("Use BuildForAnlage() with explicit schema parameter for reproducible per-Anlage output. " +
              "This method uses the global MainViewModel.Schema proxy and may produce inconsistent results.",
              error: false)]
    public static IReadOnlyList<MaterialauszugSnapshot> Build(
        MainViewModel vm,
        IReadOnlyList<IMaterialPositionProvider>? additionalProviders)
    {
        var snapshots = new List<MaterialauszugSnapshot>();

        // Collect devices and duct segments from the active schema
        var anlageNames = vm.Anlagenauslegung.Anlagen
            .Select(a => a.Name ?? "Anlage")
            .ToList();

        // For now we generate a single snapshot from the current (active) schema
        var anlageName = anlageNames.Count > 0 ? anlageNames[0] : "Anlage";

        var context = new MaterialGenerationContext(
            Schema: vm.Schema,
            AnlageId: null,
            AnlageName: anlageName
        );

        var providers = CombineProviders(additionalProviders);
        var positions = GenerateMaterialPositions(context, providers);
        var items = ConvertPositionsToItems(positions);

        snapshots.Add(new MaterialauszugSnapshot(anlageName, items));

        return snapshots;
    }

    /// <summary>
    /// Combines default providers with additional providers.
    /// </summary>
    private static IReadOnlyList<IMaterialPositionProvider> CombineProviders(
        IReadOnlyList<IMaterialPositionProvider>? additionalProviders)
    {
        if (additionalProviders == null || additionalProviders.Count == 0)
            return DefaultProviders;

        var combined = new List<IMaterialPositionProvider>(DefaultProviders);
        combined.AddRange(additionalProviders);
        return combined;
    }

    /// <summary>
    /// Generates material positions from all registered providers.
    /// This is the core material generation pipeline that aggregates positions
    /// from multiple sources.
    /// </summary>
    private static IReadOnlyList<MaterialPosition> GenerateMaterialPositions(
        MaterialGenerationContext context,
        IReadOnlyList<IMaterialPositionProvider> providers)
    {
        var allPositions = new List<MaterialPosition>();

        foreach (var provider in providers)
        {
            var positions = provider.GenerateMaterialPositions(context);
            allPositions.AddRange(positions);
        }

        return allPositions;
    }

    /// <summary>
    /// Converts MaterialPosition domain objects to MaterialauszugItem for backward compatibility.
    /// This preserves the existing snapshot format while using the new material domain model.
    /// </summary>
    private static List<MaterialauszugItem> ConvertPositionsToItems(IReadOnlyList<MaterialPosition> positions)
    {
        var items = new List<MaterialauszugItem>();
        int pos = 1;

        // Kategorie, dann Unterkategorie, dann Bezeichnung – Zahlen nach ihrem Wert (Ø 80 vor
        // Ø 100, 400×300 vor 1000×500). Die Summenzeile steht am Schluss ihrer Kategorie.
        var orderedPositions = positions
            .OrderBy(p => p.Category, NatuerlicheReihenfolge.Instanz)
            .ThenBy(p => p.SourceReference == PressureLossMaterialProposalProvider.SummenReferenz)
            .ThenBy(p => p.SubCategory ?? "", NatuerlicheReihenfolge.Instanz)
            .ThenBy(p => p.Designation, NatuerlicheReihenfolge.Instanz);

        foreach (var position in orderedPositions)
        {
            items.Add(new MaterialauszugItem(
                Pos: pos++,
                Kategorie: position.Category,
                Bezeichnung: BezeichnungMitDimension(position),
                Menge: position.Quantity,
                Einheit: position.Unit,
                Bemerkung: BemerkungMitKennwerten(position),
                Quelle: QuelleText(position)
            ));
        }

        return items;
    }

    /// <summary>
    /// Bezeichnung einschliesslich Dimension. Steht die Dimension nur im eigenen Feld (eigene
    /// Bezeichnung einer manuellen Position, importierte Zeile), wird sie angehängt – sonst
    /// wären zwei Grössen desselben Artikels in der Liste nicht zu unterscheiden.
    /// </summary>
    internal static string BezeichnungMitDimension(MaterialPosition position)
    {
        var bezeichnung = position.Designation ?? "";
        var dimension = position.DimensionText?.Trim();
        if (string.IsNullOrEmpty(dimension)) return bezeichnung;

        static string Kern(string s) => s.Replace(" ", "").Replace("\u00A0", "");
        return Kern(bezeichnung).Contains(Kern(dimension), StringComparison.OrdinalIgnoreCase)
            ? bezeichnung
            : $"{bezeichnung} {dimension}".Trim();
    }

    /// <summary>
    /// Bemerkung, ergänzt um Hersteller, Typ und Artikelnummer, soweit sie nicht schon in der
    /// Bezeichnung stehen.
    /// </summary>
    internal static string? BemerkungMitKennwerten(MaterialPosition position)
    {
        var teile = new List<string>();
        if (!string.IsNullOrWhiteSpace(position.Remarks)) teile.Add(position.Remarks.Trim());

        void Kennwert(string name, string? wert)
        {
            if (string.IsNullOrWhiteSpace(wert)) return;
            wert = wert.Trim();
            if ((position.Designation ?? "").Contains(wert, StringComparison.OrdinalIgnoreCase)) return;
            if (teile.Any(t => t.Contains(wert, StringComparison.OrdinalIgnoreCase))) return;
            teile.Add($"{name}: {wert}");
        }

        Kennwert("Hersteller", position.Manufacturer);
        Kennwert("Typ", position.TypeCode);
        Kennwert("Art.-Nr.", position.ArticleNumber);

        return teile.Count == 0 ? null : string.Join(" | ", teile);
    }

    /// <summary>Herkunft einer Position in Worten.</summary>
    internal static string QuelleText(MaterialPosition position) => position.SourceType switch
    {
        MaterialSourceType.DerivedFromSchema => "Schema",
        MaterialSourceType.DerivedFromPressureLoss
            => position.SourceReference == "Leitungsnetz" ? "Leitungsnetz" : "Druckverlusttabelle",
        MaterialSourceType.DerivedFromPlantRegistry => "Anlagenverzeichnis",
        MaterialSourceType.ImportedFromCad => "Import",
        MaterialSourceType.ImportedFromExcel => "Import",
        MaterialSourceType.Manual => "Manuell",
        _ => "",
    };

    /// <summary>
    /// Vergleicht Texte so, dass Ziffernfolgen nach ihrem Zahlenwert zählen:
    /// «Ø 80» vor «Ø 100», «400×300» vor «1000×500».
    /// </summary>
    internal sealed class NatuerlicheReihenfolge : IComparer<string>
    {
        public static readonly NatuerlicheReihenfolge Instanz = new();

        public int Compare(string? x, string? y)
        {
            x ??= "";
            y ??= "";
            int i = 0, j = 0;
            while (i < x.Length && j < y.Length)
            {
                if (char.IsDigit(x[i]) && char.IsDigit(y[j]))
                {
                    int i0 = i, j0 = j;
                    while (i < x.Length && char.IsDigit(x[i])) i++;
                    while (j < y.Length && char.IsDigit(y[j])) j++;
                    var a = x.AsSpan(i0, i - i0).TrimStart('0');
                    var b = y.AsSpan(j0, j - j0).TrimStart('0');
                    if (a.Length != b.Length) return a.Length.CompareTo(b.Length);
                    var c = a.CompareTo(b, StringComparison.Ordinal);
                    if (c != 0) return c;
                    continue;
                }

                var z = string.Compare(x, i, y, j, 1, StringComparison.CurrentCultureIgnoreCase);
                if (z != 0) return z;
                i++;
                j++;
            }

            return (x.Length - i).CompareTo(y.Length - j);
        }
    }
}
