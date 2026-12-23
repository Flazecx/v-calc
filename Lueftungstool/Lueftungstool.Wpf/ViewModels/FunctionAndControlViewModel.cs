using CommunityToolkit.Mvvm.ComponentModel;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services;
using System.Collections.ObjectModel;

namespace Lueftungstool.Wpf.ViewModels;

/// <summary>
/// Container ViewModel for the unified "Funktion &amp; Regelung" module.
/// Holds references to the per-Anlage <see cref="SchemaViewModel"/> (used by the
/// Regeltechnik sub-tab) and the <see cref="FunctionalDescriptionViewModel"/>
/// (used by the Funktionsbeschrieb sub-tab) so that both sub-tabs operate on the
/// same underlying data and remain live-synchronized via PropertyChanged propagation.
/// </summary>
public partial class FunctionAndControlViewModel : ObservableObject
{
    /// <summary>
    /// Per-Anlage schema — provides Regeltechnik flags, I/O list, and control concept.
    /// Bound as DataContext of the embedded <c>RegeltechnikView</c>.
    /// </summary>
    public SchemaViewModel Schema { get; }

    /// <summary>
    /// Functional description document — provides text-block options and live preview.
    /// Bound to the Funktionsbeschrieb section within <c>AusgabeView</c>.
    /// </summary>
    public FunctionalDescriptionViewModel FunctionalDescription { get; }

    /// <summary>Display name of the Anlage (used in breadcrumb / context line).</summary>
    public string AnlageName { get; }

    /// <summary>
    /// Per-Anlage central component registry shared across all document modules.
    /// The same instance that is held by <c>AnlageContentVm.PlantComponentRegistry</c>
    /// so that this module can read and contribute to the unified component list.
    /// </summary>
    public ObservableCollection<PlantComponentEntry> PlantComponentRegistry { get; }

    /// <summary>
    /// ViewModel for the "Komponenten" sub-tab.
    /// Surfaces the shared <see cref="PlantComponentRegistry"/> with editing
    /// commands so the user can manage document-relevant components centrally.
    /// </summary>
    public PlantComponentsViewModel PlantComponents { get; }

    /// <summary>
    /// Panel that shows the change-impact entries produced by the most recent rebuild.
    /// Updated by <see cref="ApplySnapshot"/> via <see cref="AnlageContentVm"/>.
    /// </summary>
    public ChangeImpactPanelViewModel ChangeImpactPanel { get; } = new();

    /// <summary>Currently active sub-tab index within this module.</summary>
    [ObservableProperty]
    private int selectedSubTab;

    /// <summary>
    /// Currently active section index within the Ausgabe sub-tab
    /// (0 = Funktionsbeschrieb, 1 = I/O-Liste).
    /// </summary>
    [ObservableProperty]
    private int selectedAusgabeSection;

    // ── Snapshot state ────────────────────────────────────────────────────

    // Persistent baseline from the end of the previous ApplySnapshot() cycle.
    // Using persistent state instead of a point-in-time snapshot avoids a
    // timing issue: when a Regeltechnik property changes (e.g. ReglCo2Steuerung),
    // UpdateIoList() runs synchronously in the same PropertyChanged cascade
    // *before* RebuildPlantComponentRegistry() calls TakeSnapshot().  A naive
    // snapshot would read the already-updated IoList, missing the IO diff.
    // By persisting the "after" state of each cycle, the next TakeSnapshot()
    // uses the true pre-change baseline regardless of intermediate updates.
    private List<string> _persistedComponentNames = new();
    private List<IoEntry> _persistedIoEntries      = new();

    private List<string> _componentNamesBefore = new();
    private List<IoEntry> _ioEntriesBefore      = new();

    /// <param name="schema">Per-Anlage SchemaViewModel — must be the same instance used
    /// by the other Anlage sub-tabs so that data stays consistent.</param>
    /// <param name="functionalDescription">Per-Anlage FunctionalDescriptionViewModel — owned
    /// by the calling <see cref="AnlageContentVm"/>; never shared across Anlagen.</param>
    /// <param name="anlageName">Human-readable Anlage name for context display.</param>
    /// <param name="plantComponentRegistry">
    /// Per-Anlage component registry — the same <see cref="ObservableCollection{T}"/>
    /// instance held by <c>AnlageContentVm</c>.
    /// </param>
    public FunctionAndControlViewModel(
        SchemaViewModel schema,
        FunctionalDescriptionViewModel functionalDescription,
        string anlageName,
        ObservableCollection<PlantComponentEntry> plantComponentRegistry,
        AppNotificationService? notifications = null)
    {
        Schema = schema;
        FunctionalDescription = functionalDescription;
        AnlageName = anlageName;
        PlantComponentRegistry = plantComponentRegistry;
        _notifications = notifications ?? AppNotificationService.Instance;
        PlantComponents = new PlantComponentsViewModel(plantComponentRegistry, _notifications);
    }

    private readonly AppNotificationService _notifications;

    // ── Snapshot / diff API used by AnlageContentVm ───────────────────────

    /// <summary>
    /// Prepares the baseline for the upcoming diff.  Uses the persisted state
    /// from the <em>previous</em> <see cref="ApplySnapshot"/> cycle so that IO
    /// changes that occurred earlier in the same PropertyChanged cascade (e.g.
    /// <c>UpdateIoList()</c> running before <c>RebuildPlantComponentRegistry()</c>)
    /// are correctly detected.
    /// Call this <em>before</em> any rebuild operation.
    /// </summary>
    public void TakeSnapshot()
    {
        _componentNamesBefore = new List<string>(_persistedComponentNames);
        _ioEntriesBefore      = new List<IoEntry>(_persistedIoEntries);
    }

    /// <summary>
    /// Computes the change-impact diff between the baseline captured by
    /// <see cref="TakeSnapshot"/> and the current state, then pushes the results
    /// into <see cref="ChangeImpactPanel"/> and persists the current state as the
    /// baseline for the <em>next</em> cycle.
    /// Call this <em>after</em> the rebuild operation has completed.
    /// </summary>
    /// <param name="trigger">
    /// Optional trigger describing the user action that caused the rebuild.
    /// Forwarded to <see cref="ChangeImpactPanel"/> and the global notification.
    /// </param>
    public void ApplySnapshot(ChangeTrigger? trigger = null)
    {
        var componentsBefore = _componentNamesBefore
            .Select(n => new PlantComponentEntry { Name = n });

        var impacts = PlantComponentDiffService.DiffAll(
            componentsBefore,
            PlantComponentRegistry,
            _ioEntriesBefore,
            Schema.IoList);

        ChangeImpactPanel.SetEntries(impacts, trigger);

        // Persist the current state as the baseline for the next rebuild cycle.
        _persistedComponentNames = PlantComponentRegistry.Select(e => e.Name).ToList();
        _persistedIoEntries = Schema.IoList.Select(e => new IoEntry
        {
            Tag         = e.Tag,
            Bezeichnung = e.Bezeichnung,
            Richtung    = e.Richtung,
            Signal      = e.Signal,
        }).ToList();

        // Fire a global toast so the user sees the effect immediately,
        // regardless of which tab is currently visible.
        if (impacts.Count > 0)
        {
            _notifications.ShowFromChangeImpact(
                trigger?.Label ?? "Funktion & Regelung aktualisiert",
                impacts,
                source: "Funktion & Regelung");

            // Änderungsprotokoll (Issue #432): je Auswirkung eine Zeile.
            // "+" = neu, "−" = entfernt, sonst geändert (Detail = "alt → neu", falls vorhanden).
            foreach (var e in impacts)
            {
                var (alt, neu) = e.KindSymbol switch
                {
                    "+" => ("—", "hinzugefügt"),
                    "−" => ("vorhanden", "entfernt"),
                    _   => SplitDetail(e.Detail),
                };
                ChangeLogService.Instance.Record(e.Subject, alt, neu, tab: "Funktion & Regelung");
            }
        }
    }

    /// <summary>Zerlegt ein "alt → neu"-Detail in die beiden Werte (Fallback: geändert).</summary>
    private static (string alt, string neu) SplitDetail(string? detail)
    {
        if (!string.IsNullOrWhiteSpace(detail) && detail.Contains('→'))
        {
            var parts = detail.Split('→', 2);
            return (parts[0].Trim(), parts[1].Trim());
        }
        return ("—", string.IsNullOrWhiteSpace(detail) ? "geändert" : detail!.Trim());
    }
}
