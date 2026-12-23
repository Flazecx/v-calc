using Lueftungstool.Wpf.Models;
using System.Collections.Generic;

namespace Lueftungstool.Wpf.Services;

/// <summary>
/// Maps a <see cref="ControlConceptDefinition"/> to a set of device names that
/// should be pre-selected in the maintenance document (Wartungsdokument).
/// <para>
/// The returned names match the <c>Name</c> values of the devices pre-populated
/// by <see cref="Lueftungstool.Wpf.ViewModels.MaintenanceDocumentViewModel"/>,
/// so callers can use the set to drive IsSelected on the corresponding entries.
/// </para>
/// </summary>
public static class ControlConceptToMaintenanceSuggestions
{
    /// <summary>
    /// Derives the set of device names that are relevant for maintenance based
    /// on the active functions and safety configuration of <paramref name="concept"/>.
    /// </summary>
    /// <param name="concept">The control-concept definition to evaluate.</param>
    /// <returns>
    /// A set of device name strings (case-insensitive) matching the devices that
    /// should be selected in the maintenance document.
    /// </returns>
    public static IReadOnlyCollection<string> SuggestDeviceNames(ControlConceptDefinition concept)
    {
        var names = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);

        // ── Fans ──────────────────────────────────────────────────────────
        if (concept.Functions.ZuluftventilatorEnabled)
            names.Add("Zuluftventilator");
        if (concept.Functions.AbluftventilatorEnabled)
            names.Add("Abluftventilator");

        // ── Filters (suggested whenever filter alarm monitoring is active) ─
        if (concept.Safety.FilteralarmEnabled)
        {
            names.Add("Zuluftfilter");
            names.Add("Abluftfilter");
        }

        // ── Heat recovery ─────────────────────────────────────────────────
        if (concept.Functions.WrgEnabled)
            names.Add("Wärmerückgewinnung");

        // ── Heating / cooling / humidity ──────────────────────────────────
        if (concept.Functions.HeizregisterEnabled)
            names.Add("Lufterhitzer");
        if (concept.Functions.KuehlregisterEnabled)
            names.Add("Luftkühler");
        if (concept.Functions.BefeuchterEnabled)
        {
            names.Add("Befeuchter");
            names.Add("Tropfenabscheider");
        }

        // ── Safety / fire protection ──────────────────────────────────────
        if (concept.Safety.BrandfallEnabled)
            names.Add("Brandschutzklappe");

        return names;
    }
}
