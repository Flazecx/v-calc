using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lueftungstool.Core.Domain.Tender;
using Lueftungstool.Core.DuctNetwork;
using Lueftungstool.Core.Parsing;
using Lueftungstool.Core.PressureLoss;
using Lueftungstool.Wpf.Persistence;
using Lueftungstool.Wpf.Services;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;

namespace Lueftungstool.Wpf.ViewModels;

/// <summary>Eine Stufe der Richtgeschwindigkeit; Eingaben als Text, Komma oder Punkt.</summary>
public partial class RichtgeschwindigkeitRow : ObservableObject
{
    /// <summary>Obere Grenze des Volumenstroms in m³/h; leer = gilt für alles darüber.</summary>
    [ObservableProperty] private string bisVdot = "";

    /// <summary>Richtgeschwindigkeit in m/s.</summary>
    [ObservableProperty] private string vMax = "";

    public double? BisVdot_Wert => Parse.DoubleOrNull(BisVdot);
    public double? VMax_Wert => Parse.DoubleOrNull(VMax);

    public bool IstLeer => string.IsNullOrWhiteSpace(BisVdot) && string.IsNullOrWhiteSpace(VMax);
}

/// <summary>Luftraten einer Raumluft-Stufe; Eingaben als Text, Komma oder Punkt.</summary>
public partial class LuftrateRow : ObservableObject
{
    public LuftrateRow(int stufe) => Stufe = stufe;

    public int Stufe { get; }
    public string Bezeichnung => $"Stufe {Stufe}";

    /// <summary>Aussenluft je Person in m³/h.</summary>
    [ObservableProperty] private string jePerson = "";

    /// <summary>Aussenluft je Quadratmeter Raumfläche in m³/(h·m²).</summary>
    [ObservableProperty] private string jeFlaeche = "";
}

/// <summary>Titel eines BKP-Kapitels für die Ausschreibung.</summary>
public partial class BkpTitelRow : ObservableObject
{
    /// <summary>BKP-Nummer, wie sie an den Positionen steht.</summary>
    [ObservableProperty] private string code = "";

    [ObservableProperty] private string titel = "";

    public bool IstLeer => string.IsNullOrWhiteSpace(Code) && string.IsNullOrWhiteSpace(Titel);
}

/// <summary>
/// Eigene Vorgaben des Anwenders (Menü «Daten → Eigene Vorgaben»): Richtgeschwindigkeiten,
/// Luftraten je Raumluft-Stufe, Grenzwerte der Behaglichkeit, Richtwerte der
/// Wärmerückgewinnung und Rechenwerte für Formstücke und Leitungsnetz. Die Werte werden
/// einmal eingetragen und bleiben auf diesem Rechner
/// gespeichert (<see cref="VorgabenStore"/>).
/// </summary>
public partial class VorgabenViewModel : ObservableObject
{
    public ObservableCollection<RichtgeschwindigkeitRow> Richtgeschwindigkeiten { get; } = new();

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StufeEntfernenCommand))]
    private RichtgeschwindigkeitRow? selectedStufe;

    /// <summary>Die vier Raumluft-Stufen, immer alle vorhanden.</summary>
    public IReadOnlyList<LuftrateRow> Luftraten { get; } =
        new[] { new LuftrateRow(1), new LuftrateRow(2), new LuftrateRow(3), new LuftrateRow(4) };

    // Behaglichkeit: Obergrenzen, leer = kein Grenzwert
    [ObservableProperty] private string pmvBetragMax = "";
    [ObservableProperty] private string ppdMax = "";
    [ObservableProperty] private string zugluftMax = "";
    [ObservableProperty] private string temperaturgradientMax = "";
    [ObservableProperty] private string fussbodenMax = "";
    [ObservableProperty] private string strahlungsasymmetrieMax = "";

    // Wärmerückgewinnung: Richtwert der Rückwärmzahl in %, leer = kein Richtwert
    [ObservableProperty] private string wrgKreislaufverbund = "";
    [ObservableProperty] private string wrgUebrigeSysteme = "";

    // Formstücke und Leitungsnetz: leer = Startwert des Programms
    [ObservableProperty] private string zetaBogen90 = "";
    [ObservableProperty] private string zetaTAbzweig = "";
    [ObservableProperty] private string zetaTDurchgang = "";
    [ObservableProperty] private string auslassDp = "";
    [ObservableProperty] private string rMax = "";

    private static readonly DuctCalcOptions _startLeitungsnetz = new();

    /// <summary>Startwerte des Programms als Hinweis neben den Feldern.</summary>
    public string StartZetaBogen90 => StartText(_startLeitungsnetz.ZetaBogen90, "[–]");
    public string StartZetaTAbzweig => StartText(_startLeitungsnetz.ZetaTAbzweig, "[–]");
    public string StartZetaTDurchgang => StartText(_startLeitungsnetz.ZetaTDurchgang, "[–]");
    public string StartAuslassDp => StartText(_startLeitungsnetz.AuslassDpPa, "[Pa]");
    public string StartRMax => StartText(_startLeitungsnetz.MaxRPaPerM, "[Pa/m]");

    /// <summary>Titel der BKP-Kapitel für die Ausschreibung; frei änderbar.</summary>
    public ObservableCollection<BkpTitelRow> BkpTitel { get; } = new();

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(BkpTitelEntfernenCommand))]
    private BkpTitelRow? selectedBkpTitel;

    public VorgabenViewModel() => Laden();

    /// <summary>Liest die gespeicherten Vorgaben neu ein (verwirft ungespeicherte Änderungen).</summary>
    public void Laden() => Zeige(VorgabenStore.Load());

    private void Zeige(VorgabenDto dto)
    {
        Richtgeschwindigkeiten.Clear();
        if (dto.Richtgeschwindigkeiten is { } eigene)
        {
            foreach (var s in eigene)
                Richtgeschwindigkeiten.Add(new RichtgeschwindigkeitRow
                {
                    BisVdot = Text(s.BisVdot_m3h),
                    VMax = Text(s.VMax_mps),
                });
        }
        else
        {
            ZeigeStartwerte();
        }
        SelectedStufe = null;

        foreach (var zeile in Luftraten)
        {
            var r = dto.Luftraten?.FirstOrDefault(x => x.Stufe == zeile.Stufe);
            zeile.JePerson = Text(r?.JePerson_m3h);
            zeile.JeFlaeche = Text(r?.JeFlaeche_m3hm2);
        }

        var b = dto.Behaglichkeit ?? new();
        PmvBetragMax = Text(b.PmvBetragMax);
        PpdMax = Text(b.PpdMax_Pct);
        ZugluftMax = Text(b.ZugluftMax_Pct);
        TemperaturgradientMax = Text(b.TemperaturgradientMax_Pct);
        FussbodenMax = Text(b.FussbodenMax_Pct);
        StrahlungsasymmetrieMax = Text(b.StrahlungsasymmetrieMax_Pct);

        var w = dto.Wrg ?? new();
        WrgKreislaufverbund = Text(w.Kreislaufverbund_Pct);
        WrgUebrigeSysteme = Text(w.UebrigeSysteme_Pct);

        var l = dto.Leitungsnetz ?? new();
        ZetaBogen90 = Text(l.ZetaBogen90);
        ZetaTAbzweig = Text(l.ZetaTAbzweig);
        ZetaTDurchgang = Text(l.ZetaTDurchgang);
        AuslassDp = Text(l.AuslassDp_Pa);
        RMax = Text(l.RMax_PaProM);

        if (dto.BkpTitel is { } titel)
        {
            BkpTitel.Clear();
            foreach (var t in titel)
                BkpTitel.Add(new BkpTitelRow { Code = t.Code ?? "", Titel = t.Titel ?? "" });
        }
        else
        {
            ZeigeBkpVorschlag();
        }
        SelectedBkpTitel = null;
    }

    private void ZeigeStartwerte()
    {
        Richtgeschwindigkeiten.Clear();
        foreach (var s in DuctVelocityGuide.Startwerte)
            Richtgeschwindigkeiten.Add(new RichtgeschwindigkeitRow
            {
                BisVdot = double.IsInfinity(s.BisVdotM3h) ? "" : Text(s.BisVdotM3h),
                VMax = Text(s.VMaxMps),
            });
    }

    private void ZeigeBkpVorschlag()
    {
        BkpTitel.Clear();
        foreach (var (code, title) in TenderBkpTitles.Vorschlag)
            BkpTitel.Add(new BkpTitelRow { Code = code, Titel = title });
    }

    /// <summary>Die Eingaben als speicherbare Vorgaben.</summary>
    public VorgabenDto ToDto()
    {
        var stufen = Richtgeschwindigkeiten
            .Where(z => !z.IstLeer)
            .Select(z => new RichtgeschwindigkeitDto { BisVdot_m3h = Positiv(z.BisVdot_Wert), VMax_mps = Positiv(z.VMax_Wert) })
            .ToList();

        var bkp = BkpTitel
            .Where(z => !z.IstLeer)
            .Select(z => new BkpTitelDto { Code = z.Code.Trim(), Titel = z.Titel.Trim() })
            .ToList();

        return new VorgabenDto
        {
            // Unveränderte Startwerte nicht als eigene Werte festschreiben
            Richtgeschwindigkeiten = SindStartwerte(stufen) ? null : stufen,
            Luftraten = Luftraten
                .Select(z => new LuftrateDto
                {
                    Stufe = z.Stufe,
                    JePerson_m3h = Positiv(Parse.DoubleOrNull(z.JePerson)),
                    JeFlaeche_m3hm2 = Positiv(Parse.DoubleOrNull(z.JeFlaeche)),
                })
                .Where(r => r.JePerson_m3h is not null || r.JeFlaeche_m3hm2 is not null)
                .ToList(),
            Behaglichkeit = new BehaglichkeitsGrenzenDto
            {
                PmvBetragMax = Positiv(Parse.DoubleOrNull(PmvBetragMax)),
                PpdMax_Pct = Positiv(Parse.DoubleOrNull(PpdMax)),
                ZugluftMax_Pct = Positiv(Parse.DoubleOrNull(ZugluftMax)),
                TemperaturgradientMax_Pct = Positiv(Parse.DoubleOrNull(TemperaturgradientMax)),
                FussbodenMax_Pct = Positiv(Parse.DoubleOrNull(FussbodenMax)),
                StrahlungsasymmetrieMax_Pct = Positiv(Parse.DoubleOrNull(StrahlungsasymmetrieMax)),
            },
            Wrg = new WrgRichtwerteDto
            {
                Kreislaufverbund_Pct = Positiv(Parse.DoubleOrNull(WrgKreislaufverbund)),
                UebrigeSysteme_Pct = Positiv(Parse.DoubleOrNull(WrgUebrigeSysteme)),
            },
            // Null ist bei ζ und beim Auslass ein gültiger eigener Wert, nicht «leer»
            Leitungsnetz = new LeitungsnetzVorgabenDto
            {
                ZetaBogen90 = NichtNegativ(Parse.DoubleOrNull(ZetaBogen90)),
                ZetaTAbzweig = NichtNegativ(Parse.DoubleOrNull(ZetaTAbzweig)),
                ZetaTDurchgang = NichtNegativ(Parse.DoubleOrNull(ZetaTDurchgang)),
                AuslassDp_Pa = NichtNegativ(Parse.DoubleOrNull(AuslassDp)),
                RMax_PaProM = Positiv(Parse.DoubleOrNull(RMax)),
            },
            // Unveränderten Vorschlag nicht als eigene Titel festschreiben
            BkpTitel = IstBkpVorschlag(bkp) ? null : bkp,
        };
    }

    /// <summary>Speichert die Eingaben und setzt sie sofort in Kraft.</summary>
    public void Speichern()
    {
        var dto = ToDto();
        VorgabenStore.Save(dto);
        EigeneVorgaben.Anwenden(dto);
    }

    [RelayCommand]
    private void StufeHinzufuegen()
    {
        var neu = new RichtgeschwindigkeitRow();
        Richtgeschwindigkeiten.Add(neu);
        SelectedStufe = neu;
    }

    [RelayCommand(CanExecute = nameof(KannStufeEntfernen))]
    private void StufeEntfernen()
    {
        if (SelectedStufe is not { } s) return;

        var index = Richtgeschwindigkeiten.IndexOf(s);
        Richtgeschwindigkeiten.Remove(s);
        SelectedStufe = Richtgeschwindigkeiten.Count == 0
            ? null
            : Richtgeschwindigkeiten[System.Math.Min(index, Richtgeschwindigkeiten.Count - 1)];
    }

    private bool KannStufeEntfernen() => SelectedStufe is not null;

    /// <summary>Ersetzt die Stufen durch die Startwerte des Programms.</summary>
    [RelayCommand]
    private void StartwerteWiederherstellen()
    {
        ZeigeStartwerte();
        SelectedStufe = null;
    }

    [RelayCommand]
    private void BkpTitelHinzufuegen()
    {
        var neu = new BkpTitelRow();
        BkpTitel.Add(neu);
        SelectedBkpTitel = neu;
    }

    [RelayCommand(CanExecute = nameof(KannBkpTitelEntfernen))]
    private void BkpTitelEntfernen()
    {
        if (SelectedBkpTitel is not { } z) return;

        var index = BkpTitel.IndexOf(z);
        BkpTitel.Remove(z);
        SelectedBkpTitel = BkpTitel.Count == 0
            ? null
            : BkpTitel[System.Math.Min(index, BkpTitel.Count - 1)];
    }

    private bool KannBkpTitelEntfernen() => SelectedBkpTitel is not null;

    /// <summary>Ersetzt die Titel durch den Vorschlag des Programms.</summary>
    [RelayCommand]
    private void BkpVorschlagWiederherstellen()
    {
        ZeigeBkpVorschlag();
        SelectedBkpTitel = null;
    }

    private static bool IstBkpVorschlag(IReadOnlyList<BkpTitelDto> titel)
    {
        var vorschlag = TenderBkpTitles.Vorschlag;
        if (titel.Count != vorschlag.Count) return false;

        for (var i = 0; i < vorschlag.Count; i++)
            if (titel[i].Code != vorschlag[i].Code || titel[i].Titel != vorschlag[i].Title) return false;
        return true;
    }

    private static bool SindStartwerte(IReadOnlyList<RichtgeschwindigkeitDto> stufen)
    {
        var start = DuctVelocityGuide.Startwerte;
        if (stufen.Count != start.Count) return false;

        for (var i = 0; i < start.Count; i++)
        {
            var bis = double.IsInfinity(start[i].BisVdotM3h) ? (double?)null : start[i].BisVdotM3h;
            if (stufen[i].BisVdot_m3h != bis || stufen[i].VMax_mps != start[i].VMaxMps) return false;
        }
        return true;
    }

    private static double? Positiv(double? wert) => wert is > 0 ? wert : null;

    private static double? NichtNegativ(double? wert) => wert is >= 0 ? wert : null;

    private static string StartText(double wert, string einheit)
        => $"{einheit}  ·  leer = Startwert {Text(wert)}";

    private static string Text(double? wert)
        => wert is { } w ? w.ToString("0.###", CultureInfo.InvariantCulture) : "";
}
