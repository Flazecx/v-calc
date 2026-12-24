using Lueftungstool.Core.Hydraulics;
using Lueftungstool.Core.Parsing;
using Lueftungstool.Core.Psychrometrics;
using Lueftungstool.Core.Calculation;
using Lueftungstool.Wpf.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CoreParse = Lueftungstool.Core.Parsing.Parse;

namespace Lueftungstool.Wpf.ViewModels;

public partial class SchemaViewModel
{
    private bool _suppressRecalc;

    [ObservableProperty] private double sumDpAul_Pa;
    [ObservableProperty] private double sumDpAbl_Pa;
    [ObservableProperty] private double sumDpZul_Pa;
    [ObservableProperty] private double sumDpFol_Pa;

    [ObservableProperty] private double wrgBypassPct;
    [ObservableProperty] private double wrgEpsT_Eff;
    [ObservableProperty] private double wrgEpsX_Eff;

    [ObservableProperty] private double sumLossAul_Pa;
    [ObservableProperty] private double sumLossAbl_Pa;
    [ObservableProperty] private double sumLossZul_Pa;
    [ObservableProperty] private double sumLossFol_Pa;

    [ObservableProperty] private double sumFanAul_Pa;
    [ObservableProperty] private double sumFanAbl_Pa;
    [ObservableProperty] private double sumFanZul_Pa;
    [ObservableProperty] private double sumFanFol_Pa;

    [ObservableProperty] private string umluftIssuesText = "";

    // Der Hinweis und seine Schaltfläche «Paar verbinden» gehören zusammen
    partial void OnUmluftIssuesTextChanged(string value) => OnPropertyChanged(nameof(UmluftVerbindbar));

    /// <summary>
    /// Hinweis zur Wärmebilanz der WRG bei ungleichen Luftmengen; leer bei gleichen
    /// Luftmengen oder ohne WRG.
    /// </summary>
    [ObservableProperty] private string wrgBilanzText = "";

    /// <summary>Wirkung des Frostschutzes im Auslegungsfall; leer, wenn der Bypass geschlossen bleibt.</summary>
    [ObservableProperty] private string wrgFrostText = "";

    /// <summary>
    /// Die eingegebene Rückwärmzahl ist mit den Luftmengen der Anlage nicht erreichbar;
    /// gerechnet wird mit dem erreichbaren Wert.
    /// </summary>
    [ObservableProperty] private bool wrgEpsBegrenzt;

    private void RequestSnap()
    {
        if (_suppressRecalc) return;

        SnapAllDevicesToTracks();
        UpdateWrgPlacement();
        RebuildUmluftLinks();

        // Gehäuse-Rechteck beim ersten Mal um die Apparatekette legen (no-op, sobald gesetzt).
        InitGeraetRahmenDefault();

        // Apparate und Wärmerückgewinnung können die Spur bzw. die Grösse gewechselt haben.
        RebuildAllIoPointPositions();
    }

    private void RequestRecalc()
    {
        if (_suppressRecalc) return;

        Recalculate(); // Recalculate() macht bereits Pressure + Sound + HX
    }


    private (AirState stateOut, double dpNet, double dpLoss, double dpFan, List<HxPoint> hxPoints, List<PressurePoint> pressure) RecalcChain(

        Medium medium, AirState start,
        Dictionary<string, AirState>? umlTaps = null,
        bool collectHx = false)
    {
        umlTaps ??= new Dictionary<string, AirState>();

        // Build DeviceSpecs for all devices in this medium
        var devicesForMedium = Devices.Where(d => d.Medium == medium).ToList();
        var deviceSpecs = BuildDeviceSpecs(devicesForMedium);

        // Create request for ChainCalculator
        var request = new ChainCalculationRequest(
            (Lueftungstool.Core.Domain.Medium)medium,
            start,
            Anlagenhoehe_m,
            deviceSpecs,
            umlTaps,
            FlowsLeftToRight(medium));

        // Call ChainCalculator - the Core now owns the calculation logic
        var result = ChainCalculator.Calculate(request);

        // Propagate tap states from the result back into the shared dictionary
        // so that downstream chains (e.g. Zuluft) can resolve linked taps.
        if (result.TapStates != null)
        {
            foreach (var kv in result.TapStates)
                umlTaps[kv.Key] = kv.Value;
        }

        // Map results back to WPF DeviceViewModels
        MapChainResultToDevices(devicesForMedium, result.Steps);

        // Build h-x points and pressure profile for visualization
        var hx = new List<HxPoint>();
        var pressure = new List<PressurePoint>();

        if (collectHx || devicesForMedium.Any(d => d.IncludePressure))
        {
            BuildVisualizationData(medium, start, result, devicesForMedium, hx, pressure, collectHx);
        }

        var dpNet = result.SumFanPa - result.SumLossPa;

        return (result.OutletState, dpNet, result.SumLossPa, result.SumFanPa, hx, pressure);
    }

    /// <summary>
    /// Converts WPF DeviceViewModels to Core DeviceSpecs for ChainCalculator.
    /// Merges base params with seasonal overrides based on current season.
    /// </summary>
    private List<DeviceSpec> BuildDeviceSpecs(List<DeviceViewModel> devices)
    {
        var specs = new List<DeviceSpec>(devices.Count);

        foreach (var dev in devices)
        {
            // Determine if device is active in current season
            var isActive = UseWinter ? dev.ActiveWinter : dev.ActiveSummer;

            // Merge params: base + seasonal overrides
            var mergedParams = new Dictionary<string, string>(dev.Params);
            var seasonOverrides = UseWinter ? dev.ParamsWinter : dev.ParamsSummer;
            foreach (var kv in seasonOverrides)
            {
                mergedParams[kv.Key] = kv.Value;
            }

            // Ventilator: Sein Druck steht nicht am Apparat, er kommt aus dem
            // Druckverlust-Tab (Gesamtdruck der Luftseite). Damit rechnet der Rechenkern
            // die Erwärmung der Luft; abgewählt bleibt der Luftzustand unverändert.
            if (dev.Typ == ApparatTyp.Ventilator)
            {
                var heatPa = FanHeatEnabled(dev) ? Math.Max(0.0, dev.RequiredDpPa) : 0.0;
                mergedParams["dp_Pa"] = heatPa.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
            }

            var spec = new DeviceSpec(
                dev.Id,
                dev.Name,
                (Lueftungstool.Core.Domain.ApparatTyp)dev.Typ,
                (Lueftungstool.Core.Domain.Medium)dev.Medium,
                dev.X,
                dev.Width,
                isActive,
                dev.IncludePressure,
                dev.LinkId,
                mergedParams);

            specs.Add(spec);
        }

        return specs;
    }

    /// <summary>
    /// Maps ChainCalculationResult steps back to WPF DeviceViewModels for UI display.
    /// </summary>
    private void MapChainResultToDevices(List<DeviceViewModel> devices, IReadOnlyList<DeviceStepResult> steps)
    {
        var stepsByDeviceId = steps.ToDictionary(s => s.DeviceId);

        foreach (var dev in devices)
        {
            if (stepsByDeviceId.TryGetValue(dev.Id, out var step) && !step.IsActive)
            {
                // Saisonal ausser Betrieb: Die Luft strömt unverändert durch
                dev.InletState = step.Inlet;
                dev.OutletState = step.Inlet;
                dev.UmluftTapState = null;
                dev.StatusText = $"OFF ({(UseWinter ? "Winter" : "Sommer")})\n{FBlock(step.Inlet)}";
                dev.CondensationWarning = null;
                dev.WasserseiteHinweis = null;
            }
            else if (stepsByDeviceId.TryGetValue(dev.Id, out step))
            {
                // Map inlet/outlet states
                dev.InletState = step.Inlet;
                dev.OutletState = step.Outlet;
                dev.UmluftTapState = step.UmluftTapState;

                // Build status text
                dev.WasserseiteHinweis = null;   // setzt die Statuszeile eines Registers neu
                dev.StatusText = BuildDeviceStatusText(dev, step);

                // Handle condensation warnings for coolers
                if (dev.Typ == ApparatTyp.Luftkuehler)
                {
                    dev.CondensationWarning = EvaluateCondensation(dev, step.Inlet);
                }
                else
                {
                    dev.CondensationWarning = null;
                }
            }
            else
            {
                // Device was inactive - keep previous state or use default
                var inletState = dev.InletState ?? dev.OutletState ?? new AirState(20, 50, 7.3, 35.7, 1013);
                dev.InletState = inletState;
                dev.OutletState = inletState;
                dev.UmluftTapState = null;
                dev.StatusText = $"OFF ({(UseWinter ? "Winter" : "Sommer")})\n{FBlock(inletState)}";
                dev.CondensationWarning = null;
                dev.WasserseiteHinweis = null;
            }
        }
    }

    /// <summary>
    /// Builds status text for a device based on its type and calculation result.
    /// </summary>
    private string BuildDeviceStatusText(DeviceViewModel dev, DeviceStepResult step)
    {
        var baseText = FBlock(step.Outlet);

        if (dev.Typ == ApparatTyp.Lufterhitzer)
        {
            var leInfo = BuildHeaterInfoText(dev, step.Inlet, step.Outlet);
            return string.IsNullOrWhiteSpace(leInfo) ? baseText : $"{leInfo}\n{baseText}";
        }
        else if (dev.Typ == ApparatTyp.Luftkuehler)
        {
            var lkInfo = BuildCoolerInfoText(dev, step.Inlet, step.Outlet);
            return string.IsNullOrWhiteSpace(lkInfo) ? baseText : $"{lkInfo}\n{baseText}";
        }
        else if (dev.Typ == ApparatTyp.Mischbox && step.UmluftTapState.HasValue)
        {
            var umlPct = Parse.PercentOrDefault(P(dev, "uml_pct"), 0.0);
            return $"MIX UML {umlPct:0.#}%\n{baseText}";
        }
        else if (dev.Typ == ApparatTyp.Mischbox && string.IsNullOrWhiteSpace(dev.LinkId))
        {
            // Ohne Verbindung zu einem Abgriff strömt die Zuluft unverändert durch.
            return $"KEINE UMLUFT (nicht verbunden)\n{baseText}";
        }
        else if (dev.Typ == ApparatTyp.UmluftAbgriff)
        {
            return $"UML TAP ({dev.LinkId})\n{baseText}";
        }
        else if (dev.Typ == ApparatTyp.Ventilator)
        {
            // Erwärmung durch den Ventilator sichtbar machen (Herkunft: Druck aus dem Druckverlust-Tab)
            var dT = step.Outlet.T_C - step.Inlet.T_C;
            return dT >= 0.05 ? $"Ventilatorwärme +{dT:0.0} K\n{baseText}" : baseText;
        }

        return baseText;
    }

    /// <summary>
    /// Builds visualization data (h-x points and pressure profile) from chain result.
    /// </summary>
    private void BuildVisualizationData(
        Medium medium,
        AirState start,
        ChainCalculationResult result,
        List<DeviceViewModel> devices,
        List<HxPoint> hx,
        List<PressurePoint> pressure,
        bool collectHx)
    {
        // Build h-x diagram points
        if (collectHx)
        {
            var medAbbr = medium switch
            {
                Medium.Aussenluft => "AUL",
                Medium.Abluft => "ABL",
                Medium.Zuluft => "ZUL",
                Medium.Fortluft => "FOL",
                _ => "Start"
            };

            // Start point
            AddHxPoint(hx, medAbbr, null, start, start, "", devices);

            // Device points
            foreach (var step in result.Steps)
            {
                // Saisonal inaktive Apparate ändern den Luftzustand nicht → kein Punkt im Diagramm
                if (!step.IsActive) continue;

                var dev = devices.FirstOrDefault(d => d.Id == step.DeviceId);
                if (dev != null)
                {
                    AddHxPoint(hx, dev.Name, dev, step.Inlet, step.Outlet, step.Note ?? "", devices);

                    // ADP helper line for coolers
                    if (dev.Typ == ApparatTyp.Luftkuehler && hx.Count > 0)
                    {
                        var hxPt = hx[^1];
                        var tAdp = Parse.DoubleOrDefault(P(dev, "t_surface"), 10.0);

                        // Gleiches Kriterium wie der Rechenkern (nasse Kühlung)
                        if (DeviceEngine.CoolerDehumidifies(step.Inlet, tAdp, Anlagenhoehe_m, out var xAdp))
                        {
                            hxPt.IsCooler = true;
                            hxPt.AdpT_C = tAdp;
                            hxPt.AdpX_gPerKg = xAdp;
                        }
                    }
                }
            }
        }

        // Build pressure profile
        var devicesById = devices.ToDictionary(d => d.Id);
        var startActive = devices.Any(d => d.IncludePressure);

        // Start point
        var x0 = devices.Count > 0 ? devices[0].X + devices[0].Width / 2.0 : 0.0;
        pressure.Add(new PressurePoint("IN", null, x0, 0.0, 0.0, false, startActive));

        double p = 0.0;
        foreach (var step in result.Steps)
        {
            if (devicesById.TryGetValue(step.DeviceId, out var dev))
            {
                var isFan = dev.Typ == ApparatTyp.Ventilator;
                var dpSigned = step.DpFanPa - step.DpLossPa;
                p += dpSigned;

                pressure.Add(new PressurePoint(
                    dev.Name,
                    dev.Id,
                    dev.X + dev.Width / 2.0,
                    p,
                    dpSigned,
                    isFan,
                    dev.IncludePressure));
            }
        }

        // End point
        var xEnd = devices.Count > 0 ? devices[^1].X + devices[^1].Width / 2.0 : x0;
        pressure.Add(new PressurePoint("OUT", null, xEnd, p, 0.0, false, true));
    }

    /// <summary>
    /// Adds an h-x diagram point if the device is relevant for visualization.
    /// </summary>
    private void AddHxPoint(List<HxPoint> hx, string label, DeviceViewModel? dev, AirState inlet, AirState outlet, string note, List<DeviceViewModel> allDevices)
    {
        // Apparate ohne Zustandsänderung erscheinen nicht im Diagramm. Ein Ventilator gehört
        // hinein, sobald er die Luft messbar erwärmt – sonst endet die Linie vor dem Zustand,
        // mit dem danach weitergerechnet wird.
        var ventilatorWaerme = dev?.Typ == ApparatTyp.Ventilator && outlet.T_C - inlet.T_C >= 0.05;
        if (dev != null && !IsHxRelevant(dev.Typ) && !ventilatorWaerme)
            return;

        string FormatShort(AirState s) => $"T={s.T_C:0.0}°C rF={s.Rh_Percent:0}% x={s.X_gPerKg:0.0} g/kg";

        string DumpParams(DeviceViewModel d)
        {
            if (APPARAT_FELDER.TryGetValue(d.Typ, out var defs) && defs.Count > 0)
            {
                return string.Join("\n", defs.Select(def =>
                {
                    var v = P(d, def.Key) ?? "";
                    return $"{def.Label}: {v}";
                }));
            }

            var all = new Dictionary<string, string>(d.Params);
            foreach (var kv in SeasonDict(d))
                all[kv.Key] = kv.Value;

            return string.Join(", ", all.Select(kv => $"{kv.Key}={kv.Value}"));
        }

        var details =
            $"Apparat: {(dev?.Name ?? "Start")}\n" +
            $"IN:  {FormatShort(inlet)}\n" +
            $"OUT: {FormatShort(outlet)}\n" +
            (dev is null ? "" : $"Parameter:\n{DumpParams(dev)}\n") +
            (string.IsNullOrWhiteSpace(note) ? "" : $"Info: {note}\n");

        var pt = new HxPoint
        {
            Medium = dev?.Medium ?? allDevices.FirstOrDefault()?.Medium ?? Medium.Aussenluft,
            Label = label,
            State = outlet,
            DeviceId = dev?.Id,
            Details = details.TrimEnd()
        };

        hx.Add(pt);
    }


    /// <summary>True, solange <see cref="Recalculate"/> läuft (verhindert, dass der Druckverlust-Tab eine zweite Runde anstösst).</summary>
    private bool _recalculating;

    public void Recalculate()
    {
        var outer = _recalculating;
        _recalculating = true;
        try
        {
            RecalculateCore();
        }
        finally
        {
            _recalculating = outer;

            // Energetische Bewertung mitführen: Dashboard, Wirtschaftlichkeit und Bericht
            // lesen deren Ergebnis, ohne dass jemand «Berechnen» drücken muss.
            if (!outer)
                EnergyReport?.Recalc();
        }
    }

    private void RecalculateCore()
    {
        // Phase 6b: Diagnose-Flag zurücksetzen vor jedem Recalc-Durchlauf
        _vdotFallbackActive = false;

        // 0) Guard: Ohne Startzustände können wir keine Ketten rechnen
        var umlIssues = ValidateUmluftLinks();   // Struktur-Issues (LinkId/Medium/Pairing)
        var umlTaps = new Dictionary<string, AirState>(); // wird in ABL-Kette gefüllt

        // Nur die Luftwege der Anlagenart werden gerechnet (nur Zuluft / nur Abluft)
        var hasSupply = HasSupplyAir;
        var hasExhaust = HasExhaustAir;

        if ((hasSupply && StartAussenluft is null) || (hasExhaust && StartAbluft is null))
        {
            foreach (var d in Devices)
                d.StatusText = "—";

            UmluftIssuesText = FormatUmluftIssues(umlIssues);

            WrgTextBottom = "";
            WrgBilanzText = "";
            WrgEpsBegrenzt = false;
            WrgFrostText = "";
            LegendAul = LegendAbl = LegendZul = LegendFol = LegendWrg = "—";

            HxSeries = Array.Empty<HxSeries>();
            HxLinks = Array.Empty<HxLink>();
            return;
        }

        // Druckbilanz zuerst: Sie hängt nur von den eingegebenen Druckverlusten ab, nicht
        // vom Luftzustand. Der Ventilator braucht seinen Druck aber für die Erwärmung der Luft.
        SyncPressureBalance();

        // 1) AUL bis WRG-Eintritt
        var (aul_in_wrg, dpAul, lossAul, fanAul, hxAul, pAul) = hasSupply
            ? RecalcChain(Medium.Aussenluft, StartAussenluft.GetValueOrDefault(), collectHx: true)
            : NoChain(Medium.Aussenluft);

        // 2) ABL zuerst -> setzt umlTaps[LinkId] bei UmluftAbgriff
        var (abl_in_wrg, dpAbl, lossAbl, fanAbl, hxAbl, pAbl) = hasExhaust
            ? RecalcChain(Medium.Abluft, StartAbluft.GetValueOrDefault(), umlTaps, collectHx: true)
            : NoChain(Medium.Abluft);

        // 3) WRG anwenden -> Startzustände für ZUL/FOL
        var zul_start = aul_in_wrg;
        var fol_start = abl_in_wrg;

        // Keine Eingabe heisst keine Wärmerückgewinnung – kein stiller Ersatzwert. Dieselbe Zahl
        // geht in die energetische Bewertung.
        var epsT = WrgEpsT_Eingabe_Percent;
        var epsX = Parse.PercentOrDefault(WrgEpsX_text, 0.0);
        if (!WrgXEnabled) epsX = 0.0;

        var bypassPct = 0.0;

        // Baseline (ohne Bypass) separat behalten, damit Status/Frost sauber ist
        var zul_base = zul_start;
        var fol_base = fol_start;

        if (WrgEnabled && hasSupply && hasExhaust)
        {
            // Luftmengen durch den Übertrager (Umluft strömt an ihm vorbei). Die Rückwärmzahl
            // gilt für die Zuluftseite, die Fortluftseite folgt aus der Wärmebilanz.
            var wrgFlows = WrgFlows();
            var wrgRatio = wrgFlows.Ratio;

            (zul_base, fol_base) = SelectedWrgTyp switch
            {
                WrgTyp.Rotationswaermetauscher =>
                    WrgEngine.ApplyEnthalpyRotor(aul_in_wrg, abl_in_wrg, epsT, epsX, Anlagenhoehe_m, wrgRatio),

                WrgTyp.Plattentauscher =>
                    WrgEngine.ApplyEnthalpyPlate(aul_in_wrg, abl_in_wrg, epsT, epsX, Anlagenhoehe_m, wrgRatio),

                WrgTyp.KVS =>
                    WrgEngine.ApplySensible(aul_in_wrg, abl_in_wrg, epsT, Anlagenhoehe_m, wrgRatio),

                _ =>
                    WrgEngine.ApplySensible(aul_in_wrg, abl_in_wrg, epsT, Anlagenhoehe_m, wrgRatio),
            };

            // Erreichbare Übertragung der Zuluftseite (begrenzt, wenn mehr Aussenluft als
            // Fortluft durch den Übertrager strömt)
            var epsT_user = epsT;
            epsT = WrgEngine.EffectiveEps_Percent(epsT, wrgRatio);
            epsX = WrgEngine.EffectiveEps_Percent(epsX, wrgRatio);
            UpdateWrgBilanz(wrgFlows, epsT_user, epsT);

            zul_start = Psychrometrics.ClampState(zul_base, Anlagenhoehe_m);
            fol_start = Psychrometrics.ClampState(fol_base, Anlagenhoehe_m);

            // Status aus Baseline bestimmen
            UpdateWrgStatus(zul_base, fol_base);
            OnPropertyChanged(nameof(WrgFrostActive));

            // Frostschutz nur bei Platte im Winter
            if (UseWinter && FrostschutzEnabled && _wrgFrostRisk && SelectedWrgTyp == WrgTyp.Plattentauscher)
            {
                var folMin = FrostLimit_C;

                bypassPct = WrgEngine.CalcFrostBypassPct(aul_in_wrg, abl_in_wrg, epsT, folMin, wrgRatio);

                var b = Math.Clamp(bypassPct, 0.0, 100.0) / 100.0;

                // ZUL: Mischung aus AUL (Bypass) und ZUL_hx (über HX)
                zul_start = WrgEngine.MixByMass(aul_in_wrg, zul_base, b, Anlagenhoehe_m);

                // FOL: Mischung aus ABL (Bypass) und FOL_hx (über HX)
                fol_start = WrgEngine.MixByMass(abl_in_wrg, fol_base, b, Anlagenhoehe_m);

                zul_start = Psychrometrics.ClampState(zul_start, Anlagenhoehe_m);
                fol_start = Psychrometrics.ClampState(fol_start, Anlagenhoehe_m);

                WrgStatusText = $"FROSTSCHUTZ (FOL ≥ {folMin:0.0}°C, Bypass {bypassPct:0}%)";
            }

            WrgBypassPct = bypassPct;
            WrgEpsT_Eff = epsT * (1.0 - bypassPct / 100.0);
            WrgEpsX_Eff = epsX * (1.0 - bypassPct / 100.0);
            WrgFrostText = FrostschutzText(bypassPct, epsT, zul_base, zul_start, fol_base, fol_start);
        }
        else
        {
            WrgBypassPct = 0.0;
            WrgEpsT_Eff = 0.0;
            WrgEpsX_Eff = 0.0;
            WrgBilanzText = "";
            WrgEpsBegrenzt = false;
            WrgFrostText = "";
        }

        // 4) ZUL/FOL nach WRG (Mischbox liest umlTaps)
        var (zul_out, dpZul, lossZul, fanZul, hxZul, pZul) = hasSupply
            ? RecalcChain(Medium.Zuluft, zul_start, umlTaps, collectHx: true)
            : NoChain(Medium.Zuluft);

        var (fol_out, dpFol, lossFol, fanFol, hxFol, pFol) = hasExhaust
            ? RecalcChain(Medium.Fortluft, fol_start, collectHx: true)
            : NoChain(Medium.Fortluft);

        UpdateHxOutputs(hxAul, hxAbl, hxZul, hxFol);
        RecalcOccupantOverlay();

        // Umluft-Hinweise gehören auch zur gerechneten Anlage: Eine Umluftklappe ohne Verbindung
        // mischt nicht, und das soll sichtbar sein (Schema und Prüfbericht lesen diesen Text).
        UmluftIssuesText = FormatUmluftIssues(umlIssues);

        // 5) Properties setzen (für UI)
        SumLossAul_Pa = lossAul;
        SumLossAbl_Pa = lossAbl;
        SumLossZul_Pa = lossZul;
        SumLossFol_Pa = lossFol;

        SumFanAul_Pa = fanAul;
        SumFanAbl_Pa = fanAbl;
        SumFanZul_Pa = fanZul;
        SumFanFol_Pa = fanFol;

        SumDpAul_Pa = dpAul;
        SumDpAbl_Pa = dpAbl;
        SumDpZul_Pa = dpZul;
        SumDpFol_Pa = dpFol;

        LegendAul = !hasSupply ? "—" : $"IN:\n{F(StartAussenluft.GetValueOrDefault())}\nOUT:\n{F(aul_in_wrg)}\nΔp Vent.: {SumFanAul_Pa:0} Pa\nΔp Verl.: {SumLossAul_Pa:0} Pa\nΔp Netto: {SumDpAul_Pa:0} Pa";
        LegendAbl = !hasExhaust ? "—" : $"IN:\n{F(StartAbluft.GetValueOrDefault())}\nOUT:\n{F(abl_in_wrg)}\nΔp Vent.: {SumFanAbl_Pa:0} Pa\nΔp Verl.: {SumLossAbl_Pa:0} Pa\nΔp Netto: {SumDpAbl_Pa:0} Pa";
        LegendZul = !hasSupply ? "—" : $"IN:\n{F(zul_start)}\nOUT:\n{F(zul_out)}\nΔp Vent.: {SumFanZul_Pa:0} Pa\nΔp Verl.: {SumLossZul_Pa:0} Pa\nΔp Netto: {SumDpZul_Pa:0} Pa";
        LegendFol = !hasExhaust ? "—" : $"IN:\n{F(fol_start)}\nOUT:\n{F(fol_out)}\nΔp Vent.: {SumFanFol_Pa:0} Pa\nΔp Verl.: {SumLossFol_Pa:0} Pa\nΔp Netto: {SumDpFol_Pa:0} Pa";


        // X-Achse im Druckverlustdiagramm: proportional zur Schema-Geometrie
        // -> Junction-Punkte an der WRG-Position (WrgX/WrgXRight) einfügen
        PressureSupply = hasSupply
            ? CombinePressurePath(WrgJunctionLabel, pAul, pZul, WrgX, WrgXRight)
            : Array.Empty<PressurePoint>();
        PressureExhaust = hasExhaust
            ? CombinePressurePath(WrgJunctionLabel, pAbl, pFol, WrgXRight, WrgX)
            : Array.Empty<PressurePoint>();
        OnPropertyChanged(nameof(SelectedPressureProfile));
        RecalcSound();

        // Hydraulischer Abgleich (RoomLinks)
        RecalcHydraulicBalance();

        // Phase 6b: Diagnose-Properties aktualisieren
        OnPropertyChanged(nameof(HasVdotFallbackWarning));
        OnPropertyChanged(nameof(VdotFallbackWarningText));
    }

    /// <summary>
    /// Gleicht den Druckverlust-Tab mit dem Schema ab: vorhandene Luftseiten, Apparate-Zeilen
    /// und Volumenströme. Danach steht der Gesamtdruck je Luftseite fest und der Ventilator
    /// bekommt seinen Druck.
    /// </summary>
    private void SyncPressureBalance()
    {
        DuctLoss.SetAirSides(HasSupplyAir, HasExhaustAir, WrgEnabled);

        DuctLoss.SyncSchemaDevices(
            BuildDuctLossDevices(Medium.Aussenluft, Medium.Zuluft),
            BuildDuctLossDevices(Medium.Abluft, Medium.Fortluft));

        DuctLoss.ApplyDefaultVdot(SupplySideVdot_m3h, ExtractSideVdot_m3h);

        UpdateFanRequiredPressure();
    }

    /// <summary>
    /// Apparate einer Luftseite für die Druckverlust-Tabelle, in Luftrichtung. Jeder Apparat
    /// mit Druckverlust zählt – auch wenn er in der gerechneten Jahreszeit ausser Betrieb
    /// ist: Er steht weiter im Luftstrom. Der Ventilator ist kein Verlust und fehlt deshalb.
    /// </summary>
    private List<(int deviceId, string name, double dpPa)> BuildDuctLossDevices(Medium first, Medium second)
    {
        var res = new List<(int, string, double)>();

        foreach (var medium in new[] { first, second })
        {
            foreach (var dev in DevicesInFlowOrder(medium))
            {
                if (dev.Typ == ApparatTyp.Ventilator) continue;

                var dp = DpOf(dev);
                if (dp > 0)
                    res.Add((dev.Id, dev.Name, dp));
            }
        }

        return res;
    }

    /// <summary>
    /// Luftweg, den es in dieser Anlagenart nicht gibt: nichts rechnen, nichts anzeigen.
    /// </summary>
    private (AirState stateOut, double dpNet, double dpLoss, double dpFan, List<HxPoint> hxPoints, List<PressurePoint> pressure)
        NoChain(Medium medium)
    {
        foreach (var dev in Devices.Where(d => d.Medium == medium))
            dev.StatusText = "—";

        return (default, 0.0, 0.0, 0.0, new List<HxPoint>(), new List<PressurePoint>());
    }

    /// <summary>Soll die Erwärmung der Luft durch diesen Ventilator gerechnet werden?</summary>
    private static bool FanHeatEnabled(DeviceViewModel fan)
        => Services.Schema.VentilatorWaerme.IstAktiv(
            fan.Params.TryGetValue(Services.Schema.VentilatorWaerme.ParamKey, out var wert) ? wert : null);

    /// <summary>
    /// Setzt den benötigten Druckgewinn der Ventilatoren auf den Gesamtdruck ihrer
    /// Luftseite aus dem Druckverlust-Tab (Kanalnetz + Apparate + WRG). Damit steht am
    /// Ventilator im Schema dieselbe Zahl wie im Druckverlust-Tab unter «Δp Ventilator
    /// benötigt» und wie in der energetischen Bewertung.
    ///
    /// Stehen mehrere aktive Ventilatoren in Reihe auf einer Luftseite, teilen sie sich
    /// den Druck zu gleichen Teilen (Annahme: gleiche Ventilatoren).
    ///
    /// Der Ventilatordruck bestimmt auch die Erwärmung der Luft (siehe <see cref="FanHeatEnabled"/>).
    /// </summary>
    /// <returns><c>true</c>, wenn sich der Druck eines Ventilators geändert hat.</returns>
    private bool UpdateFanRequiredPressure()
    {
        var changed = AssignFanPressure(Medium.Aussenluft, Medium.Zuluft, DuctLoss.TotalSupplyPa);
        changed |= AssignFanPressure(Medium.Abluft, Medium.Fortluft, DuctLoss.TotalExhaustPa);
        return changed;
    }

    private bool AssignFanPressure(Medium first, Medium second, double totalPa)
    {
        var fans = Devices
            .Where(d => d.Typ == ApparatTyp.Ventilator && (d.Medium == first || d.Medium == second))
            .ToList();
        if (fans.Count == 0) return false;

        var active = fans.Where(f => UseWinter ? f.ActiveWinter : f.ActiveSummer).ToList();
        var share = active.Count > 0 && double.IsFinite(totalPa)
            ? Math.Max(0.0, totalPa) / active.Count
            : 0.0;

        var changed = false;
        foreach (var fan in fans)
        {
            var value = active.Contains(fan) ? share : 0.0;
            if (Math.Abs(fan.RequiredDpPa - value) > 1e-6) changed = true;
            fan.RequiredDpPa = value;
        }

        return changed;
    }

    /// <summary>
    /// Gesamtwirkungsgrad der Ventilatoren einer Luftseite in % für die energetische Bewertung
    /// und ob die Luftseite im Schema einen Ventilator hat.
    /// <para>
    /// Mehrere Ventilatoren einer Luftseite teilen sich deren Gesamtdruck zu gleichen Teilen
    /// (wie bei der Ventilatorwärme). Ihre Leistungen addieren sich: P = V̇ · Σ(Δp_i / η_i).
    /// Der Wirkungsgrad der Luftseite ist deshalb das harmonische Mittel n / Σ(1 / η_i).
    /// Ohne Ventilator im Schema gilt der Startwert.
    /// </para>
    /// </summary>
    /// <param name="supplySide">true = Aussenluft/Zuluft, false = Abluft/Fortluft.</param>
    internal (double EtaPercent, bool HatVentilator) FanEfficiencyOfSide(bool supplySide)
    {
        var first = supplySide ? Medium.Aussenluft : Medium.Abluft;
        var second = supplySide ? Medium.Zuluft : Medium.Fortluft;

        var fans = Devices
            .Where(d => d.Typ == ApparatTyp.Ventilator && (d.Medium == first || d.Medium == second))
            .ToList();
        if (fans.Count == 0)
            return (Services.Schema.VentilatorWirkungsgrad.DefaultPercent, false);

        // In Betrieb sind die Ventilatoren der gerechneten Jahreszeit; steht keiner in Betrieb,
        // zählen alle (die Bewertung gilt für das Jahr, nicht für eine Jahreszeit).
        var active = fans.Where(f => UseWinter ? f.ActiveWinter : f.ActiveSummer).ToList();
        if (active.Count == 0) active = fans;

        var sumInverse = 0.0;
        var count = 0;
        foreach (var fan in active)
        {
            var eta = Parse.PercentOrDefault(
                P(fan, Services.Schema.VentilatorWirkungsgrad.ParamKey),
                Services.Schema.VentilatorWirkungsgrad.DefaultPercent);
            if (!(eta > 0.0)) continue;

            sumInverse += 1.0 / Math.Min(eta, 100.0);
            count++;
        }

        return count > 0 ? (count / sumInverse, true) : (0.0, true);
    }

    /// <summary>Woher der Wirkungsgrad einer Luftseite in der Energiebewertung kommt.</summary>
    private string FanEfficiencyOrigin(bool supplySide)
        => FanEfficiencyOfSide(supplySide).HatVentilator
            ? Services.Schema.VentilatorWirkungsgrad.HerkunftSchema
            : Services.Schema.VentilatorWirkungsgrad.HerkunftStartwert;

    // --- Recalc helpers (Umluft / WRG / Leistungen) ---

    /// <summary>Text der Umluft-Hinweise für Schema und Prüfbericht; leer ohne Hinweis.</summary>
    private static string FormatUmluftIssues(IReadOnlyCollection<string> issues)
        => issues.Count == 0
            ? ""
            : "⚠ Umluft-Hinweise:\n- " + string.Join("\n- ", issues);

    private List<string> ValidateUmluftLinks()
    {
        var issues = new List<string>();

        var uml = Devices
            .Where(d => d.Typ == ApparatTyp.UmluftAbgriff || d.Typ == ApparatTyp.Mischbox)
            .ToList();

        // Ohne Verbindung: Der Rechenkern mischt nur in einem verbundenen Paar. Das trifft
        // Projekte, in denen Abgriff und Umluftklappe einzeln entstanden sind.
        var ohneVerbindung = uml.Where(d => string.IsNullOrWhiteSpace(d.LinkId)).ToList();
        if (ohneVerbindung.Count > 0)
        {
            var klappen = ohneVerbindung.Count(d => d.Typ == ApparatTyp.Mischbox);
            var abgriffe = ohneVerbindung.Count - klappen;
            var wer = klappen > 0 && abgriffe > 0
                ? "Umluftklappe und Umluft-Abgriff sind nicht miteinander verbunden"
                : klappen > 0
                    ? "Die Umluftklappe ist mit keinem Umluft-Abgriff verbunden"
                    : "Der Umluft-Abgriff ist mit keiner Umluftklappe verbunden";
            issues.Add($"{wer} – es wird keine Umluft beigemischt. "
                     + (UmluftVerbindbar
                         ? "«Paar verbinden» schliesst sie zusammen; ab dann rechnet die Anlage mit Umluft."
                         : "Den Apparat löschen und das Paar mit «UML +» neu anlegen."));
        }

        var groups = uml
            .Where(d => !string.IsNullOrWhiteSpace(d.LinkId))
            .GroupBy(d => d.LinkId!);

        foreach (var g in groups)
        {
            var link = g.Key;

            var src = g.Where(d => d.Typ == ApparatTyp.UmluftAbgriff).ToList();
            var dst = g.Where(d => d.Typ == ApparatTyp.Mischbox).ToList();

            if (src.Count != 1 || dst.Count != 1 || g.Count() != 2)
            {
                issues.Add($"Umluft {link}: Zu einem Paar gehören genau eine Umluftklappe und ein Umluft-Abgriff "
                         + $"(vorhanden: {dst.Count} Umluftklappe(n), {src.Count} Abgriff(e)). "
                         + "Überzählige Apparate löschen oder das Paar mit «UML +» neu anlegen.");
                continue;
            }

            if (src[0].Medium != Medium.Abluft)
                issues.Add($"Umluft {link}: Der Umluft-Abgriff muss in der Abluft stehen.");

            if (dst[0].Medium != Medium.Zuluft)
                issues.Add($"Umluft {link}: Die Umluftklappe muss in der Zuluft stehen.");

            if (dst[0].Params == null || !dst[0].Params.ContainsKey("uml_pct"))
                issues.Add($"Umluft {link}: Der Umluftklappe fehlt der Umluftanteil. "
                         + "Das Paar löschen und mit «UML +» neu anlegen.");
        }

        return issues;
    }
    /// <summary>
    /// Luftmengen durch den WRG-Übertrager in m³/h und ihr Verhältnis. Umluft wird vor dem
    /// Übertrager aus der Abluft genommen und nach ihm der Zuluft beigemischt; sie strömt
    /// deshalb an ihm vorbei.
    /// </summary>
    internal readonly record struct WrgLuftmengen(double Aussenluft_m3h, double Fortluft_m3h, double Ratio)
    {
        /// <summary>Luftmengen sind bekannt (sonst wird ausgeglichen gerechnet).</summary>
        public bool Bekannt => Aussenluft_m3h > 0.0 || Fortluft_m3h > 0.0;
    }

    /// <summary>
    /// Bestimmt die Luftmengen durch den Übertrager aus den Volumenströmen der Anlage und
    /// dem Umluftanteil der wirksamen Mischboxen.
    /// </summary>
    private WrgLuftmengen WrgFlows()
    {
        var supply = SupplySideVdot_m3h;
        var exhaust = ExtractSideVdot_m3h;

        if (!(supply > 0.0) || !(exhaust > 0.0))
            return new WrgLuftmengen(0.0, 0.0, 1.0);

        var share = UmluftAnteilDerZuluft();

        return new WrgLuftmengen(
            supply * (1.0 - share),
            Math.Max(0.0, exhaust - supply * share),
            WrgEngine.MassFlowRatio(supply, exhaust, share));
    }

    /// <summary>
    /// Anteil der Umluft an der Zuluft (0..1) über alle wirksamen Mischboxen
    /// (siehe <see cref="WirksamerAbgriff"/>).
    /// </summary>
    private double UmluftAnteilDerZuluft(bool? winter = null)
    {
        var zuluft = VdotForMedium(Medium.Zuluft);
        if (!(zuluft > 0.0)) return 0.0;

        return Math.Clamp(UmluftJeMischbox(winter).Sum(u => u.Umluft_m3h) / zuluft, 0.0, 1.0);
    }

    /// <summary>
    /// Anteil der Umluft an der Zuluft (0..1) im Heizbetrieb – unabhängig davon, welche
    /// Jahreszeit gerade angezeigt wird. Für die Jahres-Wärmerückgewinnung.
    /// </summary>
    internal double UmluftAnteilImHeizbetrieb => UmluftAnteilDerZuluft(winter: true);

    /// <summary>
    /// Hinweis zur Wärmebilanz der WRG: leer bei gleichen Luftmengen, sonst die Luftmengen
    /// durch den Übertrager und was daraus für beide Seiten folgt.
    /// </summary>
    private void UpdateWrgBilanz(WrgLuftmengen flows, double epsT_user, double epsT_eff)
    {
        if (WrgEpsT_Fehlt)
        {
            WrgEpsBegrenzt = true;
            WrgBilanzText = "WRG: Es ist keine Rückwärmzahl eingetragen – gerechnet wird ohne Wärmerückgewinnung.";
            return;
        }

        var begrenzt = epsT_eff < epsT_user - 0.05;
        var ungleich = flows.Bekannt && Math.Abs(flows.Ratio - 1.0) > 0.005;

        WrgEpsBegrenzt = begrenzt;

        if (!ungleich)
        {
            WrgBilanzText = "";
            return;
        }

        var mengen = $"{flows.Aussenluft_m3h:0} m³/h Aussenluft und {flows.Fortluft_m3h:0} m³/h Fortluft";

        if (flows.Fortluft_m3h <= 0.0)
        {
            WrgBilanzText =
                "WRG: Durch den Übertrager strömt keine Fortluft (Umluftmenge ≥ Abluftmenge). " +
                "Gerechnet wird ohne Wärmerückgewinnung.";
            return;
        }

        if (begrenzt)
        {
            WrgBilanzText =
                $"WRG: Die Rückwärmzahl {epsT_user:0.#} % ist mit {mengen} durch den Übertrager nicht erreichbar – " +
                $"die Abluft kann höchstens bis auf die Aussenlufttemperatur abkühlen. Gerechnet wird mit {epsT_eff:0.#} %.";
            return;
        }

        var epsFol = WrgEngine.ExhaustSideEps_Percent(epsT_user, flows.Ratio);
        WrgBilanzText =
            $"WRG mit ungleichen Luftmengen: {mengen} durch den Übertrager. " +
            $"Die Rückwärmzahl {epsT_user:0.#} % gilt für die Zuluftseite; die Fortluft ändert sich nach der Wärmebilanz " +
            $"um {epsFol:0.#} % der Temperaturdifferenz. Die Rückwärmzahl muss für diese Luftmengen gelten.";
    }

    /// <summary>
    /// Was der Frostschutz im Auslegungsfall bewirkt: Anteil der Aussenluft am Wärmetauscher vorbei
    /// und die Zustände, die sich daraus ergeben. Leer, wenn der Bypass geschlossen bleibt.
    /// </summary>
    private string FrostschutzText(
        double bypassPct, double epsT, AirState zulOhne, AirState zul, AirState folOhne, AirState fol)
    {
        if (bypassPct <= 0.0) return "";

        // Gerechnet wird der kleinste Bypass, der genügt. Erst bei kälterer Abluft reicht auch
        // der ganz offene nicht.
        var ziel = fol.T_C < FrostLimit_C - 0.05
            ? $"Die Fortluft bleibt trotzdem bei {fol.T_C:0.0} °C und damit unter FOL min ({FrostLimit_C:0.#} °C), weil die Abluft nicht wärmer ist."
            : $"Damit fällt die Fortluft nicht unter {FrostLimit_C:0.#} °C (ohne Bypass {folOhne.T_C:0.0} °C).";

        return $"Frostschutz: {bypassPct:0} % der Aussenluft umgehen den Plattenwärmetauscher. {ziel} "
             + $"Wirksam bleibt eine Rückwärmzahl von {WrgEpsT_Eff:0.#} % statt {epsT:0.#} %; "
             + $"die Zuluft verlässt die Wärmerückgewinnung mit {zul.T_C:0.0} °C statt {zulOhne.T_C:0.0} °C.";
    }

    private void UpdateWrgStatus(AirState zul_base, AirState fol_base)
    {
        void SetFrost(bool risk, string status)
        {
            WrgStatusText = status;

            if (_wrgFrostRisk != risk)
            {
                _wrgFrostRisk = risk;
                OnPropertyChanged(nameof(WrgFrostActive));
            }
        }

        if (!WrgEnabled)
        {
            SetFrost(false, "");
            return;
        }

        // Frostschutz-Logik / Anzeige ist in V1 nur für Plattentauscher im Winter sinnvoll
        var frostUiRelevant = UseWinter && (SelectedWrgTyp == WrgTyp.Plattentauscher);

        if (!frostUiRelevant)
        {
            SetFrost(false, "NORMAL");
            return;
        }

        if (!FrostschutzEnabled)
        {
            SetFrost(false, "NORMAL (Frostschutz AUS)");
            return;
        }

        // Praxisnaher Indikator: Fortluft nach WRG (Abluftseite) zu kalt -> Frostgefahr
        var t_fol = fol_base.T_C;

        // Eine Auslegung ist ein fester Zustand: Das Urteil hängt nur von den Eingaben ab, nicht
        // davon, was vorher gerechnet wurde (keine Schalthysterese wie in einer Regelung).
        var risk = t_fol < FrostLimit_C;

        SetFrost(risk, risk ? "FROST-RISIKO" : "NORMAL");
    }

    /// <summary>
    /// Volumenstrom der Zuluftseite in m³/h: der getrennte Wert, ersatzweise der
    /// Anlagenvolumenstrom. Gilt für Druckverlust-Tab und energetische Bewertung.
    /// </summary>
    internal double SupplySideVdot_m3h => SupplyVdot_m3h > 0 ? SupplyVdot_m3h : Volumenstrom_m3h;

    /// <summary>Volumenstrom der Abluftseite in m³/h: der getrennte Wert, ersatzweise der Anlagenvolumenstrom.</summary>
    internal double ExtractSideVdot_m3h => ExtractVdot_m3h > 0 ? ExtractVdot_m3h : Volumenstrom_m3h;

    /// <summary>
    /// Gibt den fachlich korrekten Volumenstrom für die jeweilige Luftseite zurück.
    /// Primäre Quelle: SupplyVdot_m3h (ZUL) bzw. ExtractVdot_m3h (ABL).
    /// Fallback auf Volumenstrom_m3h nur wenn getrennte Werte nicht gesetzt (= 0).
    /// </summary>
    private double VdotForMedium(Medium medium)
    {
        var result = medium switch
        {
            Medium.Aussenluft => SupplyVdot_m3h > 0 ? SupplyVdot_m3h : Volumenstrom_m3h,
            Medium.Zuluft     => SupplyVdot_m3h > 0 ? SupplyVdot_m3h : Volumenstrom_m3h,
            Medium.Abluft     => ExtractVdot_m3h > 0 ? ExtractVdot_m3h : Volumenstrom_m3h,
            Medium.Fortluft   => ExtractVdot_m3h > 0 ? ExtractVdot_m3h : Volumenstrom_m3h,
            // Unbekanntes Medium: konservativ auf Legacy-Wert, aber Diagnose-Flag setzen
            _ => Volumenstrom_m3h
        };

        // Diagnose: Fallback aktiv wenn getrennte Werte fehlen
        if (result == Volumenstrom_m3h && Volumenstrom_m3h > 0)
        {
            var isSupplySide = medium == Medium.Aussenluft || medium == Medium.Zuluft;
            if (isSupplySide && SupplyVdot_m3h <= 0)
                _vdotFallbackActive = true;
            else if (!isSupplySide && ExtractVdot_m3h <= 0)
                _vdotFallbackActive = true;
        }

        return result;
    }

    /// <summary>
    /// Bezugszustand der Luft dieser Anlage (Anlagenhöhe, 20 °C). Aus ihm kommt die Dichte
    /// für alle Leistungen der Apparate – ein Massenstrom je Luftweg.
    /// </summary>
    public PlantAir Luftzustand => new(Anlagenhoehe_m);

    private double CalcAirPower_kW(AirState inlet, AirState outlet, DeviceViewModel dev)
        => AirFlowCalc.ThermalPower_kW(inlet, outlet, VolumeFlowAt(dev), Luftzustand);

    private double CalcDryAirMassFlow_kg_s(DeviceViewModel dev)
        => AirFlowCalc.DryAirMassFlow_kgs(VolumeFlowAt(dev), Luftzustand);

    /// <summary>Volumenstrom des Mediums in m³/h (Zuluft- bzw. Abluftseite), wie ihn die Rechnung nutzt.</summary>
    internal double VolumeFlowOf(Medium medium) => VdotForMedium(medium);

    /// <summary>
    /// Volumenstrom am Ort eines Apparats in m³/h. Ohne Umluft ist das der Volumenstrom seiner
    /// Luftseite. Mit Umluft führt der Luftweg vor der Mischbox (Aussenluft und Zuluft bis zur
    /// Mischbox) nur den Aussenluftanteil, der Luftweg nach dem Abgriff (Abluft ab dem Abgriff
    /// und Fortluft) die Abluft ohne die abgezweigte Umluft. Dieselben Luftmengen wie in der
    /// Wärmebilanz der WRG.
    /// </summary>
    internal double VolumeFlowAt(DeviceViewModel dev)
    {
        var seite = VdotForMedium(dev.Medium);
        if (!(seite > 0.0)) return seite;

        var umluft = UmluftJeMischbox();
        if (umluft.Count == 0) return seite;

        switch (dev.Medium)
        {
            case Medium.Aussenluft:
                return Math.Max(0.0, VdotForMedium(Medium.Zuluft) - umluft.Sum(u => u.Umluft_m3h));

            case Medium.Zuluft:
            {
                // Was nach diesem Apparat noch beigemischt wird, strömt hier noch nicht.
                // Die Mischbox selbst führt bereits die gemischte Luft.
                var danach = false;
                var spaeterBeigemischt = 0.0;
                foreach (var d in DevicesInFlowOrder(Medium.Zuluft))
                {
                    if (danach)
                        spaeterBeigemischt += umluft.Where(u => u.Mischbox == d).Sum(u => u.Umluft_m3h);
                    else if (d == dev)
                        danach = true;
                }
                return Math.Max(0.0, seite - spaeterBeigemischt);
            }

            case Medium.Abluft:
            {
                // Was vor diesem Apparat abgezweigt wurde, strömt hier nicht mehr.
                // Der Abgriff selbst führt noch die ganze Abluft.
                var vorherAbgezweigt = 0.0;
                foreach (var d in DevicesInFlowOrder(Medium.Abluft))
                {
                    if (d == dev) break;
                    vorherAbgezweigt += umluft.Where(u => u.Abgriff == d).Sum(u => u.Umluft_m3h);
                }
                return Math.Max(0.0, seite - vorherAbgezweigt);
            }

            case Medium.Fortluft:
                return Math.Max(0.0, seite - umluft.Sum(u => u.Umluft_m3h));

            default:
                return seite;
        }
    }

    /// <summary>Eine wirksame Mischbox mit ihrem Abgriff und der beigemischten Umluftmenge.</summary>
    private readonly record struct UmluftStrom(DeviceViewModel Mischbox, DeviceViewModel Abgriff, double Umluft_m3h);

    /// <summary>
    /// Die Umluftmengen der wirksamen Mischboxen. Nach der letzten Mischbox strömt die ganze
    /// Zuluft; jede Mischbox mischt ihren Anteil der Luft bei, die sie verlässt.
    /// </summary>
    private List<UmluftStrom> UmluftJeMischbox(bool? winter = null)
    {
        var imWinter = winter ?? UseWinter;
        var result = new List<UmluftStrom>();
        var zuluft = VdotForMedium(Medium.Zuluft);
        if (!(zuluft > 0.0)) return result;

        var mischboxen = DevicesInFlowOrder(Medium.Zuluft);
        var nachDerMischbox = zuluft;

        for (var i = mischboxen.Count - 1; i >= 0; i--)
        {
            var dev = mischboxen[i];
            if (WirksamerAbgriff(dev, imWinter) is not { } abgriff) continue;

            var anteil = Math.Clamp(Parse.PercentOrDefault(SaisonParam(dev, "uml_pct", imWinter), 0.0) / 100.0, 0.0, 1.0);
            if (anteil > 0.0)
                result.Add(new UmluftStrom(dev, abgriff, nachDerMischbox * anteil));

            nachDerMischbox *= 1.0 - anteil;
        }

        return result;
    }

    /// <summary>
    /// Der Abgriff einer wirksamen Mischbox, sonst null. Eine Mischbox wirkt, wenn sie in der
    /// gerechneten Jahreszeit in Betrieb ist und ein Abgriff derselben Verbindung in der
    /// Abluft in Betrieb ist – dieselbe Bedingung, unter der der Rechenkern mischt.
    /// </summary>
    private DeviceViewModel? WirksamerAbgriff(DeviceViewModel mischbox, bool winter)
    {
        if (mischbox.Typ != ApparatTyp.Mischbox || mischbox.Medium != Medium.Zuluft) return null;
        if (!HasExhaustAir || string.IsNullOrWhiteSpace(mischbox.LinkId)) return null;
        if (!InBetrieb(mischbox, winter)) return null;

        return Devices.FirstOrDefault(d =>
            d.Typ == ApparatTyp.UmluftAbgriff
            && d.Medium == Medium.Abluft
            && d.LinkId == mischbox.LinkId
            && InBetrieb(d, winter));
    }

    private static bool InBetrieb(DeviceViewModel dev, bool winter) => winter ? dev.ActiveWinter : dev.ActiveSummer;

    /// <summary>Parameter eines Apparats für eine bestimmte Jahreszeit (saisonaler Wert vor dem Grundwert).</summary>
    private static string? SaisonParam(DeviceViewModel dev, string key, bool winter)
    {
        if (IsSeasonalParam(dev.Typ, key))
        {
            var saison = winter ? dev.ParamsWinter : dev.ParamsSummer;
            if (saison.TryGetValue(key, out var vs) && !string.IsNullOrWhiteSpace(vs))
                return vs;
        }

        return dev.Params.TryGetValue(key, out var v) ? v : null;
    }

    /// <summary>
    /// Luftseitige Leistung eines Apparats in kW (Betrag) aus seinem Ein- und Austrittszustand,
    /// gerechnet mit dem Volumenstrom am Ort des Apparats (siehe <see cref="VolumeFlowAt"/>) und
    /// dem Luftzustand der Anlage.
    /// Bildschirm und Bericht nutzen diese eine Stelle. NaN ohne Luftzustände oder Volumenstrom.
    /// </summary>
    internal double AirPowerOf_kW(DeviceViewModel dev)
    {
        if (dev.InletState is not { } inlet || dev.OutletState is not { } outlet) return double.NaN;
        if (VolumeFlowAt(dev) <= 0.0) return double.NaN;

        return Math.Abs(CalcAirPower_kW(inlet, outlet, dev));
    }

    /// <summary>
    /// Kondensatmenge eines Apparats in g/h aus der Entfeuchtung zwischen Ein- und Austritt;
    /// 0 ohne Entfeuchtung. Gleicher Massenstrom wie bei der Leistung.
    /// </summary>
    internal double CondensateOf_gPerH(DeviceViewModel dev)
    {
        if (dev.InletState is not { } inlet || dev.OutletState is not { } outlet) return 0.0;

        var dx_gPerKg = inlet.X_gPerKg - outlet.X_gPerKg;
        if (!(dx_gPerKg > 0.0)) return 0.0;

        var mDot_kgs = CalcDryAirMassFlow_kg_s(dev);
        return double.IsFinite(mDot_kgs) && mDot_kgs > 0.0 ? mDot_kgs * dx_gPerKg * 3600.0 : 0.0;
    }

    private string BuildHeaterInfoText(DeviceViewModel dev, AirState inlet, AirState outlet)
    {
        if (VolumeFlowAt(dev) <= 0.0)
            return "Q=? kW (V̇ fehlt)";

        var q_kW = CalcAirPower_kW(inlet, outlet, dev);
        if (!double.IsFinite(q_kW))
            return "";

        // Ein Erhitzer, der nichts zu tun hat, braucht kein Wasser – das ist keine ungültige Eingabe.
        if (!(q_kW > 0.005))
            return "Q=0.0 kW";

        // Wasser VL/RL (optional)
        var twVl = Parse.DoubleOrNull(P(dev, "tw_vl"));
        var twRl = Parse.DoubleOrNull(P(dev, "tw_rl"));

        if (twVl is null || twRl is null)
            return $"Q={q_kW:0.0} kW";

        var result = RegisterHydraulics.Calculate(q_kW, twVl.Value, twRl.Value,
            Parse.DoubleOrNull(P(dev, "cp_medium")), Parse.DoubleOrNull(P(dev, "rho_medium")));
        var hinweis = RegisterHydraulics.Plausibilitaet(heizen: true, twVl.Value, twRl.Value, inlet.T_C, outlet.T_C);
        dev.WasserseiteHinweis = hinweis;
        var hinweisText = hinweis is null ? "" : $"\n⚠ {hinweis}";

        if (result is null)
            return $"Q={q_kW:0.0} kW | VL = RL: keine Spreizung{hinweisText}";

        return $"Q={result.PowerKW:0.0} kW | ΔT_w={result.SpreadK:0.0} K | V̇w={result.VolumeFlowM3h:0.00} m³/h{hinweisText}";
    }

    private string BuildCoolerInfoText(DeviceViewModel dev, AirState inlet, AirState outlet)
    {
        if (VolumeFlowAt(dev) <= 0.0)
            return "Q=? kW (V̇ fehlt)";

        // Kühlen → Δh negativ, wir zeigen Betrag
        var q_raw = CalcAirPower_kW(inlet, outlet, dev); // kW (negativ = Kühlen)
        var q_kW = Math.Max(0.0, -q_raw);          // Kühlerleistung als positive Zahl

        // Kondensat kg/h: ṁ_da * (x1-x2)
        var dX_kgPerKg = Math.Max(0.0, (inlet.X_gPerKg - outlet.X_gPerKg) / 1000.0);
        var mDot_da = CalcDryAirMassFlow_kg_s(dev);
        var mCond_kg_h = double.IsFinite(mDot_da) ? (mDot_da * dX_kgPerKg * 3600.0) : 0.0;

        var condensateText = mCond_kg_h > 0.05 ? $" | Kondensat={mCond_kg_h:0.0} kg/h" : "";

        // Kondensationsrisiko-Prüfung: Eingangsluft vs. Kühlregister-Oberfläche
        var tSurface = Parse.DoubleOrNull(P(dev, "t_surface"));
        var condensationWarning = "";
        if (tSurface.HasValue)
        {
            var checkInput = new CondensationCheckInput(inlet, tSurface.Value, dev.Name);
            var checkResult = CondensationAnalyzer.Analyze(checkInput);
            condensationWarning = checkResult.RiskLevel switch
            {
                CondensationRiskLevel.Expected => $"\n⚠ Kondensation erwartet (Td={checkResult.DewPoint_C:0.0}°C)",
                CondensationRiskLevel.Possible => $"\n⚠ Kondensation möglich (Td={checkResult.DewPoint_C:0.0}°C)",
                _                              => ""
            };
        }

        // Wasser VL/RL (optional)
        var twVl = Parse.DoubleOrNull(P(dev, "tw_vl"));
        var twRl = Parse.DoubleOrNull(P(dev, "tw_rl"));

        if (twVl is null || twRl is null)
            return $"Q={q_kW:0.0} kW{condensateText}{condensationWarning}";

        var result = RegisterHydraulics.Calculate(q_kW, twVl.Value, twRl.Value,
            Parse.DoubleOrNull(P(dev, "cp_medium")), Parse.DoubleOrNull(P(dev, "rho_medium")));
        var hinweis = q_kW > 0.005
            ? RegisterHydraulics.Plausibilitaet(heizen: false, twVl.Value, twRl.Value, inlet.T_C, outlet.T_C)
            : null;
        dev.WasserseiteHinweis = hinweis;
        var hinweisText = hinweis is null ? "" : $"\n⚠ {hinweis}";

        if (result is null)
            return q_kW > 0.005
                ? $"Q={q_kW:0.0} kW | VL = RL: keine Spreizung{condensateText}{condensationWarning}{hinweisText}"
                : $"Q=0.0 kW{condensateText}{condensationWarning}";   // Kühler ohne Last braucht kein Wasser

        return $"Q={result.PowerKW:0.0} kW | ΔT_w={result.SpreadK:0.0} K | V̇w={result.VolumeFlowM3h:0.00} m³/h{condensateText}{condensationWarning}{hinweisText}";
    }

    /// <summary>
    /// Evaluates condensation risk at a Luftkühler surface and returns a user-facing
    /// warning string, or <c>null</c> when no risk is detected.
    /// </summary>
    private string? EvaluateCondensation(DeviceViewModel dev, AirState inlet)
    {
        var tSurface = CoreParse.DoubleOrDefault(P(dev, "t_surface"), double.NaN);
        if (!double.IsFinite(tSurface)) return null;

        var input = new CondensationCheckInput(inlet, tSurface, dev.Name);
        var result = CondensationAnalyzer.Analyze(input);

        return result.RiskLevel switch
        {
            CondensationRiskLevel.Expected =>
                $"⚠ Kondensation erwartet (Tp={result.DewPoint_C:0.0}°C, Ts={result.SurfaceTemperature_C:0.0}°C, ΔT={result.Margin_C:0.0} K)",
            CondensationRiskLevel.Possible =>
                $"⚡ Kondensation möglich (Tp={result.DewPoint_C:0.0}°C, Ts={result.SurfaceTemperature_C:0.0}°C, ΔT={result.Margin_C:0.0} K)",
            _ => null
        };
    }

}
