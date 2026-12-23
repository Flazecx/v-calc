using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Media;

namespace Lueftungstool.Wpf.ViewModels;

/// <summary>
/// ViewModel for the "Thermische Behaglichkeit" tab.
/// Holds all input fields, triggers recalculation, and exposes results for binding.
/// No calculation logic is placed here – all formulas live in <see cref="ThermalComfortCalculator"/>.
/// </summary>
public partial class ThermalComfortViewModel : ObservableObject
{
    // ── Sommerfall ───────────────────────────────────────────────────────────
    [ObservableProperty] private string tA_Sommer = "26";
    [ObservableProperty] private string tR_Sommer = "26";
    [ObservableProperty] private string vA_Sommer = "0.15";
    [ObservableProperty] private string pV_Sommer = "1200";
    [ObservableProperty] private string metabol_Sommer = "126"; // 1.2 met bei 1.8 m², sitzende Tätigkeit
    [ObservableProperty] private string w_Sommer = "0";
    [ObservableProperty] private string a_Sommer = "1.8";
    [ObservableProperty] private string r_Sommer = "0.078";   // 0.5 clo, leichte Sommerkleidung

    [ObservableProperty] private string thetaP_Sommer = "34";
    [ObservableProperty] private string thetaAL_Sommer = "26";
    [ObservableProperty] private string vaL_Sommer = "0.20";
    [ObservableProperty] private string tu_Sommer = "40";
    [ObservableProperty] private string deltaT_Sommer = "2";
    [ObservableProperty] private string thetaF_Sommer = "24";
    [ObservableProperty] private string deltaThetaRC_Sommer = "5";
    [ObservableProperty] private string deltaThetaRW_Sommer = "5";
    [ObservableProperty] private bool isWarmCeiling_Sommer = false;
    [ObservableProperty] private bool isWarmWall_Sommer = false;

    // ── Winterfall ───────────────────────────────────────────────────────────
    [ObservableProperty] private string tA_Winter = "20";
    [ObservableProperty] private string tR_Winter = "20";
    [ObservableProperty] private string vA_Winter = "0.10";
    [ObservableProperty] private string pV_Winter = "600";
    [ObservableProperty] private string metabol_Winter = "126"; // 1.2 met bei 1.8 m², sitzende Tätigkeit
    [ObservableProperty] private string w_Winter = "0";
    [ObservableProperty] private string a_Winter = "1.8";
    [ObservableProperty] private string r_Winter = "0.155";   // 1.0 clo, Winterkleidung für Innenräume

    [ObservableProperty] private string thetaP_Winter = "34";
    [ObservableProperty] private string thetaAL_Winter = "20";
    [ObservableProperty] private string vaL_Winter = "0.15";
    [ObservableProperty] private string tu_Winter = "40";
    [ObservableProperty] private string deltaT_Winter = "3";
    [ObservableProperty] private string thetaF_Winter = "21";
    [ObservableProperty] private string deltaThetaRC_Winter = "5";
    [ObservableProperty] private string deltaThetaRW_Winter = "5";
    [ObservableProperty] private bool isWarmCeiling_Winter = false;
    [ObservableProperty] private bool isWarmWall_Winter = false;

    // ── Eigene Grenzwerte ─────────────────────────────────────────────────
    private readonly Func<ThermalComfortLimits> _grenzwerte;

    /// <summary>Welche eigenen Grenzwerte gelten, als Text für den Kopf des Reiters.</summary>
    [ObservableProperty] private string grenzwerteText = "";

    // ── Ergebnisse Sommer ────────────────────────────────────────────────────
    [ObservableProperty] private string pmv_Sommer = "—";
    [ObservableProperty] private string pmvText_Sommer = "—";
    [ObservableProperty] private string ppd_Sommer = "—";
    [ObservableProperty] private string urteilPmv_Sommer = "—";
    [ObservableProperty] private string urteilPpd_Sommer = "—";
    [ObservableProperty] private string tclo_Sommer = "—";
    [ObservableProperty] private string dr_Sommer = "—";
    [ObservableProperty] private string pdTG_Sommer = "—";
    [ObservableProperty] private string pdFloor_Sommer = "—";
    [ObservableProperty] private string pdCeiling_Sommer = "—";
    [ObservableProperty] private string pdWall_Sommer = "—";
    [ObservableProperty] private string urteilDR_Sommer = "—";
    [ObservableProperty] private string urteilTG_Sommer = "—";
    [ObservableProperty] private string urteilFloor_Sommer = "—";
    [ObservableProperty] private string urteilCeiling_Sommer = "—";
    [ObservableProperty] private string urteilWall_Sommer = "—";
    [ObservableProperty] private string urteilGesamt_Sommer = "—";
    [ObservableProperty] private string summaryTextSommer = "";
    [ObservableProperty] private Brush summaryColorSommer = Brushes.Gray;

    // ── Ergebnisse Winter ────────────────────────────────────────────────────
    [ObservableProperty] private string pmv_Winter = "—";
    [ObservableProperty] private string pmvText_Winter = "—";
    [ObservableProperty] private string ppd_Winter = "—";
    [ObservableProperty] private string urteilPmv_Winter = "—";
    [ObservableProperty] private string urteilPpd_Winter = "—";
    [ObservableProperty] private string tclo_Winter = "—";
    [ObservableProperty] private string dr_Winter = "—";
    [ObservableProperty] private string pdTG_Winter = "—";
    [ObservableProperty] private string pdFloor_Winter = "—";
    [ObservableProperty] private string pdCeiling_Winter = "—";
    [ObservableProperty] private string pdWall_Winter = "—";
    [ObservableProperty] private string urteilDR_Winter = "—";
    [ObservableProperty] private string urteilTG_Winter = "—";
    [ObservableProperty] private string urteilFloor_Winter = "—";
    [ObservableProperty] private string urteilCeiling_Winter = "—";
    [ObservableProperty] private string urteilWall_Winter = "—";
    [ObservableProperty] private string urteilGesamt_Winter = "—";
    [ObservableProperty] private string summaryTextWinter = "";
    [ObservableProperty] private Brush summaryColorWinter = Brushes.Gray;

    // ── Fehler ───────────────────────────────────────────────────────────────
    [ObservableProperty] private string errorText = "";

    /// <param name="grenzwerte">
    /// Liefert die eigenen Grenzwerte; ohne Angabe die auf diesem Rechner hinterlegten
    /// (<see cref="EigeneVorgaben"/>).
    /// </param>
    public ThermalComfortViewModel(Func<ThermalComfortLimits>? grenzwerte = null)
    {
        _grenzwerte = grenzwerte ?? (() => EigeneVorgaben.Behaglichkeit);
        Recalculate();
    }

    // ── Eingaben speichern, laden, zurücksetzen ─────────────────────────

    /// <summary>Alle Eingabefelder beider Fälle (Texte und Schalter), wie sie in der Projektdatei stehen.</summary>
    internal static readonly string[] Eingabefelder =
    {
        nameof(TA_Sommer), nameof(TR_Sommer), nameof(VA_Sommer), nameof(PV_Sommer), nameof(Metabol_Sommer),
        nameof(W_Sommer), nameof(A_Sommer), nameof(R_Sommer), nameof(ThetaP_Sommer), nameof(ThetaAL_Sommer),
        nameof(VaL_Sommer), nameof(Tu_Sommer), nameof(DeltaT_Sommer), nameof(ThetaF_Sommer),
        nameof(DeltaThetaRC_Sommer), nameof(DeltaThetaRW_Sommer), nameof(IsWarmCeiling_Sommer), nameof(IsWarmWall_Sommer),
        nameof(TA_Winter), nameof(TR_Winter), nameof(VA_Winter), nameof(PV_Winter), nameof(Metabol_Winter),
        nameof(W_Winter), nameof(A_Winter), nameof(R_Winter), nameof(ThetaP_Winter), nameof(ThetaAL_Winter),
        nameof(VaL_Winter), nameof(Tu_Winter), nameof(DeltaT_Winter), nameof(ThetaF_Winter),
        nameof(DeltaThetaRC_Winter), nameof(DeltaThetaRW_Winter), nameof(IsWarmCeiling_Winter), nameof(IsWarmWall_Winter),
    };

    /// <summary>Eingaben für die Projektdatei: Feldname → Text; Schalter als "1" / "0".</summary>
    public Dictionary<string, string> EingabenFuerDatei()
    {
        var werte = new Dictionary<string, string>();
        foreach (var name in Eingabefelder)
        {
            var wert = typeof(ThermalComfortViewModel).GetProperty(name)!.GetValue(this);
            werte[name] = wert is bool b ? (b ? "1" : "0") : wert as string ?? "";
        }
        return werte;
    }

    /// <summary>
    /// Übernimmt die Eingaben einer Projektdatei und rechnet neu. Felder, die die Datei nicht nennt,
    /// erhalten den Startwert; ohne Angabe (null) gelten überall die Startwerte.
    /// </summary>
    public void EingabenAusDatei(IReadOnlyDictionary<string, string>? werte)
    {
        var start = new ThermalComfortViewModel(_grenzwerte);
        foreach (var name in Eingabefelder)
        {
            var feld = typeof(ThermalComfortViewModel).GetProperty(name)!;
            var wert = feld.GetValue(start);
            if (werte is not null && werte.TryGetValue(name, out var text) && text is not null)
                wert = feld.PropertyType == typeof(bool) ? text == "1" : text;
            feld.SetValue(this, wert);
        }

        Recalculate();
    }

    /// <summary>Setzt alle Eingaben auf die Startwerte eines neuen Projekts.</summary>
    public void SetzeStartwerte() => EingabenAusDatei(null);

    [RelayCommand]
    public void Recalculate()
    {
        ErrorText = "";

        var inpS = BuildInput(
            TA_Sommer, TR_Sommer, VA_Sommer, PV_Sommer, Metabol_Sommer, W_Sommer, A_Sommer, R_Sommer,
            ThetaP_Sommer, ThetaAL_Sommer, VaL_Sommer, Tu_Sommer, DeltaT_Sommer, ThetaF_Sommer,
            DeltaThetaRC_Sommer, DeltaThetaRW_Sommer, IsWarmCeiling_Sommer, IsWarmWall_Sommer);

        var inpW = BuildInput(
            TA_Winter, TR_Winter, VA_Winter, PV_Winter, Metabol_Winter, W_Winter, A_Winter, R_Winter,
            ThetaP_Winter, ThetaAL_Winter, VaL_Winter, Tu_Winter, DeltaT_Winter, ThetaF_Winter,
            DeltaThetaRC_Winter, DeltaThetaRW_Winter, IsWarmCeiling_Winter, IsWarmWall_Winter);

        if (inpS == null || inpW == null)
        {
            ErrorText = "Bitte alle Felder mit gültigen Zahlenwerten füllen.";
            return;
        }

        var grenzen = _grenzwerte();
        GrenzwerteText = BeschreibeGrenzwerte(grenzen);

        var resS = ThermalComfortCalculator.Calculate(inpS, grenzen);
        var resW = ThermalComfortCalculator.Calculate(inpW, grenzen);

        ApplyResults(resS, "Sommer");
        ApplyResults(resW, "Winter");
    }

    private void ApplyResults(ThermalComfortResult res, string season)
    {
        if (season == "Sommer")
        {
            if (!res.IsValid) { ErrorText += $"Sommer: {res.ErrorMessage} "; return; }
            Pmv_Sommer      = Fmt(res.PMV);
            PmvText_Sommer  = res.PmvText;
            Ppd_Sommer      = $"{Fmt(res.PPD)} %";
            UrteilPmv_Sommer = Label(res.UrteilPmv);
            UrteilPpd_Sommer = Label(res.UrteilPpd);
            Tclo_Sommer     = $"{Fmt(res.Tclo)} °C";
            Dr_Sommer       = $"{Fmt(res.DR)} %";
            PdTG_Sommer     = $"{Fmt(res.PD_TempGradient)} %";
            PdFloor_Sommer  = $"{Fmt(res.PD_Floor)} %";
            PdCeiling_Sommer= $"{Fmt(res.PD_Ceiling)} %";
            PdWall_Sommer   = $"{Fmt(res.PD_Wall)} %";
            UrteilDR_Sommer = Label(res.UrteilDR);
            UrteilTG_Sommer = Label(res.UrteilTempGradient);
            UrteilFloor_Sommer = Label(res.UrteilFloor);
            UrteilCeiling_Sommer = Label(res.UrteilCeiling);
            UrteilWall_Sommer = Label(res.UrteilWall);
            UrteilGesamt_Sommer = Label(res.UrteilGesamt);
            (SummaryTextSommer, SummaryColorSommer) = SummaryInfo(res);
        }
        else
        {
            if (!res.IsValid) { ErrorText += $"Winter: {res.ErrorMessage} "; return; }
            Pmv_Winter      = Fmt(res.PMV);
            PmvText_Winter  = res.PmvText;
            Ppd_Winter      = $"{Fmt(res.PPD)} %";
            UrteilPmv_Winter = Label(res.UrteilPmv);
            UrteilPpd_Winter = Label(res.UrteilPpd);
            Tclo_Winter     = $"{Fmt(res.Tclo)} °C";
            Dr_Winter       = $"{Fmt(res.DR)} %";
            PdTG_Winter     = $"{Fmt(res.PD_TempGradient)} %";
            PdFloor_Winter  = $"{Fmt(res.PD_Floor)} %";
            PdCeiling_Winter= $"{Fmt(res.PD_Ceiling)} %";
            PdWall_Winter   = $"{Fmt(res.PD_Wall)} %";
            UrteilDR_Winter = Label(res.UrteilDR);
            UrteilTG_Winter = Label(res.UrteilTempGradient);
            UrteilFloor_Winter = Label(res.UrteilFloor);
            UrteilCeiling_Winter = Label(res.UrteilCeiling);
            UrteilWall_Winter = Label(res.UrteilWall);
            UrteilGesamt_Winter = Label(res.UrteilGesamt);
            (SummaryTextWinter, SummaryColorWinter) = SummaryInfo(res);
        }
    }

    private static readonly Brush BrushOk  = MakeFrozenBrush(34, 139, 34);
    private static readonly Brush BrushBad = MakeFrozenBrush(200, 30, 30);
    private static readonly Brush BrushNeutral = MakeFrozenBrush(110, 110, 110);

    private static Brush MakeFrozenBrush(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    /// <summary>Zusammenfassung eines Falls: gegen die eigenen Grenzwerte, nie gegen eingebaute.</summary>
    private static (string text, Brush color) SummaryInfo(ThermalComfortResult res)
    {
        var ohne = res.Urteile.Count(u => u.Urteil == ComfortVerdict.KeinGrenzwert);
        var zusatz = ohne > 0 ? $" ({ohne} Kenngrösse(n) ohne Grenzwert)" : "";

        return res.UrteilGesamt switch
        {
            ComfortVerdict.Ueberschritten => (
                "✗ Eigene Grenzwerte überschritten: "
                + string.Join(", ", res.Urteile.Where(u => u.Urteil == ComfortVerdict.Ueberschritten).Select(u => u.Name)),
                BrushBad),
            ComfortVerdict.Eingehalten => ($"✓ Eigene Grenzwerte eingehalten{zusatz}", BrushOk),
            _ => ("Keine eigenen Grenzwerte hinterlegt – die Werte werden berechnet, aber nicht bewertet.", BrushNeutral),
        };
    }

    private static string Label(ComfortVerdict urteil) => urteil switch
    {
        ComfortVerdict.Eingehalten => "✓ eingehalten",
        ComfortVerdict.Ueberschritten => "✗ überschritten",
        _ => "–"
    };

    /// <summary>Nennt die hinterlegten Grenzwerte; ohne Grenzwerte den Weg, sie einzutragen.</summary>
    private static string BeschreibeGrenzwerte(ThermalComfortLimits g)
    {
        if (!g.HatGrenzwerte)
            return "Keine eigenen Grenzwerte hinterlegt. Unter «Daten → Eigene Vorgaben…» eintragen, "
                 + "dann werden die Ergebnisse damit verglichen.";

        var teile = new System.Collections.Generic.List<string>();
        if (g.PmvAbsMax > 0) teile.Add($"|PMV| ≤ {Zahl(g.PmvAbsMax.Value)}");
        if (g.PpdMax_Pct > 0) teile.Add($"PPD ≤ {Zahl(g.PpdMax_Pct.Value)} %");
        if (g.DrMax_Pct > 0) teile.Add($"Zugluft ≤ {Zahl(g.DrMax_Pct.Value)} %");
        if (g.PdTempGradientMax_Pct > 0) teile.Add($"Temperaturgradient ≤ {Zahl(g.PdTempGradientMax_Pct.Value)} %");
        if (g.PdFloorMax_Pct > 0) teile.Add($"Fussboden ≤ {Zahl(g.PdFloorMax_Pct.Value)} %");
        if (g.PdRadiantMax_Pct > 0) teile.Add($"Strahlungsasymmetrie ≤ {Zahl(g.PdRadiantMax_Pct.Value)} %");
        return "Eigene Grenzwerte: " + string.Join(" · ", teile);
    }

    private static string Zahl(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);

    private static string Fmt(double v) => v.ToString("F2", CultureInfo.InvariantCulture);

    /// <summary>Parses all text inputs and constructs a <see cref="ThermalComfortInput"/>; returns null if any parse fails.</summary>
    private static ThermalComfortInput? BuildInput(
        string ta, string tr, string va, string pv, string m, string w, string a, string r,
        string thetaP, string thetaAL, string vaL, string tu, string deltaT, string thetaF,
        string drc, string drw, bool warmCeiling, bool warmWall)
    {
        if (!P(ta, out double dTa) || !P(tr, out double dTr) || !P(va, out double dVa)
         || !P(pv, out double dPv) || !P(m, out double dM)   || !P(w, out double dW)
         || !P(a, out double dA)   || !P(r, out double dR)
         || !P(thetaP, out double dTP) || !P(thetaAL, out double dTAL) || !P(vaL, out double dVaL)
         || !P(tu, out double dTu)    || !P(deltaT, out double dDT) || !P(thetaF, out double dTF)
         || !P(drc, out double dDRC)  || !P(drw, out double dDRW))
            return null;

        if (dA <= 0) return null;

        return new ThermalComfortInput
        {
            Ta = dTa, Tr = dTr, Va = dVa, Pv = dPv,
            M = dM, W = dW, A = dA, R = dR,
            ThetaP = dTP, ThetaAL = dTAL, VaL = dVaL, Tu = dTu,
            DeltaT = dDT, ThetaF = dTF,
            DeltaThetaR_Ceiling = dDRC, DeltaThetaR_Wall = dDRW,
            IsWarmCeiling = warmCeiling, IsWarmWall = warmWall
        };
    }

    private static bool P(string? text, out double value)
    {
        value = 0;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var s = text.Trim().Replace(',', '.');
        return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }
}
