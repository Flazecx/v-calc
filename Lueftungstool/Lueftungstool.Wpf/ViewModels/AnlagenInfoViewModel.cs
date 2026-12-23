using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lueftungstool.Core.Parsing;
using Lueftungstool.Core.Psychrometrics;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services;
using System.Collections.ObjectModel;

namespace Lueftungstool.Wpf.ViewModels;

public partial class AnlagenInfoViewModel : ObservableObject
{
    [ObservableProperty] private string? projektName;       // Projektbezeichnung
    [ObservableProperty] private string? anlagenHoehe_m;   // Eingabe als Text
    [ObservableProperty] private string status = "—";      // Ausgabe/Info

    public double Hoehe_m_Parsed { get; private set; } = 0.0;

    [ObservableProperty] private string? volumenstrom_m3h;  // Eingabe als Text
    public double Volumenstrom_m3h_Parsed { get; private set; } = 0.0;

    // ── PLZ → Ort und passender Standort aus den eigenen Klimadaten ──────
    [ObservableProperty] private string? plz;

    /// <summary>Hinweistext unter dem PLZ-Feld (z.B. "→ Zürich (Zürich)").</summary>
    [ObservableProperty] private string? plzHint;

    /// <summary>Wird beim Laden eines Projekts gesetzt, um den PLZ-Lookup zu unterdrücken.</summary>
    internal bool SuppressPlzLookup { get; set; }

    /// <summary>
    /// Callback, der vom MainViewModel gesetzt wird, um die Werte eines eigenen Standorts zu übernehmen.
    /// Parameter: der gefundene Standort aus den Klimadaten des Anwenders.
    /// </summary>
    internal Action<KlimaStation>? OnKlimaStationResolved { get; set; }

    partial void OnPlzChanged(string? value)
    {
        if (SuppressPlzLookup) return;

        if (!PlzLookupService.IsCompletePlz(value))
        {
            PlzHint = null;
            return;
        }

        var ort = PlzLookupService.Lookup(value);
        if (ort is not null)
        {
            AnlagenStandort = ort;

            // Passenden eigenen Standort suchen + anwenden
            var station = PlzLookupService.FindNearestStation(ort, value);
            if (station is not null)
            {
                PlzHint = $"→ {ort} ({station.Name})";
                OnKlimaStationResolved?.Invoke(station);
            }
            else
            {
                PlzHint = $"→ {ort}";
            }
        }
        else
        {
            // PLZ ohne bekannten Ort → eigenen Standort über den PLZ-Bereich versuchen
            var station = PlzLookupService.FindNearestStation(null, value);
            if (station is not null)
            {
                PlzHint = $"→ Station: {station.Name}";
                OnKlimaStationResolved?.Invoke(station);
            }
            else
            {
                PlzHint = null;
            }
        }
    }

    // Standort / Klimadaten (nur Info + Speicherung)
    [ObservableProperty] private string? anlagenStandort;
    [ObservableProperty] private string? klimaStation;
    [ObservableProperty] private string? sachbearbeiter;

    // ── Änderungsprotokoll (Issue #432) ───────────────────────────────────
    // 2-Arg-Hooks (alt/neu) der Projekt-Kernfelder. Der MVVM-Toolkit-Generator ruft
    // neben den evtl. vorhandenen 1-Arg-Hooks auch diese auf. Rapides Tippen wird im
    // ChangeLogService zusammengefasst; während Projekt-Load/Reset ist er unterdrückt.
    private static void LogProjektfeld(string subject, string? oldValue, string? newValue)
    {
        if ((oldValue ?? string.Empty) != (newValue ?? string.Empty))
            ChangeLogService.Instance.Record(subject, oldValue, newValue, tab: "Projektdaten");
    }

    partial void OnProjektNameChanged(string? oldValue, string? newValue)    => LogProjektfeld("Projektname", oldValue, newValue);
    partial void OnAnlagenHoehe_mChanged(string? oldValue, string? newValue) => LogProjektfeld("Anlagenhöhe [m]", oldValue, newValue);
    partial void OnVolumenstrom_m3hChanged(string? oldValue, string? newValue) => LogProjektfeld("Volumenstrom [m³/h]", oldValue, newValue);
    partial void OnPlzChanged(string? oldValue, string? newValue)            => LogProjektfeld("PLZ", oldValue, newValue);
    partial void OnAnlagenStandortChanged(string? oldValue, string? newValue) => LogProjektfeld("Standort", oldValue, newValue);
    partial void OnKlimaStationChanged(string? oldValue, string? newValue)   => LogProjektfeld("Klimastation", oldValue, newValue);
    partial void OnSachbearbeiterChanged(string? oldValue, string? newValue) => LogProjektfeld("Sachbearbeiter", oldValue, newValue);

    // Geschosse / lichte Höhen (Tabelle)
    public ObservableCollection<GeschossHoeheRowViewModel> Geschosse { get; } = new();
    [ObservableProperty] private GeschossHoeheRowViewModel? selectedGeschoss;
    [RelayCommand]
    private void AddGeschoss()
    {
        var row = new GeschossHoeheRowViewModel
        {
            Geschoss = "",
            LichteHoehe_m = ""
        };

        Geschosse.Add(row);
        SelectedGeschoss = row;
    }

    private bool CanRemoveSelectedGeschoss() => SelectedGeschoss != null;

    [RelayCommand(CanExecute = nameof(CanRemoveSelectedGeschoss))]
    private void RemoveSelectedGeschoss()
    {
        if (SelectedGeschoss == null) return;

        var idx = Geschosse.IndexOf(SelectedGeschoss);
        Geschosse.Remove(SelectedGeschoss);

        // Auswahl sinnvoll nachführen
        if (Geschosse.Count == 0)
        {
            SelectedGeschoss = null;
            return;
        }

        if (idx < 0) idx = 0;
        if (idx >= Geschosse.Count) idx = Geschosse.Count - 1;

        SelectedGeschoss = Geschosse[idx];
    }

    partial void OnSelectedGeschossChanged(GeschossHoeheRowViewModel? value)
    {
        RemoveSelectedGeschossCommand.NotifyCanExecuteChanged();
    }

    // ── Revisionsverzeichnis (Planungsstände A/B/C …) ─────────────────────
    // Planer arbeiten in Revisionen; das Verzeichnis landet auf dem
    // Berichts-Deckblatt (Nachweis: welcher Stand wurde geprüft?).

    public ObservableCollection<RevisionRowViewModel> Revisionen { get; } = new();
    [ObservableProperty] private RevisionRowViewModel? selectedRevision;

    [RelayCommand]
    private void AddRevision()
    {
        var row = new RevisionRowViewModel
        {
            Index = NextRevisionIndex(),
            Datum = DateTime.Now.ToString("dd.MM.yyyy"),
            Bearbeiter = Sachbearbeiter ?? "",
            Aenderung = "",
        };
        Revisionen.Add(row);
        SelectedRevision = row;
    }

    /// <summary>Nächster Revisions-Index: A, B, … Z, danach numerisch weiter.</summary>
    private string NextRevisionIndex()
    {
        var n = Revisionen.Count;
        return n < 26 ? ((char)('A' + n)).ToString() : (n + 1).ToString();
    }

    private bool CanRemoveSelectedRevision() => SelectedRevision != null;

    [RelayCommand(CanExecute = nameof(CanRemoveSelectedRevision))]
    private void RemoveSelectedRevision()
    {
        if (SelectedRevision == null) return;

        var idx = Revisionen.IndexOf(SelectedRevision);
        Revisionen.Remove(SelectedRevision);

        if (Revisionen.Count == 0)
        {
            SelectedRevision = null;
            return;
        }

        if (idx < 0) idx = 0;
        if (idx >= Revisionen.Count) idx = Revisionen.Count - 1;
        SelectedRevision = Revisionen[idx];
    }

    partial void OnSelectedRevisionChanged(RevisionRowViewModel? value)
    {
        RemoveSelectedRevisionCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand]
    private void RemoveRevision(RevisionRowViewModel? row)
    {
        if (row == null) return;

        var idx = Revisionen.IndexOf(row);
        Revisionen.Remove(row);

        if (Revisionen.Count == 0)
        {
            SelectedRevision = null;
            return;
        }

        if (idx < 0) idx = 0;
        if (idx >= Revisionen.Count) idx = Revisionen.Count - 1;
        SelectedRevision = Revisionen[idx];
    }

    // Wird automatisch vom Toolkit aufgerufen, sobald anlagenHoehe_m sich ändert
    partial void OnAnlagenHoehe_mChanged(string? value)
    {
        Recalculate();
    }
    partial void OnVolumenstrom_m3hChanged(string? value)
    {
        Recalculate();
    }


    public void Recalculate()
    {
        var h = Parse.DoubleOrNull(AnlagenHoehe_m);
        var v = Parse.DoubleOrNull(Volumenstrom_m3h);

        Hoehe_m_Parsed = h ?? 0.0;
        Volumenstrom_m3h_Parsed = Math.Max(0.0, v ?? 0.0);

        var pG = Psychrometrics.AmbientPressure_hPa(Hoehe_m_Parsed);

        // Ausserhalb des Bereichs, in dem der Luftdruck gerechnet wird, gilt die Bereichsgrenze –
        // das muss der Anwender sehen (z. B. Tippfehler 4500 statt 450).
        var hGerechnet = Psychrometrics.HeightInRange_m(Hoehe_m_Parsed);
        var bereich = Math.Abs(hGerechnet - Hoehe_m_Parsed) > 1e-9
            ? $" (Höhe ausserhalb {Psychrometrics.MinHeight_m:0} … {Psychrometrics.MaxHeight_m:0} m: gerechnet mit {hGerechnet:0} m)"
            : "";

        Status =
            $"H={Hoehe_m_Parsed:0} m → pG={pG:0.0} hPa{bereich} | " +
            $"V̇={Volumenstrom_m3h_Parsed:0} m³/h";
    }

    [RelayCommand]
    private void RemoveGeschoss(GeschossHoeheRowViewModel? row)
    {
        if (row == null) return;

        var idx = Geschosse.IndexOf(row);
        Geschosse.Remove(row);

        if (Geschosse.Count == 0)
        {
            SelectedGeschoss = null;
            RemoveSelectedGeschossCommand.NotifyCanExecuteChanged();
            return;
        }

        if (idx < 0) idx = 0;
        if (idx >= Geschosse.Count) idx = Geschosse.Count - 1;

        SelectedGeschoss = Geschosse[idx];
        RemoveSelectedGeschossCommand.NotifyCanExecuteChanged();
    }

}

public partial class GeschossHoeheRowViewModel : ObservableObject
{
    [ObservableProperty] private string? geschoss;
    [ObservableProperty] private string? lichteHoehe_m; // Text, z.B. "2.40"
}

/// <summary>Eine Zeile des Revisionsverzeichnisses (Index/Datum/Bearbeiter/Änderung).</summary>
public partial class RevisionRowViewModel : ObservableObject
{
    [ObservableProperty] private string? index;       // z.B. "A", "B", …
    [ObservableProperty] private string? datum;       // Text, z.B. "02.07.2026"
    [ObservableProperty] private string? bearbeiter;
    [ObservableProperty] private string? aenderung;   // Kurzbeschrieb der Änderung
}


