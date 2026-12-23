using Lueftungstool.Wpf.Models;

namespace Lueftungstool.Wpf.Services;

/// <summary>
/// Derives a sensible default maintenance interval from a <see cref="PlantComponentType"/>.
/// <para>
/// The first version intentionally uses a simple, pragmatic suggestion matrix.
/// Future refinements (e.g. manufacturer-specific or project-specific overrides) can
/// be added without touching the core model or existing call sites.
/// </para>
/// </summary>
public static class MaintenanceIntervalSuggestionService
{
    /// <summary>
    /// Returns the suggested maintenance interval string for the given component type,
    /// or <c>null</c> when no suggestion applies (e.g. sensor components that do not
    /// require scheduled maintenance).
    /// </summary>
    /// <remarks>
    /// The returned strings intentionally match the values in
    /// <c>MaintenanceDocumentViewModel.WartungsIntervallItems</c>
    /// ("Monatlich", "Quartalsweise", "Halbjährlich", "Jährlich") so that callers
    /// can bind them directly to the existing UI dropdown.
    /// </remarks>
    /// <param name="typ">The functional component type to evaluate.</param>
    /// <returns>A maintenance interval string, or <c>null</c>.</returns>
    public static string? SuggestInterval(PlantComponentType typ) => typ switch
    {
        // ── Filters – more frequent servicing required ────────────────────
        PlantComponentType.Filter               => "Halbjährlich",

        // ── Humidifier – hygiene demands more frequent inspection ─────────
        PlantComponentType.Befeuchter           => "Halbjährlich",

        // ── Annual service interval ───────────────────────────────────────
        PlantComponentType.Ventilator           => "Jährlich",
        PlantComponentType.Waermerueckgewinnung => "Jährlich",
        PlantComponentType.Lufterhitzer         => "Jährlich",
        PlantComponentType.Luftkuehler          => "Jährlich",
        PlantComponentType.Volumenstromregler   => "Jährlich",
        PlantComponentType.Frostschutzthermostat => "Jährlich",
        PlantComponentType.Revisionsschalter    => "Jährlich",
        PlantComponentType.Regenhut             => "Jährlich",
        PlantComponentType.Aussenluftgitter     => "Jährlich",
        PlantComponentType.Brandschutzklappe    => "Jährlich",

        // ── No scheduled interval for remaining types ─────────────────────
        _ => null,
    };
}
