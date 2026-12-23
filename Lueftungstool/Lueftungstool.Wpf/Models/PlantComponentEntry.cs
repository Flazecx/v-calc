using CommunityToolkit.Mvvm.ComponentModel;
using Lueftungstool.Wpf.Services;

namespace Lueftungstool.Wpf.Models;

/// <summary>
/// Represents a single component entry in the per-Anlage component registry
/// (<c>AnlageContentVm.PlantComponentRegistry</c>).
/// <para>
/// Each entry captures the component's identity, functional type, origin source,
/// optional link to a schema device, relevance flags for the three document modules
/// (Funktionsbeschrieb, Wartungsdokument, Inbetriebnahme), and meta-information
/// about how the entry was introduced (automatic suggestion vs. manual addition).
/// </para>
/// </summary>
public partial class PlantComponentEntry : ObservableObject
{
    // ── Constructor ───────────────────────────────────────────────────────

    /// <summary>
    /// Initialises the maintenance interval suggestion for the default component type
    /// so that <see cref="SuggestedMaintenanceInterval"/> and
    /// <see cref="EffectiveMaintenanceInterval"/> are always populated even when
    /// <see cref="Typ"/> is not set explicitly in an object initialiser
    /// (which would trigger <see cref="OnTypChanged"/>).
    /// </summary>
    public PlantComponentEntry()
    {
        var suggestion = MaintenanceIntervalSuggestionService.SuggestInterval(typ);
        suggestedMaintenanceInterval = suggestion;
        effectiveMaintenanceInterval = suggestion;
    }

    // ── Identity ──────────────────────────────────────────────────────────

    /// <summary>Stable unique identifier for this registry entry.</summary>
    public Guid Id { get; init; } = Guid.NewGuid();

    /// <summary>Short name / label for the component (e.g. "Zuluftventilator").</summary>
    [ObservableProperty]
    private string name = string.Empty;

    /// <summary>Optional longer designation used in document output.</summary>
    [ObservableProperty]
    private string bezeichnung = string.Empty;

    // ── Classification ────────────────────────────────────────────────────

    /// <summary>Functional type of the component.</summary>
    [ObservableProperty]
    private PlantComponentType typ;

    /// <summary>
    /// Origin source of this entry.
    /// Indicates whether the entry was derived from the schema, from the control
    /// concept, or added manually.
    /// Defaults to <see cref="PlantComponentSource.Manual"/> so that entries
    /// created without an explicit source are treated as user-added.
    /// </summary>
    public PlantComponentSource Source { get; init; } = PlantComponentSource.Manual;

    /// <summary>
    /// Optional reference to the schema device that this entry was derived from.
    /// Set when <see cref="Source"/> is <see cref="PlantComponentSource.SchemaDerived"/>
    /// and links back to the corresponding device identifier in
    /// <c>SchemaViewModel.Devices</c>.
    /// </summary>
    public Guid? SchemaDeviceId { get; init; }

    /// <summary>
    /// Nummer des Apparats im Schema (<c>DeviceViewModel.Id</c>), von dem der Eintrag stammt. Zwei
    /// Filter heissen oft gleich; an der Nummer sind sie auseinanderzuhalten.
    /// </summary>
    public int? SchemaApparatId { get; init; }

    /// <summary>Luftstrang des Apparats im Schema (AUL, ZUL, ABL oder FOL).</summary>
    public string? Luftstrang { get; init; }

    /// <summary>
    /// Optional reference to the room that this entry was derived from.
    /// Set when <see cref="Source"/> is <see cref="PlantComponentSource.RoomBookDerived"/>
    /// and links back to the corresponding <c>RoomRowViewModel.RoomId</c>
    /// in the project room book.
    /// </summary>
    public string? RoomId { get; init; }

    // ── Document relevance flags ──────────────────────────────────────────

    /// <summary>
    /// When <c>true</c> this component is considered relevant for the
    /// Funktionsbeschrieb document module.
    /// </summary>
    [ObservableProperty]
    private bool relevantForFunktionsbeschrieb;

    /// <summary>
    /// When <c>true</c> this component is considered relevant for the
    /// Wartungsdokument module.
    /// </summary>
    [ObservableProperty]
    private bool relevantForWartungsdokument;

    /// <summary>
    /// When <c>true</c> this component is considered relevant for the
    /// Inbetriebnahme (commissioning protocol) module.
    /// </summary>
    [ObservableProperty]
    private bool relevantForInbetriebnahme;

    // ── Lifecycle state ───────────────────────────────────────────────────

    /// <summary>
    /// When <c>true</c> the entry is active and participates in all document modules
    /// and re-generation logic.
    /// All new entries default to <c>true</c>, regardless of their
    /// <see cref="Source"/>.
    /// <para>
    /// For <see cref="PlantComponentSource.Manual"/> entries this flag is always
    /// kept as <c>true</c> – manual entries should be removed entirely via
    /// <c>PlantComponentsViewModel.RemoveSelectedCommand</c> rather than deactivated.
    /// </para>
    /// <para>
    /// For auto-derived entries (<see cref="PlantComponentSource.SchemaDerived"/>,
    /// <see cref="PlantComponentSource.ControlConceptDerived"/>,
    /// <see cref="PlantComponentSource.RoomBookDerived"/>) setting this to
    /// <c>false</c> suppresses the entry without physically deleting it, so that
    /// re-generation can detect and respect the user's deliberate choice.
    /// </para>
    /// </summary>
    [ObservableProperty]
    private bool isActive = true;

    /// <summary>
    /// When <c>true</c> the entry is explicitly suppressed from all document output.
    /// Suppression is independent of <see cref="IsActive"/>: an active entry can still
    /// be suppressed from appearing in documents while remaining part of the registry
    /// (e.g. for re-generation reference).
    /// <para>
    /// Like <see cref="IsActive"/>, this flag is meaningful for auto-derived entries
    /// only.  Use <c>PlantComponentsViewModel.RemoveSelectedCommand</c> to fully
    /// remove manual entries instead.
    /// </para>
    /// </summary>
    [ObservableProperty]
    private bool isSuppressed;

    // ── Origin meta-information ───────────────────────────────────────────

    /// <summary>
    /// <c>true</c> when the entry was proposed automatically (e.g. by a suggestion
    /// service); <c>false</c> when the user added or confirmed it manually.
    /// </summary>
    [ObservableProperty]
    private bool isAutoSuggested;

    /// <summary>
    /// Human-readable description of how / why this entry was added to the registry
    /// (e.g. "Abgeleitet aus Schemaapparat", "Manuell ergänzt").
    /// </summary>
    [ObservableProperty]
    private string herkunft = string.Empty;

    // ── Optional document label ───────────────────────────────────────────

    /// <summary>
    /// Optional label used specifically in document output, overriding
    /// <see cref="Name"/> when non-empty.
    /// </summary>
    [ObservableProperty]
    private string dokumentBezeichnung = string.Empty;

    // ── Maintenance interval ──────────────────────────────────────────────

    /// <summary>
    /// Maintenance interval automatically suggested by
    /// <see cref="MaintenanceIntervalSuggestionService"/> based on <see cref="Typ"/>.
    /// Updated automatically whenever <see cref="Typ"/> changes.
    /// <c>null</c> when no suggestion applies to this component type.
    /// </summary>
    [ObservableProperty]
    private string? suggestedMaintenanceInterval;

    /// <summary>
    /// The effective maintenance interval that is actually used.
    /// <list type="bullet">
    ///   <item>When <see cref="MaintenanceIntervalSource"/> is
    ///         <see cref="MaintenanceIntervalSource.Auto"/>, this always equals
    ///         <see cref="SuggestedMaintenanceInterval"/>.</item>
    ///   <item>When <see cref="MaintenanceIntervalSource"/> is
    ///         <see cref="MaintenanceIntervalSource.Manual"/>, this holds the
    ///         user-defined override value.</item>
    /// </list>
    /// </summary>
    [ObservableProperty]
    private string? effectiveMaintenanceInterval;

    /// <summary>
    /// Indicates whether the <see cref="EffectiveMaintenanceInterval"/> was derived
    /// automatically (<see cref="MaintenanceIntervalSource.Auto"/>) or set by the
    /// user (<see cref="MaintenanceIntervalSource.Manual"/>).
    /// </summary>
    [ObservableProperty]
    private MaintenanceIntervalSource maintenanceIntervalSource = MaintenanceIntervalSource.Auto;

    /// <summary>
    /// Sets a manual maintenance interval, overriding the automatic suggestion.
    /// Sets <see cref="MaintenanceIntervalSource"/> to
    /// <see cref="MaintenanceIntervalSource.Manual"/> and updates
    /// <see cref="EffectiveMaintenanceInterval"/>.
    /// </summary>
    /// <param name="interval">The interval string to apply (e.g. "Jährlich").</param>
    public void SetManualMaintenanceInterval(string interval)
    {
        MaintenanceIntervalSource    = MaintenanceIntervalSource.Manual;
        EffectiveMaintenanceInterval = interval;
    }

    /// <summary>
    /// Resets the maintenance interval to the automatic suggestion.
    /// Sets <see cref="MaintenanceIntervalSource"/> to
    /// <see cref="MaintenanceIntervalSource.Auto"/> and restores
    /// <see cref="EffectiveMaintenanceInterval"/> from
    /// <see cref="SuggestedMaintenanceInterval"/>.
    /// </summary>
    public void ResetToSuggestedInterval()
    {
        MaintenanceIntervalSource    = MaintenanceIntervalSource.Auto;
        EffectiveMaintenanceInterval = SuggestedMaintenanceInterval;
    }

    // ── Property-change hooks ─────────────────────────────────────────────

    /// <summary>
    /// When the component type changes, re-compute the automatic suggestion and,
    /// if no manual override is active, propagate the new suggestion to
    /// <see cref="EffectiveMaintenanceInterval"/>.
    /// </summary>
    partial void OnTypChanged(PlantComponentType value)
    {
        var suggestion = MaintenanceIntervalSuggestionService.SuggestInterval(value);
        SuggestedMaintenanceInterval = suggestion;
        if (MaintenanceIntervalSource == MaintenanceIntervalSource.Auto)
            EffectiveMaintenanceInterval = suggestion;
    }
}
