using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.ViewModels;
using System;
using System.Linq;

namespace Lueftungstool.Wpf.Services;

/// <summary>
/// Maps the current state of a <see cref="SchemaViewModel"/> to a
/// <see cref="ControlConceptDefinition"/>.
/// <para>
/// The Schema is the single source of truth for the device inventory and
/// control settings.  This mapper derives a complete, self-consistent
/// control-concept snapshot from the schema without requiring any manual
/// parallel maintenance.
/// </para>
/// <para>
/// Mapping rules (excerpt):
/// <list type="bullet">
///   <item>Fan with <c>RegelTyp</c> starting with "Druckregelung" ⇒ <see cref="FunctionConfig.DruckregelungEnabled"/></item>
///   <item>Lufterhitzer / Luftkühler with "Kaskadenregelung" ⇒ <see cref="FunctionConfig.KaskadenregelungEnabled"/></item>
///   <item>Lufterhitzer present ⇒ <see cref="FunctionConfig.HeizregisterEnabled"/></item>
///   <item>Luftkühler present ⇒ <see cref="FunctionConfig.KuehlregisterEnabled"/></item>
///   <item>Befeuchter present ⇒ <see cref="FunctionConfig.BefeuchterEnabled"/></item>
///   <item>Mischbox / UmluftAbgriff present ⇒ <see cref="FunctionConfig.UmluftEnabled"/></item>
///   <item><see cref="SchemaViewModel.FrostschutzEnabled"/> ⇒ <see cref="SafetyConfig.FrostschutzEnabled"/></item>
///   <item><see cref="SchemaViewModel.ReglBrandfall"/> ⇒ <see cref="SafetyConfig.BrandfallEnabled"/> and <see cref="OperatingModeConfig.Brandfall"/></item>
/// </list>
/// </para>
/// </summary>
public static class SchemaToControlConceptMapper
{
    // ── Keyword constants ────────────────────────────────────────────────────

    private const string DruckregelungPrefix    = "Druckregelung";
    private const string KaskadenregelungPrefix = "Kaskadenregelung";

    // ── Public API ───────────────────────────────────────────────────────────

    /// <summary>
    /// Derives a new <see cref="ControlConceptDefinition"/> from the current
    /// state of <paramref name="schema"/>.
    /// </summary>
    /// <param name="schema">The ventilation-system schema to read from.</param>
    /// <returns>A fresh <see cref="ControlConceptDefinition"/> reflecting the schema.</returns>
    public static ControlConceptDefinition Map(SchemaViewModel schema)
    {
        return new ControlConceptDefinition
        {
            Functions     = MapFunctions(schema),
            Safety        = MapSafety(schema),
            OperatingMode = MapOperatingMode(schema),
        };
    }

    // ── Sub-section mappers ──────────────────────────────────────────────────

    private static FunctionConfig MapFunctions(SchemaViewModel schema)
    {
        var devices = schema.Devices;

        // Pressure control: any fan with a RegelTyp that starts with "Druckregelung"
        bool hasDruckregelung = devices.Any(d =>
            d.Typ == ApparatTyp.Ventilator &&
            !string.IsNullOrWhiteSpace(d.RegelTyp) &&
            d.RegelTyp.StartsWith(DruckregelungPrefix, StringComparison.OrdinalIgnoreCase));

        // Cascade control: any heating/cooling coil with a "Kaskadenregelung" RegelTyp
        bool hasKaskade = devices.Any(d =>
            (d.Typ == ApparatTyp.Lufterhitzer || d.Typ == ApparatTyp.Luftkuehler) &&
            !string.IsNullOrWhiteSpace(d.RegelTyp) &&
            d.RegelTyp.StartsWith(KaskadenregelungPrefix, StringComparison.OrdinalIgnoreCase));

        return new FunctionConfig
        {
            // ── Fans (derived from device inventory) ────────────────────────
            ZuluftventilatorEnabled = devices.Any(d =>
                d.Typ == ApparatTyp.Ventilator &&
                (d.Medium == Medium.Zuluft || d.Medium == Medium.Aussenluft)),

            AbluftventilatorEnabled = devices.Any(d =>
                d.Typ == ApparatTyp.Ventilator &&
                (d.Medium == Medium.Abluft || d.Medium == Medium.Fortluft)),
            // ── Heat recovery (from WRG schema settings) ────────────────────
            WrgEnabled = schema.WrgEnabled,
            WrgTyp     = MapWrgTyp(schema.SelectedWrgTyp),

            // ── Heating / cooling / humidity (derived from device inventory) ─
            HeizregisterEnabled = devices.Any(d => d.Typ == ApparatTyp.Lufterhitzer),
            KuehlregisterEnabled = devices.Any(d => d.Typ == ApparatTyp.Luftkuehler),
            BefeuchterEnabled   = devices.Any(d => d.Typ == ApparatTyp.Befeuchter),
            EntfeuchtungEnabled = false, // no schema-level flag yet

            // ── Air circulation (derived from device inventory) ──────────────
            UmluftEnabled = devices.Any(d =>
                d.Typ == ApparatTyp.Mischbox || d.Typ == ApparatTyp.UmluftAbgriff),
            BypassEnabled = false, // no schema-level flag yet

            // ── Volume control (from Regeltechnik flags) ─────────────────────
            VavEnabled = schema.ReglVav,
            KvrEnabled = schema.ReglKvr,

            // ── Demand-based control ─────────────────────────────────────────
            Co2RegelungEnabled      = schema.ReglCo2Steuerung,
            DruckregelungEnabled    = hasDruckregelung,
            KaskadenregelungEnabled = hasKaskade,
            BedarfsfuehrungEnabled  = schema.ReglBedarfsgefuehrt,
            AnwesenheitEnabled      = schema.ReglAnwesenheit,
        };
    }

    private static SafetyConfig MapSafety(SchemaViewModel schema) =>
        new SafetyConfig
        {
            FrostschutzEnabled = schema.FrostschutzEnabled,
            BrandfallEnabled   = schema.ReglBrandfall,
            // Frostgrenze der Wärmerückgewinnung: der Wert der Auslegung, dort wo sie ihn anwendet.
            WrgFolMin_C        = schema.WrgFolMinWirksam ? schema.FrostLimit_C : null,
            // Filterüberwachung nur beschreiben, wenn auch ein Filter im Schema ist —
            // sonst behauptet der Funktionsbeschrieb eine Überwachung ohne Gerät.
            FilteralarmEnabled = schema.Devices.Any(d => d.Typ == ApparatTyp.Filter),
            // RevisionsschalterEnabled, VentilatorstoerungEnabled
            // keep their defaults (true) — no schema-level flags for these yet.
        };

    private static OperatingModeConfig MapOperatingMode(SchemaViewModel schema) =>
        new OperatingModeConfig
        {
            Brandfall   = schema.ReglBrandfall,
            Nacht       = schema.ReglNachtAuskuehlung,
            Frostschutz = schema.FrostschutzEnabled,
            // Aus, Komfort, Reduziert, Hand keep their defaults (true).
        };

    /// <summary>
    /// Maps the schema's <see cref="WrgTyp"/> enum to the
    /// <see cref="WrgTypConfig"/> used in <see cref="FunctionConfig"/>.
    /// </summary>
    private static WrgTypConfig MapWrgTyp(WrgTyp typ) => typ switch
    {
        WrgTyp.Rotationswaermetauscher => WrgTypConfig.Rotationswaermetauscher,
        WrgTyp.KVS                     => WrgTypConfig.Kreislaufverbund,
        _                              => WrgTypConfig.Plattenwaermetauscher,
    };
}
