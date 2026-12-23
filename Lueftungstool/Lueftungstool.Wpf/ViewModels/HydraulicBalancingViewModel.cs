using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lueftungstool.Core.PressureLoss;
using Lueftungstool.Core.Psychrometrics;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Text.RegularExpressions;

namespace Lueftungstool.Wpf.ViewModels;

/// <summary>
/// Ein Strang des Kanalnetzes: die Teilstrecken, die nur zu diesem Luftweg gehören. Mehrere
/// Stränge einer Luftseite liegen parallel zueinander.
/// </summary>
public partial class HydraulicStrangViewModel : ObservableObject
{
    [ObservableProperty] private string name = "Strang 1";

    /// <summary>
    /// Zeilennummern (#) der Teilstrecken aus der Druckverlusttabelle, einzeln oder als
    /// Bereich, z. B. «4, 6-9». Wird nachgeführt, wenn sich die Zeilennummern verschieben.
    /// </summary>
    [ObservableProperty] private string segmentNrsText = "";

    // Ergebnisse
    [ObservableProperty] private double dpTotalPa;
    [ObservableProperty] private double dpBalancePa;
    [ObservableProperty] private bool isMainStrang;

    // Bemessung der Drossel
    [ObservableProperty] private double requiredKv;
    [ObservableProperty] private double orificeDiameterMm;
    [ObservableProperty] private double requiredZeta;
    [ObservableProperty] private bool needsThrottling;

    /// <summary>
    /// Zeile, mit deren Luftmenge und Querschnitt die Drossel bemessen ist (0 = keine).
    /// Alle drei Kennwerte stammen aus dieser einen Zeile.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ThrottleRowText))]
    private int throttleRowNr;

    /// <summary>Anzeige der Bemessungszeile, leer ohne Drossel.</summary>
    public string ThrottleRowText => ThrottleRowNr > 0 ? $"#{ThrottleRowNr}" : "";

    /// <summary>Was an der Eingabe nicht verwertet werden konnte (leer = alles in Ordnung).</summary>
    [ObservableProperty] private string hinweis = "";
}

/// <summary>
/// Hydraulischer Abgleich der Luftseiten: Die Stränge einer Luftseite liegen parallel. Der
/// Strang mit dem höchsten Druckverlust (Indexstrang) bestimmt den Druck, den der Ventilator
/// aufbringen muss; die übrigen werden um die Differenz gedrosselt.
/// </summary>
public partial class HydraulicBalancingViewModel : ObservableObject
{
    private readonly DuctLossViewModel _ductLoss;

    /// <summary>Unter diesem Unterschied gilt ein Strang als abgeglichen (Pa).</summary>
    private const double DrosselSchwellePa = 1.0;

    private static readonly IReadOnlySet<DuctSegmentViewModel> Keine = new HashSet<DuctSegmentViewModel>();

    private IReadOnlySet<DuctSegmentViewModel> _parallelSupply = Keine;
    private IReadOnlySet<DuctSegmentViewModel> _parallelExhaust = Keine;
    private HydraulicStrangViewModel? _indexSupply;
    private HydraulicStrangViewModel? _indexExhaust;

    // Die Strangtexte werden gerade nachgeführt: keine Rechnung je geänderter Zeile
    private bool _nachfuehren;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RemoveSupplyStrangCommand))]
    private HydraulicStrangViewModel? selectedSupplyStrang;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RemoveExhaustStrangCommand))]
    private HydraulicStrangViewModel? selectedExhaustStrang;

    public ObservableCollection<HydraulicStrangViewModel> SupplyStraenge { get; } = new();
    public ObservableCollection<HydraulicStrangViewModel> ExhaustStraenge { get; } = new();

    public HydraulicBalancingViewModel(DuctLossViewModel ductLoss)
    {
        _ductLoss = ductLoss;

        // Die Stränge bestimmen, welche Zeilen im Gesamtdruck zählen – deshalb rechnet
        // jede Änderung an ihnen die Druckverlusttabelle neu (und diese die Stränge).
        SupplyStraenge.CollectionChanged += (_, e) => { HookStraenge(e); Recalc(); };
        ExhaustStraenge.CollectionChanged += (_, e) => { HookStraenge(e); Recalc(); };
    }

    private void HookStraenge(NotifyCollectionChangedEventArgs e)
    {
        if (e.OldItems is not null)
            foreach (HydraulicStrangViewModel s in e.OldItems)
                s.PropertyChanged -= StrangChanged;

        if (e.NewItems is not null)
            foreach (HydraulicStrangViewModel s in e.NewItems)
                s.PropertyChanged += StrangChanged;
    }

    private void StrangChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_nachfuehren) return;
        if (e.PropertyName == nameof(HydraulicStrangViewModel.SegmentNrsText))
            Recalc();
    }

    [RelayCommand]
    private void AddSupplyStrang()
    {
        var s = new HydraulicStrangViewModel { Name = $"Strang {SupplyStraenge.Count + 1}" };
        SupplyStraenge.Add(s);
        SelectedSupplyStrang = s;
    }

    [RelayCommand(CanExecute = nameof(CanRemoveSupplyStrang))]
    private void RemoveSupplyStrang()
    {
        if (SelectedSupplyStrang is null) return;
        SupplyStraenge.Remove(SelectedSupplyStrang);
        SelectedSupplyStrang = SupplyStraenge.LastOrDefault();
    }

    private bool CanRemoveSupplyStrang() => SelectedSupplyStrang is not null;

    [RelayCommand]
    private void AddExhaustStrang()
    {
        var s = new HydraulicStrangViewModel { Name = $"Strang {ExhaustStraenge.Count + 1}" };
        ExhaustStraenge.Add(s);
        SelectedExhaustStrang = s;
    }

    [RelayCommand(CanExecute = nameof(CanRemoveExhaustStrang))]
    private void RemoveExhaustStrang()
    {
        if (SelectedExhaustStrang is null) return;
        ExhaustStraenge.Remove(SelectedExhaustStrang);
        SelectedExhaustStrang = ExhaustStraenge.LastOrDefault();
    }

    private bool CanRemoveExhaustStrang() => SelectedExhaustStrang is not null;

    /// <summary>
    /// Rechnet Druckverlusttabelle und Abgleich neu. Der Gesamtdruck der Tabelle hängt von
    /// den Strängen ab, deshalb läuft die Rechnung immer über die Tabelle.
    /// </summary>
    public void Recalc() => _ductLoss.RecalcAll();

    /// <summary>
    /// Zeilen der Luftseite, die parallel zum Indexstrang liegen und deshalb im Gesamtdruck
    /// nicht zählen. Leer ohne Stränge oder mit nur einem Strang.
    /// </summary>
    internal IReadOnlySet<DuctSegmentViewModel> ParallelZeilen(bool isSupply)
        => isSupply ? _parallelSupply : _parallelExhaust;

    /// <summary>Strang mit dem höchsten Druckverlust der Luftseite; null ohne Stränge.</summary>
    internal HydraulicStrangViewModel? IndexStrang(bool isSupply)
        => isSupply ? _indexSupply : _indexExhaust;

    /// <summary>
    /// Rechnet die Stränge aus den Zeilenergebnissen der Druckverlusttabelle. Von der Tabelle
    /// aufgerufen, nachdem die Zeilen gerechnet sind und bevor sie den Gesamtdruck bildet.
    /// </summary>
    internal void RecalcStraenge()
    {
        // Dichte wie in der Druckverlustrechnung, aus der die Abgleichdrücke stammen
        var density = _ductLoss.AirDensityKgM3 > 0 ? _ductLoss.AirDensityKgM3 : PlantAir.StandardDensityKgM3;

        (_parallelSupply, _indexSupply) = RecalcSide(SupplyStraenge, _ductLoss.SupplySegments, density);
        (_parallelExhaust, _indexExhaust) = RecalcSide(ExhaustStraenge, _ductLoss.ExhaustSegments, density);
    }

    private static (IReadOnlySet<DuctSegmentViewModel> parallel, HydraulicStrangViewModel? index) RecalcSide(
        ObservableCollection<HydraulicStrangViewModel> straenge,
        ObservableCollection<DuctSegmentViewModel> segments,
        double density)
    {
        if (straenge.Count == 0) return (Keine, null);

        // 1) Zeilen je Strang, in der Reihenfolge der Tabelle
        var zeilen = new Dictionary<HydraulicStrangViewModel, List<DuctSegmentViewModel>>();
        foreach (var strang in straenge)
        {
            var (nrs, unverstanden) = ParseNrs(strang.SegmentNrsText);
            var vorhanden = segments.Where(s => nrs.Contains(s.Nr)).ToList();

            // Apparate der Anlage durchströmt die Luft jedes Strangs: Sie zählen für alle
            // gleich und gehören deshalb nicht zu einem einzelnen Strang.
            var apparate = vorhanden.Where(s => s.IsAutoFromSchema).Select(s => s.Nr).ToList();
            var eigene = vorhanden.Where(s => !s.IsAutoFromSchema).ToList();
            var fehlend = nrs.Except(vorhanden.Select(s => s.Nr)).OrderBy(n => n).ToList();

            zeilen[strang] = eigene;
            strang.DpTotalPa = eigene.Sum(s => s.DpTotalPa ?? 0.0);
            strang.Hinweis = BuildHinweis(strang.SegmentNrsText, eigene.Count, fehlend, apparate, unverstanden);
        }

        // 2) Indexstrang: der Strang mit dem höchsten Druckverlust
        var gueltig = straenge.Where(s => zeilen[s].Count > 0).ToList();
        var maxDp = gueltig.Count > 0 ? gueltig.Max(s => s.DpTotalPa) : 0.0;
        var index = maxDp > 0 ? gueltig.First(s => s.DpTotalPa >= maxDp) : null;
        var indexZeilen = index is null
            ? new HashSet<DuctSegmentViewModel>()
            : new HashSet<DuctSegmentViewModel>(zeilen[index]);

        // 3) Abgleich und Drossel je Strang
        foreach (var strang in straenge)
        {
            var eigene = zeilen[strang];
            strang.IsMainStrang = strang == index;
            strang.DpBalancePa = index is not null && eigene.Count > 0 ? maxDp - strang.DpTotalPa : 0.0;
            strang.NeedsThrottling = !strang.IsMainStrang && strang.DpBalancePa > DrosselSchwellePa;

            var ort = strang.NeedsThrottling ? DrosselZeile(eigene, indexZeilen) : null;
            if (ort is null)
            {
                if (strang.NeedsThrottling && strang.Hinweis.Length == 0)
                    strang.Hinweis = "Keine Kanalstrecke mit Luftmenge im Strang – Drossel nicht bemessen.";

                strang.ThrottleRowNr = 0;
                strang.RequiredKv = 0;
                strang.OrificeDiameterMm = 0;
                strang.RequiredZeta = 0;
                continue;
            }

            // Luftmenge, Querschnitt und Staudruck aus derselben Zeile – dort sitzt die Drossel
            strang.ThrottleRowNr = ort.Nr;
            strang.RequiredKv = ThrottleCalc.RequiredKv(strang.DpBalancePa, ort.VdotM3h, density);
            strang.OrificeDiameterMm =
                ThrottleCalc.OrificeDiameterM(strang.DpBalancePa, ort.VdotM3h, density, ort.AreaM2 ?? 0.0) * 1000.0;
            strang.RequiredZeta = ThrottleCalc.RequiredZeta(strang.DpBalancePa, ort.PdynPa ?? 0.0);
        }

        // 4) Zeilen der übrigen Stränge liegen parallel zum Indexstrang
        if (index is null || gueltig.Count < 2) return (Keine, index);

        var parallel = new HashSet<DuctSegmentViewModel>(
            gueltig.Where(s => s != index).SelectMany(s => zeilen[s]).Where(z => !indexZeilen.Contains(z)));
        return (parallel, index);
    }

    /// <summary>
    /// Die Zeile, in der die Drossel sitzt: der Beginn des Abzweigs, also die erste Kanalstrecke
    /// des Strangs, die nicht auch im Indexstrang liegt. Teilen sich beide alle Strecken, die
    /// Strecke mit der kleinsten Luftmenge.
    /// </summary>
    private static DuctSegmentViewModel? DrosselZeile(
        IReadOnlyList<DuctSegmentViewModel> strang, IReadOnlySet<DuctSegmentViewModel> indexZeilen)
    {
        static bool IstKanalstrecke(DuctSegmentViewModel s)
            => s.ItemType != DuctItemType.Geraet && s.VdotM3h > 0 && s.AreaM2 > 0 && s.PdynPa > 0;

        var kanal = strang.Where(IstKanalstrecke).ToList();
        return kanal.FirstOrDefault(s => !indexZeilen.Contains(s))
            ?? kanal.OrderBy(s => s.VdotM3h).FirstOrDefault();
    }

    private static string BuildHinweis(
        string text, int anzahl, IReadOnlyList<int> fehlend, IReadOnlyList<int> apparate, IReadOnlyList<string> unverstanden)
    {
        if (string.IsNullOrWhiteSpace(text)) return "Noch keine Teilstrecken eingetragen.";

        var teile = new List<string>();
        if (unverstanden.Count > 0)
            teile.Add($"Nicht verstanden: {string.Join(", ", unverstanden.Select(u => $"«{u}»"))}.");
        if (fehlend.Count > 0)
            teile.Add(fehlend.Count == 1
                ? $"Zeile {fehlend[0]} gibt es nicht."
                : $"Die Zeilen {FormatNrs(fehlend)} gibt es nicht.");
        if (apparate.Count > 0)
            teile.Add(apparate.Count == 1
                ? $"Zeile {apparate[0]} ist ein Apparat der Anlage – er zählt für alle Stränge und wird hier nicht mitgerechnet."
                : $"Die Zeilen {FormatNrs(apparate)} sind Apparate der Anlage – sie zählen für alle Stränge und werden hier nicht mitgerechnet.");
        if (anzahl == 0 && teile.Count == 0)
            teile.Add("Keine Teilstrecke gefunden.");

        return string.Join(" ", teile);
    }

    // ── Zeilennummern lesen und schreiben ────────────────────────────────────

    private static readonly Regex BereichStrich = new(@"\s*[-–]\s*", RegexOptions.Compiled);
    private const int MaxBereich = 2000;

    /// <summary>
    /// Liest die Zeilennummern eines Strangs in der eingegebenen Reihenfolge, ohne Doppelte.
    /// Erlaubt sind einzelne Nummern und Bereiche («4-9»), getrennt durch Komma, Strichpunkt
    /// oder Leerzeichen. Was sich nicht lesen lässt, wird zurückgemeldet statt verschwiegen.
    /// </summary>
    internal static (IReadOnlyList<int> nrs, IReadOnlyList<string> unverstanden) ParseNrs(string? text)
    {
        var nrs = new List<int>();
        var gesehen = new HashSet<int>();
        var unverstanden = new List<string>();
        if (string.IsNullOrWhiteSpace(text)) return (nrs, unverstanden);

        void Add(int nr)
        {
            if (gesehen.Add(nr)) nrs.Add(nr);
        }

        var normal = BereichStrich.Replace(text.Trim(), "-");
        foreach (var teil in normal.Split(new[] { ',', ';', ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries))
        {
            if (int.TryParse(teil, out var einzeln) && einzeln > 0)
            {
                Add(einzeln);
                continue;
            }

            var grenzen = teil.Split('-');
            if (grenzen.Length == 2
                && int.TryParse(grenzen[0], out var von) && int.TryParse(grenzen[1], out var bis)
                && von > 0 && bis >= von && bis - von <= MaxBereich)
            {
                for (var nr = von; nr <= bis; nr++) Add(nr);
                continue;
            }

            unverstanden.Add(teil);
        }

        return (nrs, unverstanden);
    }

    /// <summary>
    /// Schreibt Zeilennummern als Text; drei und mehr aufeinanderfolgende als Bereich
    /// («4-9»). Die Reihenfolge bleibt erhalten.
    /// </summary>
    internal static string FormatNrs(IReadOnlyList<int> nrs)
    {
        var teile = new List<string>();
        var i = 0;
        while (i < nrs.Count)
        {
            var j = i;
            while (j + 1 < nrs.Count && nrs[j + 1] == nrs[j] + 1) j++;

            if (j - i >= 2)
                teile.Add($"{nrs[i]}-{nrs[j]}");
            else
                for (var k = i; k <= j; k++) teile.Add(nrs[k].ToString());

            i = j + 1;
        }
        return string.Join(", ", teile);
    }

    /// <summary>
    /// Überträgt Zeilennummern auf eine neue Nummerierung: jede Nummer folgt ihrer Zeile.
    /// Nummern ohne Zeile (entfernt oder nie vorhanden) fallen weg – sonst träfe die Nummer
    /// später eine fremde Zeile. Unverändert, wenn sich nichts verschiebt.
    /// </summary>
    internal static string UebertrageNrs(string? text, IReadOnlyDictionary<int, int> neueNr)
    {
        var (alt, _) = ParseNrs(text);
        if (alt.Count == 0) return text ?? "";

        var neu = new List<int>();
        var gesehen = new HashSet<int>();
        foreach (var nr in alt)
            if (neueNr.TryGetValue(nr, out var ziel) && gesehen.Add(ziel))
                neu.Add(ziel);

        return neu.SequenceEqual(alt) ? text ?? "" : FormatNrs(neu);
    }

    /// <summary>
    /// Die Zeilen einer Luftseite haben neue Nummern bekommen oder es sind Zeilen entfallen:
    /// Die Stränge behalten ihre Teilstrecken, ihre Texte werden nachgeführt.
    /// </summary>
    /// <param name="neueNr">Bisherige Nummer jeder noch vorhandenen Zeile → ihre neue Nummer.</param>
    internal void ZeilenNeuNummeriert(bool isSupply, IReadOnlyDictionary<int, int> neueNr)
    {
        var straenge = isSupply ? SupplyStraenge : ExhaustStraenge;
        if (straenge.Count == 0) return;

        _nachfuehren = true;
        try
        {
            foreach (var strang in straenge)
            {
                var neu = UebertrageNrs(strang.SegmentNrsText, neueNr);
                if (!string.Equals(neu, strang.SegmentNrsText, StringComparison.Ordinal))
                    strang.SegmentNrsText = neu;
            }
        }
        finally
        {
            _nachfuehren = false;
        }
    }

    public void ResetToDefault()
    {
        SupplyStraenge.Clear();
        ExhaustStraenge.Clear();
    }
}
