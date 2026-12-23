using CommunityToolkit.Mvvm.ComponentModel;
using System.ComponentModel;
using System.Globalization;

namespace Lueftungstool.Wpf.ViewModels;


public partial class NutzungsdatenRowViewModel : ObservableObject, IDataErrorInfo
{
    [ObservableProperty] private string? nutzung;

    // qV,e,P / qV,e (Excel-Notation)
    [ObservableProperty] private string? vdotProPerson_m3h;      // qV,e,P [m³/h]
    [ObservableProperty] private string? vdotProFlaeche_m3hm2;   // qV,e   [m³/(m²·h)]

    // Komfort / Klima (optional – bleibt wie bisher)
    [ObservableProperty] private string? tSoll_C;                // [°C]
    [ObservableProperty] private string? rhSoll_pct;             // [%]
                                                                 // Zusatzfelder (werden in RoomsViewModel abgefragt)
    [ObservableProperty] private string? lAsoll_dBA;     // [dB(A)]
    [ObservableProperty] private string? qintSens_Wm2;   // [W/m²]
    [ObservableProperty] private string? qintLat_Wm2;    // [W/m²]
    [ObservableProperty] private string? qpersSens_Wp;   // [W/Pers]
    [ObservableProperty] private string? qpersLat_Wp;    // [W/Pers]

    // NEU: Schall + Lasten + ΔT
    [ObservableProperty] private string? lh_dB;                  // LH [dB(A)]
    [ObservableProperty] private string? phiInt_Wm2;             // Φint [W/m²]
    [ObservableProperty] private string? gInt_ghm2;              // gint [g/(h·m²)]
    [ObservableProperty] private string? phiP_Wp;                // ΦP [W/Pers]
    [ObservableProperty] private string? gP_ghp;                 // gP [g/h·Pers]
    [ObservableProperty] private string? deltaT_SupIda_K;         // ΔT(SUP–IDA) [K]

    [ObservableProperty] private string? bemerkung;

    public NutzungsdatenRowViewModel()
    {
        Nutzung = "";
        VdotProPerson_m3h = "";
        VdotProFlaeche_m3hm2 = "";
        TSoll_C = "";
        RhSoll_pct = "";

        Lh_dB = "";
        PhiInt_Wm2 = "";
        GInt_ghm2 = "";
        PhiP_Wp = "";
        GP_ghp = "";
        DeltaT_SupIda_K = "";

        Bemerkung = "";
        LAsoll_dBA = "";
        QintSens_Wm2 = "";
        QintLat_Wm2 = "";
        QpersSens_Wp = "";
        QpersLat_Wp = "";

    }

    // IDataErrorInfo
    public string Error => string.Empty;

    public string this[string columnName]
    {
        get
        {
            // Nutzung nur dann verlangen, wenn sonst irgendwas ausgefüllt ist
            if (columnName == nameof(Nutzung))
            {
                if (string.IsNullOrWhiteSpace(Nutzung) && HasAnyOtherInput())
                    return "Nutzung fehlt.";
                return "";
            }

            if (columnName == nameof(VdotProPerson_m3h))
                return ValidateNonNegativeNumber(VdotProPerson_m3h);

            if (columnName == nameof(VdotProFlaeche_m3hm2))
                return ValidateNonNegativeNumber(VdotProFlaeche_m3hm2);

            if (columnName == nameof(TSoll_C))
                return ValidateNumber(TSoll_C); // negativ erlaubt

            if (columnName == nameof(RhSoll_pct))
                return ValidateRh(RhSoll_pct);

            return "";
        }
    }

    /// <summary>Gibt an, ob irgendein Eingabefeld (ausser Nutzung) befüllt ist.</summary>
    public bool HasAnyInput() => HasAnyOtherInput();

    private bool HasAnyOtherInput()
    {
        return !string.IsNullOrWhiteSpace(VdotProPerson_m3h)
            || !string.IsNullOrWhiteSpace(VdotProFlaeche_m3hm2)
            || !string.IsNullOrWhiteSpace(TSoll_C)
            || !string.IsNullOrWhiteSpace(RhSoll_pct)
            || !string.IsNullOrWhiteSpace(Bemerkung);
    }

    private static string ValidateNumber(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        return TryParseDoubleFlexible(text, out _)
            ? ""
            : "Zahl erwartet.";
    }

    private static string ValidateNonNegativeNumber(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        if (!TryParseDoubleFlexible(text, out var v)) return "Zahl erwartet.";
        return v < 0 ? "Wert muss ≥ 0 sein." : "";
    }

    private static string ValidateRh(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        if (!TryParseDoubleFlexible(text, out var v)) return "Zahl erwartet.";
        if (v < 0 || v > 100) return "r.F. muss zwischen 0 und 100 liegen.";
        return "";
    }

    // akzeptiert Komma/Punkt unabhängig von Culture
    private static bool TryParseDoubleFlexible(string? text, out double value)
    {
        value = 0;
        if (string.IsNullOrWhiteSpace(text)) return false;

        var s = text.Trim();

        if (double.TryParse(s, NumberStyles.Float, CultureInfo.CurrentCulture, out value))
            return true;

        if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
            return true;

        // Fallback: Komma als Dezimalpunkt interpretieren
        s = s.Replace(',', '.');
        return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }
}
