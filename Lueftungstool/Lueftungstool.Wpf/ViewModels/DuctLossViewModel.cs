using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lueftungstool.Core.DuctNetwork;
using Lueftungstool.Core.PressureLoss;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;


namespace Lueftungstool.Wpf.ViewModels;

public partial class DuctSegmentViewModel : ObservableObject
{
    [ObservableProperty] private int nr;
    [ObservableProperty] private double vdotM3h;
    /// <summary>
    /// Die Zeile folgt dem Volumenstrom der Anlage (ihrer Luftseite). Ein von Hand
    /// eingetragener Wert schaltet die Automatik aus; sie lässt sich wieder einschalten.
    /// Wird mit dem Projekt gespeichert.
    /// </summary>
    [ObservableProperty] private bool autoVdot = true;
    [ObservableProperty] private string label = "";
    [ObservableProperty] private bool isAutoFromSchema;
    [ObservableProperty] private int? sourceDeviceId;

    /// <summary>
    /// Zeile stammt aus dem Leitungsnetz-Tab (Knopf «Ergebnis übernehmen»). Sie bleibt eine
    /// gewöhnliche, frei änderbare Zeile; die Kennzeichnung dient nur dazu, sie bei einer
    /// erneuten Übernahme zu ersetzen und Abweichungen zum Netz anzuzeigen.
    /// </summary>
    [ObservableProperty] private bool isFromLeitungsnetz;

    // verhindert, dass das automatische Setzen (aus Anlageninfo) AutoVdot deaktiviert
    private bool _suppressAutoVdotDisable;

    public void SetVdotFromDefault(double vdot)
    {
        _suppressAutoVdotDisable = true;
        try { VdotM3h = vdot; }
        finally { _suppressAutoVdotDisable = false; }
    }

    partial void OnVdotM3hChanged(double value)
    {
        // wenn wir programmgesteuert setzen, Auto nicht ausschalten
        if (_suppressAutoVdotDisable) return;

        // wenn User im Grid tippt -> Auto aus
        if (AutoVdot && value > 0)
            AutoVdot = false;
    }

    [ObservableProperty] private DuctItemType itemType = DuctItemType.Kanal;

    [ObservableProperty] private double widthM;
    [ObservableProperty] private double heightM;
    [ObservableProperty] private double diameterM;

    [ObservableProperty] private string material = "Lüftungskanal Blech";
    [ObservableProperty] private double roughnessMm = 0.15;

    [ObservableProperty] private double lengthM;
    [ObservableProperty] private double zetaSum;
    [ObservableProperty] private double deviceDpPa;

    // Ergebnisse (nullable => bei Gerät leer)
    [ObservableProperty] private double? areaM2;
    [ObservableProperty] private double? dhM;
    [ObservableProperty] private double? velocityMps;

    /// <summary>
    /// Plausibilitäts-Warnung: Luftgeschwindigkeit über dem v_max-Richtwert
    /// (abhängig von V̇ und Betriebsstunden, gleiche Logik wie der Kanal-Dimensionierer).
    /// <c>null</c> = unauffällig.
    /// </summary>
    [ObservableProperty] private string? velocityWarnung;

    public bool HasVelocityWarnung => VelocityWarnung != null;

    partial void OnVelocityWarnungChanged(string? value)
        => OnPropertyChanged(nameof(HasVelocityWarnung));

    [ObservableProperty] private double? pdynPa;
    [ObservableProperty] private double? re;
    [ObservableProperty] private double? lambda;
    [ObservableProperty] private double? dpPerMPaPerM;
    [ObservableProperty] private double? dpRPa;
    [ObservableProperty] private double? dpEPa;
    [ObservableProperty] private double? dpTotalPa;
    [ObservableProperty] private double? cumSumPa;

    /// <summary>
    /// Die Zeile gehört zu einem Strang, der parallel zum ungünstigsten Strang liegt: Ihr
    /// Druckverlust zählt nicht im Gesamtdruck der Luftseite (siehe hydraulischer Abgleich).
    /// </summary>
    [ObservableProperty] private bool nichtImGesamtdruck;

    // Ältere Projektdateien: frühere Materialbezeichnung auf die heutige umstellen (gleiche Rauigkeit).
    partial void OnMaterialChanged(string value)
    {
        var heutige = DuctPressureLoss.NormalizeMaterialName(value);
        if (heutige is not null && !string.Equals(heutige, value, StringComparison.Ordinal))
            Material = heutige;
    }

    public void ApplyMaterialDefaultRoughness()
    {
        RoughnessMm = DuctPressureLoss.RoughnessFromMaterial(Material, RoughnessMm);
    }

}

public partial class DuctLossViewModel : ObservableObject
{
    // wird vom SchemaViewModel gesetzt => Anlagenhöhe aus „Anlageninfo“
    public Func<double> GetAltitudeM { get; set; } = () => 0;
    [ObservableProperty] private bool autoViscosity = true;

    private bool _settingNuProgrammatically;
    private bool _suppressAutoRecalc;

    [ObservableProperty] private double airTempC = 20.0;
    [ObservableProperty] private double kinematicViscosityMm2s = 15.0; // Excel: mm²/s
    // Wird nicht mehr ausgewertet (die Richtgeschwindigkeit kommt aus den eigenen Vorgaben);
    // bleibt, damit ältere Projektdateien unverändert geladen und gespeichert werden.
    [ObservableProperty] private double fullLoadHoursHPerA = 6000.0;
    [ObservableProperty] private double wrgDpPa = 0.0;

    /// <summary>
    /// Apparate (aus dem Schema übernommene Geräte-Zeilen) in der Tabelle anzeigen.
    /// Reine Anzeigeoption (Issue #450): ausgeblendet zeigt die Tabelle nur das
    /// Kanalnetz. Die Summen bleiben davon unberührt – der externe Druckverlust
    /// (<see cref="NetworkSupplyPa"/>) zählt immer nur das Kanalnetz, der Gesamtdruck
    /// (<see cref="TotalSupplyPa"/>) immer Kanalnetz und Apparate. Sonst würde ein
    /// Häkchen an der Tabelle den Ventilatordruck und damit SFP und Energie verändern.
    /// </summary>
    [ObservableProperty] private bool includeApparate = true;

    partial void OnIncludeApparateChanged(bool value)
    {
        if (_suppressAutoRecalc) return;
        RecalcAll();
    }

    [ObservableProperty] private double airDensityKgM3;

    public ObservableCollection<DuctSegmentViewModel> SupplySegments { get; } = new();
    public ObservableCollection<DuctSegmentViewModel> ExhaustSegments { get; } = new();

    public HydraulicBalancingViewModel HydraulicBalancing { get; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RemoveSupplyCommand))]
    private DuctSegmentViewModel? selectedSupply;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RemoveExhaustCommand))]
    private DuctSegmentViewModel? selectedExhaust;


    /// <summary>
    /// Die Anlage hat einen Zuluftweg (Aussenluft → Zuluft). Bei einer reinen Abluftanlage
    /// entfällt die Zuluftseite: Ihre Zeilen bleiben gespeichert, zählen aber nicht.
    /// </summary>
    [ObservableProperty] private bool hasSupply = true;

    /// <summary>Die Anlage hat einen Abluftweg (Abluft → Fortluft); entfällt bei «nur Zuluft».</summary>
    [ObservableProperty] private bool hasExhaust = true;

    /// <summary>
    /// Eine WRG gibt es nur, wenn beide Luftwege vorhanden sind und sie in der Anlage
    /// eingeschaltet ist. Ohne WRG zählt ihr Druckverlust nicht; die Eingabe bleibt gespeichert.
    /// </summary>
    public bool HasWrg => HasSupply && HasExhaust && WrgVorhanden;

    /// <summary>Die Wärmerückgewinnung ist in der Anlage eingeschaltet.</summary>
    [ObservableProperty] private bool wrgVorhanden = true;

    /// <summary>Wirksamer Druckverlust der WRG je Luftseite; 0 ohne WRG.</summary>
    public double EffectiveWrgDpPa => HasWrg ? Math.Max(0.0, WrgDpPa) : 0.0;

    /// <summary>
    /// Setzt die Luftseiten, die es in der Anlage gibt, und rechnet bei einer Änderung neu.
    /// </summary>
    public void SetAirSides(bool hasSupply, bool hasExhaust, bool wrgVorhanden = true)
    {
        if (HasSupply == hasSupply && HasExhaust == hasExhaust && WrgVorhanden == wrgVorhanden) return;

        HasSupply = hasSupply;
        HasExhaust = hasExhaust;
        WrgVorhanden = wrgVorhanden;
        OnPropertyChanged(nameof(HasWrg));
        RecalcAll();
    }

    /// <summary>
    /// Gesamtdruckverlust der Luftseite = Kanalnetz + Apparate + WRG. Das ist der Druck,
    /// den der Ventilator aufbringen muss; unabhängig von <see cref="IncludeApparate"/>.
    /// </summary>
    [ObservableProperty] private double totalSupplyPa;
    /// <inheritdoc cref="TotalSupplyPa"/>
    [ObservableProperty] private double totalExhaustPa;

    /// <summary>Externer Druckverlust (Δp ext.): nur das Kanalnetz, ohne Apparate und WRG.</summary>
    [ObservableProperty] private double networkSupplyPa;
    /// <inheritdoc cref="NetworkSupplyPa"/>
    [ObservableProperty] private double networkExhaustPa;

    /// <summary>Druckverlust der Apparate einschliesslich WRG (Anteil im Gerät).</summary>
    [ObservableProperty] private double deviceSupplyPa;
    /// <inheritdoc cref="DeviceSupplyPa"/>
    [ObservableProperty] private double deviceExhaustPa;

    [ObservableProperty] private int ductLossRevision = 0;
    public Array ItemTypeChoices => Enum.GetValues(typeof(DuctItemType));
    public ObservableCollection<string> MaterialChoices { get; } =
        new(DuctPressureLoss.Materials.Select(m => m.Name));

    public DuctLossViewModel()
    {
        HydraulicBalancing = new HydraulicBalancingViewModel(this);

        SupplySegments.CollectionChanged += (_, e) => HookSegments(e, isSupply: true);
        ExhaustSegments.CollectionChanged += (_, e) => HookSegments(e, isSupply: false);

        PropertyChanged += (_, e) =>
        {
            if (_suppressAutoRecalc) return;

            if (e.PropertyName is nameof(AirTempC) or nameof(KinematicViscosityMm2s)
                or nameof(AutoViscosity) or nameof(WrgDpPa))
                RecalcAll();
        };


        // Default: 1 Zeile je Seite
        SupplySegments.Add(NewRow(1));
        ExhaustSegments.Add(NewRow(1));
        RecalcAll();
    }

    private DuctSegmentViewModel NewRow(int nr, double vdotDefaultM3h = 0.0)
    {
        var r = new DuctSegmentViewModel { Nr = nr };
        r.ApplyMaterialDefaultRoughness();
        if (vdotDefaultM3h > 0) r.SetVdotFromDefault(vdotDefaultM3h);   // Automatik bleibt an
        return r;
    }

    private void HookSegments(NotifyCollectionChangedEventArgs e, bool isSupply)
    {
        if (e.OldItems is not null)
            foreach (DuctSegmentViewModel r in e.OldItems)
                r.PropertyChanged -= SegmentChanged;

        if (e.NewItems is not null)
            foreach (DuctSegmentViewModel r in e.NewItems)
                r.PropertyChanged += SegmentChanged;

        // Neue Zeilen kann noch kein Strang nennen; entfernte fallen aus den Strängen.
        var neu = e.Action == NotifyCollectionChangedAction.Add ? e.NewItems : null;
        var entfernt = e.Action is NotifyCollectionChangedAction.Remove
            or NotifyCollectionChangedAction.Replace or NotifyCollectionChangedAction.Reset;
        Renumber(isSupply, neu, entfernt);
        if (!_suppressAutoRecalc)
            RecalcAll();
    }

    /// <summary>
    /// Ergebnisfelder einer Zeile. Sie entstehen in der Rechnung und lösen deshalb keine
    /// neue aus – sonst startet jedes geschriebene Ergebnis eine Rechnung in der Rechnung.
    /// </summary>
    private static readonly HashSet<string> RowResultProperties = new()
    {
        nameof(DuctSegmentViewModel.Nr),
        nameof(DuctSegmentViewModel.AreaM2),
        nameof(DuctSegmentViewModel.DhM),
        nameof(DuctSegmentViewModel.VelocityMps),
        nameof(DuctSegmentViewModel.VelocityWarnung),
        nameof(DuctSegmentViewModel.HasVelocityWarnung),
        nameof(DuctSegmentViewModel.PdynPa),
        nameof(DuctSegmentViewModel.Re),
        nameof(DuctSegmentViewModel.Lambda),
        nameof(DuctSegmentViewModel.DpPerMPaPerM),
        nameof(DuctSegmentViewModel.DpRPa),
        nameof(DuctSegmentViewModel.DpEPa),
        nameof(DuctSegmentViewModel.DpTotalPa),
        nameof(DuctSegmentViewModel.CumSumPa),
        nameof(DuctSegmentViewModel.NichtImGesamtdruck),
    };

    private void SegmentChanged(object? sender, PropertyChangedEventArgs e)
    {
        // Wenn Material geändert wird: Rauheit automatisch nachführen (du kannst später auch „Auto/Manuell“ machen)
        if (sender is DuctSegmentViewModel r && e.PropertyName == nameof(DuctSegmentViewModel.Material))
            r.ApplyMaterialDefaultRoughness();

        // Automatik eingeschaltet: Die Zeile übernimmt sofort den Volumenstrom ihrer Luftseite
        if (!_suppressAutoRecalc && sender is DuctSegmentViewModel row
            && e.PropertyName == nameof(DuctSegmentViewModel.AutoVdot) && row.AutoVdot)
        {
            var plant = SupplySegments.Contains(row) ? SupplyVdotDefaultM3h : ExtractVdotDefaultM3h;
            if (plant > 0) row.SetVdotFromDefault(plant);
        }

        if (_suppressAutoRecalc) return;
        if (e.PropertyName != null && RowResultProperties.Contains(e.PropertyName)) return;
        RecalcAll();
    }

    /// <summary>
    /// Nummeriert die Zeilen einer Luftseite fortlaufend. Verschieben sich dabei Nummern
    /// oder sind Zeilen entfallen, folgen die Stränge des hydraulischen Abgleichs ihren
    /// Zeilen – sonst zeigte ein Strang nach dem Einfügen einer Zeile auf fremde Strecken.
    /// </summary>
    private void Renumber(bool isSupply, System.Collections.IList? neueZeilen = null, bool entfernt = false)
    {
        var list = isSupply ? SupplySegments : ExhaustSegments;

        var neueNr = new Dictionary<int, int>();
        var verschoben = entfernt;
        for (int i = 0; i < list.Count; i++)
        {
            var alt = list[i].Nr;
            if (alt <= 0 || (neueZeilen is not null && neueZeilen.Contains(list[i]))) continue;

            neueNr.TryAdd(alt, i + 1);
            if (alt != i + 1) verschoben = true;
        }

        for (int i = 0; i < list.Count; i++)
            list[i].Nr = i + 1;

        if (verschoben)
            HydraulicBalancing.ZeilenNeuNummeriert(isSupply, neueNr);
    }

    [RelayCommand]
    private void AddSupply() => SupplySegments.Add(NewRow(SupplySegments.Count + 1, SupplyVdotDefaultM3h));

    [RelayCommand(CanExecute = nameof(CanRemoveSupply))]

    private void RemoveSupply()
    {
        if (!TryRemoveRow(SelectedSupply)) return;

        // Selektion auf sinnvolle Zeile setzen
        SelectedSupply = SupplySegments.LastOrDefault();
    }

    private bool CanRemoveSupply()
        => SelectedSupply is not null && !SelectedSupply.IsAutoFromSchema;


    [RelayCommand]
    private void AddExhaust() => ExhaustSegments.Add(NewRow(ExhaustSegments.Count + 1, ExtractVdotDefaultM3h));

    [RelayCommand(CanExecute = nameof(CanRemoveExhaust))]
    private void RemoveExhaust()
    {
        if (!TryRemoveRow(SelectedExhaust)) return;

        SelectedExhaust = ExhaustSegments.LastOrDefault();
    }

    private bool CanRemoveExhaust()
        => SelectedExhaust is not null && !SelectedExhaust.IsAutoFromSchema;

    public bool TryRemoveRow(DuctSegmentViewModel? row)
    {
        if (row is null) return false;
        if (row.IsAutoFromSchema) return false;

        if (SupplySegments.Contains(row))
        {
            SupplySegments.Remove(row);
            if (SupplySegments.Count == 0)
                SupplySegments.Add(NewRow(1));
            return true;
        }

        if (ExhaustSegments.Contains(row))
        {
            ExhaustSegments.Remove(row);
            if (ExhaustSegments.Count == 0)
                ExhaustSegments.Add(NewRow(1));
            return true;
        }

        return false;
    }
    /// <summary>Dimensionieren geht nur mit einer Richtgeschwindigkeit aus den eigenen Vorgaben.</summary>
    private bool KannAutoDimensionieren() => DuctVelocityGuide.Current.Count > 0;
    private bool KannSegmentDimensionieren(DuctSegmentViewModel? segment) => KannAutoDimensionieren();

    [RelayCommand(CanExecute = nameof(KannSegmentDimensionieren))]
    private void AutoSizeSegment(DuctSegmentViewModel? segment)
    {
        if (segment is null || segment.ItemType == DuctItemType.Geraet) return;
        if (segment.VdotM3h <= 0) return;

        var vMax = DuctPressureLoss.VelocityMaxMps(segment.VdotM3h);
        var proposal = DuctSizing.Suggest(segment.VdotM3h, vMax, segment.ItemType);
        if (proposal is null) return;

        if (segment.ItemType == DuctItemType.Kanal)
        {
            segment.WidthM = proposal.WidthM;
            segment.HeightM = proposal.HeightM;
        }
        else if (segment.ItemType == DuctItemType.Rohr)
        {
            segment.DiameterM = proposal.DiameterM;
        }
    }

    [RelayCommand(CanExecute = nameof(KannAutoDimensionieren))]
    private void AutoSizeAllSupply() => AutoSizeAll(SupplySegments);

    [RelayCommand(CanExecute = nameof(KannAutoDimensionieren))]
    private void AutoSizeAllExhaust() => AutoSizeAll(ExhaustSegments);

    private void AutoSizeAll(ObservableCollection<DuctSegmentViewModel> segments)
    {
        _suppressAutoRecalc = true;
        try
        {
            foreach (var seg in segments)
            {
                if (seg.ItemType == DuctItemType.Geraet || seg.VdotM3h <= 0) continue;

                var vMax = DuctPressureLoss.VelocityMaxMps(seg.VdotM3h);
                var proposal = DuctSizing.Suggest(seg.VdotM3h, vMax, seg.ItemType);
                if (proposal is null) continue;

                if (seg.ItemType == DuctItemType.Kanal)
                {
                    seg.WidthM = proposal.WidthM;
                    seg.HeightM = proposal.HeightM;
                }
                else if (seg.ItemType == DuctItemType.Rohr)
                {
                    seg.DiameterM = proposal.DiameterM;
                }
            }
        }
        finally { _suppressAutoRecalc = false; }
        RecalcAll();
    }

    /// <summary>Läuft gerade eine Rechnung?</summary>
    private bool _recalcRunning;

    /// <summary>Während der laufenden Rechnung wurde eine weitere verlangt.</summary>
    private bool _recalcPending;

    /// <summary>Die Richtgeschwindigkeiten der eigenen Vorgaben haben sich geändert.</summary>
    public event EventHandler? RichtwerteGeaendert;

    /// <summary>Rechnet nach geänderten eigenen Vorgaben neu und meldet es dem Leitungsnetz.</summary>
    public void RichtwerteNeuLesen()
    {
        RecalcAll();
        AutoSizeSegmentCommand.NotifyCanExecuteChanged();
        AutoSizeAllSupplyCommand.NotifyCanExecuteChanged();
        AutoSizeAllExhaustCommand.NotifyCanExecuteChanged();
        RichtwerteGeaendert?.Invoke(this, EventArgs.Empty);
    }

    public void RecalcAll()
    {
        // Wird während der Rechnung eine weitere verlangt (ein Hörer ändert eine Eingabe),
        // folgt danach ein weiterer Durchgang – keine Rechnung mitten in der laufenden.
        if (_recalcRunning)
        {
            _recalcPending = true;
            return;
        }

        _recalcRunning = true;
        try
        {
            var passes = 0;
            do
            {
                _recalcPending = false;
                RecalcCore();
            }
            while (_recalcPending && ++passes < 5);
        }
        finally
        {
            _recalcRunning = false;
            _recalcPending = false;
        }

        // Erst nach der Rechnung melden: Wer darauf hört, darf die Tabelle wieder ändern
        DuctLossRevision++;
    }

    private void RecalcCore()
    {
        var altitude = GetAltitudeM();

        // Ältere Projektdatei ohne gespeicherte Einstellung: Entspricht der gespeicherte Wert dem
        // gerechneten (bei Höhe und Temperatur der Anlage), stammte er aus der Automatik.
        if (_nuHerkunftOffen && !AutoViscosity
            && Math.Abs(DuctPressureLoss.KinematicViscosityMm2s(altitude, AirTempC) - KinematicViscosityMm2s) <= 0.002)
            AutoViscosity = true;

        // Ohne brauchbaren Wert (0, negativ) gäbe es keine Reibung – dann gilt die Automatik
        if (!AutoViscosity && !(KinematicViscosityMm2s > 0))
            AutoViscosity = true;

        if (AutoViscosity)
        {
            var nu = DuctPressureLoss.KinematicViscosityMm2s(altitude, AirTempC);

            // nur setzen wenn merklich anders, sonst unnötige UI-Updates
            if (!(Math.Abs(nu - KinematicViscosityMm2s) <= 0.001))   // auch bei NaN
            {
                _suppressAutoRecalc = true;
                _settingNuProgrammatically = true;
                try { KinematicViscosityMm2s = nu; }
                finally { _settingNuProgrammatically = false; _suppressAutoRecalc = false; }
            }
        }

        AirDensityKgM3 = DuctPressureLoss.AirDensityKgPerM3(altitude, AirTempC);

        var wrg = EffectiveWrgDpPa;

        // Eine Luftseite, die es in der Anlage nicht gibt, trägt nichts zur Summe bei
        // Erst die Zeilen, dann die Stränge des Abgleichs (sie lesen die Zeilenergebnisse),
        // dann die Summen: Zeilen paralleler Stränge zählen im Gesamtdruck nicht.
        RecalcRows(SupplySegments);
        RecalcRows(ExhaustSegments);
        HydraulicBalancing.RecalcStraenge();

        var (netSupply, devSupply) = SumList(SupplySegments, HydraulicBalancing.ParallelZeilen(isSupply: true));
        NetworkSupplyPa = HasSupply ? netSupply : 0.0;
        DeviceSupplyPa = HasSupply ? devSupply + wrg : 0.0;
        TotalSupplyPa = NetworkSupplyPa + DeviceSupplyPa;

        var (netExhaust, devExhaust) = SumList(ExhaustSegments, HydraulicBalancing.ParallelZeilen(isSupply: false));
        NetworkExhaustPa = HasExhaust ? netExhaust : 0.0;
        DeviceExhaustPa = HasExhaust ? devExhaust + wrg : 0.0;
        TotalExhaustPa = NetworkExhaustPa + DeviceExhaustPa;

        OnPropertyChanged(nameof(TotalSupplyPa));
        OnPropertyChanged(nameof(TotalExhaustPa));

        RefreshStrangHinweis();
        RefreshLeitungsnetzHinweis();
        RefreshVdotHinweis();
    }

    // ── Volumenstrom der Anlage ──────────────────────────────────────────────

    /// <summary>Abweichungen unter diesem Wert gelten als gleich (m³/h).</summary>
    private const double VdotToleranzM3h = 0.5;

    /// <summary>
    /// Volumenstrom der Anlage auf der Zuluftseite in m³/h. Zeilen mit Automatik
    /// (<see cref="DuctSegmentViewModel.AutoVdot"/>) folgen ihm; 0 = noch nicht bekannt.
    /// </summary>
    [ObservableProperty] private double supplyVdotDefaultM3h;

    /// <summary>Volumenstrom der Anlage auf der Abluftseite in m³/h; siehe <see cref="SupplyVdotDefaultM3h"/>.</summary>
    [ObservableProperty] private double extractVdotDefaultM3h;

    /// <summary>
    /// Hinweis, wenn die Tabelle der Zuluftseite nicht zum Volumenstrom der Anlage passt:
    /// Eine Zeile rechnet mit mehr Luft, als die Anlage fördert, oder keine Zeile führt den
    /// vollen Volumenstrom. Leer = unauffällig. Teilstrecken mit kleinerem Volumenstrom
    /// sind gewollt und lösen keinen Hinweis aus.
    /// </summary>
    [ObservableProperty] private string vdotHinweisSupply = "";
    /// <inheritdoc cref="VdotHinweisSupply"/>
    [ObservableProperty] private string vdotHinweisExhaust = "";

    // Zeilen, die der Knopf «Volumenstrom der Anlage übernehmen» umstellt
    private List<DuctSegmentViewModel> _vdotUebernahmeSupply = new();
    private List<DuctSegmentViewModel> _vdotUebernahmeExhaust = new();

    /// <summary>
    /// Stellt die im Hinweis genannten Zeilen der Zuluftseite auf den Volumenstrom der
    /// Anlage um; sie folgen ihm danach automatisch. Aus dem Leitungsnetz übernommene
    /// Zeilen bleiben unberührt.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanVdotUebernehmenSupply))]
    private void VdotUebernehmenSupply() => VdotUebernehmen(_vdotUebernahmeSupply, SupplyVdotDefaultM3h);

    private bool CanVdotUebernehmenSupply() => _vdotUebernahmeSupply.Count > 0;

    /// <inheritdoc cref="VdotUebernehmenSupply"/>
    [RelayCommand(CanExecute = nameof(CanVdotUebernehmenExhaust))]
    private void VdotUebernehmenExhaust() => VdotUebernehmen(_vdotUebernahmeExhaust, ExtractVdotDefaultM3h);

    private bool CanVdotUebernehmenExhaust() => _vdotUebernahmeExhaust.Count > 0;

    private void VdotUebernehmen(List<DuctSegmentViewModel> rows, double plantM3h)
    {
        if (rows.Count == 0 || !(plantM3h > 0)) return;

        _suppressAutoRecalc = true;
        try
        {
            foreach (var r in rows.ToList())
            {
                r.AutoVdot = true;
                r.SetVdotFromDefault(plantM3h);
            }
        }
        finally
        {
            _suppressAutoRecalc = false;
        }

        RecalcAll();
    }

    /// <summary>Prüft beide Luftseiten gegen den Volumenstrom der Anlage und setzt die Hinweise.</summary>
    private void RefreshVdotHinweis()
    {
        (VdotHinweisSupply, _vdotUebernahmeSupply) = BuildVdotHinweis(isSupply: true);
        (VdotHinweisExhaust, _vdotUebernahmeExhaust) = BuildVdotHinweis(isSupply: false);

        VdotUebernehmenSupplyCommand.NotifyCanExecuteChanged();
        VdotUebernehmenExhaustCommand.NotifyCanExecuteChanged();
    }

    private (string text, List<DuctSegmentViewModel> uebernahme) BuildVdotHinweis(bool isSupply)
    {
        var none = ("", new List<DuctSegmentViewModel>());
        if (isSupply ? !HasSupply : !HasExhaust) return none;

        var plant = isSupply ? SupplyVdotDefaultM3h : ExtractVdotDefaultM3h;
        if (!(plant > 0)) return none;

        // Nur Zeilen, bei denen der Volumenstrom in die Rechnung eingeht (nicht «Gerät» mit festem Δp)
        var rows = (isSupply ? SupplySegments : ExhaustSegments)
            .Where(r => !r.IsAutoFromSchema && r.ItemType != DuctItemType.Geraet && r.VdotM3h > 0)
            .ToList();
        var manual = rows.Where(r => !r.AutoVdot).ToList();
        if (manual.Count == 0) return none;

        // 1) Mehr Luft, als die Anlage auf dieser Seite fördert
        var tooMuch = manual.Where(r => r.VdotM3h > plant + VdotToleranzM3h).ToList();
        if (tooMuch.Count > 0)
        {
            var wer = tooMuch.Count == 1 ? $"Zeile {tooMuch[0].Nr} rechnet" : $"{tooMuch.Count} Zeilen rechnen";
            return ($"{wer} mit mehr Luft, als die Anlage auf dieser Seite fördert ({plant:0} m³/h).",
                    tooMuch.Where(r => !r.IsFromLeitungsnetz).ToList());
        }

        // 2) Keine Zeile führt den vollen Volumenstrom der Anlage
        if (rows.Any(r => r.AutoVdot || Math.Abs(r.VdotM3h - plant) <= VdotToleranzM3h)) return none;

        var max = manual.Max(r => r.VdotM3h);
        var atMax = manual.Where(r => Math.Abs(r.VdotM3h - max) <= VdotToleranzM3h).ToList();
        return ($"Keine Zeile rechnet mit dem Volumenstrom der Anlage ({plant:0} m³/h); "
                + $"der grösste Wert in der Tabelle ist {max:0} m³/h.",
                atMax.Where(r => !r.IsFromLeitungsnetz).ToList());
    }

    // ── Übernahme aus dem Leitungsnetz-Tab ───────────────────────────────────

    /// <summary>
    /// Liefert den aktuellen massgebenden Strang des Leitungsnetzes als Tabellenzeilen
    /// (true = Zuluftseite). Vom Leitungsnetz-Tab gesetzt; nur zum Vergleichen, es wird
    /// daraus nie von selbst etwas in die Tabelle geschrieben.
    /// </summary>
    public Func<bool, IReadOnlyList<DuctTransferRow>?>? GetLeitungsnetzRows { get; set; }

    /// <summary>Herkunftshinweis zu den aus dem Leitungsnetz übernommenen Zeilen (leer = keine).</summary>
    [ObservableProperty] private string leitungsnetzHinweisSupply = "";
    /// <inheritdoc cref="LeitungsnetzHinweisSupply"/>
    [ObservableProperty] private string leitungsnetzHinweisExhaust = "";

    /// <summary>Die übernommenen Zeilen entsprechen nicht mehr dem aktuellen Leitungsnetz.</summary>
    [ObservableProperty] private bool leitungsnetzWeichtAbSupply;
    /// <inheritdoc cref="LeitungsnetzWeichtAbSupply"/>
    [ObservableProperty] private bool leitungsnetzWeichtAbExhaust;

    /// <summary>
    /// Hinweis, dass im Gesamtdruck der Luftseite nur der ungünstigste Strang des
    /// hydraulischen Abgleichs zählt (leer ohne parallele Stränge).
    /// </summary>
    [ObservableProperty] private string strangHinweisSupply = "";
    /// <inheritdoc cref="StrangHinweisSupply"/>
    [ObservableProperty] private string strangHinweisExhaust = "";

    private void RefreshStrangHinweis()
    {
        StrangHinweisSupply = BuildStrangHinweis(isSupply: true);
        StrangHinweisExhaust = BuildStrangHinweis(isSupply: false);
    }

    private string BuildStrangHinweis(bool isSupply)
    {
        var index = HydraulicBalancing.IndexStrang(isSupply);
        var parallel = (isSupply ? SupplySegments : ExhaustSegments)
            .Where(r => r.NichtImGesamtdruck).Select(r => r.Nr).ToList();
        if (index is null || parallel.Count == 0) return "";

        var zeilen = parallel.Count == 1 ? $"Zeile {parallel[0]}" : $"Zeilen {HydraulicBalancingViewModel.FormatNrs(parallel)}";
        var liegen = parallel.Count == 1 ? "liegt" : "liegen";
        var zaehlen = parallel.Count == 1 ? "zählt" : "zählen";
        return $"Hydraulischer Abgleich: Im Gesamtdruck zählt der ungünstigste Strang «{index.Name}» "
             + $"({index.DpTotalPa:0} Pa). {zeilen} der übrigen Stränge {liegen} parallel dazu und {zaehlen} nicht mit.";
    }

    /// <summary>
    /// Trägt den massgebenden Strang des Leitungsnetzes als Zeilen ein. Zuvor übernommene
    /// Zeilen dieser Luftseite werden ersetzt (an derselben Stelle), alle anderen Zeilen
    /// bleiben unverändert. Eine leere Liste entfernt die übernommenen Zeilen.
    /// </summary>
    /// <returns>Anzahl der eingetragenen Zeilen.</returns>
    public int ApplyLeitungsnetz(bool isSupply, IReadOnlyList<DuctTransferRow> rows)
    {
        var list = isSupply ? SupplySegments : ExhaustSegments;

        _suppressAutoRecalc = true;
        try
        {
            // Die unberührte, leere Vorgabezeile eines frischen Tabs weicht dem Netz.
            var manual = list.Where(r => !r.IsAutoFromSchema && !r.IsFromLeitungsnetz).ToList();
            if (rows.Count > 0 && manual.Count == 1 && IsEmptyDefaultRow(manual[0]))
                list.Remove(manual[0]);

            // Früher übernommene Zeilen entfernen; die neuen kommen an deren Stelle.
            var insertAt = -1;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (!list[i].IsFromLeitungsnetz) continue;
                list.RemoveAt(i);
                insertAt = i;
            }
            if (insertAt < 0) insertAt = list.Count;

            foreach (var row in rows)
            {
                var vm = new DuctSegmentViewModel
                {
                    IsFromLeitungsnetz = true,
                    AutoVdot = false,
                    ItemType = row.ItemType,
                    Label = row.Label,
                    Material = row.ItemType == DuctItemType.Rohr ? "Wickelfalzrohr" : "Lüftungskanal Blech",
                    VdotM3h = row.Vdot_m3h,
                    DiameterM = row.DiameterM,
                    WidthM = row.WidthM,
                    HeightM = row.HeightM,
                    LengthM = row.LengthM,
                    ZetaSum = row.ZetaSum,
                    DeviceDpPa = row.DeviceDpPa,
                };
                // Rauheit nach dem Material setzen: massgebend ist der Wert aus dem Leitungsnetz.
                if (row.ItemType != DuctItemType.Geraet)
                    vm.RoughnessMm = row.RoughnessMm;

                list.Insert(insertAt++, vm);
            }

            if (list.Count == 0) list.Add(NewRow(1));
        }
        finally
        {
            _suppressAutoRecalc = false;
        }

        Renumber(isSupply);
        RecalcAll();
        return rows.Count;
    }

    private static bool IsEmptyDefaultRow(DuctSegmentViewModel r)
        => !r.IsAutoFromSchema && !r.IsFromLeitungsnetz
           && r.ItemType != DuctItemType.Geraet
           && r.WidthM <= 0 && r.HeightM <= 0 && r.DiameterM <= 0
           && r.LengthM <= 0 && r.ZetaSum <= 0 && r.DeviceDpPa <= 0
           && string.IsNullOrWhiteSpace(r.Label);

    /// <summary>
    /// Vergleicht die übernommenen Zeilen mit dem aktuellen Leitungsnetz und setzt die
    /// Hinweistexte. Aufgerufen nach jeder Neuberechnung der Tabelle und nach jeder
    /// Analyse des Leitungsnetzes.
    /// </summary>
    public void RefreshLeitungsnetzHinweis()
    {
        var (textSupply, staleSupply) = BuildLeitungsnetzHinweis(isSupply: true);
        LeitungsnetzHinweisSupply = textSupply;
        LeitungsnetzWeichtAbSupply = staleSupply;

        var (textExhaust, staleExhaust) = BuildLeitungsnetzHinweis(isSupply: false);
        LeitungsnetzHinweisExhaust = textExhaust;
        LeitungsnetzWeichtAbExhaust = staleExhaust;
    }

    private (string text, bool weichtAb) BuildLeitungsnetzHinweis(bool isSupply)
    {
        var taken = (isSupply ? SupplySegments : ExhaustSegments)
            .Where(r => r.IsFromLeitungsnetz)
            .ToList();
        if (taken.Count == 0) return ("", false);

        var sum = taken.Sum(r => r.DpTotalPa ?? 0.0);
        var head = $"Aus dem Leitungsnetz übernommen: {taken.Count} Zeilen, {sum:0} Pa";

        // Ohne angeschlossenen Leitungsnetz-Tab gibt es nichts zu vergleichen.
        if (GetLeitungsnetzRows is null) return ($"{head}.", false);

        var current = GetLeitungsnetzRows(isSupply);
        if (current is null || current.Count == 0)
            return ($"{head} – im Leitungsnetz gibt es dazu keinen Strang mehr.", true);

        var same = current.Count == taken.Count
                   && current.Zip(taken, MatchesLeitungsnetzRow).All(equal => equal);

        return same
            ? ($"{head} – entspricht dem aktuellen Leitungsnetz.", false)
            : ($"{head} – weicht vom aktuellen Leitungsnetz ab (dort geändert oder hier von Hand angepasst). "
               + "«Ergebnis übernehmen» im Leitungsnetz-Tab gleicht ab.", true);
    }

    private static bool MatchesLeitungsnetzRow(DuctTransferRow net, DuctSegmentViewModel row)
    {
        static bool Eq(double a, double b) => Math.Abs(a - b) <= 1e-6 * Math.Max(1.0, Math.Abs(a));

        if (net.ItemType != row.ItemType) return false;
        if (net.ItemType == DuctItemType.Geraet) return Eq(net.DeviceDpPa, row.DeviceDpPa);

        return Eq(net.Vdot_m3h, row.VdotM3h)
               && Eq(net.DiameterM, row.DiameterM)
               && Eq(net.WidthM, row.WidthM)
               && Eq(net.HeightM, row.HeightM)
               && Eq(net.LengthM, row.LengthM)
               && Eq(net.RoughnessMm, row.RoughnessMm)
               && Eq(net.ZetaSum, row.ZetaSum);
    }
    /// <summary>Legacy/Übergang: Setzt denselben Volumenstrom für beide Luftseiten.</summary>
    public void ApplyDefaultVdot(double vdotM3h)
    {
        ApplyDefaultVdot(vdotM3h, vdotM3h);
    }

    /// <summary>Setzt getrennte Volumenströme für Zuluft- und Abluft-Segmente.</summary>
    public void ApplyDefaultVdot(double supplyVdotM3h, double extractVdotM3h)
    {
        SupplyVdotDefaultM3h = Math.Max(0.0, supplyVdotM3h);
        ExtractVdotDefaultM3h = Math.Max(0.0, extractVdotM3h);

        _suppressAutoRecalc = true;
        try
        {
            foreach (var r in SupplySegments)
                if (r.AutoVdot) r.SetVdotFromDefault(supplyVdotM3h);
            foreach (var r in ExhaustSegments)
                if (r.AutoVdot) r.SetVdotFromDefault(extractVdotM3h);
        }
        finally
        {
            _suppressAutoRecalc = false;
        }

        RecalcAll();
    }

    /// <summary>Aktualisiert nur Zuluft-Segmente (Zuluftseite).</summary>
    public void ApplySupplyVdot(double supplyVdotM3h)
    {
        SupplyVdotDefaultM3h = Math.Max(0.0, supplyVdotM3h);

        _suppressAutoRecalc = true;
        try
        {
            foreach (var r in SupplySegments)
                if (r.AutoVdot) r.SetVdotFromDefault(supplyVdotM3h);
        }
        finally
        {
            _suppressAutoRecalc = false;
        }

        RecalcAll();
    }

    /// <summary>Aktualisiert nur Abluft-Segmente (Abluftseite).</summary>
    public void ApplyExtractVdot(double extractVdotM3h)
    {
        ExtractVdotDefaultM3h = Math.Max(0.0, extractVdotM3h);

        _suppressAutoRecalc = true;
        try
        {
            foreach (var r in ExhaustSegments)
                if (r.AutoVdot) r.SetVdotFromDefault(extractVdotM3h);
        }
        finally
        {
            _suppressAutoRecalc = false;
        }

        RecalcAll();
    }
    public void RemoveAutoRows()
    {
        for (int i = SupplySegments.Count - 1; i >= 0; i--)
            if (SupplySegments[i].IsAutoFromSchema)
                SupplySegments.RemoveAt(i);

        for (int i = ExhaustSegments.Count - 1; i >= 0; i--)
            if (ExhaustSegments[i].IsAutoFromSchema)
                ExhaustSegments.RemoveAt(i);
    }

    // Viskosität aus einer älteren Projektdatei: noch offen, ob sie aus der Automatik stammt
    private bool _nuHerkunftOffen;

    partial void OnAutoViscosityChanged(bool value) => _nuHerkunftOffen = false;

    /// <summary>
    /// Setzt die Viskosität beim Laden eines Projekts, ohne die Automatik auszuschalten.
    /// <paramref name="auto"/> ist die gespeicherte Einstellung; null bei älteren
    /// Projektdateien, die sie nicht kennen: Dort gilt die Automatik wieder, sobald der
    /// gespeicherte Wert dem gerechneten entspricht.
    /// </summary>
    public void LadeViskositaet(double nuMm2s, bool? auto)
    {
        // Erst die Einstellung, dann der Wert: Mit eingeschalteter Automatik überschriebe
        // die Rechnung den geladenen Wert, bevor die Einstellung gesetzt ist.
        AutoViscosity = auto ?? false;

        _settingNuProgrammatically = true;
        try { KinematicViscosityMm2s = nuMm2s; }
        finally { _settingNuProgrammatically = false; }

        _nuHerkunftOffen = auto is null;
        RecalcAll();
    }

    partial void OnKinematicViscosityMm2sChanged(double value)
    {
        // Eine Eingabe von Hand schaltet die Automatik aus (nicht, wenn das Programm den Wert setzt)
        if (!_settingNuProgrammatically)
        {
            _nuHerkunftOffen = false;
            AutoViscosity = false;
        }

        // Auf 3 Nachkommastellen runden (mm²/s)
        var rounded = Math.Round(value, 3);

        if (Math.Abs(rounded - value) > 0.0005)
        {
            _suppressAutoRecalc = true;
            _settingNuProgrammatically = true;
            try { KinematicViscosityMm2s = rounded; }
            finally { _settingNuProgrammatically = false; _suppressAutoRecalc = false; }
        }
    }

    /// <summary>
    /// Wird die Zeile in der Tabelle (und im Bericht) gezeigt? Ausgeblendet werden nur
    /// die aus dem Schema übernommenen Apparate, und nur über <see cref="IncludeApparate"/>.
    /// </summary>
    public bool IsRowVisible(DuctSegmentViewModel row)
        => IncludeApparate || !row.IsAutoFromSchema;

    /// <summary>
    /// Rechnet die Zeilen einer Luftseite, jede für sich. Die Summen bildet
    /// <see cref="SumList"/>, sobald der hydraulische Abgleich die Stränge kennt.
    /// </summary>
    private void RecalcRows(ObservableCollection<DuctSegmentViewModel> rows)
    {
        var rho = AirDensityKgM3;
        var nu_m2s = KinematicViscosityMm2s * 1e-6;

        foreach (var r in rows)
        {
            if (r.ItemType == DuctItemType.Geraet)
            {
                r.AreaM2 = null;
                r.DhM = null;
                r.VelocityMps = null;
                r.VelocityWarnung = null;
                r.PdynPa = null;
                r.Re = null;
                r.Lambda = null;
                r.DpPerMPaPerM = null;
                r.DpRPa = null;
                r.DpEPa = null;

                var dpDevice = Math.Max(0, r.DeviceDpPa);
                r.DpTotalPa = dpDevice;
                continue;
            }

            // Die Rechnung der Strecke steht im Rechenkern; hier werden nur die Ergebnisse angezeigt
            var s = DuctPressureLoss.CalcSegment(
                r.ItemType, r.WidthM, r.HeightM, r.DiameterM,
                r.VdotM3h, r.LengthM, r.ZetaSum, r.RoughnessMm, rho, nu_m2s);

            r.AreaM2 = s.AreaM2;
            r.DhM = s.DhM;
            r.VelocityMps = s.VelocityMps;
            var w = s.VelocityMps;

            // Plausibilität: v gegen die Richtgeschwindigkeit aus den eigenen Vorgaben — ein manuell
            // zu klein gewählter Querschnitt fällt sonst erst im Schall/Betrieb auf.
            var vMax = DuctPressureLoss.VelocityMaxMps(r.VdotM3h);
            r.VelocityWarnung = (r.VdotM3h > 0 && vMax > 0 && w > vMax)
                ? $"v = {w:0.0} m/s liegt über dem Richtwert {vMax:0.0} m/s "
                  + $"(bei {r.VdotM3h:0} m³/h) — grösseren Querschnitt prüfen."
                : null;

            r.PdynPa = s.PdynPa;
            r.Re = s.Re;
            r.Lambda = s.Lambda;
            r.DpPerMPaPerM = s.R_PaPerM;
            r.DpRPa = s.DpReibungPa;
            r.DpEPa = s.DpEinzelPa;

            r.DpTotalPa = s.DpTotalPa;
        }
    }

    /// <summary>
    /// Bildet den Druckverlust einer Luftseite, getrennt nach Kanalnetz und Apparaten.
    /// Zeilen in <paramref name="parallel"/> liegen parallel zum ungünstigsten Strang und
    /// zählen nicht: Parallele Luftwege addieren sich nicht, massgebend ist der mit dem
    /// höchsten Druckverlust. Die laufende Summe der Tabelle (Σ) zählt nur die sichtbaren
    /// Zeilen, die beiden Rückgabewerte auch die ausgeblendeten Apparate.
    /// </summary>
    private (double networkPa, double devicePa) SumList(
        ObservableCollection<DuctSegmentViewModel> rows, IReadOnlySet<DuctSegmentViewModel> parallel)
    {
        double cum = 0;
        double network = 0;
        double devices = 0;

        foreach (var r in rows)
        {
            var zaehlt = !parallel.Contains(r);
            r.NichtImGesamtdruck = !zaehlt;
            if (!zaehlt)
            {
                r.CumSumPa = null;
                continue;
            }

            var dp = r.DpTotalPa ?? 0.0;

            // Aus dem Schema übernommene Zeilen sind die Apparate der Anlage. Von Hand
            // eingetragene Einzelverluste (Auslass, Brandschutzklappe, Wetterschutzgitter …)
            // gehören wie die Kanalstrecken zum Kanalnetz und damit zum externen Druckverlust.
            if (r.ItemType == DuctItemType.Geraet && r.IsAutoFromSchema)
                devices += dp;
            else
                network += dp;

            // Ausgeblendete Apparate fehlen in der Tabelle, also auch in deren
            // laufender Summe – im Gesamtdruck bleiben sie enthalten.
            if (IsRowVisible(r))
                cum += dp;
            r.CumSumPa = cum;
        }

        return (network, devices);
    }
    public void SyncSchemaDevices(
        IReadOnlyList<(int deviceId, string name, double dpPa)> supply,
        IReadOnlyList<(int deviceId, string name, double dpPa)> exhaust)
    {
        _suppressAutoRecalc = true;
        try
        {
            ReplaceAutoRows(SupplySegments, supply);
            ReplaceAutoRows(ExhaustSegments, exhaust);
        }
        finally
        {
            _suppressAutoRecalc = false;
        }
        if (SupplySegments.Count == 0) SupplySegments.Add(NewRow(1));
        if (ExhaustSegments.Count == 0) ExhaustSegments.Add(NewRow(1));
        Renumber(isSupply: true);
        Renumber(isSupply: false);
        RecalcAll();
    }

    private void ReplaceAutoRows(
        ObservableCollection<DuctSegmentViewModel> list,
        IReadOnlyList<(int deviceId, string name, double dpPa)> devices)
    {
        var wantedIds = devices.Select(d => d.deviceId).ToHashSet();

        // 1) Auto-Zeilen entfernen, die nicht mehr gebraucht werden
        for (int i = list.Count - 1; i >= 0; i--)
        {
            var r = list[i];
            if (!r.IsAutoFromSchema) continue;

            if (!r.SourceDeviceId.HasValue || !wantedIds.Contains(r.SourceDeviceId.Value))
                list.RemoveAt(i);
        }

        // 2) vorhandene Auto-Zeilen nach DeviceId indexieren
        var autoById = list
            .Where(r => r.IsAutoFromSchema && r.SourceDeviceId.HasValue)
            .ToDictionary(r => r.SourceDeviceId!.Value);

        // 3) Auto-Block oben in richtiger Reihenfolge herstellen/aktualisieren
        int insertAt = 0;

        foreach (var d in devices)
        {
            if (!autoById.TryGetValue(d.deviceId, out var r))
            {
                r = new DuctSegmentViewModel
                {
                    IsAutoFromSchema = true,
                    SourceDeviceId = d.deviceId,
                    AutoVdot = true
                };

                list.Insert(insertAt, r);
            }
            else
            {
                var idx = list.IndexOf(r);
                if (idx >= 0 && idx != insertAt)
                    list.Move(idx, insertAt);
            }

            // Werte aus Erinnerung (Schema)
            r.ItemType = DuctItemType.Geraet;
            r.Label = d.name ?? "";
            r.DeviceDpPa = Math.Max(0, d.dpPa);

            // neutral halten
            r.WidthM = 0;
            r.HeightM = 0;
            r.DiameterM = 0;
            r.LengthM = 0;
            r.ZetaSum = 0;

            insertAt++;
        }
    }
    public void ResetToDefault()
    {
        _suppressAutoRecalc = true;
        try
        {
            SupplySegments.Clear();
            ExhaustSegments.Clear();

            SupplySegments.Add(NewRow(1));
            ExhaustSegments.Add(NewRow(1));

            SelectedSupply = null;
            SelectedExhaust = null;

            HydraulicBalancing.ResetToDefault();
        }
        finally
        {
            _suppressAutoRecalc = false;
        }

        RecalcAll();
    }


}
