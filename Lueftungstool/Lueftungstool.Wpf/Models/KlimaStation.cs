using CommunityToolkit.Mvvm.ComponentModel;
using Lueftungstool.Core.Parsing;
using Lueftungstool.Wpf.Persistence;
using System.Globalization;

namespace Lueftungstool.Wpf.Models;

/// <summary>
/// Eine Zeile der eigenen Klimadaten: Standort mit Auslegungswerten der Aussenluft für
/// Sommer und Winter. Die Werte trägt der Anwender selbst ein. Zahlen werden als Text
/// geführt, damit Komma und Punkt als Dezimalzeichen gelten und Felder leer bleiben dürfen.
/// </summary>
public partial class KlimaStation : ObservableObject
{
    [ObservableProperty] private string land = "";
    [ObservableProperty] private string name = "";
    [ObservableProperty] private string hoeheM = "";
    [ObservableProperty] private string tempSommer = "";
    [ObservableProperty] private string feuchteSommer = "";
    [ObservableProperty] private string tempWinter = "";
    [ObservableProperty] private string feuchteWinter = "";
    [ObservableProperty] private string heizgradtage = "";
    [ObservableProperty] private string quelle = "";

    public double? HoeheM_Wert => Parse.DoubleOrNull(HoeheM);
    public double? TempSommer_Wert => Parse.DoubleOrNull(TempSommer);
    public double? FeuchteSommer_Wert => Parse.DoubleOrNull(FeuchteSommer);
    public double? TempWinter_Wert => Parse.DoubleOrNull(TempWinter);
    public double? FeuchteWinter_Wert => Parse.DoubleOrNull(FeuchteWinter);
    public double? Heizgradtage_Wert => Parse.DoubleOrNull(Heizgradtage);

    /// <summary>Anzeigename für das Projekt, z. B. «Bern (CH)».</summary>
    public string Anzeigename
        => string.IsNullOrWhiteSpace(Land) ? Name.Trim() : $"{Name.Trim()} ({Land.Trim()})";

    /// <summary>Zeile ohne jede Angabe; solche Zeilen werden nicht gespeichert.</summary>
    public bool IstLeer
        => string.IsNullOrWhiteSpace(Land) && string.IsNullOrWhiteSpace(Name)
           && string.IsNullOrWhiteSpace(HoeheM)
           && string.IsNullOrWhiteSpace(TempSommer) && string.IsNullOrWhiteSpace(FeuchteSommer)
           && string.IsNullOrWhiteSpace(TempWinter) && string.IsNullOrWhiteSpace(FeuchteWinter)
           && string.IsNullOrWhiteSpace(Heizgradtage) && string.IsNullOrWhiteSpace(Quelle);

    public static KlimaStation FromDto(KlimaStationDto dto) => new()
    {
        Land = dto.Land ?? "",
        Name = dto.Name ?? "",
        HoeheM = Text(dto.HoeheM),
        TempSommer = Text(dto.TempSommer_C),
        FeuchteSommer = Text(dto.FeuchteSommer_Pct),
        TempWinter = Text(dto.TempWinter_C),
        FeuchteWinter = Text(dto.FeuchteWinter_Pct),
        Heizgradtage = Text(dto.Heizgradtage_Kd),
        Quelle = dto.Quelle ?? "",
    };

    public KlimaStationDto ToDto() => new()
    {
        Land = Land.Trim(),
        Name = Name.Trim(),
        HoeheM = HoeheM_Wert,
        TempSommer_C = TempSommer_Wert,
        FeuchteSommer_Pct = FeuchteSommer_Wert,
        TempWinter_C = TempWinter_Wert,
        FeuchteWinter_Pct = FeuchteWinter_Wert,
        Heizgradtage_Kd = Heizgradtage_Wert,
        Quelle = string.IsNullOrWhiteSpace(Quelle) ? null : Quelle.Trim(),
    };

    private static string Text(double? value)
        => value is double v ? v.ToString("0.###", CultureInfo.InvariantCulture) : "";
}
