using Lueftungstool.Wpf.Models;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Lueftungstool.Wpf.Services;

/// <summary>
/// Manages the component library (Bauteilbibliothek).
/// Provides built-in generic entries for each ApparatTyp and supports
/// loading/saving custom (e.g. manufacturer) entries from/to JSON.
/// </summary>
public class ComponentLibraryService
{
    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private readonly List<ComponentLibraryEntry> _builtIn = BuildBuiltInEntries();
    private List<ComponentLibraryEntry> _custom = new();

    /// <summary>Singleton instance shared across the application.</summary>
    public static ComponentLibraryService Instance { get; } = new();

    // Allows subclassing for testing purposes
    protected ComponentLibraryService() { }

    /// <summary>
    /// Returns all library entries (built-in + custom) for the given component type.
    /// </summary>
    public IReadOnlyList<ComponentLibraryEntry> GetEntries(ApparatTyp typ) =>
        _builtIn.Concat(_custom)
                .Where(e => e.ComponentType == typ)
                .ToList();

    /// <summary>
    /// Returns all library entries regardless of type.
    /// </summary>
    public IReadOnlyList<ComponentLibraryEntry> GetAllEntries() =>
        _builtIn.Concat(_custom).ToList();

    /// <summary>
    /// Loads additional (custom/manufacturer) entries from a JSON file.
    /// Existing custom entries are replaced.
    /// </summary>
    public void LoadFromJson(string path)
    {
        var json = File.ReadAllText(path);
        var dto = JsonSerializer.Deserialize<ComponentLibraryDto>(json, _jsonOptions);
        var raw = dto?.Entries ?? new List<ComponentLibraryEntry>();

        // Validate entries: skip those with empty IDs or invalid component types
        var validTypes = Enum.GetValues<ApparatTyp>().ToHashSet();
        _custom = raw
            .Where(e => !string.IsNullOrWhiteSpace(e.Id)
                     && !string.IsNullOrWhiteSpace(e.Name)
                     && validTypes.Contains(e.ComponentType))
            .ToList();

        // Bibliotheken älterer Stände: überholte Standardwerte ersetzen
        foreach (var entry in _custom)
            Utilities.ApparatUtilities.MigrateLegacyParams(entry.ComponentType, entry.Params);
    }

    /// <summary>
    /// Exports all entries (built-in + custom) to a JSON file.
    /// </summary>
    public void SaveToJson(string path)
    {
        var dto = new ComponentLibraryDto { Entries = GetAllEntries().ToList() };
        var json = JsonSerializer.Serialize(dto, _jsonOptions);
        File.WriteAllText(path, json);
    }

    // -------------------------------------------------------------------------
    // Built-in generic standard entries
    // -------------------------------------------------------------------------

    private static List<ComponentLibraryEntry> BuildBuiltInEntries()
    {
        var entries = new List<ComponentLibraryEntry>();

        // ── Filter ────────────────────────────────────────────────────────────
        // Allgemeine Bauarten mit frei gewählten Start-Druckverlusten. Die Filterklasse trägt der
        // Anwender nach dem Datenblatt seines Produkts selbst ein.
        entries.Add(new ComponentLibraryEntry
        {
            Id = "filter-taschen-fein",
            Name = "Taschenfilter fein",
            ComponentType = ApparatTyp.Filter,
            Params = new() { ["dp_Pa"] = "100" }
        });
        entries.Add(new ComponentLibraryEntry
        {
            Id = "filter-taschen-sehr-fein",
            Name = "Taschenfilter sehr fein",
            ComponentType = ApparatTyp.Filter,
            Params = new() { ["dp_Pa"] = "130" }
        });
        entries.Add(new ComponentLibraryEntry
        {
            Id = "filter-kompakt",
            Name = "Kompaktfilter",
            ComponentType = ApparatTyp.Filter,
            Params = new() { ["dp_Pa"] = "80" }
        });
        entries.Add(new ComponentLibraryEntry
        {
            Id = "filter-grob",
            Name = "Grobfilter (Vorfilter)",
            ComponentType = ApparatTyp.Filter,
            Params = new() { ["dp_Pa"] = "50" }
        });

        // ── Schalldämpfer ─────────────────────────────────────────────────────
        entries.Add(new ComponentLibraryEntry
        {
            Id = "sd-1000",
            Name = "Kulissenschalldämpfer L=1000 mm",
            ComponentType = ApparatTyp.Schalldaempfer,
            Params = new() { ["dp_Pa"] = "30" }
        });
        entries.Add(new ComponentLibraryEntry
        {
            Id = "sd-1500",
            Name = "Kulissenschalldämpfer L=1500 mm",
            ComponentType = ApparatTyp.Schalldaempfer,
            Params = new() { ["dp_Pa"] = "40" }
        });
        entries.Add(new ComponentLibraryEntry
        {
            Id = "sd-500",
            Name = "Kulissenschalldämpfer L=500 mm",
            ComponentType = ApparatTyp.Schalldaempfer,
            Params = new() { ["dp_Pa"] = "20" }
        });

        // ── Tropfenabscheider ─────────────────────────────────────────────────
        entries.Add(new ComponentLibraryEntry
        {
            Id = "ta-standard",
            Name = "Tropfenabscheider Standard",
            ComponentType = ApparatTyp.Tropfenabscheider,
            Params = new() { ["dp_Pa"] = "20" }
        });
        entries.Add(new ComponentLibraryEntry
        {
            Id = "ta-hochleistung",
            Name = "Tropfenabscheider Hochleistung",
            ComponentType = ApparatTyp.Tropfenabscheider,
            Params = new() { ["dp_Pa"] = "35" }
        });

        // ── Ventilator ────────────────────────────────────────────────────────
        entries.Add(new ComponentLibraryEntry
        {
            Id = "vent-radial",
            Name = "Radialventilator",
            ComponentType = ApparatTyp.Ventilator,
            Params = new() { ["eta"] = "65" }
        });
        entries.Add(new ComponentLibraryEntry
        {
            Id = "vent-axial",
            Name = "Axialventilator",
            ComponentType = ApparatTyp.Ventilator,
            Params = new() { ["eta"] = "55" }
        });
        entries.Add(new ComponentLibraryEntry
        {
            Id = "vent-ec-radial",
            Name = "EC-Radialventilator (hocheffizient)",
            ComponentType = ApparatTyp.Ventilator,
            Params = new() { ["eta"] = "72" }
        });

        // ── Lufterhitzer (Heizregister) ───────────────────────────────────────
        entries.Add(new ComponentLibraryEntry
        {
            Id = "le-wasser-standard",
            Name = "Warmwasser-Heizregister Standard",
            ComponentType = ApparatTyp.Lufterhitzer,
            Params = new()
            {
                ["dp_Pa"] = "80",
                ["t_out"] = "21",
                ["tw_vl"] = "40",
                ["tw_rl"] = "30",
                ["hydraulic_circuit"] = "Beimischschaltung"
            }
        });
        entries.Add(new ComponentLibraryEntry
        {
            Id = "le-wasser-hochtemp",
            Name = "Warmwasser-Heizregister Hochtemperatur",
            ComponentType = ApparatTyp.Lufterhitzer,
            Params = new()
            {
                ["dp_Pa"] = "100",
                ["t_out"] = "21",
                ["tw_vl"] = "70",
                ["tw_rl"] = "50",
                ["hydraulic_circuit"] = "Drosselschaltung"
            }
        });

        // ── Luftkühler (Kühlregister) ─────────────────────────────────────────
        entries.Add(new ComponentLibraryEntry
        {
            Id = "lk-wasser-standard",
            Name = "Kaltwasser-Kühlregister Standard",
            ComponentType = ApparatTyp.Luftkuehler,
            Params = new()
            {
                ["dp_Pa"] = "80",
                ["t_surface"] = "10",
                ["eps"] = "70",
                ["tw_vl"] = "6",
                ["tw_rl"] = "12",
                ["hydraulic_circuit"] = "Drosselschaltung"
            }
        });
        entries.Add(new ComponentLibraryEntry
        {
            Id = "lk-wasser-effizient",
            Name = "Kaltwasser-Kühlregister (erhöhte Spreizung)",
            ComponentType = ApparatTyp.Luftkuehler,
            Params = new()
            {
                ["dp_Pa"] = "90",
                ["t_surface"] = "12",
                ["eps"] = "65",
                ["tw_vl"] = "8",
                ["tw_rl"] = "16",
                ["hydraulic_circuit"] = "Drosselschaltung"
            }
        });

        // ── Befeuchter ────────────────────────────────────────────────────────
        entries.Add(new ComponentLibraryEntry
        {
            Id = "bf-adiabat",
            Name = "Adiabatbefeuchter (Hochdruck-Sprühbefeuchter)",
            ComponentType = ApparatTyp.Befeuchter,
            Params = new()
            {
                ["dp_Pa"] = "80",
                [Schema.ApparatBauart.ParamKey] = Schema.ApparatBauart.Luftwaescher,
                ["rh_target_pct"] = "90"
            }
        });
        entries.Add(new ComponentLibraryEntry
        {
            Id = "bf-dampf",
            Name = "Dampfbefeuchter",
            ComponentType = ApparatTyp.Befeuchter,
            Params = new()
            {
                ["dp_Pa"] = "60",
                [Schema.ApparatBauart.ParamKey] = Schema.ApparatBauart.Dampfbefeuchter,
                ["dx_gPerKg"] = "2.0",
                ["hvap_kJkg"] = "2676"
            }
        });

        // ── VAV / KVR (mapped to Geraet) ──────────────────────────────────────
        entries.Add(new ComponentLibraryEntry
        {
            Id = "vav-standard",
            Name = "VAV-Regler (Variabler Volumenstromregler)",
            ComponentType = ApparatTyp.Geraet,
            Params = new() { ["dp_Pa"] = "50" }
        });
        entries.Add(new ComponentLibraryEntry
        {
            Id = "kvr-standard",
            Name = "KVR (Konstantvolumenstromregler)",
            ComponentType = ApparatTyp.Geraet,
            Params = new() { ["dp_Pa"] = "30" }
        });
        entries.Add(new ComponentLibraryEntry
        {
            Id = "bsk-standard",
            Name = "BSK (Bypassschaltklappe)",
            ComponentType = ApparatTyp.Geraet,
            Params = new() { ["dp_Pa"] = "20" }
        });

        return entries;
    }
}
