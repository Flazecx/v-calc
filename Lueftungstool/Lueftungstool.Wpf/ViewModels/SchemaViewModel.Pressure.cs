using CommunityToolkit.Mvvm.ComponentModel;
using Lueftungstool.Core.PressureLoss;
using Lueftungstool.Wpf.Models;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace Lueftungstool.Wpf.ViewModels;

public partial class SchemaViewModel
{
    // Druckverlust-Profile pro Strang (für Druckverlust-Tab)
    [ObservableProperty] private IReadOnlyList<PressurePoint> pressureSupply = Array.Empty<PressurePoint>();
    [ObservableProperty] private IReadOnlyList<PressurePoint> pressureExhaust = Array.Empty<PressurePoint>();

    public string[] PressureProfileChoices { get; } = new[]
    {
        "Zuluft (AUL + ZUL)",
        "Abluft (ABL + FOL)",
    };

    [ObservableProperty] private string selectedPressureProfileName = "Zuluft (AUL + ZUL)";

    /// <summary>Beschriftung der beiden Nahtpunkte über der WRG im Geräte-Druckprofil.</summary>
    private const string WrgJunctionLabel = "WRG / Übergang";


    public IReadOnlyList<PressurePoint> SelectedPressureProfile
        => BuildCombinedPressureProfile(SelectedPressureProfileName.StartsWith("Zuluft"));

    partial void OnSelectedPressureProfileNameChanged(string value)
        => OnPropertyChanged(nameof(SelectedPressureProfile));

    private static IReadOnlyList<PressurePoint> CombinePressurePath(
        string junctionLabel,
        IReadOnlyList<PressurePoint> first,
        IReadOnlyList<PressurePoint> second,
        double junctionX1,
        double junctionX2)
    {
        var res = new List<PressurePoint>();

        first ??= Array.Empty<PressurePoint>();
        second ??= Array.Empty<PressurePoint>();
        if (first.Count == 0 && second.Count == 0) return res;

        // 1) Erstes Segment übernehmen (OUT optional rausnehmen, damit die Naht sauber ist)
        var a = first.Where(p => p.Label != "OUT").ToList();
        if (a.Count == 0) a = first.ToList();
        res.AddRange(a);

        var offset = res.Count > 0 ? res[^1].P_Pa : 0.0;

        // 2) Junction über WRG (als horizontale "Naht" über reale Schema-X-Positionen)
        res.Add(new PressurePoint(junctionLabel, null, junctionX1, offset, 0.0, false, true));
        res.Add(new PressurePoint(junctionLabel, null, junctionX2, offset, 0.0, false, true));

        // 3) Zweites Segment: IN rausnehmen, Druckniveau offsetten, SchemaX beibehalten
        foreach (var p in second.Where(p => p.Label != "IN"))
        {
            res.Add(p with { P_Pa = p.P_Pa + offset });
        }

        return res;
    }

    private static IReadOnlyList<PressurePoint> BuildPressureFromDuctLoss(ObservableCollection<DuctSegmentViewModel> rows)
    {
        var res = new List<PressurePoint>();

        double x_m = 0.0;   // ΣL [m]
        double p_pa = 0.0;  // p [Pa] relativ (Start = 0)

        void Add(string label, double x, double p, double dp)
        {
            // doppelte Punkte vermeiden (gleiches x und p)
            if (res.Count > 0)
            {
                var last = res[^1];
                if (Math.Abs(last.SchemaX - x) < 1e-9 && Math.Abs(last.P_Pa - p) < 1e-9)
                    return;
            }
            res.Add(new PressurePoint(label, null, x, p, dp, IsFan: false, IsActive: true));
        }

        Add("IN", x_m, p_pa, 0.0);

        foreach (var r in rows)
        {
            // Zeilen paralleler Stränge liegen nicht auf dem massgebenden Luftweg: Der
            // Verlauf endet sonst bei einem höheren Druck als der Gesamtdruck der Tabelle.
            if (r.NichtImGesamtdruck) continue;

            // Gerät: reiner Einzelverlust, keine Strecke
            if (r.ItemType == DuctItemType.Geraet)
            {
                // Apparate aus dem Schema stehen schon im Geräteabschnitt des Verlaufs –
                // hier nochmals aufgeführt wären sie doppelt gezählt.
                if (r.IsAutoFromSchema) continue;

                var dpDev = Math.Max(0.0, r.DpTotalPa ?? Math.Max(0.0, r.DeviceDpPa));
                if (dpDev > 0.0)
                {
                    p_pa -= dpDev;
                    Add($"Gerät #{r.Nr}", x_m, p_pa, -dpDev);
                }
                continue;
            }

            // Kanal/Rohr: ein Punkt pro Zeile (Reibung + Formstückverlust zusammengefasst)
            var L = Math.Max(0.0, r.LengthM);
            x_m += L;

            var dpTot = Math.Max(0.0, r.DpTotalPa ?? 0.0);
            p_pa -= dpTot;
            Add($"Strecke #{r.Nr}", x_m, p_pa, -dpTot);
        }

        Add("OUT", x_m, p_pa, 0.0);

        // sicherstellen: mind. 2 Punkte
        if (res.Count < 2)
            res.Add(new PressurePoint("OUT", null, x_m, p_pa, 0.0, false, true));

        return res;
    }

    private IReadOnlyList<PressurePoint> BuildCombinedPressureProfile(bool isSupply)
    {
        // Luftseite, die es in dieser Anlagenart nicht gibt: kein Verlauf
        if (isSupply ? !HasSupplyAir : !HasExhaustAir)
            return Array.Empty<PressurePoint>();

        var deviceProfile = isSupply ? (PressureSupply ?? Array.Empty<PressurePoint>())
                                     : (PressureExhaust ?? Array.Empty<PressurePoint>());

        var ductProfile = BuildPressureFromDuctLoss(isSupply ? DuctLoss.SupplySegments
                                                             : DuctLoss.ExhaustSegments);

        var res = new List<PressurePoint>();
        int idx = 0;

        // Druckverlust der WRG (Eingabe im Druckverlust-Tab): fällt über der WRG ab, also
        // zwischen den beiden Nahtpunkten des Geräteabschnitts. So endet der Verlauf beim
        // selben Gesamtdruck, den der Tab als «Δp Ventilator benötigt» ausweist.
        var wrgDrop = DuctLoss.EffectiveWrgDpPa;

        void AddDeviceSection(double offset)
        {
            if (deviceProfile.Count >= 2)
            {
                var junctions = 0;
                var shift = 0.0;

                foreach (var p in deviceProfile)
                {
                    var isJunction = p.DeviceId is null && p.Label == WrgJunctionLabel;
                    if (isJunction && ++junctions == 2 && wrgDrop > 0.0)
                    {
                        shift = -wrgDrop;
                        res.Add(p with { SchemaX = idx++, P_Pa = p.P_Pa + offset + shift, dP_Pa = -wrgDrop });
                        continue;
                    }

                    res.Add(p with { SchemaX = idx++, P_Pa = p.P_Pa + offset + shift });
                }

                // Kein Nahtpunkt im Profil (unidirektionale Anlage): WRG-Verlust am Ende ausweisen
                if (junctions < 2 && wrgDrop > 0.0)
                    res.Add(new PressurePoint("WRG", null, idx++, res[^1].P_Pa - wrgDrop, -wrgDrop, false, true));
            }
            else
            {
                res.Add(new PressurePoint("IN", null, idx++, offset, 0.0, false, true));
                res.Add(new PressurePoint("OUT", null, idx++, offset - wrgDrop, -wrgDrop, false, true));
            }
        }

        if (isSupply)
        {
            // Zuluft folgt der Flussrichtung: Gerät (AUL→ZUL) zuerst, dann Netz.
            AddDeviceSection(0.0);
            var pStart = res[^1].P_Pa;

            // Übergangspunkt (Trennlinie Gerät / Leitungsnetz im Plot)
            res.Add(new PressurePoint("Übergang Gerät → Leitung", null, idx++, pStart, 0.0, false, true));

            foreach (var p in ductProfile)
            {
                if (p.Label == "IN") continue;
                res.Add(p with { SchemaX = idx++, P_Pa = pStart + p.P_Pa });
            }
        }
        else
        {
            // Abluft folgt der Flussrichtung: erst Leitungsnetz (Raum → Gerät,
            // Saugseite), dann Gerät (ABL→FOL) — nicht umgekehrt.
            foreach (var p in ductProfile)
            {
                if (p.Label == "OUT") continue;
                res.Add(p with { SchemaX = idx++ });
            }

            var pNet = res.Count > 0 ? res[^1].P_Pa : 0.0;
            res.Add(new PressurePoint("Übergang Leitung → Gerät", null, idx++, pNet, 0.0, false, true));

            var insertAt = res.Count;
            AddDeviceSection(pNet);
            // Geräteabschnitt beginnt mit "IN" (Duplikat der Nahtstelle) — entfernen
            if (insertAt < res.Count && res[insertAt].Label == "IN")
            {
                res.RemoveAt(insertAt);
                for (int i = insertAt; i < res.Count; i++)
                    res[i] = res[i] with { SchemaX = res[i].SchemaX - 1 };
                idx--;
            }
        }

        ApplyFanPressureRise(res);
        return res;
    }

    /// <summary>
    /// Physikalisch korrekter Druckverlauf im Auslegungspunkt: Der Ventilator
    /// deckt exakt die Gesamtverluste des Strangs. Vor dem Ventilator liegt
    /// der Strang im Unterdruck, am Ventilator springt der Druck um die
    /// Gesamtdruckerhöhung nach oben, danach baut sich der Überdruck bis
    /// p = 0 am Austritt ab.
    /// </summary>
    private static void ApplyFanPressureRise(List<PressurePoint> res)
    {
        if (res.Count == 0) return;

        int fanIdx = -1;
        for (int i = 0; i < res.Count; i++)
            if (res[i].IsFan && res[i].IsActive) { fanIdx = i; break; }
        if (fanIdx < 0) return; // kein aktiver Ventilator → reine Verlustkurve

        var rise = -res[^1].P_Pa; // Austritt auf p₀ = 0 normieren
        if (Math.Abs(rise) < 1e-9) return;

        for (int i = fanIdx; i < res.Count; i++)
            res[i] = res[i] with { P_Pa = res[i].P_Pa + rise };

        // Am Ventilator-Punkt die tatsächliche Druckerhöhung ausweisen (Tooltip)
        res[fanIdx] = res[fanIdx] with { dP_Pa = res[fanIdx].dP_Pa + rise };
    }
}
