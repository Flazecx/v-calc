using CommunityToolkit.Mvvm.ComponentModel;
using Lueftungstool.Wpf.Models;

namespace Lueftungstool.Wpf.ViewModels;

public partial class SchemaViewModel
{
    // ── Dropdown options ────────────────────────────────────────────────────

    public static IReadOnlyList<string> AvailableWrgPrioritaeten { get; } =
        new[] { "Vor Heizregister", "Nach Heizregister", "Parallel" };

    public static IReadOnlyList<string> AvailableHeaterMedien { get; } =
        new[] { "Wasser", "Elektrisch", "Dampf" };

    public static IReadOnlyList<string> AvailableCoolerMedien { get; } =
        new[] { "Wasser", "DX" };

    public static IReadOnlyList<string> AvailableHumidifierMedien { get; } =
        new[] { "Dampf", "Spray", "Verdunstung" };

    public static IReadOnlyList<string> AvailableFroststrategien { get; } =
        new[] { "Ventilator Aus", "Vorheizregister", "Umluft" };

    public static IReadOnlyList<string> AvailableStartlogiken { get; } =
        new[] { "Zeitprogramm", "Externe Freigabe", "Kombiniert", "Manuell" };

    // ════════════════════════════════════════════════════════════════════════
    // WRG Module
    // ════════════════════════════════════════════════════════════════════════

    private bool _syncingWrgFromModel;

    [ObservableProperty] private string wrgSeqPrioritaet = "Vor Heizregister";
    [ObservableProperty] private bool wrgSeqFeuchterueckgewinnung;
    [ObservableProperty] private bool wrgSeqSpuelzone;
    [ObservableProperty] private bool wrgSeqDrehzahlregelung = true;
    [ObservableProperty] private bool wrgSeqBypassEnabled = true;
    [ObservableProperty] private double wrgSeqBypassUmschaltpunkt = 18.0;
    [ObservableProperty] private bool wrgSeqFreigabeNachAussen = true;
    [ObservableProperty] private double wrgSeqFreigabeGrenzwert = 5.0;

    partial void OnWrgSeqPrioritaetChanged(string value)
    {
        if (_syncingWrgFromModel) return;
        PersistWrgToModel();
        FuehreWrgVorrangNach();
    }
    partial void OnWrgSeqFeuchterueckgewinnungChanged(bool value) { if (!_syncingWrgFromModel) PersistWrgToModel(); }
    partial void OnWrgSeqSpuelzoneChanged(bool value) { if (!_syncingWrgFromModel) PersistWrgToModel(); }
    partial void OnWrgSeqDrehzahlregelungChanged(bool value) { if (!_syncingWrgFromModel) PersistWrgToModel(); }
    partial void OnWrgSeqBypassEnabledChanged(bool value) { if (!_syncingWrgFromModel) PersistWrgToModel(); }
    partial void OnWrgSeqBypassUmschaltpunktChanged(double value) { if (!_syncingWrgFromModel) PersistWrgToModel(); }
    partial void OnWrgSeqFreigabeNachAussenChanged(bool value) { if (!_syncingWrgFromModel) PersistWrgToModel(); }
    partial void OnWrgSeqFreigabeGrenzwertChanged(double value) { if (!_syncingWrgFromModel) PersistWrgToModel(); }

    private void SyncWrgEditorFromModel()
    {
        var seq = _derivedControlConcept.WrgSequence;
        if (seq is null) return;

        _syncingWrgFromModel = true;
        try
        {
            WrgSeqPrioritaet = WrgPrioritaetToDisplay(seq.Prioritaet);
            WrgSeqFeuchterueckgewinnung = seq.FeuchterueckgewinnungEnabled;
            WrgSeqSpuelzone = seq.SpuelzoneEnabled;
            WrgSeqDrehzahlregelung = seq.DrehzahlregelungEnabled;
            WrgSeqBypassEnabled = seq.BypassEnabled;
            WrgSeqBypassUmschaltpunkt = seq.BypassUmschaltpunkt_C;
            WrgSeqFreigabeNachAussen = seq.FreigabeNachAussentemperatur;
            WrgSeqFreigabeGrenzwert = seq.FreigabeGrenzwert_C;
        }
        finally { _syncingWrgFromModel = false; }
    }

    private void PersistWrgToModel()
    {
        var seq = _derivedControlConcept.WrgSequence;
        if (seq is null) return;

        seq.Prioritaet = DisplayToWrgPrioritaet(WrgSeqPrioritaet);
        seq.FeuchterueckgewinnungEnabled = WrgSeqFeuchterueckgewinnung;
        seq.SpuelzoneEnabled = WrgSeqSpuelzone;
        seq.DrehzahlregelungEnabled = WrgSeqDrehzahlregelung;
        seq.BypassEnabled = WrgSeqBypassEnabled;
        seq.BypassUmschaltpunkt_C = WrgSeqBypassUmschaltpunkt;
        seq.FreigabeNachAussentemperatur = WrgSeqFreigabeNachAussen;
        seq.FreigabeGrenzwert_C = WrgSeqFreigabeGrenzwert;

        _controlConceptUserValues ??= new ControlConceptDefinition
        {
            Setpoints = _derivedControlConcept.Setpoints,
            OperatingMode = _derivedControlConcept.OperatingMode,
            Safety = _derivedControlConcept.Safety,
            Functions = _derivedControlConcept.Functions,
        };
        _controlConceptUserValues.WrgSequence = seq;
        OnPropertyChanged(nameof(DerivedControlConcept));
        AktualisiereBeschriebNachSollwertEingabe();
    }

    // ════════════════════════════════════════════════════════════════════════
    // Heater Module
    // ════════════════════════════════════════════════════════════════════════

    private bool _syncingHeaterFromModel;

    [ObservableProperty] private string heaterSeqMedium = "Wasser";
    [ObservableProperty] private double heaterSeqSollwert = 20.0;
    [ObservableProperty] private bool heaterSeqKaskade;
    [ObservableProperty] private bool heaterSeqWrgVorrang = true;
    [ObservableProperty] private bool heaterSeqFreigabeNachAussen = true;
    [ObservableProperty] private double heaterSeqFreigabeGrenzwert = 16.0;
    [ObservableProperty] private bool heaterSeqFrostschutzEnabled = true;
    [ObservableProperty] private string heaterSeqFroststrategie = "Ventilator Aus";
    [ObservableProperty] private double heaterSeqFrostGrenzwert = 5.0;
    [ObservableProperty] private double heaterSeqVorlaufMax = 80.0;

    partial void OnHeaterSeqMediumChanged(string value)
    {
        OnPropertyChanged(nameof(HeaterSeqKannEinfrieren));
        OnPropertyChanged(nameof(HeaterSeqMitWasser));
        if (_syncingHeaterFromModel) return;
        PersistHeaterToModel();
        // führt der Lufterhitzer neu Wasser oder Dampf, gilt der Frostschutz der Sicherheit auch für ihn
        GleicheFrostEingabeAb(vomErhitzer: false);
    }
    partial void OnHeaterSeqSollwertChanged(double value)
    {
        if (_syncingHeaterFromModel) return;
        PersistHeaterToModel();
        SchreibeSollwertInDetails(value, heizfall: true);
    }
    partial void OnHeaterSeqKaskadeChanged(bool value)
    {
        if (_syncingHeaterFromModel) return;
        PersistHeaterToModel();
        SetzeKaskadenRegelart(ApparatTyp.Lufterhitzer, value);
    }
    partial void OnHeaterSeqWrgVorrangChanged(bool value)
    {
        if (_syncingHeaterFromModel) return;
        PersistHeaterToModel();
        SetzeWrgPrioritaetAusVorrang(value);
    }
    partial void OnHeaterSeqFreigabeNachAussenChanged(bool value) { if (!_syncingHeaterFromModel) PersistHeaterToModel(); }
    partial void OnHeaterSeqFreigabeGrenzwertChanged(double value) { if (!_syncingHeaterFromModel) PersistHeaterToModel(); }
    partial void OnHeaterSeqFrostschutzEnabledChanged(bool value) { if (!_syncingHeaterFromModel) { PersistHeaterToModel(); GleicheFrostEingabeAb(vomErhitzer: true); SchreibeFrostgrenzwertInDetails(); } }
    partial void OnHeaterSeqFroststrategieChanged(string value) { if (!_syncingHeaterFromModel) { PersistHeaterToModel(); GleicheFrostEingabeAb(vomErhitzer: true); } }
    partial void OnHeaterSeqFrostGrenzwertChanged(double value) { if (!_syncingHeaterFromModel) { PersistHeaterToModel(); GleicheFrostEingabeAb(vomErhitzer: true); SchreibeFrostgrenzwertInDetails(); } }
    partial void OnHeaterSeqVorlaufMaxChanged(double value) { if (!_syncingHeaterFromModel) PersistHeaterToModel(); }

    // ── Zuluft-Sollwert: eine Zahl, zwei Eingabestellen ─────────────────────────
    // Der Sollwert der Zulufttemperatur lässt sich in der Detailkarte des Apparats und im
    // Sequenz-Editor eintragen. Eine Eingabe an einer Stelle gilt für beide; der Text des
    // Funktionsbeschriebs nennt überall den Sollwert der Sequenz.

    /// <summary>
    /// Übernimmt die Zuluft-Sollwerte der Detailkarten in die Sequenzen (nach einer Eingabe
    /// dort). Leere oder nicht lesbare Felder ändern nichts.
    /// </summary>
    internal void UebernehmeSollwerteAusDetails()
    {
        var o = FunktionsbeschriebDetails;
        if (o is null) return;

        if (_derivedControlConcept.HeaterSequence is not null
            && Lueftungstool.Core.Parsing.Parse.DoubleOrNull(o.SollZulufttemperaturHeizfall) is double heizen
            && Math.Abs(heizen - HeaterSeqSollwert) > 1e-9)
            HeaterSeqSollwert = heizen;

        if (_derivedControlConcept.CoolerSequence is not null
            && Lueftungstool.Core.Parsing.Parse.DoubleOrNull(o.SollZulufttemperaturKuehlung) is double kuehlen
            && Math.Abs(kuehlen - CoolerSeqSollwert) > 1e-9)
            CoolerSeqSollwert = kuehlen;
    }

    /// <summary>Schreibt den Sollwert einer Sequenz in die Detailkarte, wenn dort eine andere Zahl steht.</summary>
    private void SchreibeSollwertInDetails(double wert, bool heizfall)
    {
        var o = FunktionsbeschriebDetails;
        if (o is null || !double.IsFinite(wert)) return;

        var bisher = Lueftungstool.Core.Parsing.Parse.DoubleOrNull(
            heizfall ? o.SollZulufttemperaturHeizfall : o.SollZulufttemperaturKuehlung);
        if (bisher is double b && Math.Abs(b - wert) < 1e-9) return;

        var text = wert.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        if (heizfall) o.SollZulufttemperaturHeizfall = text;
        else o.SollZulufttemperaturKuehlung = text;
    }

    /// <summary>
    /// Widerspruch zwischen einer Zahl der Detailkarten (Zuluft-Sollwert, Frost-Auslösetemperatur)
    /// und dem Wert der Sequenz – kann in
    /// Projektdateien stehen, die vor dem Abgleich der beiden Eingaben gespeichert wurden.
    /// Leer, wenn die Werte übereinstimmen.
    /// </summary>
    public string SollwertKonfliktText
    {
        get
        {
            var o = FunktionsbeschriebDetails;
            if (o is null) return "";

            var teile = new List<string>();
            if (_derivedControlConcept.HeaterSequence is { } h
                && Lueftungstool.Core.Parsing.Parse.DoubleOrNull(o.SollZulufttemperaturHeizfall) is double dh
                && Math.Abs(dh - h.SollwertZuluft_C) > 0.05)
                teile.Add($"Heizfall: Detailkarte {dh:0.#} °C, Sequenz Lufterhitzer {h.SollwertZuluft_C:0.#} °C");
            if (_derivedControlConcept.CoolerSequence is { } k
                && Lueftungstool.Core.Parsing.Parse.DoubleOrNull(o.SollZulufttemperaturKuehlung) is double dk
                && Math.Abs(dk - k.SollwertZuluft_C) > 0.05)
                teile.Add($"Kühlfall: Detailkarte {dk:0.#} °C, Sequenz Luftkühler {k.SollwertZuluft_C:0.#} °C");
            if (RegisterFrostschutzAktuell()?.Grenzwert_C is double frost
                && Lueftungstool.Core.Parsing.Parse.DoubleOrNull(o.FrostschutzAusloesetemperatur) is double df
                && Math.Abs(df - frost) > 0.05)
                teile.Add($"Frostschutz: Detailkarte {df:0.#} °C, Sequenz {frost:0.#} °C");
            return string.Join(" · ", teile);
        }
    }

    private void SyncHeaterEditorFromModel()
    {
        var seq = _derivedControlConcept.HeaterSequence;
        if (seq is null) return;

        _syncingHeaterFromModel = true;
        try
        {
            HeaterSeqMedium = HeaterMediumToDisplay(seq.Medium);
            HeaterSeqSollwert = seq.SollwertZuluft_C;
            HeaterSeqKaskade = seq.KaskadenregelungEnabled;
            HeaterSeqWrgVorrang = seq.WrgVorrangEnabled;
            HeaterSeqFreigabeNachAussen = seq.FreigabeNachAussentemperatur;
            HeaterSeqFreigabeGrenzwert = seq.FreigabeGrenzwert_C;
            HeaterSeqFrostschutzEnabled = seq.FrostschutzEnabled;
            HeaterSeqFroststrategie = FroststrategieToDisplay(seq.Froststrategie);
            HeaterSeqFrostGrenzwert = seq.FrostGrenzwert_C;
            HeaterSeqVorlaufMax = seq.VorlauftemperaturMax_C;
        }
        finally { _syncingHeaterFromModel = false; }
    }

    private void PersistHeaterToModel()
    {
        var seq = _derivedControlConcept.HeaterSequence;
        if (seq is null) return;

        seq.Medium = DisplayToHeaterMedium(HeaterSeqMedium);
        seq.SollwertZuluft_C = HeaterSeqSollwert;
        seq.KaskadenregelungEnabled = HeaterSeqKaskade;
        seq.WrgVorrangEnabled = HeaterSeqWrgVorrang;
        seq.FreigabeNachAussentemperatur = HeaterSeqFreigabeNachAussen;
        seq.FreigabeGrenzwert_C = HeaterSeqFreigabeGrenzwert;
        seq.FrostschutzEnabled = HeaterSeqFrostschutzEnabled;
        seq.Froststrategie = DisplayToFroststrategie(HeaterSeqFroststrategie);
        seq.FrostGrenzwert_C = HeaterSeqFrostGrenzwert;
        seq.VorlauftemperaturMax_C = HeaterSeqVorlaufMax;

        _controlConceptUserValues ??= new ControlConceptDefinition
        {
            Setpoints = _derivedControlConcept.Setpoints,
            OperatingMode = _derivedControlConcept.OperatingMode,
            Safety = _derivedControlConcept.Safety,
            Functions = _derivedControlConcept.Functions,
        };
        _controlConceptUserValues.HeaterSequence = seq;
        OnPropertyChanged(nameof(DerivedControlConcept));
        AktualisiereBeschriebNachSollwertEingabe();
    }

    // ════════════════════════════════════════════════════════════════════════
    // Cooler Module
    // ════════════════════════════════════════════════════════════════════════

    private bool _syncingCoolerFromModel;

    [ObservableProperty] private string coolerSeqMedium = "Wasser";
    [ObservableProperty] private double coolerSeqSollwert = 18.0;
    [ObservableProperty] private bool coolerSeqKaskade;
    [ObservableProperty] private bool coolerSeqFreeCoolingVorrang = true;
    [ObservableProperty] private double coolerSeqUmschaltpunkt = 22.0;
    [ObservableProperty] private double coolerSeqMinZuluft = 14.0;
    [ObservableProperty] private bool coolerSeqTaupunktbegrenzung = true;
    [ObservableProperty] private double coolerSeqTaupunktGrenzwert = 12.0;
    [ObservableProperty] private double coolerSeqVorlaufMin = 6.0;

    partial void OnCoolerSeqMediumChanged(string value)
    {
        OnPropertyChanged(nameof(CoolerSeqMitWasser));
        if (!_syncingCoolerFromModel) PersistCoolerToModel();
    }
    partial void OnCoolerSeqSollwertChanged(double value)
    {
        if (_syncingCoolerFromModel) return;
        PersistCoolerToModel();
        SchreibeSollwertInDetails(value, heizfall: false);
    }
    partial void OnCoolerSeqKaskadeChanged(bool value)
    {
        if (_syncingCoolerFromModel) return;
        PersistCoolerToModel();
        SetzeKaskadenRegelart(ApparatTyp.Luftkuehler, value);
    }
    partial void OnCoolerSeqFreeCoolingVorrangChanged(bool value) { if (!_syncingCoolerFromModel) PersistCoolerToModel(); }
    partial void OnCoolerSeqUmschaltpunktChanged(double value) { if (!_syncingCoolerFromModel) PersistCoolerToModel(); }
    partial void OnCoolerSeqMinZuluftChanged(double value) { if (!_syncingCoolerFromModel) PersistCoolerToModel(); }
    partial void OnCoolerSeqTaupunktbegrenzungChanged(bool value) { if (!_syncingCoolerFromModel) PersistCoolerToModel(); }
    partial void OnCoolerSeqTaupunktGrenzwertChanged(double value) { if (!_syncingCoolerFromModel) PersistCoolerToModel(); }
    partial void OnCoolerSeqVorlaufMinChanged(double value) { if (!_syncingCoolerFromModel) PersistCoolerToModel(); }

    private void SyncCoolerEditorFromModel()
    {
        var seq = _derivedControlConcept.CoolerSequence;
        if (seq is null) return;

        _syncingCoolerFromModel = true;
        try
        {
            CoolerSeqMedium = CoolerMediumToDisplay(seq.Medium);
            CoolerSeqSollwert = seq.SollwertZuluft_C;
            CoolerSeqKaskade = seq.KaskadenregelungEnabled;
            CoolerSeqFreeCoolingVorrang = seq.FreeCoolingVorrangEnabled;
            CoolerSeqUmschaltpunkt = seq.UmschaltpunktAussen_C;
            CoolerSeqMinZuluft = seq.MinZulufttemperatur_C;
            CoolerSeqTaupunktbegrenzung = seq.TaupunktbegrenzungEnabled;
            CoolerSeqTaupunktGrenzwert = seq.TaupunktGrenzwert_C;
            CoolerSeqVorlaufMin = seq.VorlauftemperaturMin_C;
        }
        finally { _syncingCoolerFromModel = false; }
    }

    private void PersistCoolerToModel()
    {
        var seq = _derivedControlConcept.CoolerSequence;
        if (seq is null) return;

        seq.Medium = DisplayToCoolerMedium(CoolerSeqMedium);
        seq.SollwertZuluft_C = CoolerSeqSollwert;
        seq.KaskadenregelungEnabled = CoolerSeqKaskade;
        seq.FreeCoolingVorrangEnabled = CoolerSeqFreeCoolingVorrang;
        seq.UmschaltpunktAussen_C = CoolerSeqUmschaltpunkt;
        seq.MinZulufttemperatur_C = CoolerSeqMinZuluft;
        seq.TaupunktbegrenzungEnabled = CoolerSeqTaupunktbegrenzung;
        seq.TaupunktGrenzwert_C = CoolerSeqTaupunktGrenzwert;
        seq.VorlauftemperaturMin_C = CoolerSeqVorlaufMin;

        _controlConceptUserValues ??= new ControlConceptDefinition
        {
            Setpoints = _derivedControlConcept.Setpoints,
            OperatingMode = _derivedControlConcept.OperatingMode,
            Safety = _derivedControlConcept.Safety,
            Functions = _derivedControlConcept.Functions,
        };
        _controlConceptUserValues.CoolerSequence = seq;
        OnPropertyChanged(nameof(DerivedControlConcept));
        AktualisiereBeschriebNachSollwertEingabe();
    }

    // ════════════════════════════════════════════════════════════════════════
    // Humidifier Module
    // ════════════════════════════════════════════════════════════════════════

    private bool _syncingHumidifierFromModel;

    [ObservableProperty] private string humidifierSeqMedium = "Dampf";
    [ObservableProperty] private double humidifierSeqSollwertMin = 30.0;
    [ObservableProperty] private double humidifierSeqSollwertMax = 60.0;
    [ObservableProperty] private bool humidifierSeqFreigabeNachBetrieb = true;
    [ObservableProperty] private double humidifierSeqMaxZuluftfeuchte = 80.0;
    [ObservableProperty] private bool humidifierSeqTaupunktueberwachung = true;
    [ObservableProperty] private bool humidifierSeqHygieneEnabled;
    [ObservableProperty] private int humidifierSeqHygieneIntervall = 24;
    [ObservableProperty] private double humidifierSeqMinAussentemperatur = 0.0;

    partial void OnHumidifierSeqMediumChanged(string value) { if (!_syncingHumidifierFromModel) PersistHumidifierToModel(); }
    partial void OnHumidifierSeqSollwertMinChanged(double value) { if (!_syncingHumidifierFromModel) PersistHumidifierToModel(); }
    partial void OnHumidifierSeqSollwertMaxChanged(double value) { if (!_syncingHumidifierFromModel) PersistHumidifierToModel(); }
    partial void OnHumidifierSeqFreigabeNachBetriebChanged(bool value) { if (!_syncingHumidifierFromModel) PersistHumidifierToModel(); }
    partial void OnHumidifierSeqMaxZuluftfeuchteChanged(double value) { if (!_syncingHumidifierFromModel) PersistHumidifierToModel(); }
    partial void OnHumidifierSeqTaupunktueberwachungChanged(bool value) { if (!_syncingHumidifierFromModel) PersistHumidifierToModel(); }
    partial void OnHumidifierSeqHygieneEnabledChanged(bool value) { if (!_syncingHumidifierFromModel) PersistHumidifierToModel(); }
    partial void OnHumidifierSeqHygieneIntervallChanged(int value) { if (!_syncingHumidifierFromModel) PersistHumidifierToModel(); }
    partial void OnHumidifierSeqMinAussentemperaturChanged(double value) { if (!_syncingHumidifierFromModel) PersistHumidifierToModel(); }

    private void SyncHumidifierEditorFromModel()
    {
        var seq = _derivedControlConcept.HumidifierSequence;
        if (seq is null) return;

        _syncingHumidifierFromModel = true;
        try
        {
            HumidifierSeqMedium = HumidifierMediumToDisplay(seq.Medium);
            HumidifierSeqSollwertMin = seq.SollwertMin_Percent;
            HumidifierSeqSollwertMax = seq.SollwertMax_Percent;
            HumidifierSeqFreigabeNachBetrieb = seq.FreigabeNachBetrieb;
            HumidifierSeqMaxZuluftfeuchte = seq.MaxZuluftfeuchte_Percent;
            HumidifierSeqTaupunktueberwachung = seq.TaupunktueberwachungEnabled;
            HumidifierSeqHygieneEnabled = seq.HygieneSpuelzyklusEnabled;
            HumidifierSeqHygieneIntervall = seq.HygieneIntervall_h;
            HumidifierSeqMinAussentemperatur = seq.MinAussentemperatur_C;
        }
        finally { _syncingHumidifierFromModel = false; }
    }

    private void PersistHumidifierToModel()
    {
        var seq = _derivedControlConcept.HumidifierSequence;
        if (seq is null) return;

        seq.Medium = DisplayToHumidifierMedium(HumidifierSeqMedium);
        seq.SollwertMin_Percent = HumidifierSeqSollwertMin;
        seq.SollwertMax_Percent = HumidifierSeqSollwertMax;
        seq.FreigabeNachBetrieb = HumidifierSeqFreigabeNachBetrieb;
        seq.MaxZuluftfeuchte_Percent = HumidifierSeqMaxZuluftfeuchte;
        seq.TaupunktueberwachungEnabled = HumidifierSeqTaupunktueberwachung;
        seq.HygieneSpuelzyklusEnabled = HumidifierSeqHygieneEnabled;
        seq.HygieneIntervall_h = HumidifierSeqHygieneIntervall;
        seq.MinAussentemperatur_C = HumidifierSeqMinAussentemperatur;

        _controlConceptUserValues ??= new ControlConceptDefinition
        {
            Setpoints = _derivedControlConcept.Setpoints,
            OperatingMode = _derivedControlConcept.OperatingMode,
            Safety = _derivedControlConcept.Safety,
            Functions = _derivedControlConcept.Functions,
        };
        _controlConceptUserValues.HumidifierSequence = seq;
        OnPropertyChanged(nameof(DerivedControlConcept));
        AktualisiereBeschriebNachSollwertEingabe();
    }

    // ════════════════════════════════════════════════════════════════════════
    // Safety Module
    // ════════════════════════════════════════════════════════════════════════

    private bool _syncingSafetyFromModel;

    [ObservableProperty] private bool safetySeqFrostschutzEnabled = true;
    [ObservableProperty] private double safetySeqFrostGrenzwert = 5.0;
    [ObservableProperty] private string safetySeqFroststrategie = "Ventilator Aus";
    [ObservableProperty] private int safetySeqFrostVerzoegerung = 30;
    [ObservableProperty] private bool safetySeqBrandfallEnabled;
    [ObservableProperty] private bool safetySeqBrandfallKlappen = true;
    [ObservableProperty] private bool safetySeqBrandfallVentStop = true;
    [ObservableProperty] private int safetySeqBrandfallVerzoegerung = 0;
    [ObservableProperty] private string safetySeqFreigabeLogik = "Zeitprogramm";
    [ObservableProperty] private bool safetySeqNachlaufEnabled = true;
    [ObservableProperty] private int safetySeqNachlaufzeit = 15;
    [ObservableProperty] private bool safetySeqVorlaufEnabled;
    [ObservableProperty] private int safetySeqVorlaufzeit = 5;

    partial void OnSafetySeqFrostschutzEnabledChanged(bool value) { if (!_syncingSafetyFromModel) { PersistSafetyToModel(); GleicheFrostEingabeAb(vomErhitzer: false); SchreibeFrostgrenzwertInDetails(); } }
    partial void OnSafetySeqFrostGrenzwertChanged(double value) { if (!_syncingSafetyFromModel) { PersistSafetyToModel(); GleicheFrostEingabeAb(vomErhitzer: false); SchreibeFrostgrenzwertInDetails(); } }
    partial void OnSafetySeqFroststrategieChanged(string value) { if (!_syncingSafetyFromModel) { PersistSafetyToModel(); GleicheFrostEingabeAb(vomErhitzer: false); } }
    partial void OnSafetySeqFrostVerzoegerungChanged(int value) { if (!_syncingSafetyFromModel) PersistSafetyToModel(); }
    partial void OnSafetySeqBrandfallEnabledChanged(bool value)
    {
        if (_syncingSafetyFromModel) return;
        PersistSafetyToModel();
        // derselbe Schalter wie die Regelfunktion «Brandfall» im Register «Konfiguration»
        if (ReglBrandfall != value) ReglBrandfall = value;
    }
    partial void OnSafetySeqBrandfallKlappenChanged(bool value) { if (!_syncingSafetyFromModel) PersistSafetyToModel(); }
    partial void OnSafetySeqBrandfallVentStopChanged(bool value) { if (!_syncingSafetyFromModel) PersistSafetyToModel(); }
    partial void OnSafetySeqBrandfallVerzoegerungChanged(int value) { if (!_syncingSafetyFromModel) PersistSafetyToModel(); }
    partial void OnSafetySeqFreigabeLogikChanged(string value) { if (!_syncingSafetyFromModel) PersistSafetyToModel(); }
    partial void OnSafetySeqNachlaufEnabledChanged(bool value) { if (!_syncingSafetyFromModel) PersistSafetyToModel(); }
    partial void OnSafetySeqNachlaufzeitChanged(int value) { if (!_syncingSafetyFromModel) PersistSafetyToModel(); }
    partial void OnSafetySeqVorlaufEnabledChanged(bool value) { if (!_syncingSafetyFromModel) PersistSafetyToModel(); }
    partial void OnSafetySeqVorlaufzeitChanged(int value) { if (!_syncingSafetyFromModel) PersistSafetyToModel(); }

    private void SyncSafetyEditorFromModel()
    {
        var seq = _derivedControlConcept.SafetySequence;
        if (seq is null) return;

        _syncingSafetyFromModel = true;
        try
        {
            SafetySeqFrostschutzEnabled = seq.FrostschutzEnabled;
            SafetySeqFrostGrenzwert = seq.FrostGrenzwert_C;
            SafetySeqFroststrategie = FroststrategieToDisplay(seq.Froststrategie);
            SafetySeqFrostVerzoegerung = seq.FrostVerzoegerung_s;
            SafetySeqBrandfallEnabled = seq.BrandfallEnabled;
            SafetySeqBrandfallKlappen = seq.BrandfallKlappenSchliessen;
            SafetySeqBrandfallVentStop = seq.BrandfallVentilatorenStop;
            SafetySeqBrandfallVerzoegerung = seq.BrandfallVerzoegerung_s;
            SafetySeqFreigabeLogik = StartlogikToDisplay(seq.FreigabeLogik);
            SafetySeqNachlaufEnabled = seq.NachlaufEnabled;
            SafetySeqNachlaufzeit = seq.Nachlaufzeit_min;
            SafetySeqVorlaufEnabled = seq.VorlaufEnabled;
            SafetySeqVorlaufzeit = seq.Vorlaufzeit_min;
        }
        finally { _syncingSafetyFromModel = false; }
    }

    private void PersistSafetyToModel()
    {
        var seq = _derivedControlConcept.SafetySequence;
        if (seq is null) return;

        seq.FrostschutzEnabled = SafetySeqFrostschutzEnabled;
        seq.FrostGrenzwert_C = SafetySeqFrostGrenzwert;
        seq.Froststrategie = DisplayToFroststrategie(SafetySeqFroststrategie);
        seq.FrostVerzoegerung_s = SafetySeqFrostVerzoegerung;
        seq.BrandfallEnabled = SafetySeqBrandfallEnabled;
        seq.BrandfallKlappenSchliessen = SafetySeqBrandfallKlappen;
        seq.BrandfallVentilatorenStop = SafetySeqBrandfallVentStop;
        seq.BrandfallVerzoegerung_s = SafetySeqBrandfallVerzoegerung;
        seq.FreigabeLogik = DisplayToStartlogik(SafetySeqFreigabeLogik);
        seq.NachlaufEnabled = SafetySeqNachlaufEnabled;
        seq.Nachlaufzeit_min = SafetySeqNachlaufzeit;
        seq.VorlaufEnabled = SafetySeqVorlaufEnabled;
        seq.Vorlaufzeit_min = SafetySeqVorlaufzeit;

        _controlConceptUserValues ??= new ControlConceptDefinition
        {
            Setpoints = _derivedControlConcept.Setpoints,
            OperatingMode = _derivedControlConcept.OperatingMode,
            Safety = _derivedControlConcept.Safety,
            Functions = _derivedControlConcept.Functions,
        };
        _controlConceptUserValues.SafetySequence = seq;
        OnPropertyChanged(nameof(DerivedControlConcept));
        AktualisiereBeschriebNachSollwertEingabe();
    }

    // ════════════════════════════════════════════════════════════════════════
    // Master sync (called from RebuildDerivedControlConcept)
    // ════════════════════════════════════════════════════════════════════════

    private void SyncSequenceModulesFromModel()
    {
        SyncWrgEditorFromModel();
        SyncHeaterEditorFromModel();
        SyncCoolerEditorFromModel();
        SyncHumidifierEditorFromModel();
        SyncSafetyEditorFromModel();
        SyncSetpointEditorFromModel();
    }

    // ══════════════════════════════════════════════════════════════════════
    // Sollwerte ohne eigene Sequenz
    // ══════════════════════════════════════════════════════════════════════
    // Zahlen, die im Funktionsbeschrieb und in den Regelkreisen stehen, aber zu keiner Sequenz
    // gehören: die CO₂-Schwellen der bedarfsgeführten Lüftung und der Zuluft-Sollwert einer
    // Anlage, die allein über die Wärmerückgewinnung temperiert. Die Startwerte sind frei
    // gewählt; jede Anlage erhält hier ihre eigenen Werte.

    private static readonly SetpointConfig SetpointStartwerte = new();
    private bool _syncingSetpointsFromModel;

    /// <summary>CO₂-Konzentration [ppm], ab der die Luftmenge erhöht wird.</summary>
    [ObservableProperty] private double setpointCo2Warnung = SetpointStartwerte.Co2GrenzwertWarnung;

    /// <summary>CO₂-Konzentration [ppm], ab der eine Meldung ausgegeben wird.</summary>
    [ObservableProperty] private double setpointCo2Alarm = SetpointStartwerte.Co2GrenzwertAlarm;

    /// <summary>Sollwert der Zulufttemperatur [°C], solange kein Lufterhitzer oder Luftkühler ihn führt.</summary>
    [ObservableProperty] private double setpointZuluftOhneRegister = SetpointStartwerte.SollZulufttemperaturHeizen;

    /// <summary>
    /// Der Zuluft-Sollwert steht bei der Wärmerückgewinnung, wenn sie das einzige Stellglied des
    /// Temperaturregelkreises ist. Mit Lufterhitzer oder Luftkühler gilt der Sollwert der
    /// jeweiligen Sequenz.
    /// </summary>
    public bool ZeigtZuluftSollwertOhneRegister
        => WrgEnabled
           && !Devices.Any(d => d.Typ is ApparatTyp.Lufterhitzer or ApparatTyp.Luftkuehler);

    /// <summary>Hinweis, wenn die Alarmschwelle unter der Warnschwelle liegt; sonst leer.</summary>
    public string Co2SchwellenHinweis
        => SetpointCo2Alarm < SetpointCo2Warnung
            ? "Die Alarmschwelle liegt unter der Warnschwelle."
            : "";

    public bool HatCo2SchwellenHinweis => Co2SchwellenHinweis.Length > 0;

    partial void OnSetpointCo2WarnungChanged(double value)
    {
        if (_syncingSetpointsFromModel) return;
        if (!double.IsFinite(value) || value <= 0) { SyncSetpointEditorFromModel(); return; }
        PersistSetpoint(s => s.Co2GrenzwertWarnung = value);
    }

    partial void OnSetpointCo2AlarmChanged(double value)
    {
        if (_syncingSetpointsFromModel) return;
        if (!double.IsFinite(value) || value <= 0) { SyncSetpointEditorFromModel(); return; }
        PersistSetpoint(s => s.Co2GrenzwertAlarm = value);
    }

    partial void OnSetpointZuluftOhneRegisterChanged(double value)
    {
        if (_syncingSetpointsFromModel) return;
        if (!double.IsFinite(value)) { SyncSetpointEditorFromModel(); return; }
        PersistSetpoint(s => s.SollZulufttemperaturHeizen = value);
    }

    private void SyncSetpointEditorFromModel()
    {
        var sp = _derivedControlConcept.Setpoints;

        _syncingSetpointsFromModel = true;
        try
        {
            SetpointCo2Warnung = sp.Co2GrenzwertWarnung;
            SetpointCo2Alarm = sp.Co2GrenzwertAlarm;
            SetpointZuluftOhneRegister = sp.SollZulufttemperaturHeizen;
        }
        finally { _syncingSetpointsFromModel = false; }

        OnPropertyChanged(nameof(ZeigtZuluftSollwertOhneRegister));
        OnPropertyChanged(nameof(Co2SchwellenHinweis));
        OnPropertyChanged(nameof(HatCo2SchwellenHinweis));
    }

    private void PersistSetpoint(Action<SetpointConfig> schreiben)
    {
        var sp = _derivedControlConcept.Setpoints;
        schreiben(sp);

        _controlConceptUserValues ??= new ControlConceptDefinition
        {
            OperatingMode = _derivedControlConcept.OperatingMode,
            Safety = _derivedControlConcept.Safety,
            Functions = _derivedControlConcept.Functions,
        };
        _controlConceptUserValues.Setpoints = sp;

        OnPropertyChanged(nameof(DerivedControlConcept));
        OnPropertyChanged(nameof(Co2SchwellenHinweis));
        OnPropertyChanged(nameof(HatCo2SchwellenHinweis));
        AktualisiereBeschriebNachSollwertEingabe();
    }

    /// <summary>
    /// Nach einer Eingabe im Sequenz-Editor: Kapitel des Funktionsbeschriebs und Regelkreise neu
    /// aufbauen, damit die Ansicht dieselben Zahlen zeigt wie der Bericht.
    /// </summary>
    private void AktualisiereBeschriebNachSollwertEingabe()
    {
        SpiegleSequenzenInDetails();
        UpdateFunktionsSequenzen();
        RebuildFunctionBlocks();
        RebuildRegelkreise();
    }

    // ═══════════════════════════════════════════════════════════════
    // Eine Angabe, mehrere Eingabestellen
    // ═══════════════════════════════════════════════════════════════
    // Einige Schalter und Zahlen der Sequenz-Editoren stehen auch an anderer Stelle: als Regelart
    // des Apparats, als Regelfunktion oder in einer Detailkarte. Damit der Funktionsbeschrieb sich
    // nie widerspricht, gibt es je Angabe eine einzige Wahrheit; jede Eingabestelle zeigt und
    // ändert dieselbe.
    //
    //   Kaskadenregelung (Lufterhitzer/Luftkühler)  ↔  Regelart des Apparats
    //   WRG-Vorrang (Lufterhitzer)                  ↔  Priorität der Wärmerückgewinnung
    //   Brandfallsteuerung aktiv (Sicherheit)       ↔  Regelfunktion «Brandfall»
    //   Feuchterückgewinnung, Spülzone, Drehzahl    ↔  Detailkarte der Wärmerückgewinnung
    //   Frost-Grenzwert der Register                ↔  Detailkarte «Frostschutzsteuerung»

    private const string RegelartKaskade = "Kaskadenregelung (Raum/Zuluft)";
    private const string RegelartEinfach = "Einfache Zulufttemperaturregelung";

    private static bool IstKaskadenRegelart(string? regelTyp)
        => !string.IsNullOrWhiteSpace(regelTyp)
           && regelTyp.StartsWith("Kaskadenregelung", StringComparison.OrdinalIgnoreCase);

    /// <summary>Ein Apparat dieser Art hat die Regelart «Kaskadenregelung».</summary>
    private bool HatKaskadenRegelart(ApparatTyp typ)
        => Devices.Any(d => d.Typ == typ && IstKaskadenRegelart(d.RegelTyp));

    /// <summary>Der Schalter im Sequenz-Editor stellt die Regelart des Apparats um.</summary>
    private void SetzeKaskadenRegelart(ApparatTyp typ, bool ein)
    {
        foreach (var dev in Devices.Where(d => d.Typ == typ).ToList())
        {
            bool ist = IstKaskadenRegelart(dev.RegelTyp);
            if (ein && !ist) dev.RegelTyp = RegelartKaskade;
            else if (!ein && ist) dev.RegelTyp = RegelartEinfach;
        }
    }

    /// <summary>
    /// Der Schalter «WRG-Vorrang» des Lufterhitzers stellt die Priorität der Wärmerückgewinnung:
    /// ein = «Vor Heizregister»; aus macht aus «Vor Heizregister» ein «Parallel».
    /// </summary>
    private void SetzeWrgPrioritaetAusVorrang(bool vorrang)
    {
        if (_derivedControlConcept.WrgSequence is null || !WrgEnabled) return;

        const string vor = "Vor Heizregister";
        var ziel = vorrang ? vor : (WrgSeqPrioritaet == vor ? "Parallel" : WrgSeqPrioritaet);
        if (WrgSeqPrioritaet != ziel)
            WrgSeqPrioritaet = ziel;
    }

    /// <summary>Nach einer Änderung der Priorität: Schalter «WRG-Vorrang» des Lufterhitzers nachführen.</summary>
    private void FuehreWrgVorrangNach()
    {
        if (_derivedControlConcept.HeaterSequence is not { } heizen
            || _derivedControlConcept.WrgSequence is not { } wrg) return;

        bool vorrang = wrg.Prioritaet == WrgPrioritaet.VorHeizregister;
        heizen.WrgVorrangEnabled = vorrang;

        _syncingHeaterFromModel = true;
        try { HeaterSeqWrgVorrang = vorrang; }
        finally { _syncingHeaterFromModel = false; }
    }

    /// <summary>
    /// Stellt die abgeleiteten Schalter der Sequenzen auf den Stand ihrer Quelle. Läuft bei jedem
    /// Neuaufbau des Regelkonzepts, bevor die Editoren ihre Werte lesen.
    /// </summary>
    private void GleicheVerknuepfteSchalterAb(ControlConceptDefinition derived)
    {
        // Kaskade: Regelart des Apparats (nur, solange die Anlage den Apparat hat)
        if (derived.HeaterSequence is { } heizen && derived.Functions.HeizregisterEnabled)
            heizen.KaskadenregelungEnabled = HatKaskadenRegelart(ApparatTyp.Lufterhitzer);
        if (derived.CoolerSequence is { } kuehlen && derived.Functions.KuehlregisterEnabled)
            kuehlen.KaskadenregelungEnabled = HatKaskadenRegelart(ApparatTyp.Luftkuehler);

        // WRG-Vorrang: Priorität der Wärmerückgewinnung
        if (derived.HeaterSequence is { } h && derived.WrgSequence is { } wrg && derived.Functions.WrgEnabled)
            h.WrgVorrangEnabled = wrg.Prioritaet == WrgPrioritaet.VorHeizregister;

        // Brandfall: Regelfunktion
        if (derived.SafetySequence is { } sicherheit)
            sicherheit.BrandfallEnabled = derived.Safety.BrandfallEnabled;

        // Frostschutz der Register: Schalter, Grenzwert und Schutzaktion stehen im Editor des
        // Lufterhitzers und im Editor «Sicherheit». Es gilt weiter, was bisher wirkte – der
        // Lufterhitzer, wenn sein Frostschutz eingeschaltet ist, sonst die Sicherheit.
        if (derived.HeaterSequence is { } hf && derived.SafetySequence is { } sf
            && derived.Functions.HeizregisterEnabled && hf.Medium != HeaterMedium.Elektrisch)
        {
            if (hf.FrostschutzEnabled)
            {
                sf.FrostGrenzwert_C = hf.FrostGrenzwert_C;
                sf.Froststrategie = hf.Froststrategie;
            }
            else if (sf.FrostschutzEnabled)
            {
                hf.FrostGrenzwert_C = sf.FrostGrenzwert_C;
                hf.Froststrategie = sf.Froststrategie;
            }

            bool ein = hf.FrostschutzEnabled || sf.FrostschutzEnabled;
            hf.FrostschutzEnabled = ein;
            sf.FrostschutzEnabled = ein;
        }
    }

    /// <summary>Frostschutz der Register, so wie er für diese Anlage gilt (oder <c>null</c>).</summary>
    internal Services.Regeltechnik.RegisterFrostschutz? RegisterFrostschutzAktuell()
        => Services.Regeltechnik.FrostschutzLogik.Register(
            _derivedControlConcept,
            _derivedControlConcept.Functions.HeizregisterEnabled,
            _derivedControlConcept.Functions.KuehlregisterEnabled);

    private bool _spiegleInDetails;

    /// <summary>
    /// Schreibt die drei Schalter der Wärmerückgewinnung in ihre Detailkarte, damit beide Stellen
    /// dasselbe zeigen.
    /// </summary>
    private void SpiegleSequenzenInDetails()
    {
        var o = FunktionsbeschriebDetails;
        if (o is null || _spiegleInDetails) return;
        if (_derivedControlConcept.WrgSequence is not { } wrg || !WrgEnabled) return;

        _spiegleInDetails = true;
        try
        {
            if (o.WrgFeuchterueckgewinnung != wrg.FeuchterueckgewinnungEnabled)
                o.WrgFeuchterueckgewinnung = wrg.FeuchterueckgewinnungEnabled;
            if (o.WrgSpuelzone != wrg.SpuelzoneEnabled)
                o.WrgSpuelzone = wrg.SpuelzoneEnabled;
            if (o.WrgDrehzahlregelung != wrg.DrehzahlregelungEnabled)
                o.WrgDrehzahlregelung = wrg.DrehzahlregelungEnabled;
        }
        finally { _spiegleInDetails = false; }
    }

    /// <summary>
    /// Übernimmt die Schalter der Detailkarte der Wärmerückgewinnung in die Sequenz (nach einer
    /// Eingabe dort). <paramref name="nurEinschalten"/>: nach dem Öffnen einer Projektdatei, die
    /// vor dem Abgleich gespeichert wurde – ein an einer der beiden Stellen gesetzter Schalter
    /// bleibt gesetzt.
    /// </summary>
    internal void UebernehmeWrgAngabenAusDetails(bool nurEinschalten = false)
    {
        var o = FunktionsbeschriebDetails;
        if (o is null || _spiegleInDetails || _derivedControlConcept.WrgSequence is null || !WrgEnabled) return;

        if (nurEinschalten)
        {
            if (o.WrgFeuchterueckgewinnung && !WrgSeqFeuchterueckgewinnung) WrgSeqFeuchterueckgewinnung = true;
            if (o.WrgSpuelzone && !WrgSeqSpuelzone) WrgSeqSpuelzone = true;
            return;
        }

        if (WrgSeqFeuchterueckgewinnung != o.WrgFeuchterueckgewinnung) WrgSeqFeuchterueckgewinnung = o.WrgFeuchterueckgewinnung;
        if (WrgSeqSpuelzone != o.WrgSpuelzone) WrgSeqSpuelzone = o.WrgSpuelzone;
        if (WrgSeqDrehzahlregelung != o.WrgDrehzahlregelung) WrgSeqDrehzahlregelung = o.WrgDrehzahlregelung;
    }

    // ── Frostschutz der Register: eine Angabe, zwei Editoren ────────────────────
    // Schalter, Grenzwert und Schutzaktion stehen im Editor des Lufterhitzers und im Editor
    // «Sicherheit». Eine Eingabe an einer Stelle gilt für beide. Ein Elektro-Lufterhitzer kann
    // nicht einfrieren – dann gilt allein der Editor «Sicherheit».

    /// <summary>Der Lufterhitzer führt Wasser oder Dampf: seine Frostschutz-Felder gelten.</summary>
    public bool HeaterSeqKannEinfrieren => HeaterSeqMedium != "Elektrisch";

    /// <summary>Der Lufterhitzer führt Heizwasser: die Vorlauftemperatur gilt.</summary>
    public bool HeaterSeqMitWasser => HeaterSeqMedium == "Wasser";

    /// <summary>Der Luftkühler führt Kaltwasser: die Vorlauftemperatur gilt.</summary>
    public bool CoolerSeqMitWasser => CoolerSeqMedium == "Wasser";

    private bool _gleicheFrostAb;

    private void GleicheFrostEingabeAb(bool vomErhitzer)
    {
        if (_gleicheFrostAb) return;
        if (_derivedControlConcept.HeaterSequence is not { } h
            || _derivedControlConcept.SafetySequence is null
            || !_derivedControlConcept.Functions.HeizregisterEnabled
            || h.Medium == HeaterMedium.Elektrisch) return;

        _gleicheFrostAb = true;
        try
        {
            if (vomErhitzer)
            {
                if (SafetySeqFrostschutzEnabled != HeaterSeqFrostschutzEnabled)
                    SafetySeqFrostschutzEnabled = HeaterSeqFrostschutzEnabled;
                if (Math.Abs(SafetySeqFrostGrenzwert - HeaterSeqFrostGrenzwert) > 1e-9)
                    SafetySeqFrostGrenzwert = HeaterSeqFrostGrenzwert;
                if (SafetySeqFroststrategie != HeaterSeqFroststrategie)
                    SafetySeqFroststrategie = HeaterSeqFroststrategie;
            }
            else
            {
                if (HeaterSeqFrostschutzEnabled != SafetySeqFrostschutzEnabled)
                    HeaterSeqFrostschutzEnabled = SafetySeqFrostschutzEnabled;
                if (Math.Abs(HeaterSeqFrostGrenzwert - SafetySeqFrostGrenzwert) > 1e-9)
                    HeaterSeqFrostGrenzwert = SafetySeqFrostGrenzwert;
                if (HeaterSeqFroststrategie != SafetySeqFroststrategie)
                    HeaterSeqFroststrategie = SafetySeqFroststrategie;
            }
        }
        finally { _gleicheFrostAb = false; }
    }

    // ── Frost-Grenzwert der Register: eine Zahl, drei Eingabestellen ────────────
    // Editor des Lufterhitzers, Editor «Sicherheit» und Detailkarte «Frostschutzsteuerung». Es
    // gilt der Wert der Sequenz, die den Frostschutz führt; eine Eingabe an einer Stelle gleicht
    // die anderen ab – wie beim Sollwert der Zulufttemperatur.

    /// <summary>
    /// Übernimmt die Auslösetemperatur der Detailkarte als Frost-Grenzwert der Register (nach
    /// einer Eingabe dort) – in beide Editoren, damit die Zahl stimmt, gleich welche Sequenz den
    /// Frostschutz führt. Leere oder nicht lesbare Felder ändern nichts; ebenso, wenn die Anlage
    /// keinen Frostschutz der Register hat.
    /// </summary>
    internal void UebernehmeFrostgrenzwertAusDetails()
    {
        var o = FunktionsbeschriebDetails;
        if (o is null || _spiegleInDetails) return;
        if (Lueftungstool.Core.Parsing.Parse.DoubleOrNull(o.FrostschutzAusloesetemperatur) is not double wert
            || !double.IsFinite(wert)) return;

        var frost = RegisterFrostschutzAktuell();
        if (frost is null) return;
        if (frost.Grenzwert_C is double bisher && Math.Abs(bisher - wert) < 1e-9) return;

        // während der Übernahme nichts in die Karte zurückschreiben
        _spiegleInDetails = true;
        try
        {
            if (_derivedControlConcept.HeaterSequence is not null && _derivedControlConcept.Functions.HeizregisterEnabled)
                HeaterSeqFrostGrenzwert = wert;
            if (_derivedControlConcept.SafetySequence is not null)
                SafetySeqFrostGrenzwert = wert;
        }
        finally { _spiegleInDetails = false; }
    }

    /// <summary>
    /// Nach einer Eingabe im Sequenz-Editor: den geltenden Frost-Grenzwert in die Detailkarte
    /// schreiben, wenn dort eine andere Zahl steht.
    /// </summary>
    private void SchreibeFrostgrenzwertInDetails()
    {
        var o = FunktionsbeschriebDetails;
        if (o is null || _spiegleInDetails) return;
        if (RegisterFrostschutzAktuell()?.Grenzwert_C is not double wert || !double.IsFinite(wert)) return;

        if (Lueftungstool.Core.Parsing.Parse.DoubleOrNull(o.FrostschutzAusloesetemperatur) is double bisher
            && Math.Abs(bisher - wert) < 1e-9) return;

        _spiegleInDetails = true;
        try { o.FrostschutzAusloesetemperatur = wert.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture); }
        finally { _spiegleInDetails = false; }
    }

    /// <summary>
    /// Nach dem Öffnen einer Projektdatei: Detailkarte und Sequenz der Wärmerückgewinnung auf
    /// denselben Stand bringen. Dateien, die nach dem Abgleich gespeichert wurden, ändern sich
    /// dadurch nicht. Zahlen werden beim Öffnen nie überschrieben; ein Widerspruch steht in
    /// <see cref="SollwertKonfliktText"/>.
    /// </summary>
    internal void GleicheDetailkartenNachLadenAb()
    {
        UebernehmeWrgAngabenAusDetails(nurEinschalten: true);
        SpiegleSequenzenInDetails();
        RebuildFunctionBlocks();
    }

    // ════════════════════════════════════════════════════════════════════════
    // Display ↔ Enum conversion helpers
    // ════════════════════════════════════════════════════════════════════════

    private static string WrgPrioritaetToDisplay(WrgPrioritaet p) => p switch
    {
        WrgPrioritaet.VorHeizregister => "Vor Heizregister",
        WrgPrioritaet.NachHeizregister => "Nach Heizregister",
        WrgPrioritaet.Parallel => "Parallel",
        _ => "Vor Heizregister",
    };

    private static WrgPrioritaet DisplayToWrgPrioritaet(string s) => s switch
    {
        "Nach Heizregister" => WrgPrioritaet.NachHeizregister,
        "Parallel" => WrgPrioritaet.Parallel,
        _ => WrgPrioritaet.VorHeizregister,
    };

    private static string HeaterMediumToDisplay(HeaterMedium m) => m switch
    {
        HeaterMedium.Wasser => "Wasser",
        HeaterMedium.Elektrisch => "Elektrisch",
        HeaterMedium.Dampf => "Dampf",
        _ => "Wasser",
    };

    private static HeaterMedium DisplayToHeaterMedium(string s) => s switch
    {
        "Elektrisch" => HeaterMedium.Elektrisch,
        "Dampf" => HeaterMedium.Dampf,
        _ => HeaterMedium.Wasser,
    };

    private static string CoolerMediumToDisplay(CoolerMedium m) => m switch
    {
        CoolerMedium.Wasser => "Wasser",
        CoolerMedium.DX => "DX",
        _ => "Wasser",
    };

    private static CoolerMedium DisplayToCoolerMedium(string s) => s switch
    {
        "DX" => CoolerMedium.DX,
        _ => CoolerMedium.Wasser,
    };

    private static string HumidifierMediumToDisplay(HumidifierMedium m) => m switch
    {
        HumidifierMedium.Dampf => "Dampf",
        HumidifierMedium.Spray => "Spray",
        HumidifierMedium.Verdunstung => "Verdunstung",
        _ => "Dampf",
    };

    private static HumidifierMedium DisplayToHumidifierMedium(string s) => s switch
    {
        "Spray" => HumidifierMedium.Spray,
        "Verdunstung" => HumidifierMedium.Verdunstung,
        _ => HumidifierMedium.Dampf,
    };

    private static string FroststrategieToDisplay(FrostrategieTyp f) => f switch
    {
        FrostrategieTyp.VentilatorAus => "Ventilator Aus",
        FrostrategieTyp.Vorheizregister => "Vorheizregister",
        FrostrategieTyp.Umluft => "Umluft",
        _ => "Ventilator Aus",
    };

    private static FrostrategieTyp DisplayToFroststrategie(string s) => s switch
    {
        "Vorheizregister" => FrostrategieTyp.Vorheizregister,
        "Umluft" => FrostrategieTyp.Umluft,
        _ => FrostrategieTyp.VentilatorAus,
    };

    private static string StartlogikToDisplay(StartlogikTyp l) => l switch
    {
        StartlogikTyp.Zeitprogramm => "Zeitprogramm",
        StartlogikTyp.ExterneFreigabe => "Externe Freigabe",
        StartlogikTyp.Kombiniert => "Kombiniert",
        StartlogikTyp.Manuell => "Manuell",
        _ => "Zeitprogramm",
    };

    private static StartlogikTyp DisplayToStartlogik(string s) => s switch
    {
        "Externe Freigabe" => StartlogikTyp.ExterneFreigabe,
        "Kombiniert" => StartlogikTyp.Kombiniert,
        "Manuell" => StartlogikTyp.Manuell,
        _ => StartlogikTyp.Zeitprogramm,
    };
}
