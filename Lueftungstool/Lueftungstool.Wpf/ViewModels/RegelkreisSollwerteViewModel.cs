using CommunityToolkit.Mvvm.ComponentModel;
using Lueftungstool.Wpf.Models;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;

namespace Lueftungstool.Wpf.ViewModels;

/// <summary>Eine Zeile im Betriebsart-Sollwert-Editor (ein Regelkreis).</summary>
public partial class RegelkreisSollwertRowVm : ObservableObject
{
    public string Key { get; init; } = "";
    public string Label { get; init; } = "";
    public string Einheit { get; init; } = "";
    public string DefaultText { get; init; } = "";

    // Leer = Default-Sollwert verwenden.
    [ObservableProperty] private string komfort = "";
    [ObservableProperty] private string reduziert = "";
    [ObservableProperty] private string nacht = "";
}

/// <summary>
/// ViewModel des Dialogs „Regelkreis-Sollwerte je Betriebsart". Editiert pro Regelkreis die
/// Sollwerte für die setpoint-relevanten Betriebsarten Komfort / Reduziert / Nacht.
/// </summary>
public partial class RegelkreisSollwerteViewModel : ObservableObject
{
    public ObservableCollection<RegelkreisSollwertRowVm> Rows { get; } = new();

    public RegelkreisSollwerteViewModel(
        IReadOnlyList<Regelkreis> loops,
        IReadOnlyList<RegelkreisSollwertOverride> existing)
    {
        foreach (var loop in loops)
        {
            var ovr = existing.FirstOrDefault(o => o.Key == loop.Key);

            string Val(Betriebsart ba)
            {
                var w = ovr?.Werte.FirstOrDefault(x => x.Betriebsart == ba);
                return w != null ? w.Sollwert.ToString("0.#", CultureInfo.CurrentCulture) : "";
            }

            Rows.Add(new RegelkreisSollwertRowVm
            {
                Key = loop.Key,
                Label = loop.Label,
                Einheit = loop.SollwertEinheit,
                DefaultText = loop.DefaultSollwert.HasValue
                    ? $"{loop.DefaultSollwert.Value:0.#} {loop.SollwertEinheit}"
                    : "—",
                Komfort = Val(Betriebsart.Komfort),
                Reduziert = Val(Betriebsart.Reduziert),
                Nacht = Val(Betriebsart.Nacht),
            });
        }
    }

    /// <summary>Erzeugt die Override-Liste aus den eingegebenen Zellen (leere Zellen = kein Override).</summary>
    public List<RegelkreisSollwertOverride> BuildOverrides()
    {
        var result = new List<RegelkreisSollwertOverride>();

        foreach (var row in Rows)
        {
            var werte = new List<BetriebsartSollwert>();
            AddIfSet(werte, Betriebsart.Komfort, row.Komfort);
            AddIfSet(werte, Betriebsart.Reduziert, row.Reduziert);
            AddIfSet(werte, Betriebsart.Nacht, row.Nacht);

            if (werte.Count > 0)
                result.Add(new RegelkreisSollwertOverride { Key = row.Key, Werte = werte });
        }

        return result;
    }

    private static void AddIfSet(List<BetriebsartSollwert> werte, Betriebsart ba, string text)
    {
        if (TryParse(text, out var v))
            werte.Add(new BetriebsartSollwert { Betriebsart = ba, Sollwert = v });
    }

    private static bool TryParse(string? s, out double v)
    {
        v = 0;
        s = (s ?? "").Trim();
        if (s.Length == 0) return false;
        return double.TryParse(s.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out v);
    }
}
