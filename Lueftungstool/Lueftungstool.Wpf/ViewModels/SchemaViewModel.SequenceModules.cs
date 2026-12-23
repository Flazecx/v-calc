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
    [ObservableProperty] private bool wrgSeqFrostschutzIntegration = true;
    [ObservableProperty] private double wrgSeqMinAussentemperaturFrost = -5.0;

    partial void OnWrgSeqPrioritaetChanged(string value) { if (!_syncingWrgFromModel) PersistWrgToModel(); }
    partial void OnWrgSeqFeuchterueckgewinnungChanged(bool value) { if (!_syncingWrgFromModel) PersistWrgToModel(); }
    partial void OnWrgSeqSpuelzoneChanged(bool value) { if (!_syncingWrgFromModel) PersistWrgToModel(); }
    partial void OnWrgSeqDrehzahlregelungChanged(bool value) { if (!_syncingWrgFromModel) PersistWrgToModel(); }
    partial void OnWrgSeqBypassEnabledChanged(bool value) { if (!_syncingWrgFromModel) PersistWrgToModel(); }
    partial void OnWrgSeqBypassUmschaltpunktChanged(double value) { if (!_syncingWrgFromModel) PersistWrgToModel(); }
    partial void OnWrgSeqFreigabeNachAussenChanged(bool value) { if (!_syncingWrgFromModel) PersistWrgToModel(); }
    partial void OnWrgSeqFreigabeGrenzwertChanged(double value) { if (!_syncingWrgFromModel) PersistWrgToModel(); }
    partial void OnWrgSeqFrostschutzIntegrationChanged(bool value) { if (!_syncingWrgFromModel) PersistWrgToModel(); }
    partial void OnWrgSeqMinAussentemperaturFrostChanged(double value) { if (!_syncingWrgFromModel) PersistWrgToModel(); }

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
            WrgSeqFrostschutzIntegration = seq.FrostschutzIntegration;
            WrgSeqMinAussentemperaturFrost = seq.MinAussentemperaturFrost_C;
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
        seq.FrostschutzIntegration = WrgSeqFrostschutzIntegration;
        seq.MinAussentemperaturFrost_C = WrgSeqMinAussentemperaturFrost;

        _controlConceptUserValues ??= new ControlConceptDefinition
        {
            Setpoints = _derivedControlConcept.Setpoints,
            OperatingMode = _derivedControlConcept.OperatingMode,
            Safety = _derivedControlConcept.Safety,
            Functions = _derivedControlConcept.Functions,
        };
        _controlConceptUserValues.WrgSequence = seq;
        OnPropertyChanged(nameof(DerivedControlConcept));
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

    partial void OnHeaterSeqMediumChanged(string value) { if (!_syncingHeaterFromModel) PersistHeaterToModel(); }
    partial void OnHeaterSeqSollwertChanged(double value) { if (!_syncingHeaterFromModel) PersistHeaterToModel(); }
    partial void OnHeaterSeqKaskadeChanged(bool value) { if (!_syncingHeaterFromModel) PersistHeaterToModel(); }
    partial void OnHeaterSeqWrgVorrangChanged(bool value) { if (!_syncingHeaterFromModel) PersistHeaterToModel(); }
    partial void OnHeaterSeqFreigabeNachAussenChanged(bool value) { if (!_syncingHeaterFromModel) PersistHeaterToModel(); }
    partial void OnHeaterSeqFreigabeGrenzwertChanged(double value) { if (!_syncingHeaterFromModel) PersistHeaterToModel(); }
    partial void OnHeaterSeqFrostschutzEnabledChanged(bool value) { if (!_syncingHeaterFromModel) PersistHeaterToModel(); }
    partial void OnHeaterSeqFroststrategieChanged(string value) { if (!_syncingHeaterFromModel) PersistHeaterToModel(); }
    partial void OnHeaterSeqFrostGrenzwertChanged(double value) { if (!_syncingHeaterFromModel) PersistHeaterToModel(); }
    partial void OnHeaterSeqVorlaufMaxChanged(double value) { if (!_syncingHeaterFromModel) PersistHeaterToModel(); }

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

    partial void OnCoolerSeqMediumChanged(string value) { if (!_syncingCoolerFromModel) PersistCoolerToModel(); }
    partial void OnCoolerSeqSollwertChanged(double value) { if (!_syncingCoolerFromModel) PersistCoolerToModel(); }
    partial void OnCoolerSeqKaskadeChanged(bool value) { if (!_syncingCoolerFromModel) PersistCoolerToModel(); }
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

    partial void OnSafetySeqFrostschutzEnabledChanged(bool value) { if (!_syncingSafetyFromModel) PersistSafetyToModel(); }
    partial void OnSafetySeqFrostGrenzwertChanged(double value) { if (!_syncingSafetyFromModel) PersistSafetyToModel(); }
    partial void OnSafetySeqFroststrategieChanged(string value) { if (!_syncingSafetyFromModel) PersistSafetyToModel(); }
    partial void OnSafetySeqFrostVerzoegerungChanged(int value) { if (!_syncingSafetyFromModel) PersistSafetyToModel(); }
    partial void OnSafetySeqBrandfallEnabledChanged(bool value) { if (!_syncingSafetyFromModel) PersistSafetyToModel(); }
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
