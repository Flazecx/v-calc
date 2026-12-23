using CommunityToolkit.Mvvm.ComponentModel;
using Lueftungstool.Core.Loads;
using Lueftungstool.Core.Parsing;
using Lueftungstool.Core.Psychrometrics;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Models.History;
using Lueftungstool.Wpf.Services;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Lueftungstool.Wpf.ViewModels;

public partial class SchemaViewModel
{
    [ObservableProperty] private bool hxUseFixedAxes = true;

    [ObservableProperty] private double hxFixedTMin = -20;
    [ObservableProperty] private double hxFixedTMax = 50;

    [ObservableProperty] private double hxFixedXMin = 0;
    [ObservableProperty] private double hxFixedXMax = 30;

    // Occupant load overlay toggle
    [ObservableProperty] private bool hxShowOccupantLoad = false;

    // Occupant overlay: supply air state (ZUL outlet) and occupied room state
    private AirState? _hxOccupantSupplyState;
    public AirState? HxOccupantSupplyState
    {
        get => _hxOccupantSupplyState;
        private set => SetProperty(ref _hxOccupantSupplyState, value);
    }

    private AirState? _hxOccupantRoomState;
    public AirState? HxOccupantRoomState
    {
        get => _hxOccupantRoomState;
        private set => SetProperty(ref _hxOccupantRoomState, value);
    }

    partial void OnHxShowOccupantLoadChanged(bool value)
    {
        RecalcOccupantOverlay();
    }

    /// <summary>
    /// Leitet aus dem Zuluftzustand und den Personenlasten der zugeordneten Räume den
    /// Raumzustand ab. Gerechnet wird mit den Werten, die im Raumbuch stehen: sensible Wärme
    /// ΦP und Feuchteabgabe gP je Person, mal Personenzahl. Ergebnis in
    /// <see cref="HxOccupantSupplyState"/> / <see cref="HxOccupantRoomState"/>.
    /// </summary>
    internal void RecalcOccupantOverlay()
    {
        if (!HxShowOccupantLoad)
        {
            HxOccupantSupplyState = null;
            HxOccupantRoomState = null;
            return;
        }

        // ZUL outlet = last point of ZUL series
        var zulSeries = HxSeries.FirstOrDefault(s => s.Medium == Medium.Zuluft);
        if (zulSeries is null || zulSeries.Points.Count == 0)
        {
            HxOccupantSupplyState = null;
            HxOccupantRoomState = null;
            return;
        }

        var supplyState = zulSeries.Points[^1].State;

        // Aggregate occupant loads from assigned rooms
        var rooms = AssignedRooms;
        // Luftmenge der Zuluftseite – dieselbe, mit der die Zuluftapparate gerechnet sind
        var vZuluft_m3h = SupplySideVdot_m3h;
        if (rooms is null || rooms.Count == 0 || vZuluft_m3h <= 0.0)
        {
            HxOccupantSupplyState = null;
            HxOccupantRoomState = null;
            return;
        }

        double totalSensible_W = 0.0;
        double totalMoisture_gh = 0.0;

        foreach (var ra in rooms)
        {
            if (!ra.IsAssigned) continue;
            totalSensible_W += ra.Room.PhiPersTot_W;     // ΦP · Personen
            totalMoisture_gh += ra.Room.GPersTot_gh;     // gP · Personen
        }

        if (totalSensible_W <= 0.0 && totalMoisture_gh <= 0.0)
        {
            HxOccupantSupplyState = null;
            HxOccupantRoomState = null;
            return;
        }

        var roomState = RoomStateCalculator.DeriveRoomStateFromMoisture(
            supplyState,
            vZuluft_m3h,
            totalSensible_W,
            totalMoisture_gh,
            Anlagenhoehe_m);

        HxOccupantSupplyState = supplyState;
        HxOccupantRoomState = roomState;
    }

    // --- HX UI State (Hover / Labels / Series / Links) ---

    [ObservableProperty] private HxPoint? hxHoverPoint;

    // Text für die HX-Detailanzeige (Binding: HxHoverText)
    public string HxHoverText => HxHoverPoint?.Details ?? "—";

    partial void OnHxHoverPointChanged(HxPoint? value)
    {
        OnPropertyChanged(nameof(HxHoverText));
    }

    [ObservableProperty] private bool hxShowLabels = true;
    [ObservableProperty] private IReadOnlyList<HxSeries> hxSeries = Array.Empty<HxSeries>();
    [ObservableProperty] private IReadOnlyList<HxLink> hxLinks = Array.Empty<HxLink>();

    public bool IsHxEditableDevice(int deviceId)
    {
        var dev = Devices.FirstOrDefault(d => d.Id == deviceId);
        if (dev == null) return false;

        // nur wenn im aktuellen Modus aktiv
        var isActive = UseWinter ? dev.ActiveWinter : dev.ActiveSummer;
        if (!isActive) return false;

// Mischbox: editierbar, wenn Zuluft + Inlet vorhanden und (TapState ODER Partner-OutletState)
if (dev.Typ == ApparatTyp.Mischbox)
{
    if (dev.Medium != Medium.Zuluft) return false;
    if (dev.InletState is null) return false;

    // 1) Wenn TapState schon gesetzt ist -> ok
    if (dev.UmluftTapState is AirState) return true;

    // 2) Fallback: Partner (UmluftAbgriff) muss einen OutletState haben
    var partner = FindUmluftPartner(dev);
    return partner?.OutletState is not null;
}



        return dev.Typ is ApparatTyp.Lufterhitzer
            or ApparatTyp.Befeuchter
            or ApparatTyp.Luftkuehler
            or ApparatTyp.Mischbox;
    }

    public void ApplyHxPointEdit(int deviceId, double newT_C, double newX_gPerKg)
    {
        // DeviceId kommt aus HxPoint.DeviceId (Start/WRG haben typischerweise null)
        if (deviceId <= 0) return;

        var dev = Devices.FirstOrDefault(d => d.Id == deviceId);
        if (dev == null) return;

        // Sicherheit: In der aktuell gewählten Saison darf ein OFF-Gerät nicht per Drag verändert werden.
        if (!IsHxEditableDevice(deviceId))
            return;

        // inlet aus letzter Berechnung
        var inlet = dev.InletState;
        if (inlet is null) return;

        // Zielzustand aus Maus (noch ungeprüft)
        var desired = Psychrometrics.StateFrom_Tx(newT_C, newX_gPerKg, Anlagenhoehe_m);
        desired = Psychrometrics.ClampState(desired, Anlagenhoehe_m);

        // Use a temporary batch to capture which params SetParam modifies
        var capturedBatch = new List<ParamChange>();
        var prevBatch = _currentBatch;
        _currentBatch = capturedBatch;
        bool changed;
        try
        {
            changed = TryUpdateDeviceFromDesiredOutlet(dev, inlet.Value, desired);
        }
        finally
        {
            _currentBatch = prevBatch;
        }

        if (!changed || capturedBatch.Count == 0) return;

        // Local helper: resolve the correct parameter dictionary for a captured change.
        IDictionary<string, string> ResolveDict(ParamChange c)
            => c.Seasonal ? (IDictionary<string, string>)SeasonDict(dev) : dev.Params;

        // Revert the changes made by TryUpdateDeviceFromDesiredOutlet so that
        // HxPointChange.Apply() can re-apply them via the history service.
        foreach (var c in capturedBatch)
        {
            var dict = ResolveDict(c);
            if (c.OldValue is null) dict.Remove(c.Key);
            else dict[c.Key] = c.OldValue;
        }

        // Build the change list (store direct dictionary references for Apply/Revert)
        var paramChanges = capturedBatch
            .Select(c => (ResolveDict(c), c.Key, c.OldValue, c.NewValue))
            .ToList<(IDictionary<string, string>, string, string?, string?)>();

        var hxChange = new HxPointChange(dev, paramChanges, () =>
        {
            dev.NotifyParamsChanged();   // aktualisiert ParamsSummary etc.
            RequestRecalc();             // besser als Recalculate() direkt (respektiert _suppressRecalc)
            DevicesView?.Refresh();
        });

        // Änderungsprotokoll (Issue #432): jede tatsächlich geänderte Kenngröße festhalten.
        foreach (var (_, key, oldV, newV) in paramChanges)
        {
            if (oldV != newV)
                ChangeLogService.Instance.Record($"Hx · {key}", oldV, newV, tab: "Schema");
        }

        _historyService.Execute(hxChange);
    }
    public bool TryConstrainHxDrag(int deviceId, double tC, double xg, out double tC2, out double xg2)
    {
        tC2 = tC;
        xg2 = xg;

        var dev = Devices.FirstOrDefault(d => d.Id == deviceId);
        if (dev == null) return false;

        // lokale Helper (damit kein "ProjectToSeg" Fehler)
        static (double t, double x) ProjectToSeg((double t, double x) p, (double t, double x) a, (double t, double x) b)
        {
            var dt = b.t - a.t;
            var dx = b.x - a.x;
            var denom = dt * dt + dx * dx;
            if (denom < 1e-12) return a;

            var wt = p.t - a.t;
            var wx = p.x - a.x;
            var s = (wt * dt + wx * dx) / denom;
            s = Math.Clamp(s, 0.0, 1.0);
            return (a.t + s * dt, a.x + s * dx);
        }

        static double D2((double t, double x) a, (double t, double x) b)
        {
            var dt = a.t - b.t;
            var dx = a.x - b.x;
            return dt * dt + dx * dx;
        }

        // nur wenn Gerät aktiv ist (Saison)
        var isActive = UseWinter ? dev.ActiveWinter : dev.ActiveSummer;
        if (!isActive) return false;

        if (dev.InletState is null) return false;
        var inlet = dev.InletState.Value;

        // 0) Lufterhitzer: nur sensible Erwärmung -> x bleibt konstant (horizontale Linie)
        //    Zusätzlich: kein "Kühlen" erlauben (T2 >= T1)
        if (dev.Typ == ApparatTyp.Lufterhitzer)
        {
            tC2 = Math.Max(inlet.T_C, tC);
            xg2 = inlet.X_gPerKg;
            return true;
        }

        // 1) Luftkühler: nur auf der Prozesslinie des Rechenkerns (DeviceEngine.ApplyCooler)
        if (dev.Typ == ApparatTyp.Luftkuehler)
        {
            var t1 = inlet.T_C;
            var x1 = inlet.X_gPerKg;

            var tAdp = Parse.DoubleOrDefault(P(dev, "t_surface"), 10.0);

            // Guard: Oberfläche muss kälter als Eintritt sein.
            // Wenn nicht, kann der "Luftkühler" physikalisch nicht kühlen -> Punkt bleibt auf Eintritt.
            if (tAdp >= t1 - 1e-9)
            {
                tC2 = t1;
                xg2 = x1;
                return true;
            }

            // Nass (Oberfläche unter dem Eintrittstaupunkt): Gerade Eintritt → ADP.
            // Trocken: waagrecht (x konstant) von Eintritt bis Oberflächentemperatur.
            var wet = DeviceEngine.CoolerDehumidifies(inlet, tAdp, Anlagenhoehe_m, out var xAdp);
            var end = wet ? (tAdp, xAdp) : (tAdp, x1);

            var res = ProjectToSeg((tC, xg), (t1, x1), end);

            tC2 = res.t;
            xg2 = res.x;
            return true;
        }
        // 1b) Befeuchter: geführt auf Prozesslinie (Adiabat/Zerstäubung = isenthalp, Dampf = hvap-kurve)
        if (dev.Typ == ApparatTyp.Befeuchter)
        {
            var p = (t: tC, x: xg);

            var t1 = inlet.T_C;
            var x1 = inlet.X_gPerKg;

            var dampf = DeviceEngine.IsDampfBefeuchtung(P(dev, "bauart"), P(dev, "hum_mode"));

            // --- DAMPF: Kurve über dx (hvap konstant) ---
            if (dampf)
            {
                var hvap = Parse.DoubleOrDefault(P(dev, "hvap_kJkg"), DeviceEngine.DefaultSteamEnthalpy_kJPerKg);

                // dx-Range (dynamisch etwas an Mausposition anlehnen)
                var dxSuggest = Math.Max(0.0, p.x - x1);
                var dxMax = Math.Clamp(dxSuggest + 10.0, 5.0, 60.0);

                const int N = 80;
                var step = dxMax / (N - 1);

                var bestDx = 0.0;
                var bestD = double.PositiveInfinity;

                for (int i = 0; i < N; i++)
                {
                    var dx = i * step;
                    var s = DeviceEngine.ApplyHumidifier_Steam(inlet, dx, hvap, Anlagenhoehe_m);
                    var d = D2((s.T_C, s.X_gPerKg), p);
                    if (d < bestD)
                    {
                        bestD = d;
                        bestDx = dx;
                    }
                }

                // Refinement (golden-section) um bestDx +/- step
                var a = Math.Max(0.0, bestDx - step);
                var b = Math.Min(dxMax, bestDx + step);

                for (int it = 0; it < 22; it++)
                {
                    var m1 = a + (b - a) * 0.382;
                    var m2 = a + (b - a) * 0.618;

                    var s1 = DeviceEngine.ApplyHumidifier_Steam(inlet, m1, hvap, Anlagenhoehe_m);
                    var s2 = DeviceEngine.ApplyHumidifier_Steam(inlet, m2, hvap, Anlagenhoehe_m);

                    var d1 = D2((s1.T_C, s1.X_gPerKg), p);
                    var d2 = D2((s2.T_C, s2.X_gPerKg), p);

                    if (d1 < d2) b = m2;
                    else a = m1;
                }

                var dxOpt = 0.5 * (a + b);
                var sOpt = DeviceEngine.ApplyHumidifier_Steam(inlet, dxOpt, hvap, Anlagenhoehe_m);

                tC2 = sOpt.T_C;
                xg2 = sOpt.X_gPerKg;
                return true;
            }

            // --- ADIABAT / ZERSTÄUBUNG: Isenthalpe (h konstant) ---
            {
                var h1 = Psychrometrics.Enthalpy_kJPerKg(t1, x1);

                double XonH(double t)
                {
                    var denom = 2501.0 + 1.86 * t;
                    if (denom <= 1e-9) return x1;

                    var W = (h1 - 1.006 * t) / denom; // kg/kg
                    if (!double.IsFinite(W)) return x1;

                    return Math.Max(0.0, 1000.0 * W); // g/kg
                }

                // Untere Grenze der isenthalpen Strecke: dort wo Sättigung (rF≈100%) erreicht wird
                var tMin = Math.Max(-40.0, t1 - 60.0);
                var tSat = tMin;

                // Scan von t1 abwärts bis rF ~ 100%
                const int scan = 240;
                for (int i = 0; i <= scan; i++)
                {
                    var tt = t1 - (t1 - tMin) * i / scan;
                    var xx = XonH(tt);
                    var rh = DeviceEngine.RhFrom_Tx(tt, xx, Anlagenhoehe_m);

                    if (rh >= 100.0 - 1e-6)
                    {
                        tSat = tt;
                        break;
                    }
                }

                // Projektion auf Kurve (T -> XonH(T))
                const int N = 100;
                var bestT = t1;
                var bestD = double.PositiveInfinity;

                var range = (t1 - tSat);
                var dT = range / (N - 1);

                for (int i = 0; i < N; i++)
                {
                    var tt = tSat + range * i / (N - 1);
                    var xx = XonH(tt);
                    var d = D2((tt, xx), p);
                    if (d < bestD)
                    {
                        bestD = d;
                        bestT = tt;
                    }
                }

                // Refinement um bestT +/- dT (golden-section)
                var a = Math.Max(tSat, bestT - dT);
                var b = Math.Min(t1, bestT + dT);

                double Obj(double t)
                {
                    var xx = XonH(t);
                    return D2((t, xx), p);
                }

                for (int it = 0; it < 22; it++)
                {
                    var m1 = a + (b - a) * 0.382;
                    var m2 = a + (b - a) * 0.618;

                    if (Obj(m1) < Obj(m2)) b = m2;
                    else a = m1;
                }

                var tOpt = 0.5 * (a + b);
                var xOpt = XonH(tOpt);

                // Guards: nicht entfeuchten / nicht "wärmen" im adiabaten Befeuchter
                tC2 = Math.Min(t1, tOpt);
                xg2 = Math.Max(x1, xOpt);

                return true;
            }
        }

        // 2) Mischbox: auf physikalischer Mischlinie inlet <-> Tap (linear in h und x)
        if (dev.Typ == ApparatTyp.Mischbox)
        {
            // Tap-State bestimmen (nullable!)
            AirState? tapOpt = null;

            if (dev.UmluftTapState is AirState tap1)
                tapOpt = tap1;
            else
            {
                var partner = FindUmluftPartner(dev);
                if (partner?.OutletState is AirState tap2)
                    tapOpt = tap2;
            }

            if (tapOpt is not AirState tap)
                return false;

            // Nearest-point projection onto the physical mixing curve (linear in h and x,
            // non-linear in T).  MixerCurve.FindNearestFraction() scans f ∈ [0, 1] and
            // refines around the best candidate.
            var bestF = MixerCurve.FindNearestFraction(tC, xg, inlet, tap);
            var (tMix, xMix) = MixerCurve.GetMixStateAtFraction(bestF, inlet, tap);

            tC2 = tMix;
            xg2 = xMix;
            return true;
        }


        return false;
    }

    /// <summary>
    /// Returns constraint metadata for the D3/JavaScript drag preview in the WebView2 diagram.
    /// The returned object is serialised to JSON and consumed by hx-diagram.html's
    /// <c>constrainDragPoint()</c> function.  The shape must stay in sync with the
    /// JavaScript implementation.
    ///
    /// Returns <c>null</c> when the point is not draggable or no inlet state is available.
    /// </summary>
    public object? GetHxDragConstraint(int deviceId)
    {
        var dev = Devices.FirstOrDefault(d => d.Id == deviceId);
        if (dev == null || !IsHxEditableDevice(deviceId)) return null;
        if (dev.InletState is not AirState inlet) return null;

        switch (dev.Typ)
        {
            case ApparatTyp.Lufterhitzer:
                // Sensible heating only: x stays constant, T cannot drop below inlet T.
                return new { type = "heater", inletT = inlet.T_C, inletX = inlet.X_gPerKg };

            case ApparatTyp.Luftkuehler:
            {
                var tAdp = Parse.DoubleOrDefault(P(dev, "t_surface"), 10.0);
                var wet  = DeviceEngine.CoolerDehumidifies(inlet, tAdp, Anlagenhoehe_m, out var xAdp);
                // Cooler: one straight segment from the inlet to (adpT, endX).
                // Wet coil: endX = saturation humidity at the ADP; dry coil: endX = inlet x.
                return new { type = "cooler", inletT = inlet.T_C, inletX = inlet.X_gPerKg,
                             adpT = tAdp, endX = wet ? xAdp : inlet.X_gPerKg };
            }

            case ApparatTyp.Befeuchter:
            {
                if (DeviceEngine.IsDampfBefeuchtung(P(dev, "bauart"), P(dev, "hum_mode")))
                {
                    var hvap = Parse.DoubleOrDefault(P(dev, "hvap_kJkg"), DeviceEngine.DefaultSteamEnthalpy_kJPerKg);
                    // Steam humidifier: T increases, x increases along hvap curve.
                    return new { type = "humidifier_steam", inletT = inlet.T_C, inletX = inlet.X_gPerKg, hvap };
                }
                else
                {
                    var inletH = Psychrometrics.Enthalpy_kJPerKg(inlet.T_C, inlet.X_gPerKg);
                    // Adiabatic humidifier: isenthalpic line from inlet down to saturation.
                    return new { type = "humidifier_adiabatic", inletT = inlet.T_C, inletX = inlet.X_gPerKg, inletH };
                }
            }

            case ApparatTyp.Mischbox:
            {
                // Mixing line between inlet and the recirculation tap state.
                AirState? tapOpt = dev.UmluftTapState;
                if (tapOpt is null)
                {
                    var partner = FindUmluftPartner(dev);
                    if (partner?.OutletState is AirState tap2) tapOpt = tap2;
                }
                if (tapOpt is not AirState tap)
                    return new { type = "free" };
                return new { type = "mixer", inletT = inlet.T_C, inletX = inlet.X_gPerKg,
                             tapT = tap.T_C, tapX = tap.X_gPerKg };
            }

            default:
                return null;
        }
    }

    private bool TryUpdateDeviceFromDesiredOutlet(DeviceViewModel dev, AirState inlet, AirState desired)
    {
        // InvariantCulture: damit 10.5 immer mit Punkt gespeichert wird
        var inv = CultureInfo.InvariantCulture;

        switch (dev.Typ)
        {
            case ApparatTyp.Lufterhitzer:
                {
                    // Physik: Heater ändert nur T, x bleibt
                    var t2 = Math.Max(inlet.T_C, desired.T_C); // darf nicht kühlen
                    SetParam(dev, "t_out", t2.ToString("0.0", inv));
                    return true;
                }

            case ApparatTyp.Befeuchter:
                {
                    if (DeviceEngine.IsDampfBefeuchtung(P(dev, "bauart"), P(dev, "hum_mode")))
                    {
                        var dx = Math.Max(0.0, desired.X_gPerKg - inlet.X_gPerKg);
                        SetParam(dev, "dx_gPerKg", dx.ToString("0.0", inv));
                        return true;
                    }
                    else
                    {
                        var rh = Math.Clamp(desired.Rh_Percent, 0.0, 100.0);
                        SetParam(dev, "rh_target_pct", rh.ToString("0.0", inv));
                        return true;
                    }
                }


            case ApparatTyp.Luftkuehler:
                {
                    var tAdp = Parse.DoubleOrDefault(P(dev, "t_surface"), 10.0);

                    // Guard: Oberfläche muss kälter als Eintritt sein
                    if (tAdp >= inlet.T_C) return false;

                    var t1 = inlet.T_C;
                    var denomT = (t1 - tAdp);
                    if (denomT <= 1e-9) return false;

                    // Der Rechenkern legt den Austritt auf die Gerade Eintritt → ADP (nass) bzw.
                    // auf die Waagrechte bis zur Oberflächentemperatur (trocken). In beiden Fällen
                    // gilt T_aus = T_ADP + (1 − ε)·(T_ein − T_ADP); ε folgt deshalb eindeutig aus
                    // der gewünschten Austrittstemperatur. Der Zielpunkt liegt durch die
                    // Zieh-Begrenzung (TryConstrainHxDrag bzw. constrainDragPoint im Diagramm)
                    // bereits auf dieser Linie.
                    var t2 = Math.Clamp(desired.T_C, tAdp, t1);
                    var eps = Math.Clamp((t1 - t2) / denomT, 0.0, 1.0);

                    // WICHTIG: saisonal schreiben (dein SetParam macht das)
                    SetParam(dev, "eps", (eps * 100.0).ToString("0.0", inv));
                    return true;
                }

            case ApparatTyp.Mischbox:
                {
                    // Wir brauchen den Abgriff-Zustand (UmluftAbgriff) mit gleicher LinkId
                    if (string.IsNullOrWhiteSpace(dev.LinkId))
                        return false;

                    var tapDev = Devices.FirstOrDefault(d =>
                        d.Typ == ApparatTyp.UmluftAbgriff &&
                        !string.IsNullOrWhiteSpace(d.LinkId) &&
                        d.LinkId == dev.LinkId);

                    AirState tap;

                    if (dev.UmluftTapState is AirState t)
                    {
                        tap = t;
                    }
                    else if (tapDev?.OutletState is AirState t2)
                    {
                        tap = t2; // Fallback
                    }
                    else
                    {
                        return false;
                    }

                    // Hilfsfunktion: Mischanteil f aus out = in + f*(tap-in)
                    static bool TryFrac(double outV, double inV, double tapV, out double f)
                    {
                        var denom = tapV - inV;
                        if (Math.Abs(denom) < 1e-9) { f = 0; return false; }
                        f = (outV - inV) / denom;
                        return double.IsFinite(f);
                    }

                    var candidates = new List<double>();

                    if (TryFrac(desired.X_gPerKg, inlet.X_gPerKg, tap.X_gPerKg, out var fx))
                        candidates.Add(fx);

                    if (TryFrac(desired.H_kJPerKg, inlet.H_kJPerKg, tap.H_kJPerKg, out var fh))
                        candidates.Add(fh);

                    if (candidates.Count == 0)
                        return false;

                    // Mittelwert (robust), dann clamp 0..1
                    var f = candidates.Average();
                    f = Math.Clamp(f, 0.0, 1.0);

                    SetParam(dev, "uml_pct", (f * 100.0).ToString("0.0", inv));
                    return true;
                }

            default:
                return false;
        }
    }
    private static bool IsHxRelevant(ApparatTyp typ) => typ switch
    {
        ApparatTyp.Lufterhitzer => true,
        ApparatTyp.Luftkuehler => true,
        ApparatTyp.Befeuchter => true,
        ApparatTyp.Mischbox => true,

        // Alles andere NICHT als HX-Punkt:
        // Ventilator, Filter, Schalldämpfer, Leerteil, Tropfenabscheider, Geräte ohne Zustandsänderung etc.
        _ => false
    };

    /// <summary>
    /// Liefert das Min/Max der Temperatur (°C) und absoluten Feuchte (g/kg)
    /// über alle im aktuellen HX-Datenstand verwendeten Punkte – inklusive
    /// aller Geräte-Prozessstationen (Heizung, Kühlung, Befeuchter, Mischbox)
    /// und WRG-Verbindungspunkte. Wird vom Report-Export benutzt, um den
    /// Diagrammausschnitt automatisch auf die genutzten Zustände zu zoomen.
    /// </summary>
    /// <returns>true, wenn mindestens ein Punkt gefunden wurde.</returns>
    public bool TryGetHxUsedRange(
        out double tMin, out double tMax,
        out double xMin, out double xMax)
    {
        tMin = tMax = xMin = xMax = 0.0;

        var ts = new List<double>();
        var xs = new List<double>();

        foreach (var s in HxSeries)
        {
            foreach (var p in s.Points)
            {
                ts.Add(p.T_C);
                xs.Add(p.X_gPerKg);
            }
        }

        foreach (var lk in HxLinks)
        {
            ts.Add(lk.FromT_C); ts.Add(lk.ToT_C);
            xs.Add(lk.FromX_gPerKg); xs.Add(lk.ToX_gPerKg);
        }

        if (ts.Count == 0) return false;

        tMin = ts.Min(); tMax = ts.Max();
        xMin = xs.Min(); xMax = xs.Max();
        return true;
    }

    private void UpdateHxOutputs(List<HxPoint> hxAul, List<HxPoint> hxAbl, List<HxPoint> hxZul, List<HxPoint> hxFol)
    {
        // Nur die Luftwege, die es in der Anlage gibt (bei «nur Zuluft» / «nur Abluft» je zwei)
        var series = new List<HxSeries>();
        if (hxAul.Count > 0) series.Add(new HxSeries(Medium.Aussenluft, hxAul));
        if (hxAbl.Count > 0) series.Add(new HxSeries(Medium.Abluft, hxAbl));
        if (hxZul.Count > 0) series.Add(new HxSeries(Medium.Zuluft, hxZul));
        if (hxFol.Count > 0) series.Add(new HxSeries(Medium.Fortluft, hxFol));
        HxSeries = series;

        // Verbindung über die WRG – nur wo beide Seiten eines Luftwegs vorhanden sind
        // und die Anlagenart eine WRG kennt
        var links = new List<HxLink>();
        if (WrgAvailable && hxAul.Count > 0 && hxZul.Count > 0)
        {
            links.Add(new HxLink
            {
                Label = WrgTitle,
                Kind = "wrg",
                FromT_C = hxAul.Last().T_C,
                FromX_gPerKg = hxAul.Last().X_gPerKg,
                ToT_C = hxZul.First().T_C,
                ToX_gPerKg = hxZul.First().X_gPerKg,
            });
        }

        if (WrgAvailable && hxAbl.Count > 0 && hxFol.Count > 0)
        {
            links.Add(new HxLink
            {
                Label = WrgTitle,
                Kind = "wrg",
                FromT_C = hxAbl.Last().T_C,
                FromX_gPerKg = hxAbl.Last().X_gPerKg,
                ToT_C = hxFol.First().T_C,
                ToX_gPerKg = hxFol.First().X_gPerKg,
            });
        }

        // Zusatz-Hilfslinien: vom Apparat-Auslass bis zum 100%-Wirkungsgradpunkt
        // gestrichelt in der jeweiligen Apparatfarbe (analog zur klassischen
        // HxView-Darstellung: DrawSeries → ADP-Linie für Luftkühler;
        // DrawUmluftLinkLines → Mischbox-Abgriff → Mischpunkt).

        // Luftkühler: Out-Punkt → ADP (Sättigungspunkt = 100% Wirkungsgrad)
        foreach (var s in HxSeries)
        {
            var color = HxLinkColors.ForMedium(s.Medium);
            foreach (var p in s.Points)
            {
                if (!p.IsCooler) continue;
                if (p.AdpT_C is not double adpT) continue;
                if (p.AdpX_gPerKg is not double adpX) continue;

                links.Add(new HxLink
                {
                    Label = string.Empty,
                    Kind  = "cooler-adp",
                    Color = color,
                    FromT_C      = p.T_C,
                    FromX_gPerKg = p.X_gPerKg,
                    ToT_C        = adpT,
                    ToX_gPerKg   = adpX,
                });
            }
        }

        // Umluftklappe: Abgriff (UmluftTapState) → Mischpunkt (Mischbox-Out)
        foreach (var mix in Devices.Where(d => d.Typ == ApparatTyp.Mischbox))
        {
            var isActive = UseWinter ? mix.ActiveWinter : mix.ActiveSummer;
            if (!isActive) continue;
            if (string.IsNullOrWhiteSpace(mix.LinkId)) continue;
            if (mix.UmluftTapState is not AirState tap) continue;

            var mixPt = hxZul.FirstOrDefault(p => p.DeviceId == mix.Id);
            if (mixPt is null) continue;

            links.Add(new HxLink
            {
                Label = $"UML {mix.LinkId}",
                Kind  = "umluft",
                Color = HxLinkColors.Umluft,
                FromT_C      = tap.T_C,
                FromX_gPerKg = tap.X_gPerKg,
                ToT_C        = mixPt.T_C,
                ToX_gPerKg   = mixPt.X_gPerKg,
            });
        }

        HxLinks = links;
    }


}
