using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services.Import.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Lueftungstool.Wpf.Services.Import;

/// <summary>
/// Default implementation of ICadRowClassifier using pattern matching and heuristics.
/// Classifies CAD rows based on designation text, category fields, and dimension patterns.
/// </summary>
public class CadRowClassifier : ICadRowClassifier
{
    /// <summary>
    /// Classifies a raw imported row into a normalized CadRowCategory.
    /// Uses multiple signals: designation keywords, category fields, dimension patterns.
    /// </summary>
    public CadRowCategory Classify(MaterialImportRow row, IReadOnlyList<string> columnNames)
    {
        if (row == null)
            throw new ArgumentNullException(nameof(row));

        // Collect text fields for analysis
        var designation = GetColumnValue(row, "Bezeichnung", "Designation", "Description", "Name", "Benennung");
        var category = GetColumnValue(row, "Kategorie", "Category", "Type", "Typ", "Art");
        var remarks = GetColumnValue(row, "Bemerkung", "Remarks", "Notes", "Notiz");

        // Combine all text for comprehensive pattern matching
        var allText = $"{designation} {category} {remarks}".ToLowerInvariant();

        // Classification priority order:
        // 1. Explicit category-based classification
        // 2. Keyword-based classification
        // 3. Dimension-based inference
        // 4. Unknown fallback

        // Check for device/major components first
        if (IsDeviceComponent(allText))
            return CadRowCategory.DeviceComponent;

        // Check for silencers
        if (IsSilencer(allText))
            return CadRowCategory.Silencer;

        // Check for dampers
        if (IsDamper(allText))
            return CadRowCategory.Damper;

        // Check for weather louvres before grilles: "Wetterschutzgitter" would
        // otherwise always match the more generic "gitter" pattern first.
        if (IsWeatherLouvre(allText))
            return CadRowCategory.WeatherLouvre;

        // Check for grilles/diffusers
        if (IsGrille(allText))
            return CadRowCategory.Grille;

        // Check for flexible connectors
        if (IsFlexibleConnector(allText))
            return CadRowCategory.FlexibleConnector;

        // Check for accessories before ducts/fittings: rows like "Halterung für
        // Kanal" name the related duct but are accessories, not ducts.
        if (IsAccessory(allText))
            return CadRowCategory.Accessory;

        // Check for ducts and fittings (shape-dependent)
        var dimensionText = GetColumnValue(row, "Durchmesser", "Dimension", "Abmessung", "Größe", "Size", "Maße");
        var isRound = IsRoundDimension(dimensionText);
        var isRectangular = IsRectangularDimension(dimensionText);

        // Distinguish ducts from fittings
        if (IsDuct(allText))
        {
            if (isRound)
                return CadRowCategory.DuctRound;
            else if (isRectangular)
                return CadRowCategory.DuctRectangular;
            else
                return CadRowCategory.DuctRound; // Default to round if unclear
        }

        if (IsFitting(allText))
        {
            if (isRound)
                return CadRowCategory.FittingRound;
            else if (isRectangular)
                return CadRowCategory.FittingRectangular;
            else
                return CadRowCategory.FittingRound; // Default to round if unclear
        }

        // If we still can't classify but have dimension info, make educated guess
        if (isRound || isRectangular)
        {
            // If dimension but no clear duct/fitting indicator, assume duct
            return isRound ? CadRowCategory.DuctRound : CadRowCategory.DuctRectangular;
        }

        // Fallback to unknown
        return CadRowCategory.Unknown;
    }

    private string GetColumnValue(MaterialImportRow row, params string[] possibleColumnNames)
    {
        foreach (var columnName in possibleColumnNames)
        {
            if (row.ValuesByColumn.TryGetValue(columnName, out var value))
            {
                return value ?? string.Empty;
            }
        }
        return string.Empty;
    }

    private bool IsDeviceComponent(string text)
    {
        var patterns = new[]
        {
            "ventilator", "lüfter", "fan",
            "filter", "wärmetauscher", "heat exchanger", "recuperator",
            "luftbehandlungsgerät", "ahu", "air handling unit",
            "kühlregister", "heizregister", "cooling coil", "heating coil",
            "befeucht", "humidifier", "entfeucht", "dehumidifier",
            "gerät", "device", "unit", "anlage"
        };

        return patterns.Any(p => text.Contains(p));
    }

    private bool IsSilencer(string text)
    {
        var patterns = new[]
        {
            "schalldämpfer", "silencer", "dämpfer", "akustik",
            "schallschutz", "sound attenuator", "acoustic"
        };

        return patterns.Any(p => text.Contains(p));
    }

    private bool IsDamper(string text)
    {
        var patterns = new[]
        {
            "brandschutzklappe", "fire damper", "volumenstromregler",
            "absperrklappe", "control damper", "regelklappe",
            "rückschlagklappe", "backdraft damper", "klappe", "damper"
        };

        // Exclude silencer patterns
        if (IsSilencer(text))
            return false;

        return patterns.Any(p => text.Contains(p));
    }

    private bool IsGrille(string text)
    {
        var patterns = new[]
        {
            "gitter", "grille", "diffusor", "diffuser",
            "auslass", "outlet", "einlass", "inlet",
            "luftdurchlass", "air terminal", "deckenauslass",
            "wandauslass", "bodenauslass"
        };

        return patterns.Any(p => text.Contains(p));
    }

    private bool IsWeatherLouvre(string text)
    {
        var patterns = new[]
        {
            "wetterschutzgitter", "weather louvre", "außenluftgitter",
            "schutzgitter", "außenluft", "outdoor air grille"
        };

        return patterns.Any(p => text.Contains(p));
    }

    private bool IsFlexibleConnector(string text)
    {
        var patterns = new[]
        {
            "flexibel", "flexible", "textil", "textile",
            "schlauch", "hose", "kompensator", "compensator",
            "faltenbalg", "bellows", "stoffschlauch"
        };

        return patterns.Any(p => text.Contains(p));
    }

    private bool IsDuct(string text)
    {
        var patterns = new[]
        {
            "kanal", "duct", "rohr", "pipe", "leitung", "wickelfalz"
        };

        // Must not be a fitting
        if (IsFitting(text))
            return false;

        return patterns.Any(p => text.Contains(p));
    }

    private bool IsFitting(string text)
    {
        var patterns = new[]
        {
            "bogen", "elbow", "bend", "reduktion", "reducer", "reduzierung",
            "t-stück", "t-piece", "tee", "abzweig", "branch",
            "verteiler", "distributor", "sammler", "collector",
            "übergang", "transition", "formstück", "fitting",
            "winkel", "angle", "knie", "knee"
        };

        return patterns.Any(p => text.Contains(p));
    }

    private bool IsAccessory(string text)
    {
        var patterns = new[]
        {
            "halterung", "bracket", "support", "konsole",
            "dämmung", "insulation", "isolierung",
            "dichtung", "seal", "sealing",
            "befestigung", "fastener", "schelle", "clamp",
            "zubehör", "accessory", "kleinteil"
        };

        return patterns.Any(p => text.Contains(p));
    }

    private bool IsRoundDimension(string dimensionText)
    {
        if (string.IsNullOrWhiteSpace(dimensionText))
            return false;

        var normalized = dimensionText.ToLowerInvariant();

        // Check for round indicators: Ø, DN, diameter notation
        if (normalized.Contains("ø") || normalized.Contains("dn") || normalized.Contains("diameter"))
            return true;

        // Check for single number pattern (e.g., "250", "250 mm")
        // vs rectangular which would be "400×300" or "400x300"
        var hasMultiplier = normalized.Contains("×") || normalized.Contains("x") ||
                            normalized.Contains("/") || normalized.Contains("-");

        // Single dimension usually indicates round
        if (!hasMultiplier && Regex.IsMatch(normalized, @"\d+"))
            return true;

        return false;
    }

    private bool IsRectangularDimension(string dimensionText)
    {
        if (string.IsNullOrWhiteSpace(dimensionText))
            return false;

        var normalized = dimensionText.ToLowerInvariant();

        // Check for rectangular indicators: ×, x, width×height
        if (normalized.Contains("×") ||
            (normalized.Contains("x") && !normalized.Contains("approx")) ||
            Regex.IsMatch(normalized, @"\d+\s*[x×/-]\s*\d+"))
            return true;

        return false;
    }
}
