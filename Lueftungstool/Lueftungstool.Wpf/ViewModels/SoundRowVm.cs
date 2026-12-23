using CommunityToolkit.Mvvm.ComponentModel;
using Lueftungstool.Core.Acoustics;
using Lueftungstool.Wpf.Helpers;
using Lueftungstool.Wpf.Models;
using System;
using System.ComponentModel;
using Lueftungstool.Wpf.Utilities;
namespace Lueftungstool.Wpf.ViewModels;

/// <summary>
/// UI-Zeile für den Schall-DataGrid.
/// Ein physischer Apparat (= SoundStepVm) kann 1 oder 2 UI-Zeilen erzeugen:
/// - Quelle (Lw)
/// - Dämpfer (IL)
/// </summary>
public sealed class SoundRowVm : ObservableObject
{
    public SoundStepVm Step { get; }
    public DeviceViewModel Device => Step.Device;

    public SoundRowKind Kind { get; }
    public bool IsPrimary { get; }
    public bool IsManual { get; }

    public bool CanEditName => IsManual; // nur ManualSoundDevices

    public string EditableName
    {
        get => Device.Name;
        set
        {
            if (!IsManual) return;
            if (Device.Name == value) return;
            Device.Name = value;
        }
    }


    // Global-Gerät-Zeilen haben bei uns reservierte IDs (z.B. -1000, -1001, ...)
    // Damit können wir sie im Grid optisch absetzen.
    public bool IsGlobal => Device.Id <= -1000 && Device.Id > -1100;

    // Nur in der Primärzeile sollen die Checkboxen (Quelle/Dämpfer) für Schema-Geräte erscheinen
    // Gerät (AHU) behandeln wir fix als Quelle -> daher keine Quelle/Dämpfer-Checkboxen anzeigen
    public bool ShowAutoControls => IsPrimary && !IsManual && Device.Typ != ApparatTyp.Geraet;


    // Anzeige: Sekundärzeile soll optisch "unter" dem Apparat hängen (Name/Typ leer)
    // Sekundärzeile leicht eingerückt anzeigen, statt komplett leer
    public string DisplayName
    {
        get
        {
            // Primärlabel: Schema-Geräte -> Device.Name (falls gesetzt), sonst Fallback Step.Name
            var baseLabel = IsManual
                ? Device.Name
                : (!string.IsNullOrWhiteSpace(Device.Name) ? Device.Name : Step.Name);

            // Sekundärzeile (Quelle/Dämpfer) eingerückt
            return !IsPrimary ? "  " + baseLabel : baseLabel;
        }
    }

    /// <summary>
    /// Das Häkchen «Auslass» gibt es in der Primärzeile der Stränge, die im Raum münden
    /// (Zuluft und Abluft) – nicht beim Gerät selbst.
    /// </summary>
    public bool ShowAuslass => IsPrimary && !IsGlobal && Device.Medium is Medium.Zuluft or Medium.Abluft;

    public string DisplayTyp
        => (!IsPrimary && !IsManual) ? "" : Step.Typ;


    public string KindLabel => Kind switch
    {
        SoundRowKind.Source => "Quelle (Lw)",
        SoundRowKind.Damper => "Dämpfer (IL)",
        SoundRowKind.Eigen => "Eigengeräusch (Lw)",
        _ => "—"
    };

    // Manuell: Dropdown steuert SoundMode (Quelle/Dämpfer) -> synchronisiert booleans
    public SchallBeitragTyp ManualMode
    {
        get => Device.SoundMode;
        set
        {
            if (Device.SoundMode == value) return;
            Device.SoundMode = value;
            OnPropertyChanged();
        }
    }

    public bool BandsEnabled
        => Device.IncludeSound
           && (Kind == SoundRowKind.Source && Device.SoundIsSource
               || Kind == SoundRowKind.Damper && Device.SoundIsDamper
               || Kind == SoundRowKind.Eigen && Device.SoundHasEigen);

    // Resultate je Zeile anzeigen:
    // - Dämpfer-Zeile: In = vor IL, Out = nach IL
    // - Quelle-Zeile:  In = nach IL (falls IL aktiv), Out = nach Quelle
    // - None:          In/Out = gesamter Step
    public string LA_In_Text => SoundFormatting.FormatDbA(GetRowLaIn());
    public string LA_Out_Text => SoundFormatting.FormatDbA(GetRowLaOut());
    public string DeltaLA_Text => SoundFormatting.FormatDelta(GetRowDelta());

    private double GetRowLaIn()
    {
        var (laIn, _) = GetRowLaPair();
        return laIn;
    }

    private double GetRowLaOut()
    {
        var (_, laOut) = GetRowLaPair();
        return laOut;
    }

    private double GetRowDelta()
    {
        var (laIn, laOut) = GetRowLaPair();
        if (double.IsNegativeInfinity(laIn) || double.IsNegativeInfinity(laOut)) return double.NegativeInfinity;
        if (double.IsNaN(laIn) || double.IsNaN(laOut)) return double.NegativeInfinity;
        if (double.IsInfinity(laIn) || double.IsInfinity(laOut)) return double.NegativeInfinity;
        return laOut - laIn;
    }

    private (double laIn, double laOut) GetRowLaPair()
    {
        // Die Zwischenstände rechnet der Rechenkern (Reihenfolge Dämpfung → Quelle → Eigengeräusch);
        // hier wird nur zugeordnet, welcher Stand zu welcher Zeile gehört.
        var calc = Step.Calc;

        return Kind switch
        {
            SoundRowKind.Damper => (calc.LA_In_dBA, calc.LA_AfterIl_dBA),

            // Quelle wirkt auf den Stand «nach Dämpfung»
            SoundRowKind.Source => (calc.LA_AfterIl_dBA, calc.LA_AfterSource_dBA),

            // Eigengeräusch wirkt auf den Stand «nach Quelle»
            SoundRowKind.Eigen => (calc.LA_AfterSource_dBA, calc.LA_Out_dBA),

            // Gesamtschritt anzeigen
            _ => (calc.LA_In_dBA, calc.LA_Out_dBA),
        };
    }


    public SoundRowVm(SoundStepVm step, SoundRowKind kind, bool isPrimary, bool isManual)
    {
        Step = step;
        Kind = kind;
        IsPrimary = isPrimary;
        IsManual = isManual;

        PropertyChangedEventManager.AddHandler(Device, OnDevicePropertyChanged, string.Empty);
        PropertyChangedEventManager.AddHandler(Step, OnStepPropertyChanged, string.Empty);
    }

    private void OnStepPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        // Wenn der Step in-place aktualisiert wird, Resultattexte neu melden
        OnPropertyChanged(nameof(LA_In_Text));
        OnPropertyChanged(nameof(LA_Out_Text));
        OnPropertyChanged(nameof(DeltaLA_Text));
    }

    private void OnDevicePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        // Diese Row zeigt mehrere "abgeleitete" Werte -> bei Device-Änderungen neu melden
        // (WPF triggert DisplayName/DisplayTyp/BandsEnabled nicht automatisch)
        OnPropertyChanged(nameof(DisplayName));
        OnPropertyChanged(nameof(DisplayTyp));
        OnPropertyChanged(nameof(ShowAutoControls));
        OnPropertyChanged(nameof(BandsEnabled));

        // Optional: falls du möchtest, dass sich Resultattexte sofort aktualisieren,
        // sobald Step neu gerechnet wurde und die Row neu gebunden wird, kann das bleiben.
        OnPropertyChanged(nameof(LA_In_Text));
        OnPropertyChanged(nameof(LA_Out_Text));
        OnPropertyChanged(nameof(DeltaLA_Text));
    }

    // Indexer für Oktavband-Spalten (63..8000)
    // Je nach Zeilentyp werden lw_63.. oder il_63.. beschrieben.
    public string this[int hz]
    {
        get
        {
            var key = GetKey(hz);
            if (key is null) return "";
            return Device.Params.TryGetValue(key, out var v) ? v : "";
        }
        set
        {
            var key = GetKey(hz);
            if (key is null) return;

            var isIl = Kind == SoundRowKind.Damper;
            var sanitized = SoundValueSanitizer.SanitizeBandString(value, isIl);

            Device.Params[key] = sanitized;
            Device.NotifyParamsChanged();


            // damit WPF die Zellen aktualisiert
            OnPropertyChanged("Item[]");
        }
    }

    private string? GetKey(int hz)
    {
        return Kind switch
        {
            SoundRowKind.Source => $"lw_{hz}",
            SoundRowKind.Damper => $"il_{hz}",
            SoundRowKind.Eigen => $"lwe_{hz}",
            _ => null
        };
    }
}
