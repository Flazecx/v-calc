using CommunityToolkit.Mvvm.ComponentModel;
using System;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.Linq;

namespace Lueftungstool.Wpf.ViewModels;

/// <summary>
/// Represents a single ventilation system (Anlage) with assigned rooms
/// and a simultaneity factor (Gleichzeitigkeitsfaktor).
/// </summary>
public partial class AnlageViewModel : ObservableObject
{
    /// <summary>
    /// Stable, non-editable technical identity for this Anlage.
    /// Generated once on construction and never changed by the user.
    /// Persisted in the project file so that internal references (import sessions,
    /// material positions) survive renames of <see cref="Name"/>.
    /// </summary>
    public string AnlageId { get; internal set; } = Guid.NewGuid().ToString("D");

    [ObservableProperty] private string name = "Anlage 1";
    [ObservableProperty] private double gleichzeitigkeit = 1.0;
    [ObservableProperty] private string gleichzeitigkeitText = "1,0";

    private bool _updatingFromText;

    /// <summary>Per-anlage schema (Schema, HX diagram, pressure, sound, control).</summary>
    public SchemaViewModel Schema { get; } = new();

    /// <summary>Room assignments for this system.</summary>
    public ObservableCollection<RoomAssignmentViewModel> RoomAssignments { get; } = new();

    /// <summary>
    /// Sum of <see cref="RoomRowViewModel.VdotRequired_m3h"/> for all assigned rooms.
    /// Legacy/Übergang – nicht mehr primäre Quelle für getrennte ZUL/ABL-Verbraucher.
    /// Bleibt bestehen für Bindings, Tests und nicht migrierte Verbraucher.
    /// </summary>
    public double TotalVdot_m3h => RoomAssignments
        .Where(ra => ra.IsAssigned)
        .Sum(ra => ra.Room.VdotRequired_m3h);

    // ═══════════════════════════════════════════════════════════════════════════
    // Phase 5: Getrennte Zuluft-/Abluft-Totale pro Anlage
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary>Zuluft total dieser Anlage [m³/h] (fachlich: Zuluftseite).</summary>
    public double TotalSupplyAirflow_m3h => RoomAssignments
        .Where(ra => ra.IsAssigned)
        .Sum(ra => ra.Room.SupplyAirflow_m3h);

    /// <summary>Anlagenwirksame Abluft total dieser Anlage [m³/h] (fachlich: Abluftseite).</summary>
    public double TotalExtractAirflow_m3h => RoomAssignments
        .Where(ra => ra.IsAssigned)
        .Sum(ra => ra.Room.ExtractAirflowToSystem_m3h);

    /// <summary>Design supply volume flow = TotalSupplyAirflow * Gleichzeitigkeit (Zuluftseite).</summary>
    public double DesignSupplyVdot_m3h => TotalSupplyAirflow_m3h * Gleichzeitigkeit;

    /// <summary>Design extract volume flow = TotalExtractAirflow * Gleichzeitigkeit (Abluftseite).</summary>
    public double DesignExtractVdot_m3h => TotalExtractAirflow_m3h * Gleichzeitigkeit;

    /// <summary>Design volume flow = TotalVdot * Gleichzeitigkeit. Legacy – für bestehende Verbraucher.</summary>
    public double DesignVdot_m3h => TotalVdot_m3h * Gleichzeitigkeit;

    public AnlageViewModel()
    {
        RoomAssignments.CollectionChanged += RoomAssignments_CollectionChanged;
        Schema.AssignedRooms = RoomAssignments;
    }

    void RoomAssignments_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.NewItems != null)
            foreach (RoomAssignmentViewModel ra in e.NewItems)
            {
                ra.PropertyChanged += RoomAssignment_PropertyChanged;
                ra.Room.PropertyChanged += Room_PropertyChanged;
            }

        if (e.OldItems != null)
            foreach (RoomAssignmentViewModel ra in e.OldItems)
            {
                ra.PropertyChanged -= RoomAssignment_PropertyChanged;
                ra.Room.PropertyChanged -= Room_PropertyChanged;
            }

        Schema.AktualisiereRaumnamen();
        RaiseVdot();
    }

    void RoomAssignment_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(RoomAssignmentViewModel.IsAssigned))
            RaiseVdot();
    }

    void Room_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(RoomRowViewModel.Name))
            Schema.AktualisiereRaumnamen();

        if (e.PropertyName == nameof(RoomRowViewModel.VdotRequired_m3h)
         || e.PropertyName == nameof(RoomRowViewModel.ExtractAirflowToSystem_m3h)
         || e.PropertyName == nameof(RoomRowViewModel.SupplyAirflow_m3h))
            RaiseVdot();
    }

    void RaiseVdot()
    {
        OnPropertyChanged(nameof(TotalVdot_m3h));
        OnPropertyChanged(nameof(TotalSupplyAirflow_m3h));
        OnPropertyChanged(nameof(TotalExtractAirflow_m3h));
        OnPropertyChanged(nameof(DesignVdot_m3h));
        OnPropertyChanged(nameof(DesignSupplyVdot_m3h));
        OnPropertyChanged(nameof(DesignExtractVdot_m3h));
    }

    partial void OnGleichzeitigkeitChanged(double value)
    {
        RaiseVdot();

        if (_updatingFromText) return;
        GleichzeitigkeitText = value.ToString("0.###", CultureInfo.CurrentCulture);
    }

    partial void OnGleichzeitigkeitTextChanged(string value)
    {
        if (_updatingFromText) return;

        var s = (value ?? "").Trim();
        if (string.IsNullOrEmpty(s)) return;
        if (s == "-" || s == "+") return;
        if (s.EndsWith(",") || s.EndsWith(".")) return;

        if (!TryParseFlexibleDouble(s, out var d)) return;

        d = Math.Clamp(d, 0.0, 20);
        if (d > 0.0 && d < 0.01) d = 0.01;
        d = Math.Round(d, 2);

        _updatingFromText = true;
        Gleichzeitigkeit = d;
        _updatingFromText = false;
    }

    private static bool TryParseFlexibleDouble(string s, out double d)
    {
        if (double.TryParse(s, NumberStyles.Float, CultureInfo.CurrentCulture, out d)) return true;

        var sInv = s.Replace(',', '.');
        if (double.TryParse(sInv, NumberStyles.Float, CultureInfo.InvariantCulture, out d)) return true;

        var sDe = s.Replace('.', ',');
        if (double.TryParse(sDe, NumberStyles.Float, CultureInfo.GetCultureInfo("de-CH"), out d)) return true;
        if (double.TryParse(sDe, NumberStyles.Float, CultureInfo.GetCultureInfo("de-DE"), out d)) return true;

        d = 0;
        return false;
    }
}
