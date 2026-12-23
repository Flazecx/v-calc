using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services;
using System.Collections.Specialized;
using System.ComponentModel;

namespace Lueftungstool.Wpf.ViewModels;

public partial class SchemaViewModel
{
    // ── Derived control-concept ──────────────────────────────────────────────

    private ControlConceptDefinition _derivedControlConcept = new();

    /// <summary>
    /// The trigger that caused the most recent <see cref="DerivedControlConcept"/>
    /// rebuild.  Set by the Regeltechnik / device-change handlers before calling
    /// <see cref="RebuildDerivedControlConcept"/> and consumed (cleared) by
    /// <see cref="ConsumeLastChangeTrigger"/> in <c>AnlageContentVm</c>.
    /// </summary>
    public ChangeTrigger? LastChangeTrigger { get; set; }

    /// <summary>
    /// Stores user-editable <see cref="ControlConceptDefinition"/> values that
    /// are not automatically derivable from the schema state (e.g. setpoints,
    /// startup logic, frost-protection strategy).
    /// <para>
    /// Set via <see cref="RestoreControlConceptUserValues"/> when loading a
    /// persisted project.  <c>null</c> when no values have been saved yet
    /// (e.g. when a freshly created or legacy project is loaded), in which case
    /// all non-derived fields use their built-in defaults.
    /// </para>
    /// </summary>
    private ControlConceptDefinition? _controlConceptUserValues;

    /// <summary>
    /// A <see cref="ControlConceptDefinition"/> automatically derived from the
    /// current schema state (devices, WRG settings, Regeltechnik flags),
    /// merged with any persisted user-editable overrides.
    /// <para>
    /// The value is rebuilt whenever any relevant schema property or device
    /// changes, so consumers always receive an up-to-date snapshot.
    /// </para>
    /// </summary>
    public ControlConceptDefinition DerivedControlConcept => _derivedControlConcept;

    /// <summary>
    /// Rebuilds <see cref="DerivedControlConcept"/> from the current schema
    /// state, then overlays any persisted user-editable values, and notifies
    /// observers via <see cref="System.ComponentModel.INotifyPropertyChanged"/>.
    /// Called automatically by the registered change hooks; may also be
    /// called manually after bulk data imports (e.g. after
    /// <c>ApplySchemaDto</c>).
    /// </summary>
    public void RebuildDerivedControlConcept()
    {
        var derived = SchemaToControlConceptMapper.Map(this);
        MergeUserValues(derived, _controlConceptUserValues);
        // Sequenzen, die es noch nicht gibt, entstehen gleich mit Startwerten
        var heizSequenzNeu = derived.HeaterSequence is null;
        var kuehlSequenzNeu = derived.CoolerSequence is null;
        EnsureDefaultOperatingStagePrograms(derived);
        EnsureDefaultFanSequence(derived);
        // Stufen, die noch ihre Startwerte tragen, sind ein Anteil der Auslegungsluftmenge
        SetzeStufenLuftmengen(derived);
        EnsureDefaultWrgSequence(derived);
        EnsureDefaultHeaterSequence(derived);
        EnsureDefaultCoolerSequence(derived);
        EnsureDefaultHumidifierSequence(derived);
        EnsureDefaultSafetySequence(derived);
        UebernehmeDetailSollwerte(derived, heizSequenzNeu, kuehlSequenzNeu);
        // Schalter, die auch an anderer Stelle stehen (Regelart, Regelfunktion), folgen ihrer Quelle
        GleicheVerknuepfteSchalterAb(derived);
        _derivedControlConcept = derived;
        OnPropertyChanged(nameof(DerivedControlConcept));
        RebuildOperatingStageRows();
        SyncSequenceModulesFromModel();
        SpiegleSequenzenInDetails();
        // die Funktionssequenzen nennen Zeiten und Grenzwerte der Sequenz-Editoren
        UpdateFunktionsSequenzen();
        RebuildFunctionBlocks();
        RebuildRegelkreise();
    }

    private bool SetzeStufenLuftmengen(ControlConceptDefinition konzept)
    {
        if (konzept.FanSequence is null)
            return false;

        return MsrlOperatingStageDefaults.FuehreLuftmengenNach(
            konzept.FanSequence,
            konzept.OperatingStagePrograms.FirstOrDefault(),
            SupplySideVdot_m3h,
            ExtractSideVdot_m3h);
    }

    /// <summary>
    /// Führt Betriebsstufen, die noch ihre Startwerte tragen, der Auslegungsluftmenge nach.
    /// Aufgerufen, wenn sich die Luftmenge einer Seite ändert – die Stufen stünden sonst auf
    /// Anteilen einer Luftmenge, die es nicht mehr gibt.
    /// </summary>
    private void FuehreBetriebsstufenNach()
    {
        if (!SetzeStufenLuftmengen(_derivedControlConcept))
            return;

        OnPropertyChanged(nameof(DerivedControlConcept));
        RebuildOperatingStageRows();
        UpdateFunktionsSequenzen();
        RebuildFunctionBlocks();
    }

    /// <summary>
    /// Stores the given <paramref name="saved"/> definition as the user-value
    /// source and triggers a rebuild of <see cref="DerivedControlConcept"/>.
    /// Call this after loading a persisted project to restore non-derived
    /// values such as setpoints and startup logic.
    /// <para>
    /// Passing <c>null</c> clears any previously stored user values so that
    /// the next rebuild uses built-in defaults for all non-derived fields.
    /// </para>
    /// </summary>
    public void RestoreControlConceptUserValues(ControlConceptDefinition? saved)
    {
        _controlConceptUserValues = saved;
        RebuildDerivedControlConcept();

        // Der Sequenztext und die Auswahl der Sequenz-Editoren hängen am eben geladenen
        // Stufenprogramm. Ohne diesen Neuaufbau nannte der Funktionsbeschrieb nach dem Öffnen
        // einer Projektdatei die Startwerte der Stufen statt der gespeicherten.
        RebuildSequenceEditorModules();
        UpdateFunktionsSequenzen();
        RebuildFunctionBlocks();
    }

    /// <summary>
    /// Reads and clears <see cref="LastChangeTrigger"/>.
    /// Called by <c>AnlageContentVm.RebuildPlantComponentRegistry</c> so that
    /// the trigger is used exactly once and then discarded.
    /// </summary>
    public ChangeTrigger? ConsumeLastChangeTrigger()
    {
        var trigger = LastChangeTrigger;
        LastChangeTrigger = null;
        return trigger;
    }

    /// <summary>
    /// Eine neu entstandene Sequenz beginnt mit dem Zuluft-Sollwert, der in der Detailkarte des
    /// Apparats schon eingetragen ist – nicht mit dem Startwert daneben.
    /// </summary>
    private void UebernehmeDetailSollwerte(ControlConceptDefinition derived, bool heizSequenzNeu, bool kuehlSequenzNeu)
    {
        var o = FunktionsbeschriebDetails;
        if (o is null) return;

        if (heizSequenzNeu && derived.HeaterSequence is { } h
            && Lueftungstool.Core.Parsing.Parse.DoubleOrNull(o.SollZulufttemperaturHeizfall) is double heizen)
            h.SollwertZuluft_C = heizen;

        if (kuehlSequenzNeu && derived.CoolerSequence is { } k
            && Lueftungstool.Core.Parsing.Parse.DoubleOrNull(o.SollZulufttemperaturKuehlung) is double kuehlen)
            k.SollwertZuluft_C = kuehlen;
    }

    // ── Private merge helper ─────────────────────────────────────────────────

    /// <summary>
    /// Copies user-editable fields from <paramref name="userValues"/> into the
    /// freshly mapped <paramref name="derived"/> concept.
    /// Only fields that cannot be derived from the schema state are overwritten.
    /// </summary>
    private static void MergeUserValues(
        ControlConceptDefinition derived,
        ControlConceptDefinition? userValues)
    {
        if (userValues is null)
            return;

        // Setpoints are entirely user-defined – not derived from schema.
        derived.Setpoints = userValues.Setpoints;

        // Startup / release logic is user-defined.
        derived.OperatingMode.Startlogik = userValues.OperatingMode.Startlogik;

        // Frost-protection strategy is user-defined.
        derived.Safety.Froststrategie = userValues.Safety.Froststrategie;

        // Operating-stage programs are user-editable and must survive rebuilds.
        if (userValues.OperatingStagePrograms is { Count: > 0 })
            derived.OperatingStagePrograms = userValues.OperatingStagePrograms;

        // Generalized fan sequence is user-editable; prefer it over the legacy list.
        if (userValues.FanSequence is not null)
            derived.FanSequence = userValues.FanSequence;

        // Module-specific sequence definitions are user-editable.
        if (userValues.WrgSequence is not null)
            derived.WrgSequence = userValues.WrgSequence;
        if (userValues.HeaterSequence is not null)
            derived.HeaterSequence = userValues.HeaterSequence;
        if (userValues.CoolerSequence is not null)
            derived.CoolerSequence = userValues.CoolerSequence;
        if (userValues.HumidifierSequence is not null)
            derived.HumidifierSequence = userValues.HumidifierSequence;
        if (userValues.SafetySequence is not null)
            derived.SafetySequence = userValues.SafetySequence;

        // Betriebsartabhängige Regelkreis-Sollwerte sind reine Nutzerdaten.
        if (userValues.RegelkreisSollwerte is { Count: > 0 })
            derived.RegelkreisSollwerte = userValues.RegelkreisSollwerte;
    }

    /// <summary>
    /// Seeds a default CO₂ fan-stage program when the derived concept has none
    /// and the schema qualifies for one (see <see cref="ShouldSeedOperatingStageProgram"/>).
    /// </summary>
    private static void EnsureDefaultOperatingStagePrograms(ControlConceptDefinition derived)
    {
        if (derived.OperatingStagePrograms.Count > 0)
            return;

        if (!ShouldSeedOperatingStageProgram(derived))
            return;

        derived.OperatingStagePrograms.Add(
            MsrlOperatingStageDefaults.CreateCo2FanStageProgram(
                nominalSupplyAirflow_m3h: 0,
                nominalExtractAirflow_m3h: 0));
    }

    /// <summary>
    /// Ensures <see cref="ControlConceptDefinition.FanSequence"/> is populated.
    /// <para>
    /// Migration order:
    /// <list type="number">
    ///   <item>If <see cref="ControlConceptDefinition.FanSequence"/> is already set → nothing to do.</item>
    ///   <item>If legacy <see cref="ControlConceptDefinition.OperatingStagePrograms"/> exist → migrate 1:1.</item>
    ///   <item>If a fan with a demand trigger exists → seed the CO₂ default.</item>
    /// </list>
    /// </para>
    /// </summary>
    private static void EnsureDefaultFanSequence(ControlConceptDefinition derived)
    {
        if (derived.FanSequence is not null)
            return;

        // Migrate from legacy OperatingStagePrograms if available.
        var legacyProgram = derived.OperatingStagePrograms.FirstOrDefault();
        if (legacyProgram is not null)
        {
            derived.FanSequence = FanSequenceDefinition.FromLegacyProgram(legacyProgram);
            return;
        }

        // No legacy data – seed a default only when relevant.
        if (!ShouldSeedOperatingStageProgram(derived))
            return;

        derived.FanSequence = MsrlOperatingStageDefaults.CreateDefaultCo2FanSequence(
            nominalSupplyAirflow_m3h: 0,
            nominalExtractAirflow_m3h: 0);
    }

    private static bool ShouldSeedOperatingStageProgram(ControlConceptDefinition derived)
    {
        var hasFan =
            derived.Functions.ZuluftventilatorEnabled ||
            derived.Functions.AbluftventilatorEnabled;

        var hasDemandStageTrigger =
            derived.Functions.Co2RegelungEnabled ||
            derived.Functions.BedarfsfuehrungEnabled;

        return hasFan && hasDemandStageTrigger;
    }

    private static void EnsureDefaultWrgSequence(ControlConceptDefinition derived)
    {
        if (derived.WrgSequence is not null) return;
        if (!derived.Functions.WrgEnabled) return;
        derived.WrgSequence = new WrgSequenceDefinition
        {
            WrgTyp = derived.Functions.WrgTyp,
        };
    }

    private static void EnsureDefaultHeaterSequence(ControlConceptDefinition derived)
    {
        if (derived.HeaterSequence is not null) return;
        if (!derived.Functions.HeizregisterEnabled) return;
        derived.HeaterSequence = new HeaterSequenceDefinition
        {
            SollwertZuluft_C = derived.Setpoints.SollZulufttemperaturHeizen,
            FrostschutzEnabled = derived.Safety.FrostschutzEnabled,
            Froststrategie = derived.Safety.Froststrategie,
            KaskadenregelungEnabled = derived.Functions.KaskadenregelungEnabled,
            WrgVorrangEnabled = derived.Functions.WrgEnabled,
        };
    }

    private static void EnsureDefaultCoolerSequence(ControlConceptDefinition derived)
    {
        if (derived.CoolerSequence is not null) return;
        if (!derived.Functions.KuehlregisterEnabled) return;
        derived.CoolerSequence = new CoolerSequenceDefinition
        {
            SollwertZuluft_C = derived.Setpoints.SollZulufttemperaturKuehlen,
            KaskadenregelungEnabled = derived.Functions.KaskadenregelungEnabled,
            FreeCoolingVorrangEnabled = derived.Functions.BypassEnabled,
        };
    }

    private static void EnsureDefaultHumidifierSequence(ControlConceptDefinition derived)
    {
        if (derived.HumidifierSequence is not null) return;
        if (!derived.Functions.BefeuchterEnabled) return;
        derived.HumidifierSequence = new HumidifierSequenceDefinition
        {
            SollwertMin_Percent = derived.Setpoints.FeuchteSollwertMin,
            SollwertMax_Percent = derived.Setpoints.FeuchteSollwertMax,
        };
    }

    private static void EnsureDefaultSafetySequence(ControlConceptDefinition derived)
    {
        // Die Sequenz gibt es immer: ihr Editor ist stets erreichbar, und eine Eingabe dort
        // braucht ein Ziel. Was eingeschaltet ist, bestimmen weiterhin die Schalter darin.
        if (derived.SafetySequence is not null) return;
        derived.SafetySequence = new SafetySequenceDefinition
        {
            FrostschutzEnabled = derived.Safety.FrostschutzEnabled,
            Froststrategie = derived.Safety.Froststrategie,
            BrandfallEnabled = derived.Safety.BrandfallEnabled,
            FreigabeLogik = derived.OperatingMode.Startlogik,
        };
    }

    private void InitControlConcept()
    {
        // Schema-level properties that affect the control concept but are not
        // Regeltechnik flags (those are handled by InitRegeltechnik).
        PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is
                nameof(WrgEnabled) or
                nameof(SelectedWrgTyp) or
                nameof(FrostschutzEnabled))
            {
                OnRegeltechnikStateChanged();
            }
            else if (e.PropertyName is nameof(FrostLimit_C_text))
            {
                // «FOL min» der Auslegung ist die Frostgrenze der Wärmerückgewinnung im
                // Funktionsbeschrieb und im Regelkreis: beide folgen der Eingabe.
                RebuildDerivedControlConcept();
            }
        };

        // Per-device property subscriptions: Typ and Medium changes affect which
        // device types are present and which fan direction is active. RegelTyp is
        // already handled by OnRegeltechnikDeviceChanged in InitRegeltechnik.
        Devices.CollectionChanged += (_, e) =>
        {
            if (e.NewItems != null)
                foreach (DeviceViewModel dev in e.NewItems)
                    dev.PropertyChanged += OnControlConceptDevicePropertyChanged;
            if (e.OldItems != null)
                foreach (DeviceViewModel dev in e.OldItems)
                    dev.PropertyChanged -= OnControlConceptDevicePropertyChanged;
            // No rebuild here — InitRegeltechnik's handler already calls
            // OnRegeltechnikStateChanged() for CollectionChanged events.
        };

        foreach (var dev in Devices)
            dev.PropertyChanged += OnControlConceptDevicePropertyChanged;

        // Initial build so the property is never null/stale.
        RebuildDerivedControlConcept();
    }

    private void OnControlConceptDevicePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        // Typ and Medium changes affect the control concept but are not covered
        // by the Regeltechnik flag handler. RegelTyp is handled by
        // OnRegeltechnikDeviceChanged, so it's excluded here to avoid double-rebuild.
        if (e.PropertyName is
            nameof(DeviceViewModel.Typ) or
            nameof(DeviceViewModel.Medium))
        {
            OnRegeltechnikStateChanged();
        }
    }
}
