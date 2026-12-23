using CommunityToolkit.Mvvm.ComponentModel;
using System.Globalization;

namespace Lueftungstool.Wpf.ViewModels;

/// <summary>
/// Represents one row in the Personendaten (person activity data) library.
/// Contains activity name, sensible heat load, moisture load and clo value.
/// </summary>
public partial class PersonendatenRowViewModel : ObservableObject
{
    [ObservableProperty] private string? aktivitaet;
    [ObservableProperty] private string? waermelastSens_W;    // sensible Wärmelast [W/Pers]
    [ObservableProperty] private string? feuchtelast_gh;      // Feuchtelast [g/h·Pers]
    [ObservableProperty] private string? cloWert;             // Bekleidungswiderstand [clo]
    [ObservableProperty] private string? metabolisch_W;       // metabolische Rate M [W]
    [ObservableProperty] private string? bemerkung;

    public PersonendatenRowViewModel()
    {
        Aktivitaet = "";
        WaermelastSens_W = "";
        Feuchtelast_gh = "";
        CloWert = "";
        Metabolisch_W = "";
        Bemerkung = "";
    }

    public string Error => string.Empty;

    public string this[string columnName]
    {
        get
        {
            if (columnName == nameof(Aktivitaet))
            {
                if (string.IsNullOrWhiteSpace(Aktivitaet) && HasAnyOtherInput())
                    return "Aktivität fehlt.";
                return "";
            }
            if (columnName == nameof(WaermelastSens_W))
                return ValidateNonNegativeNumber(WaermelastSens_W);
            if (columnName == nameof(Feuchtelast_gh))
                return ValidateNonNegativeNumber(Feuchtelast_gh);
            if (columnName == nameof(CloWert))
                return ValidateNonNegativeNumber(CloWert);
            if (columnName == nameof(Metabolisch_W))
                return ValidateNonNegativeNumber(Metabolisch_W);
            return "";
        }
    }

    public bool HasAnyInput() => HasAnyOtherInput();

    private bool HasAnyOtherInput()
    {
        return !string.IsNullOrWhiteSpace(WaermelastSens_W)
            || !string.IsNullOrWhiteSpace(Feuchtelast_gh)
            || !string.IsNullOrWhiteSpace(CloWert)
            || !string.IsNullOrWhiteSpace(Metabolisch_W)
            || !string.IsNullOrWhiteSpace(Bemerkung);
    }

    private static string ValidateNonNegativeNumber(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        if (!TryParseDoubleFlexible(text, out var v)) return "Zahl erwartet.";
        return v < 0 ? "Wert muss ≥ 0 sein." : "";
    }

    private static bool TryParseDoubleFlexible(string? text, out double value)
    {
        value = 0;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var s = text.Trim();
        if (double.TryParse(s, NumberStyles.Float, CultureInfo.CurrentCulture, out value)) return true;
        if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out value)) return true;
        s = s.Replace(',', '.');
        return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }
}
