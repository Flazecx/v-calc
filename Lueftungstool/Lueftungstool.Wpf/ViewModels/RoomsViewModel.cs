using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lueftungstool.Core.FloorPlan;
using Lueftungstool.Core.Loads;
using Lueftungstool.Core.Parsing;
using Lueftungstool.Wpf.Services;
using Lueftungstool.Wpf.Services.Rooms;
using Lueftungstool.Wpf.ViewModels.FloorPlan;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Windows.Data;
namespace Lueftungstool.Wpf.ViewModels;

public partial class RoomsViewModel : ObservableObject
{
    private ObservableCollection<NutzungsdatenRowViewModel>? _nutzungsdatenLibrary;

    /// <summary>
    /// Verfügbare Nutzungsarten (für Dropdown im Raumbuch).
    /// Wird aus den Stammdaten (Nutzungsdaten-Library) abgeleitet.
    /// </summary>
    public ObservableCollection<string> Nutzungsarten { get; } = new();

    /// <summary>
    /// Geschoss-Vorschläge für das Dropdown im Raumbuch. Wird strikt aus den in den Projektdaten
    /// gepflegten Geschossen abgeleitet (siehe <see cref="BindGeschosse"/>) — das Raumbuch bietet
    /// ausschließlich die dort eingegebenen Geschosse an (Bug #425). Startet leer, bis gebunden.
    /// </summary>
    public ObservableCollection<string> GeschossVorschlaege { get; } = new();

    /// <summary>
    /// Verwaltete Bereiche/Zonen (Brandabschnitt, Lüftungszone …). Wird über den Dialog
    /// „Bereiche verwalten…" gepflegt und mit dem Projekt gespeichert. Authoritative Liste:
    /// Räume werden im Raumbuch per Dropdown daraus zugeordnet (kein Freitext mehr).
    /// Alphabetisch sortiert gehalten.
    /// </summary>
    public ObservableCollection<string> Bereiche { get; } = new();

    /// <summary>
    /// Auswahlliste für das Raumbuch-Dropdown: führender Leereintrag ("ohne Bereich")
    /// gefolgt von allen <see cref="Bereiche"/>. Wird automatisch synchron gehalten.
    /// </summary>
    public ObservableCollection<string> BereichAuswahl { get; } = new();

    public ObservableCollection<RoomRowViewModel> Rooms { get; } = new();

    [ObservableProperty] private RoomRowViewModel? selectedRoom;

    /// <summary>True wenn ein Raum ausgewählt ist — steuert die Sichtbarkeit des Detail-Panels.</summary>
    public bool HasSelectedRoom => SelectedRoom != null;

    /// <summary>Ein-/ausgeklappter Zustand des Detail-Panels unter der Tabelle (Doppelklick klappt es auf).</summary>
    [ObservableProperty] private bool isDetailExpanded;

    partial void OnSelectedRoomChanged(RoomRowViewModel? value)
        => OnPropertyChanged(nameof(HasSelectedRoom));

    /// <summary>Wenn true, wird das Raumbuch nach Geschoss → Bereich gruppiert.</summary>
    [ObservableProperty] private bool groupByStructure = true;

    /// <summary>Toolbar-Umschalter „Eingaben": blendet die Eingabespalten ein/aus.</summary>
    [ObservableProperty] private bool showInputColumns = true;

    /// <summary>Toolbar-Umschalter „Berechnungen": blendet die Ergebnisspalten ein/aus
    /// (der massgebende Volumenstrom V̇ gewählt bleibt immer sichtbar).</summary>
    [ObservableProperty] private bool showCalcColumns = true;

    /// <summary>
    /// Wird bei jeder relevanten Wertänderung erhöht. Gruppenkopf-Zwischensummen binden
    /// darauf mit, damit sie sich live aktualisieren (Items-Binding allein feuert nicht).
    /// </summary>
    [ObservableProperty] private int roomDataVersion;

    partial void OnGroupByStructureChanged(bool value) => ApplyGrouping();

    // Room-book total: sums the authoritative aggregate value (VdotRequired_m3h = Qv_m3h)
    // to stay consistent with AnlageViewModel.TotalVdot_m3h and the dashboard total.
    // Legacy – bleibt bestehen, da AnlageViewModel und Dashboard darauf referenzieren.
    public double TotalVdot_m3h => Rooms.Sum(r => r.VdotRequired_m3h);
    public double SumArea_m2 => Rooms.Sum(r => r.Area_m2);
    public int SumPersons => Rooms.Sum(r => r.Persons);

    // ═══════════════════════════════════════════════════════════════════════
    // Phase 2: Getrennte Zuluft-/Abluft-Aggregation
    // ═══════════════════════════════════════════════════════════════════════

    /// <summary>Zuluft total [m³/h]: Summe aller Raum-Zuluftvolumenströme.</summary>
    public double TotalSupplyAirflow_m3h => Rooms.Sum(r => r.SupplyAirflow_m3h);

    /// <summary>Anlagenwirksame Abluft total [m³/h]: Was tatsächlich über das Kanalnetz abgesaugt werden muss.</summary>
    public double TotalExtractAirflow_m3h => Rooms.Sum(r => r.ExtractAirflowToSystem_m3h);

    /// <summary>Überströmung raus total [m³/h].</summary>
    public double TotalTransferOutAirflow_m3h => Rooms.Sum(r => r.TransferOutAirflow_m3h);

    /// <summary>Überströmung rein total [m³/h].</summary>
    public double TotalTransferInAirflow_m3h => Rooms.Sum(r => r.TransferInAirflow_m3h);

    // ═══════════════════════════════════════════════════════════════════════════
    // Phase 4: Bilanz-Plausibilität
    // ═══════════════════════════════════════════════════════════════════════════

    // Phase 7b: Toleranz für Bilanzabweichung. Verhindert unnötige Warnungen bei Rundungsfehlern.
    // Anlagenweites ΔV̇ durch Druck-Offsets wird nicht physikalisch korrigiert – nur diagnostiziert.
    private const double BalanceTolerance_m3h = 1.0;

    /// <summary>Differenz Zuluft − Abluft [m³/h]. Positiv = Überdruck-Tendenz.</summary>
    public double AirflowBalanceDelta_m3h => TotalSupplyAirflow_m3h - TotalExtractAirflow_m3h;

    /// <summary>True wenn ZUL/ABL-Differenz die Toleranz überschreitet.</summary>
    public bool HasAirflowBalanceWarning => Math.Abs(AirflowBalanceDelta_m3h) > BalanceTolerance_m3h;

    public string PressureTendencyLabel => AirflowBalanceDelta_m3h switch
    {
        > 1.0  => $"Überdruck (ΔV̇ = +{AirflowBalanceDelta_m3h:0} m³/h)",
        < -1.0 => $"Unterdruck (ΔV̇ = {AirflowBalanceDelta_m3h:0} m³/h)",
        _      => "Neutral"
    };

    // Phase 7b: Überströmungs-Kettenbilanz
    /// <summary>Differenz Σ TransferOut − Σ TransferIn [m³/h]. Soll 0 sein wenn alle Ketten geschlossen.</summary>
    public double TransferChainImbalance_m3h => TotalTransferOutAirflow_m3h - TotalTransferInAirflow_m3h;

    /// <summary>True wenn Überströmungsketten nicht ausgeglichen sind (Toleranz: 1 m³/h).</summary>
    public bool HasTransferChainImbalance => Math.Abs(TransferChainImbalance_m3h) > BalanceTolerance_m3h;

    /// <summary>True when the room list is empty — used to show the empty-state overlay.</summary>
    public bool HasNoRooms => Rooms.Count == 0;

    // --- Search / Filter ---
    [ObservableProperty]
    private string roomSearchText = "";

    partial void OnRoomSearchTextChanged(string value)
    {
        _roomsView?.Refresh();
    }

    private ICollectionView? _roomsView;
    public ICollectionView RoomsView
    {
        get
        {
            if (_roomsView == null)
            {
                _roomsView = CollectionViewSource.GetDefaultView(Rooms);
                _roomsView.Filter = RoomFilter;
                if (_roomsView is ListCollectionView lcv)
                {
                    lcv.IsLiveGrouping = true;
                    lcv.IsLiveSorting = true;
                }
                ApplyGrouping();
            }
            return _roomsView;
        }
    }

    /// <summary>
    /// Aktiviert/deaktiviert die zweistufige Gruppierung (Geschoss → Bereich) inkl. Live-Gruppierung.
    /// </summary>
    private void ApplyGrouping()
    {
        if (_roomsView == null) return;

        using (_roomsView.DeferRefresh())
        {
            _roomsView.GroupDescriptions.Clear();
            _roomsView.SortDescriptions.Clear();
            if (_roomsView is ListCollectionView lcv)
                lcv.LiveGroupingProperties.Clear();

            if (GroupByStructure)
            {
                _roomsView.GroupDescriptions.Add(new PropertyGroupDescription(nameof(RoomRowViewModel.Geschoss)));
                _roomsView.GroupDescriptions.Add(new PropertyGroupDescription(nameof(RoomRowViewModel.Bereich)));
                _roomsView.SortDescriptions.Add(new SortDescription(nameof(RoomRowViewModel.Geschoss), ListSortDirection.Ascending));
                _roomsView.SortDescriptions.Add(new SortDescription(nameof(RoomRowViewModel.Bereich), ListSortDirection.Ascending));

                if (_roomsView is ListCollectionView lcv2)
                {
                    lcv2.LiveGroupingProperties.Add(nameof(RoomRowViewModel.Geschoss));
                    lcv2.LiveGroupingProperties.Add(nameof(RoomRowViewModel.Bereich));
                }
            }
        }
    }

    /// <summary>
    /// Setzt die Spalten-Sortierung. Bei aktiver Gruppierung bleiben Geschoss/Bereich
    /// als führende Sortierkriterien erhalten, damit die Gruppenreihenfolge stabil bleibt.
    /// </summary>
    public void ApplyColumnSort(string? sortMemberPath, ListSortDirection direction)
    {
        if (_roomsView == null || string.IsNullOrEmpty(sortMemberPath)) return;

        using (_roomsView.DeferRefresh())
        {
            _roomsView.SortDescriptions.Clear();
            if (GroupByStructure)
            {
                _roomsView.SortDescriptions.Add(new SortDescription(nameof(RoomRowViewModel.Geschoss), ListSortDirection.Ascending));
                _roomsView.SortDescriptions.Add(new SortDescription(nameof(RoomRowViewModel.Bereich), ListSortDirection.Ascending));
            }
            _roomsView.SortDescriptions.Add(new SortDescription(sortMemberPath, direction));
        }
    }

    private bool RoomFilter(object obj)
    {
        if (string.IsNullOrWhiteSpace(RoomSearchText)) return true;
        if (obj is not RoomRowViewModel room) return true;
        var search = RoomSearchText.Trim().ToLowerInvariant();
        return (room.Name?.ToLowerInvariant().Contains(search) ?? false)
            || (room.Nutzung?.ToLowerInvariant().Contains(search) ?? false)
            || (room.Raumnummer?.ToLowerInvariant().Contains(search) ?? false);
    }

    [RelayCommand]
    private void ClearRoomSearch() => RoomSearchText = "";

    public RoomsViewModel()
    {
        Rooms.CollectionChanged += Rooms_CollectionChanged;
        Bereiche.CollectionChanged += (_, _) => SyncBereichAuswahl();
        SyncBereichAuswahl();

        // Startzeile
        Rooms.Add(new RoomRowViewModel { Name = "Raum 1", Nutzung = "Büro", Area_m2 = 25, Persons = 2 });
    }

    private ObservableCollection<GeschossHoeheRowViewModel>? _geschosseLibrary;

    /// <summary>
    /// Bindet die in den Projektdaten gepflegten Geschosse an das Raumbuch. Danach zeigt das
    /// Geschoss-Dropdown ausschließlich die dort eingegebenen Geschosse an (strikte Kopplung,
    /// Bug #425). Änderungen an der Liste oder an einzelnen Geschossnamen werden nachgeführt.
    /// </summary>
    public void BindGeschosse(ObservableCollection<GeschossHoeheRowViewModel> geschosse)
    {
        if (_geschosseLibrary is not null)
        {
            _geschosseLibrary.CollectionChanged -= Geschosse_CollectionChanged;
            foreach (var g in _geschosseLibrary)
                g.PropertyChanged -= Geschoss_PropertyChanged;
        }

        _geschosseLibrary = geschosse;

        _geschosseLibrary.CollectionChanged += Geschosse_CollectionChanged;
        foreach (var g in _geschosseLibrary)
            g.PropertyChanged += Geschoss_PropertyChanged;

        RebuildGeschossVorschlaege();
    }

    void Geschosse_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.OldItems != null)
            foreach (GeschossHoeheRowViewModel g in e.OldItems)
                g.PropertyChanged -= Geschoss_PropertyChanged;

        if (e.NewItems != null)
            foreach (GeschossHoeheRowViewModel g in e.NewItems)
                g.PropertyChanged += Geschoss_PropertyChanged;

        RebuildGeschossVorschlaege();
    }

    void Geschoss_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(GeschossHoeheRowViewModel.Geschoss))
            RebuildGeschossVorschlaege();
    }

    /// <summary>
    /// Spiegelt die Projektdaten-Geschosse (nicht-leer, dedupliziert, in Eingabereihenfolge) auf
    /// <see cref="GeschossVorschlaege"/>. Clear/Rebuild ist hier ungefährlich: die Geschoss-Combo
    /// im Raumbuch ist Text-gebunden (nicht SelectedItem), ein Reset verwirft also keine
    /// Raum-Zuordnung — anders als bei <see cref="BereichAuswahl"/>.
    /// </summary>
    void RebuildGeschossVorschlaege()
    {
        var target = (_geschosseLibrary ?? Enumerable.Empty<GeschossHoeheRowViewModel>())
            .Select(g => g.Geschoss?.Trim())
            .Where(s => !string.IsNullOrEmpty(s))
            .Distinct(System.StringComparer.OrdinalIgnoreCase)
            .ToList();

        GeschossVorschlaege.Clear();
        foreach (var g in target)
            GeschossVorschlaege.Add(g!);
    }

    /// <summary>
    /// Bindet die Stammdaten-Library (frei editierbare Nutzungsdaten) an das Raumbuch.
    /// Sobald die Stammdaten geändert werden, werden Dropdown + abgeleitete V̇-Werte aktualisiert.
    /// </summary>
    public void BindNutzungsdaten(ObservableCollection<NutzungsdatenRowViewModel> library)
    {
        if (_nutzungsdatenLibrary is not null)
        {
            _nutzungsdatenLibrary.CollectionChanged -= Nutzungsdaten_CollectionChanged;
            foreach (var r in _nutzungsdatenLibrary)
                r.PropertyChanged -= Nutzungsdatensatz_PropertyChanged;
        }

        _nutzungsdatenLibrary = library;

        _nutzungsdatenLibrary.CollectionChanged += Nutzungsdaten_CollectionChanged;
        foreach (var r in _nutzungsdatenLibrary)
            r.PropertyChanged += Nutzungsdatensatz_PropertyChanged;

        RebuildNutzungsarten();
        ReapplyRoomsFromLibrary(); // nur dort, wo kein Override aktiv ist
    }

    void Nutzungsdaten_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.NewItems != null)
            foreach (NutzungsdatenRowViewModel r in e.NewItems)
                r.PropertyChanged += Nutzungsdatensatz_PropertyChanged;

        if (e.OldItems != null)
            foreach (NutzungsdatenRowViewModel r in e.OldItems)
                r.PropertyChanged -= Nutzungsdatensatz_PropertyChanged;

        RebuildNutzungsarten();
        ReapplyRoomsFromLibrary();
    }

    void Nutzungsdatensatz_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(NutzungsdatenRowViewModel.Nutzung)
            or nameof(NutzungsdatenRowViewModel.VdotProFlaeche_m3hm2)
            or nameof(NutzungsdatenRowViewModel.VdotProPerson_m3h)
            or nameof(NutzungsdatenRowViewModel.Lh_dB)
            or nameof(NutzungsdatenRowViewModel.PhiInt_Wm2)
            or nameof(NutzungsdatenRowViewModel.GInt_ghm2)
            or nameof(NutzungsdatenRowViewModel.PhiP_Wp)
            or nameof(NutzungsdatenRowViewModel.GP_ghp)
            or nameof(NutzungsdatenRowViewModel.DeltaT_SupIda_K))
        {
            RebuildNutzungsarten();
            ReapplyRoomsFromLibrary();
        }

    }

    void RebuildNutzungsarten()
    {
        Nutzungsarten.Clear();
        if (_nutzungsdatenLibrary is null) return;

        foreach (var n in _nutzungsdatenLibrary
            .Select(r => r.Nutzung?.Trim())
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Distinct())
        {
            Nutzungsarten.Add(n!);
        }
    }

    void ReapplyRoomsFromLibrary()
    {
        foreach (var room in Rooms)
            ApplyLibraryToRoom(room, forceDefaults: false);

        OnPropertyChanged(nameof(TotalVdot_m3h));
    }

    void ApplyLibraryToRoom(RoomRowViewModel room, bool forceDefaults)
    {
        if (_nutzungsdatenLibrary is null) return;
        if (string.IsNullOrWhiteSpace(room.Nutzung)) return;

        var key = room.Nutzung.Trim();

        var hit = _nutzungsdatenLibrary.FirstOrDefault(r =>
            string.Equals(r.Nutzung?.Trim(), key, System.StringComparison.OrdinalIgnoreCase));

        if (hit is null) return;

        var perArea = Parse.NonNegativeOrDefault(hit.VdotProFlaeche_m3hm2, 0.0);  // [m³/h·m²]
        var perPerson = Parse.NonNegativeOrDefault(hit.VdotProPerson_m3h, 0.0);  // [m³/h·Pers]

        var lh = Parse.NonNegativeOrDefault(hit.Lh_dB, 35.0);

        var phiInt = Parse.NonNegativeOrDefault(hit.PhiInt_Wm2, 0.0);
        var gInt = Parse.NonNegativeOrDefault(hit.GInt_ghm2, 0.0);

        var phiP = Parse.NonNegativeOrDefault(hit.PhiP_Wp, 0.0);
        var gP = Parse.NonNegativeOrDefault(hit.GP_ghp, 0.0);

        var dT = Parse.NonNegativeOrDefault(hit.DeltaT_SupIda_K, 6.0);

        var applyPerson = forceDefaults || !room.OverrideVdotPerPerson;
        var applyArea = forceDefaults || !room.OverrideVdotPerArea;

        var applyLH = forceDefaults || !room.OverrideLH;
        var applyPhiInt = forceDefaults || !room.OverridePhiInt;
        var applyGInt = forceDefaults || !room.OverrideGInt;
        var applyPhiP = forceDefaults || !room.OverridePhiP;
        var applyGP = forceDefaults || !room.OverrideGP;
        var applyDeltaT = forceDefaults || !room.OverrideDeltaT;

        room.ApplyStammdaten(
            perPerson, perArea,
            lh,
            phiInt, gInt,
            phiP, gP,
            dT,
            applyPerson, applyArea,
            applyLH,
            applyPhiInt, applyGInt,
            applyPhiP, applyGP,
            applyDeltaT
        );

    }

    // ── Issue #424: Personendaten-Bibliothek (Aktivität → ΦP/gP + Notiz) ──────────
    // Paralleler Strang zum Nutzungsdaten-Muster oben. Der Raum referenziert eine
    // Aktivität per Name; deren sensible/latente Wärme wird nach ΦP/gP übertragen und
    // die Bemerkung in die Raum-Notiz. Aktivität = Leitwert (siehe ApplyPersonenAktivitaetToRoom).

    private ObservableCollection<PersonendatenRowViewModel>? _personendatenLibrary;

    /// <summary>
    /// Verfügbare Personen-Aktivitäten für das Dropdown im Raumbuch, abgeleitet aus der
    /// Personendaten-Bibliothek. Die Combo ist Text-gebunden, daher ist Clear/Rebuild
    /// ungefährlich (verwirft keine Raum-Zuordnung, vgl. <see cref="RebuildGeschossVorschlaege"/>).
    /// </summary>
    public ObservableCollection<string> PersonenAktivitaeten { get; } = new();

    /// <summary>
    /// Bindet die Personendaten-Bibliothek an das Raumbuch (Issue #424). 1:1-Analogon zu
    /// <see cref="BindNutzungsdaten"/>: abonniert Collection + Row-Änderungen und hält Dropdown
    /// sowie abgeleitete ΦP/gP/Notiz der Räume synchron (override-bewusst).
    /// </summary>
    public void BindPersonendaten(ObservableCollection<PersonendatenRowViewModel> library)
    {
        if (_personendatenLibrary is not null)
        {
            _personendatenLibrary.CollectionChanged -= Personendaten_CollectionChanged;
            foreach (var r in _personendatenLibrary)
                r.PropertyChanged -= Personendatensatz_PropertyChanged;
        }

        _personendatenLibrary = library;

        _personendatenLibrary.CollectionChanged += Personendaten_CollectionChanged;
        foreach (var r in _personendatenLibrary)
            r.PropertyChanged += Personendatensatz_PropertyChanged;

        RebuildPersonenAktivitaeten();
        ReapplyPersonendatenToRooms();
    }

    void Personendaten_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        // Set-Wechsel (ApplySelectedPersonendatenSetToUi) macht Clear()+Add(): der Clear feuert
        // Reset (OldItems null, alte Rows werden verworfen), die folgenden Adds abonnieren die neuen.
        if (e.OldItems != null)
            foreach (PersonendatenRowViewModel r in e.OldItems)
                r.PropertyChanged -= Personendatensatz_PropertyChanged;

        if (e.NewItems != null)
            foreach (PersonendatenRowViewModel r in e.NewItems)
                r.PropertyChanged += Personendatensatz_PropertyChanged;

        RebuildPersonenAktivitaeten();
        ReapplyPersonendatenToRooms();
    }

    void Personendatensatz_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        // Nur relevante Felder → sonst löst der Auto-Save-je-Tastendruck im Personendaten-Dialog
        // (OnPersonendatenRowChanged) unnötige Reapplies aus.
        if (e.PropertyName is nameof(PersonendatenRowViewModel.Aktivitaet)
            or nameof(PersonendatenRowViewModel.WaermelastSens_W)
            or nameof(PersonendatenRowViewModel.Feuchtelast_gh)
            or nameof(PersonendatenRowViewModel.Bemerkung))
        {
            RebuildPersonenAktivitaeten();
            ReapplyPersonendatenToRooms();
        }
    }

    void RebuildPersonenAktivitaeten()
    {
        PersonenAktivitaeten.Clear();
        if (_personendatenLibrary is null) return;

        foreach (var a in _personendatenLibrary
            .Select(r => r.Aktivitaet?.Trim())
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Distinct(System.StringComparer.OrdinalIgnoreCase))
        {
            PersonenAktivitaeten.Add(a!);
        }
    }

    /// <summary>Beiläufiger Reapply über alle Räume (kein forceDefaults → respektiert Overrides,
    /// überschreibt Notiz nicht). Wird nach Bibliotheks-Änderungen und nach Projekt-Load aufgerufen.</summary>
    public void ReapplyPersonendatenToRooms() => ReapplyPersonendatenToRooms(Rooms);

    /// <summary>Wie <see cref="ReapplyPersonendatenToRooms()"/>, aber nur für die genannten Räume.</summary>
    public void ReapplyPersonendatenToRooms(IEnumerable<RoomRowViewModel> raeume)
    {
        foreach (var room in raeume.ToList())
            ApplyPersonenAktivitaetToRoom(room, forceDefaults: false);

        OnPropertyChanged(nameof(TotalVdot_m3h));
    }

    /// <summary>
    /// Issue #424: Überträgt die Werte der referenzierten Personendaten-Bibliothekszeile in den Raum.
    /// <paramref name="forceDefaults"/>=true (expliziter Aktivitätswechsel) überschreibt ΦP/gP + Notiz
    /// autoritativ; =false (beiläufiger Reapply) nur ΦP/gP wo kein Override, Notiz nie.
    /// Kein Treffer in der Bibliothek → nichts anfassen (Snapshot am Raum bleibt erhalten, kein Nullen).
    /// </summary>
    void ApplyPersonenAktivitaetToRoom(RoomRowViewModel room, bool forceDefaults)
    {
        if (_personendatenLibrary is null) return;
        if (string.IsNullOrWhiteSpace(room.PersonenAktivitaet)) return;

        var key = room.PersonenAktivitaet.Trim();

        var hit = _personendatenLibrary.FirstOrDefault(r =>
            string.Equals(r.Aktivitaet?.Trim(), key, System.StringComparison.OrdinalIgnoreCase));

        if (hit is null) return;   // No-Hit → Snapshot am Raum unangetastet lassen

        var phiP = Parse.NonNegativeOrDefault(hit.WaermelastSens_W, 0.0);  // [W/Pers] sensibel → ΦP
        var gP   = Parse.NonNegativeOrDefault(hit.Feuchtelast_gh, 0.0);    // [g/h·Pers] latent → gP

        var applyPhiP = forceDefaults || !room.OverridePhiP;
        var applyGP   = forceDefaults || !room.OverrideGP;

        room.ApplyPersonenAktivitaet(
            phiP, gP, hit.Bemerkung,
            applyPhiP: applyPhiP,
            applyGP:   applyGP,
            applyNotiz: forceDefaults);
    }

    // ── Luftzustand der Anlage ───────────────────────────────────────────────

    private double _anlagenhoehe_m;

    /// <summary>
    /// Höhe der Anlage über Meer [m]. Bestimmt die Luftdichte, mit der das Raumbuch aus
    /// Wärme- und Feuchtelasten Volumenströme macht – dieselbe wie im Schema, in der
    /// Energie und im Bericht.
    /// </summary>
    public double Anlagenhoehe_m
    {
        get => _anlagenhoehe_m;
        set
        {
            if (!double.IsFinite(value)) value = 0.0;
            if (Math.Abs(_anlagenhoehe_m - value) < 1e-9) return;

            _anlagenhoehe_m = value;
            var rho = AirDensity_kgm3;
            foreach (var r in Rooms)
                r.AirDensity_kgm3 = rho;

            OnPropertyChanged();
            OnPropertyChanged(nameof(AirDensity_kgm3));
            OnPropertyChanged(nameof(AirDensityText));
        }
    }

    /// <summary>Luftdichte im Bezugszustand der Anlage [kg/m³] (Anlagenhöhe, 20 °C).</summary>
    public double AirDensity_kgm3
        => new Lueftungstool.Core.Psychrometrics.PlantAir(_anlagenhoehe_m).DensityKgM3;

    /// <summary>Anzeige der Dichte, mit der das Raumbuch rechnet.</summary>
    public string AirDensityText
        => $"Luftdichte {AirDensity_kgm3:0.000} kg/m³ ({_anlagenhoehe_m:0} m ü. M., 20 °C)";

    void Rooms_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.NewItems != null)
            foreach (RoomRowViewModel r in e.NewItems)
            {
                r.AirDensity_kgm3 = AirDensity_kgm3;
                r.PropertyChanged += Room_PropertyChanged;
            }

        if (e.OldItems != null)
            foreach (RoomRowViewModel r in e.OldItems)
                r.PropertyChanged -= Room_PropertyChanged;

        OnPropertyChanged(nameof(TotalVdot_m3h));
        OnPropertyChanged(nameof(SumArea_m2));
        OnPropertyChanged(nameof(SumPersons));
        OnPropertyChanged(nameof(HasNoRooms));
        OnPropertyChanged(nameof(CheckedCount));
        OnPropertyChanged(nameof(HasCheckedRooms));
        RaiseAirflowTotals();
        RoomDataVersion++;
        EnsureBereicheFromRooms();
    }

    /// <summary>
    /// Spiegelt <see cref="Bereiche"/> inkrementell auf <see cref="BereichAuswahl"/> (führender
    /// Leereintrag + Bereiche). WICHTIG: niemals <c>Clear()</c> auf der gebundenen Auswahlliste —
    /// ein Reset würde bei jeder ComboBox die Selektion auf null setzen und über das TwoWay-Binding
    /// die Bereichs-Zuordnung der Räume überschreiben. Daher nur gezielte Insert/Remove.
    /// </summary>
    void SyncBereichAuswahl()
    {
        if (BereichAuswahl.Count == 0)
            BereichAuswahl.Add("");                 // führender "ohne Bereich"-Eintrag
        else if (!string.IsNullOrEmpty(BereichAuswahl[0]))
            BereichAuswahl.Insert(0, "");

        // entfernen, was nicht mehr in Bereiche ist (außer dem Leereintrag)
        for (int i = BereichAuswahl.Count - 1; i >= 1; i--)
            if (!Bereiche.Contains(BereichAuswahl[i]))
                BereichAuswahl.RemoveAt(i);

        // fehlende Bereiche an sortierter Position einfügen
        foreach (var b in Bereiche)
        {
            if (BereichAuswahl.Contains(b)) continue;
            int idx = 1;
            while (idx < BereichAuswahl.Count
                   && string.Compare(BereichAuswahl[idx], b, System.StringComparison.OrdinalIgnoreCase) < 0)
                idx++;
            BereichAuswahl.Insert(idx, b);
        }
    }

    /// <summary>Fügt einen Namen sortiert in <see cref="Bereiche"/> ein, falls noch nicht vorhanden (case-sensitiv).</summary>
    void InsertBereichSorted(string n)
    {
        if (Bereiche.Contains(n)) return;
        int i = 0;
        while (i < Bereiche.Count
               && string.Compare(Bereiche[i], n, System.StringComparison.OrdinalIgnoreCase) < 0)
            i++;
        Bereiche.Insert(i, n);
    }

    /// <summary>
    /// Nimmt einen Bereichsnamen in die verwaltete Liste auf (sortiert, dedupliziert,
    /// Groß-/Kleinschreibung-unabhängig). Leere Namen werden ignoriert.
    /// </summary>
    public void EnsureBereich(string? name)
    {
        var n = name?.Trim();
        if (string.IsNullOrEmpty(n)) return;
        if (Bereiche.Any(b => string.Equals(b, n, System.StringComparison.OrdinalIgnoreCase)))
            return;
        InsertBereichSorted(n);
    }

    /// <summary>
    /// Migration/Sicherung: registriert alle an Räumen vergebenen Bereiche in der verwalteten
    /// Liste, damit sie im Dropdown auswählbar sind (z. B. nach Import oder aus Altprojekten).
    /// </summary>
    void EnsureBereicheFromRooms()
    {
        foreach (var r in Rooms)
            EnsureBereich(r.Bereich);
    }

    /// <summary>
    /// Gleicht <see cref="Bereiche"/> inkrementell an die Zielmenge an (hinzufügen/entfernen ohne
    /// Clear). Der Aufrufer muss sicherstellen, dass kein Raum mehr einen zu entfernenden Namen
    /// referenziert, bevor er entfernt wird.
    /// </summary>
    void ReconcileBereiche(IReadOnlyList<string> target)
    {
        // entfernen, was nicht im Ziel ist
        for (int i = Bereiche.Count - 1; i >= 0; i--)
            if (!target.Contains(Bereiche[i]))
                Bereiche.RemoveAt(i);

        // hinzufügen, was fehlt
        foreach (var t in target)
            InsertBereichSorted(t);
    }

    /// <summary>
    /// Lädt die verwalteten Bereiche aus dem Projekt und ergänzt fehlende Werte aus den Räumen
    /// (Abwärtskompatibilität für Projekte ohne gespeicherte Bereichsliste).
    /// </summary>
    public void LoadBereiche(IEnumerable<string>? saved)
    {
        var target = (saved ?? Enumerable.Empty<string>())
            .Concat(Rooms.Select(r => r.Bereich ?? ""))
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Select(s => s.Trim())
            .Distinct(System.StringComparer.OrdinalIgnoreCase)
            .OrderBy(s => s, System.StringComparer.OrdinalIgnoreCase)
            .ToList();

        // Ziel ist eine Obermenge aller Raum-Werte → es wird kein zugeordneter Bereich entfernt.
        ReconcileBereiche(target);
    }

    /// <summary>
    /// Übernimmt das Ergebnis des Verwaltungs-Dialogs: benennt Bereiche an allen Räumen um,
    /// entfernt die Zuordnung gelöschter Bereiche und setzt die verwaltete Liste neu.
    /// </summary>
    /// <param name="finalList">die endgültige Bereichsliste</param>
    /// <param name="renames">alter Name → neuer Name</param>
    /// <param name="removed">entfernte Bereichsnamen</param>
    public void ApplyBereichManagement(
        IReadOnlyList<string> finalList,
        IReadOnlyDictionary<string, string> renames,
        IReadOnlyCollection<string> removed)
    {
        var clean = finalList
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Select(s => s.Trim())
            .Distinct(System.StringComparer.OrdinalIgnoreCase)
            .OrderBy(s => s, System.StringComparer.OrdinalIgnoreCase)
            .ToList();

        // 1) Zielnamen (neue Bereiche, neue Schreibweisen) VORAB in die Liste aufnehmen, damit beim
        //    anschließenden Umbenennen der Räume das Dropdown den neuen Wert bereits kennt
        //    (sonst findet die ComboBox die Selektion nicht und schreibt null zurück).
        foreach (var name in clean)
            InsertBereichSorted(name);

        // 2) Räume umbenennen bzw. Zuordnung gelöschter Bereiche aufheben
        var removedSet = new HashSet<string>(removed, System.StringComparer.OrdinalIgnoreCase);
        foreach (var r in Rooms)
        {
            if (string.IsNullOrEmpty(r.Bereich)) continue;

            if (renames.TryGetValue(r.Bereich, out var neu))
                r.Bereich = neu?.Trim() ?? "";
            else if (removedSet.Contains(r.Bereich))
                r.Bereich = "";
        }

        // 3) Liste exakt auf die Endmenge reduzieren (kein Raum referenziert jetzt noch Alt-/Lösch-Namen)
        ReconcileBereiche(clean);

        OnPropertyChanged(nameof(TotalVdot_m3h));
        OnPropertyChanged(nameof(SumArea_m2));
        OnPropertyChanged(nameof(SumPersons));
    }

    void Room_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(RoomRowViewModel.Bereich) && sender is RoomRowViewModel rb)
            EnsureBereich(rb.Bereich);

        if (e.PropertyName == nameof(RoomRowViewModel.Nutzung) && sender is RoomRowViewModel rr)
        {
            // Nutzungswechsel -> Defaults immer neu übernehmen (Overrides wurden im RoomRowViewModel zurückgesetzt)
            ApplyLibraryToRoom(rr, forceDefaults: true);
            OnPropertyChanged(nameof(TotalVdot_m3h));
            OnPropertyChanged(nameof(SumArea_m2));
            OnPropertyChanged(nameof(SumPersons));
            RaiseAirflowTotals();
            return;
        }

        if (e.PropertyName == nameof(RoomRowViewModel.PersonenAktivitaet) && sender is RoomRowViewModel rp)
        {
            // Issue #424: Aktivität = Leitwert → expliziter Wechsel leitet ΦP/gP + Notiz neu ab.
            ApplyPersonenAktivitaetToRoom(rp, forceDefaults: true);
            OnPropertyChanged(nameof(TotalVdot_m3h));
            RaiseAirflowTotals();
            return;
        }

        if (e.PropertyName == nameof(RoomRowViewModel.IsChecked))
        {
            OnPropertyChanged(nameof(CheckedCount));
            OnPropertyChanged(nameof(HasCheckedRooms));
            return;
        }

        if (e.PropertyName == nameof(RoomRowViewModel.TransferAirflow_m3h)
         || e.PropertyName == nameof(RoomRowViewModel.TransferTargetRoomId))
        {
            RecalculateTransferAir();
        }

        if (e.PropertyName == nameof(RoomRowViewModel.VdotRequired_m3h)
         || e.PropertyName == nameof(RoomRowViewModel.Area_m2)
         || e.PropertyName == nameof(RoomRowViewModel.Persons)
         || e.PropertyName == nameof(RoomRowViewModel.RoomVolume_m3)
         || e.PropertyName == nameof(RoomRowViewModel.Ach_1h))
        {
            OnPropertyChanged(nameof(TotalVdot_m3h));
            OnPropertyChanged(nameof(SumArea_m2));
            OnPropertyChanged(nameof(SumPersons));
            RaiseAirflowTotals();
            RoomDataVersion++;
        }
    }

    /// <summary>
    /// Recalculates IncomingTransferAir_m3h for all rooms based on current transfer air assignments.
    /// </summary>
    public void RecalculateTransferAir()
    {
        var incoming = new Dictionary<string, double>();
        var sources = new Dictionary<string, List<string>>();
        foreach (var room in Rooms)
        {
            if (room.TransferAirflow_m3h > 0 && !string.IsNullOrEmpty(room.TransferTargetRoomId))
            {
                var tid = room.TransferTargetRoomId;
                if (!incoming.ContainsKey(tid)) { incoming[tid] = 0; sources[tid] = new List<string>(); }
                incoming[tid] += room.TransferAirflow_m3h;
                sources[tid].Add($"{room.Name}: {room.TransferAirflow_m3h:0} m³/h");
            }
        }

        // Phase 4: Verfügbare RoomIds für Validierung setzen
        var roomIds = Rooms.Select(r => r.RoomId).ToHashSet();
        foreach (var room in Rooms)
        {
            incoming.TryGetValue(room.RoomId, out double val);
            room.IncomingTransferAir_m3h = val;
            room.IncomingTransferSources = sources.TryGetValue(room.RoomId, out var list) ? string.Join("\n", list) : "";
            room.AvailableRoomIds = roomIds;
        }

        OnPropertyChanged(nameof(TotalVdot_m3h));
        RaiseAirflowTotals();
    }

    private void RaiseAirflowTotals()
    {
        OnPropertyChanged(nameof(TotalSupplyAirflow_m3h));
        OnPropertyChanged(nameof(TotalExtractAirflow_m3h));
        OnPropertyChanged(nameof(TotalTransferOutAirflow_m3h));
        OnPropertyChanged(nameof(TotalTransferInAirflow_m3h));
        OnPropertyChanged(nameof(AirflowBalanceDelta_m3h));
        OnPropertyChanged(nameof(HasAirflowBalanceWarning));
        // Phase 7
        OnPropertyChanged(nameof(PressureTendencyLabel));
        // Phase 7b: Kettenbilanz
        OnPropertyChanged(nameof(TransferChainImbalance_m3h));
        OnPropertyChanged(nameof(HasTransferChainImbalance));
    }

    [RelayCommand]
    private void AddRoom()
    {
        Rooms.Add(new RoomRowViewModel { Name = $"Raum {Rooms.Count + 1}", Nutzung = "Büro", Area_m2 = 20, Persons = 1 });
    }

    /// <summary>
    /// Schnell-Erfassung: legt einen Raum mit dem getippten Namen an und gibt ihn zurück
    /// (leerer Name → automatische Nummerierung). Wird von der Schnell-Erfassungszeile genutzt.
    /// </summary>
    public RoomRowViewModel QuickAddRoom(string? name)
    {
        var room = new RoomRowViewModel
        {
            Name = string.IsNullOrWhiteSpace(name) ? $"Raum {Rooms.Count + 1}" : name.Trim(),
            Nutzung = "Büro",
            Area_m2 = 20,
            Persons = 1,
        };
        Rooms.Add(room);
        SelectedRoom = room;
        return room;
    }

    /// <summary>Aktuelle Mehrfachauswahl (vom DataGrid via Code-behind synchronisiert).</summary>
    public List<RoomRowViewModel> SelectedRooms { get; } = new();

    // ── Auswahl-Modus (Kästchen-Spalte, Apple-Stil) ─────────────────────────

    /// <summary>Auswahl-Modus: blendet die Kästchen-Spalte ein und schaltet die
    /// Toolbar auf die Kontext-Aktionen (Duplizieren/Kopieren/Einfügen/Löschen) um.</summary>
    [ObservableProperty] private bool isSelectionMode;

    /// <summary>Anzahl angehakter Räume (Zähler „N ausgewählt" im Auswahl-Modus).</summary>
    public int CheckedCount => Rooms.Count(r => r.IsChecked);

    /// <summary>True sobald mindestens ein Raum angehakt ist (schaltet die Aktions-Buttons frei).</summary>
    public bool HasCheckedRooms => Rooms.Any(r => r.IsChecked);

    [RelayCommand]
    private void EnterSelectionMode() => IsSelectionMode = true;

    /// <summary>„Auswahl aufheben": alle Häkchen entfernen und den Auswahl-Modus beenden.</summary>
    [RelayCommand]
    private void ExitSelectionMode()
    {
        foreach (var r in Rooms)
            r.IsChecked = false;
        IsSelectionMode = false;
    }

    /// <summary>Liefert die Ziel-Räume für Sammelaktionen: im Auswahl-Modus die
    /// angehakten Räume, sonst Mehrfach- bzw. Einzelauswahl des Grids.
    /// Public, damit auch View-seitige Aktionen (z. B. „Auf Auswahl anwenden…")
    /// dieselbe Weiche nutzen.</summary>
    public List<RoomRowViewModel> ActionTargets()
    {
        if (IsSelectionMode)
            return Rooms.Where(r => r.IsChecked).ToList();

        return SelectedRooms.Count > 0
            ? SelectedRooms.ToList()
            : (SelectedRoom is null ? new List<RoomRowViewModel>() : new List<RoomRowViewModel> { SelectedRoom });
    }

    /// <summary>UI-Rückfrage vor dem Sammel-Löschen (Parameter: Anzahl Räume).
    /// Null = keine Rückfrage (z. B. in Tests); wird von RoomsView verdrahtet.</summary>
    public Func<int, bool>? ConfirmBulkDelete { get; set; }

    [RelayCommand]
    private void RemoveSelected()
    {
        var targets = ActionTargets();
        if (targets.Count == 0) return;

        // Ab 2 Räumen bestätigen lassen — Löschen ist nicht rückgängig machbar.
        if (targets.Count >= 2 && ConfirmBulkDelete is { } confirm && !confirm(targets.Count))
            return;

        foreach (var r in targets)
            Rooms.Remove(r);

        SelectedRoom = null;
        SelectedRooms.Clear();
        OnPropertyChanged(nameof(TotalVdot_m3h));
        OnPropertyChanged(nameof(SumArea_m2));
        OnPropertyChanged(nameof(SumPersons));
    }

    /// <summary>
    /// Verschiebt Räume in ein Geschoss/einen Bereich (Drag &amp; Drop im Raumbuch).
    /// Setzt beide Zuordnungen; die Live-Gruppierung sortiert die Zeilen automatisch um,
    /// neue Bereiche werden über Room_PropertyChanged/EnsureBereich registriert.
    /// </summary>
    public void MoveRooms(IReadOnlyList<RoomRowViewModel> rooms, string geschoss, string bereich)
    {
        if (rooms.Count == 0) return;
        ApplyBulkEdit(rooms, null, geschoss, bereich);
    }

    /// <summary>Setzt die angegebenen Felder (nur nicht-null) auf allen Ziel-Räumen (Sammelbearbeitung).</summary>
    public void ApplyBulkEdit(IReadOnlyList<RoomRowViewModel> targets, string? nutzung, string? geschoss, string? bereich)
    {
        foreach (var r in targets)
        {
            if (nutzung is not null) r.Nutzung = nutzung;
            if (geschoss is not null) r.Geschoss = geschoss;
            if (bereich is not null) r.Bereich = bereich;
        }

        OnPropertyChanged(nameof(TotalVdot_m3h));
        OnPropertyChanged(nameof(SumArea_m2));
        OnPropertyChanged(nameof(SumPersons));
    }

    /// <summary>Dupliziert die Ziel-Räume (im Auswahl-Modus alle angehakten, sonst den ausgewählten).</summary>
    [RelayCommand]
    private void DuplicateSelectedRoom()
    {
        var sources = ActionTargets();
        if (sources.Count == 0) return;

        RoomRowViewModel? lastCopy = null;
        foreach (var src in sources)
            lastCopy = DuplicateRoom(src);

        if (lastCopy is not null)
            SelectedRoom = lastCopy;
    }

    private RoomRowViewModel DuplicateRoom(RoomRowViewModel src)
    {
        // Kopie über denselben Weg wie Speichern und Öffnen: So geht kein Wert verloren
        // (RLQ-Stufe, Lüftungseffektivität, Aussenluftanteil, Druckhaltung, Personendaten …),
        // und die Kopie rechnet dieselbe Luftmenge wie das Original.
        var dto = src.ToDto();
        dto.RoomId = string.Empty;                       // die Kopie behält ihre eigene Kennung
        dto.Name = (src.Name ?? string.Empty) + " (Kopie)";

        var copy = new RoomRowViewModel();
        copy.ApplyDto(dto);
        copy.AirDensity_kgm3 = src.AirDensity_kgm3;
        copy.TransferAirflow_m3h = src.TransferAirflow_m3h;
        copy.TransferTargetRoomId = src.TransferTargetRoomId;

        Rooms.Add(copy);
        return copy;
    }

    [RelayCommand]
    private void CopySelectedRooms()
    {
        var targets = ActionTargets();
        if (targets.Count == 0) return;

        var sb = new System.Text.StringBuilder();
        sb.AppendLine("Raum\tNutzung\tFläche [m²]\tPersonen\tVolumen [m³]\tV̇ gewählt [m³/h]");
        foreach (var r in targets)
            sb.AppendLine($"{r.Name}\t{r.Nutzung}\t{r.Area_m2:0.##}\t{r.Persons}\t{r.RoomVolume_m3:0.#}\t{r.Qv_m3h:0}");

        System.Windows.Clipboard.SetText(sb.ToString());
    }

    /// <summary>
    /// Legt für jeden eingelesenen Datensatz einen Raum an. Die Nutzung treibt über die bestehende
    /// Katalog-Bindung die Default-Kennwerte; nur vorhandene Werte werden gesetzt.
    /// </summary>
    public void ImportRooms(IReadOnlyList<ParsedRoom> parsed)
    {
        var n = 0;
        foreach (var p in parsed)
        {
            var raum = new RoomRowViewModel
            {
                Name = p.Name,
                Nutzung = p.Nutzung ?? "",
                Area_m2 = p.Area_m2 ?? 0,
                Persons = p.Persons ?? 0,
            };
            if (p.Volume_m3 is > 0)
                raum.RoomVolume_m3 = p.Volume_m3.Value;
            Rooms.Add(raum);
            n++;
        }

        if (n == 0) return;

        OnPropertyChanged(nameof(TotalVdot_m3h));
        OnPropertyChanged(nameof(SumArea_m2));
        OnPropertyChanged(nameof(SumPersons));
    }

    /// <summary>
    /// Räume, deren Volumen nicht Fläche × lichte Höhe ihres Geschosses entspricht, mit dem
    /// Volumen, das sich daraus ergibt. Räume ohne Fläche und Geschosse ohne Höhe zählen nicht.
    /// </summary>
    public IReadOnlyList<(RoomRowViewModel Raum, double Volumen_m3)> VolumenAusLichterHoehe()
    {
        var hoehen = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        foreach (var g in _geschosseLibrary ?? [])
        {
            if (!string.IsNullOrWhiteSpace(g.Geschoss) && Parse.DoubleOrNull(g.LichteHoehe_m) is > 0 and var hoehe)
                hoehen.TryAdd(g.Geschoss.Trim(), hoehe);
        }

        var ergebnis = new List<(RoomRowViewModel, double)>();
        foreach (var raum in Rooms)
        {
            if (!(raum.Area_m2 > 0) || !hoehen.TryGetValue((raum.Geschoss ?? "").Trim(), out var hoehe)) continue;

            var volumen = Math.Round(raum.Area_m2 * hoehe, 1);
            if (Math.Abs(volumen - raum.RoomVolume_m3) > 1e-9)
                ergebnis.Add((raum, volumen));
        }
        return ergebnis;
    }

    /// <summary>True, solange die Tabelle mit einer offenen Excel-Datei verknüpft ist
    /// (Round-Trip). Steuert den Status-Chip im Raumbuch.</summary>
    [ObservableProperty] private bool isExcelLinked;

    /// <summary>
    /// Übernimmt in Excel gespeicherte Zeilen zurück ins Raumbuch (Round-Trip):
    /// bestehende Räume per RoomId aktualisieren, neue Zeilen anlegen — gelöschte
    /// Zeilen bleiben erhalten (kein Auto-Löschen). Nutzung wird zuerst gesetzt,
    /// damit die Override-Kaskade die aus Excel gesetzten Werte nicht überschreibt.
    /// </summary>
    public void UpsertRoomsFromExcel(IReadOnlyList<RaumbuchExcelRow> rows)
    {
        var consumed = new HashSet<string>();

        foreach (var ex in rows)
        {
            RoomRowViewModel? room = null;
            if (!string.IsNullOrWhiteSpace(ex.RoomId) && !consumed.Contains(ex.RoomId))
                room = Rooms.FirstOrDefault(r => r.RoomId == ex.RoomId);

            if (room is null)
            {
                room = new RoomRowViewModel();
                ApplyExcelRow(room, ex);
                Rooms.Add(room);
            }
            else
            {
                consumed.Add(room.RoomId);
                ApplyExcelRow(room, ex);
            }
        }

        OnPropertyChanged(nameof(TotalVdot_m3h));
        OnPropertyChanged(nameof(SumArea_m2));
        OnPropertyChanged(nameof(SumPersons));
        RaiseAirflowTotals();
        RoomDataVersion++;
    }

    private static void ApplyExcelRow(RoomRowViewModel room, RaumbuchExcelRow ex)
    {
        // Nutzung ZUERST: der Setter setzt Overrides zurück und lädt Katalog-Defaults.
        if (room.Nutzung != (ex.Nutzung ?? ""))
            room.Nutzung = ex.Nutzung ?? "";

        if (room.Raumnummer != (ex.Raumnummer ?? "")) room.Raumnummer = ex.Raumnummer ?? "";
        if (room.Name != (ex.Bezeichnung ?? ""))       room.Name = ex.Bezeichnung ?? "";
        if (room.Geschoss != (ex.Geschoss ?? ""))      room.Geschoss = ex.Geschoss ?? "";
        if (room.Bereich != (ex.Bereich ?? ""))        room.Bereich = ex.Bereich ?? "";
        if (room.Persons != ex.Personen)               room.Persons = ex.Personen;

        // Zahlenfelder nur bei echter Abweichung setzen — sonst würde jeder Sync die
        // Override-Flags unnötig „festnageln". Die override-getriebenen Werte (V̇, LH, ΔT)
        // laufen NACH der Nutzung, damit der aus Excel gesetzte Wert erhalten bleibt.
        SetD(room.Area_m2, ex.Flaeche_m2, v => room.Area_m2 = v);
        SetD(room.RoomVolume_m3, ex.Raumvolumen_m3, v => room.RoomVolume_m3 = v);
        SetD(room.Ach_1h, ex.Luftwechsel_1h, v => room.Ach_1h = v);
        SetD(room.VdotPerPerson_m3h, ex.VdotPerPerson_m3h, v => room.VdotPerPerson_m3h = v);
        SetD(room.VdotPerArea_m3h, ex.VdotPerArea_m3h, v => room.VdotPerArea_m3h = v);
        SetD(room.LH_dBA, ex.LH_dBA, v => room.LH_dBA = v);
        SetD(room.DeltaT_SupIda_K, ex.DeltaT_SupIda_K, v => room.DeltaT_SupIda_K = v);
    }

    private static void SetD(double current, double next, Action<double> set)
    {
        if (Math.Abs(current - next) > 1e-9) set(next);
    }

    /// <summary>Fügt Räume aus der Zwischenablage ein (Excel-Tab oder CSV).</summary>
    [RelayCommand]
    private void EinfuegenAusZwischenablage()
    {
        string text = "";
        try { text = System.Windows.Clipboard.GetText(); } catch { /* Zwischenablage nicht lesbar */ }
        ImportRooms(RoomImportParser.Parse(text));
    }

    public IReadOnlyList<RoomRowViewModel> BatchCreateFromFloorPlan(
        IReadOnlyList<RoomMappingVm> mappings,
        string? geschoss = null,
        double? storeyHeightM = null)
    {
        var created = new List<RoomRowViewModel>();

        foreach (var mapping in mappings)
        {
            if (!mapping.WillCreate) continue;

            // KI-Pfad setzt Persons explizit (auch 0 = "leer lassen"); Wizard-Pfad lässt
            // null → automatische Schätzung wie bisher.
            var persons = mapping.Persons ?? NutzungGuesser.EstimatePersons(mapping.SelectedNutzung, mapping.AreaM2);

            var room = new RoomRowViewModel
            {
                Name = mapping.FinalName,
                Nutzung = mapping.SelectedNutzung ?? "",
                Area_m2 = mapping.AreaM2,
                Persons = persons,
                Geschoss = geschoss ?? ""
            };

            // Raumvolumen aus Geschosshöhe (V = Fläche × Höhe), falls angegeben.
            if (storeyHeightM is > 0)
                room.RoomVolume_m3 = System.Math.Round(mapping.AreaM2 * storeyHeightM.Value, 1);

            Rooms.Add(room);
            ApplyLibraryToRoom(room, forceDefaults: true);
            created.Add(room);
        }

        OnPropertyChanged(nameof(TotalVdot_m3h));
        OnPropertyChanged(nameof(SumArea_m2));
        OnPropertyChanged(nameof(SumPersons));
        RaiseAirflowTotals();

        return created;
    }

    /// <summary>
    /// Schätzt den Auslegungs-Volumenstrom für eine geplante Raum-Zuordnung – über exakt
    /// denselben Pfad wie ein real angelegter Raum: Library-Defaults anwenden, dann
    /// V̇ = max(Hygiene/Personen, Wärme, Feuchte), aufgerundet. Reine Vorschau für den
    /// Raumbuch-Review; der Raum wird <b>nicht</b> ins Raumbuch aufgenommen.
    /// </summary>
    /// <param name="persons">Personen; <c>null</c> → gleiche Auto-Schätzung wie beim Anlegen.</param>
    /// <returns>Volumenstrom [m³/h] und der massgebende Auslegungsfall.</returns>
    public (double Vdot, string Driver) EstimateDesignVdot(string? nutzung, double areaM2, int? persons)
    {
        var p = persons ?? NutzungGuesser.EstimatePersons(nutzung, areaM2);

        var room = new RoomRowViewModel
        {
            Nutzung = nutzung ?? "",
            Area_m2 = areaM2,
            Persons = p
        };
        ApplyLibraryToRoom(room, forceDefaults: true);

        // Massgebenden Fall bestimmen (gleiche Reihenfolge wie QvProv_m3h = max(...)).
        var hyg = room.Qv_e_Hyg_m3h;
        var therm = room.Qv_e_C_m3h;
        var feuchte = room.Qv_e_X_m3h;

        var driver = "Hygiene";
        var max = hyg;
        if (therm > max) { max = therm; driver = "Wärme"; }
        if (feuchte > max) { max = feuchte; driver = "Feuchte"; }
        if (room.Qv_e_Ach_m3h > max) { driver = "Luftwechsel"; }

        return (room.Qv_m3h, driver);
    }

    /// <summary>
    /// Creates a single Raumbuch room from a manually drawn floor-plan polygon,
    /// applying the same library defaults as imported rooms.
    /// </summary>
    public RoomRowViewModel CreateRoomFromDrawing(string name, string? nutzung, double areaM2)
    {
        var persons = NutzungGuesser.EstimatePersons(nutzung, areaM2);

        var room = new RoomRowViewModel
        {
            Name = name,
            Nutzung = nutzung ?? "",
            Area_m2 = System.Math.Round(areaM2, 1),
            Persons = persons
        };

        Rooms.Add(room);
        ApplyLibraryToRoom(room, forceDefaults: true);

        OnPropertyChanged(nameof(TotalVdot_m3h));
        OnPropertyChanged(nameof(SumArea_m2));
        OnPropertyChanged(nameof(SumPersons));
        RaiseAirflowTotals();

        return room;
    }
}
