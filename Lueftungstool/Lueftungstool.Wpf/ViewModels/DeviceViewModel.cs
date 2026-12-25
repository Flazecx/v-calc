using CommunityToolkit.Mvvm.ComponentModel;
using Lueftungstool.Core.Psychrometrics;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Utilities;
using System.Collections.Generic;
using System.Windows.Media;
namespace Lueftungstool.Wpf.ViewModels;

public partial class DeviceViewModel : ObservableObject
{
    public int Id { get; }
    public Medium Medium { get; }
    [ObservableProperty] private ApparatTyp typ;
    [ObservableProperty] private string name = "";
    [ObservableProperty] private double x;
    [ObservableProperty] private double y;

    [ObservableProperty] private double width = Config.SchemaLayout.DefaultDeviceWidth;
    [ObservableProperty] private double height = Config.SchemaLayout.DefaultDeviceHeight;

    [ObservableProperty] private bool isSelected;
    [ObservableProperty] private string statusText = "—";

    // ---------- Thermodynamischer Zustand (für Legende / HX / Probe) ----------
    [ObservableProperty] private AirState? inletState;
    [ObservableProperty] private AirState? outletState;
    [ObservableProperty] private int typNumber;
    // ---------- UML: transienter Tap-Zustand (nicht persistiert) ----------
    [ObservableProperty] private AirState? umluftTapState;
    [ObservableProperty] private bool useWinterContext;

    // ---------- Kondensationswarnung (gesetzt durch Recalc, nicht persistiert) ----------
    [ObservableProperty] private string? condensationWarning;

    // ---------- Wasserseite eines Registers passt nicht zur Luftseite (gesetzt durch Recalc, nicht persistiert) ----------
    [ObservableProperty] private string? wasserseiteHinweis;

    // ---------- Ventilator: berechneter benötigter Druckgewinn (automatisch, nicht manuell) ----------
    [ObservableProperty] private double requiredDpPa;

    partial void OnRequiredDpPaChanged(double value)
    {
        NotifyParamsChanged();
    }

    partial void OnUseWinterContextChanged(bool value)
    {
        NotifyParamsChanged(); // ParamsSummary neu berechnen/anzeigen
    }

    public string InletText => InletState is null ? "—" : FormatState(InletState.Value);
    public string OutletText => OutletState is null ? "—" : FormatState(OutletState.Value);

    private static string FormatState(AirState s) =>
        $"T={s.T_C:0.0}°C rF={s.Rh_Percent:0}% x={s.X_gPerKg:0.0} g/kg h={s.H_kJPerKg:0.0}";
  
    // Saison-Aktivierung pro Apparat
    [ObservableProperty] private bool activeSummer = true;
    [ObservableProperty] private bool activeWinter = true;

    // --- Einbezug in Zusatzberechnungen ---
    // Default: Druckverlust berücksichtigen = true, damit bestehende Projekte unverändert bleiben.
    [ObservableProperty] private bool includePressure = true;

    // Default: Schall-Berechnung erst aktivieren, wenn der Benutzer es will.
    [ObservableProperty] private bool includeSound = false;

    // Regeltechnik: gewählte Regelungsart für diesen Apparat
    [ObservableProperty] private string regelTyp = "";

    // Gerät kann gleichzeitig Quelle und Dämpfer sein
    [ObservableProperty] private bool soundIsSource = false;
    [ObservableProperty] private bool soundIsDamper = false;

    // Anzahl identischer Quellen (z.B. 4 gleiche Auslässe)
    [ObservableProperty] private int soundCount = 1;

    // Erzeugung / Dämpfung (für spätere Oktavbandrechnung)
    [ObservableProperty] private SchallBeitragTyp soundMode = SchallBeitragTyp.Erzeugung;

    partial void OnSoundModeChanged(SchallBeitragTyp value)
    {
        // Für manuelle Schall-Zeilen: Dropdown -> booleans, damit RecalcSound weiter funktioniert
        IncludeSound = true;

        if (value == SchallBeitragTyp.Erzeugung)
        {
            SoundIsSource = true;
            SoundIsDamper = false;
        }
        else
        {
            SoundIsSource = false;
            SoundIsDamper = true;
        }
    }

    /// <summary>
    /// Eigengeräusch (Strömungsgeräusch) dieses Apparats aktiv? Das Eigengeräusch
    /// entsteht NACH einer Dämpfung und begrenzt damit die Wirkung eines Schalldämpfers.
    /// Bewusst in <see cref="Params"/> persistiert (Schlüssel "sound_eigen"), damit kein
    /// DTO-Schema geändert werden muss; die Oktavwerte stehen unter lwe_63 … lwe_8000.
    /// </summary>
    public bool SoundHasEigen
    {
        get => Params.TryGetValue("sound_eigen", out var v) && v == "1";
        set
        {
            if (SoundHasEigen == value) return;
            Params["sound_eigen"] = value ? "1" : "";
            OnPropertyChanged();
            // ParamsSummary-Signal -> SchemaViewModel rechnet die Schallkette neu.
            NotifyParamsChanged();
        }
    }

    /// <summary>
    /// Dieses Bauteil ist der Luftauslass (oder Lufteinlass) im Raum. Sein Geräusch entsteht
    /// am Auslass selbst und strahlt direkt in den Raum: Die Raumrechnung zieht dafür keine
    /// Mündungsreflexion ab und teilt es nicht auf die Auslässe auf. Wie
    /// <see cref="SoundHasEigen"/> in <see cref="Params"/> persistiert (Schlüssel "sound_auslass").
    /// </summary>
    public bool SoundIstAuslass
    {
        get => Params.TryGetValue("sound_auslass", out var v) && v == "1";
        set
        {
            if (SoundIstAuslass == value) return;
            Params["sound_auslass"] = value ? "1" : "";
            OnPropertyChanged();
            NotifyParamsChanged();
        }
    }

    // statt: private string? P(string key) => Params.TryGetValue(key, out var v) ? v : null;

    private string? PActive(string key)
    {
        // Falls du UseWinterContext + ParamsWinter/ParamsSummer hast:
        // 1) saisonaler Override hat Vorrang
        if (UseWinterContext)
        {
            if (ParamsWinter != null && ParamsWinter.TryGetValue(key, out var vw)) return vw;
        }
        else
        {
            if (ParamsSummer != null && ParamsSummer.TryGetValue(key, out var vs)) return vs;
        }

        // 2) Fallback: Basis-Params
        return Params.TryGetValue(key, out var v) ? v : null;
    }



    // ✅ UML-Verknüpfung: NUR EINMAL definieren
    [ObservableProperty] private string? linkId;

    /// <summary>Optionales importiertes Symbol aus der Schema-Symbolbibliothek
    /// (null = Standardsymbol nach <see cref="Typ"/>).</summary>
    [ObservableProperty] private string? customSymbolId;

    public Dictionary<string, string> Params { get; } = new();


    // Saison-Overrides für einzelne Parameter (z.B. t_out im Winter, dx im Sommer)
    // Regeln/Precedence werden im
    // implementiert (Season-Override > Params).
    public Dictionary<string, string> ParamsSummer { get; } = new();
    public Dictionary<string, string> ParamsWinter { get; } = new();

    public DeviceViewModel(int id, Medium medium, string name, double x, double y)
    {
        Id = id;
        Medium = medium;
        _isFlowReversed = medium is Medium.Abluft or Medium.Fortluft;

        this.name = name;
        this.x = x;
        this.y = y;
        typ = ApparatTyp.Ventilator;
    }

    // ---------- Derived UI Helpers ----------

    public string MediumShort => Medium switch
    {
        Medium.Aussenluft => "AUL",
        Medium.Abluft => "ABL",
        Medium.Zuluft => "ZUL",
        Medium.Fortluft => "FOL",
        _ => "?"
    };

    private bool _isFlowReversed;

    /// <summary>
    /// Die Luft strömt im Schema von rechts nach links; das Symbol ist dann gespiegelt. Startwert
    /// ist die Zu-/Abluftanlage. Das Schema führt den Wert nach der Anlagenart nach: Eine reine
    /// Abluftanlage zeichnet Abluft und Fortluft von links nach rechts.
    /// </summary>
    public bool IsFlowReversed
    {
        get => _isFlowReversed;
        internal set => SetProperty(ref _isFlowReversed, value);
    }

    private bool _symbolStehtKopf;

    /// <summary>
    /// Das Symbol ist an der Waagrechten gespiegelt: die Mischbox, wenn die Abluft unter der Zuluft
    /// liegt – ihre zweite Klappe zeigt dann nach unten zur Abluft. Das Schema führt den Wert nach.
    /// </summary>
    public bool SymbolStehtKopf
    {
        get => _symbolStehtKopf;
        internal set => SetProperty(ref _symbolStehtKopf, value);
    }

    /// <summary>
    /// Bauart-Untertyp (z. B. Befeuchter: Luftwäscher/Dampf, Filter: Elektro/Feinstaub/Fett).
    /// Steuert das Schema-Symbol; beim Befeuchter zusätzlich adiabat/Dampf. Aus Params['bauart'].
    /// </summary>
    public string? Bauart => GetParamActive(Services.Schema.ApparatBauart.ParamKey);

    // Label oben links im Block
    public string RefKey => $"{MediumShort}{Id}";
    
    // Label im Apparat-Rechteck (statt "ZUL7" etc.)
    public string BlockLabel => Typ switch
    {
        ApparatTyp.Mischbox => string.IsNullOrWhiteSpace(LinkId) ? "Umluftklappe" : $"UML {LinkId}",
        ApparatTyp.UmluftAbgriff => string.IsNullOrWhiteSpace(LinkId) ? "UML" : $"UML {LinkId}",
        _ => TypNumber > 0 ? $"{TypShort} {TypNumber}" : TypShort
    };


    public string TypShort => Typ switch
    {
        ApparatTyp.Ventilator => "Vent",
        ApparatTyp.Lufterhitzer => "LE",
        ApparatTyp.Luftkuehler => "LK",
        ApparatTyp.Befeuchter => "BF",

        ApparatTyp.Schalldaempfer => "SD",
        ApparatTyp.Tropfenabscheider => "TA",
        ApparatTyp.Leerteil => "LT",
        ApparatTyp.Regenhut => "RH",

        ApparatTyp.Filter => "Filter",
        ApparatTyp.Geraet => "Gerät",
        ApparatTyp.Mischbox => "UML",
        ApparatTyp.UmluftAbgriff => "UML-Abg",
        _ => Typ.ToString()
    };


    /// <summary>
    /// Controls whether an outer device frame is drawn around this device in the schema UI.
    /// Only <see cref="ApparatTyp.Leerteil"/> and <see cref="ApparatTyp.Geraet"/> intentionally
    /// show a device frame. For all other device types the symbol geometry carries its own visual
    /// boundary (e.g. circles for fans, inner rectangles for registers) and no additional outer
    /// frame is desired.
    /// <para>
    /// Frame ownership rules:
    /// <list type="bullet">
    ///   <item>Inner symbol frame (geometry): defined in <c>HvacSymbolGeometry</c> as explicit lines.</item>
    ///   <item>Outer device frame (UI border): this property, consumed by <c>SchemaView.xaml</c>.</item>
    ///   <item>Selection border (orange): driven by <see cref="IsSelected"/>; always independent.</item>
    ///   <item>DXF export frame: Leerteil/Geraet frames appear via symbol geometry in <c>HvacSymbolGeometry</c>;
    ///         no separate DXF border rectangle is emitted.</item>
    /// </list>
    /// </para>
    /// </summary>
    public bool ShowDeviceFrame => Typ is ApparatTyp.Leerteil or ApparatTyp.Geraet;

    // ---------- ParamsSummary (optional) ----------
    string? P(string key) => GetParamActive(key);


    // Befeuchter: je nach Bauart gilt eine andere Eingabe (Dampf: Δx, adiabat: Ziel-Feuchte)
    private bool IstDampfBefeuchter => DeviceEngine.IsDampfBefeuchtung(Bauart, P("hum_mode"));

    private string BefeuchterZielFeuchte
        => string.IsNullOrWhiteSpace(PActive("rh_target_pct")) ? "90" : PActive("rh_target_pct")!;

    private string BefeuchterZeile()
        => IstDampfBefeuchter
            ? $"Dampf Δx {PActive("dx_gPerKg")} g/kg"
            : $"adiabat auf {BefeuchterZielFeuchte} % r.F.";

    public string ParamsSummary => Typ switch
    {
        ApparatTyp.Ventilator => RequiredDpPa > 0
            ? $"η {P("eta")} %\nΔp {RequiredDpPa:0} Pa"
            : $"η {P("eta")} %",
        ApparatTyp.Lufterhitzer => $"Taus {PActive("t_out")} °C\nVL/RL {P("tw_vl")}/{P("tw_rl")} °C",
        ApparatTyp.Luftkuehler => $"Ts {PActive("t_surface")} °C\nε {P("eps")} %\nVL/RL {P("tw_vl")}/{P("tw_rl")} °C",
        ApparatTyp.Befeuchter => BefeuchterZeile(),

        ApparatTyp.Schalldaempfer => $"Δp {PActive("dp_Pa")} Pa{DaempfungsZeile()}",
        ApparatTyp.Tropfenabscheider => $"Δp {PActive("dp_Pa")} Pa",
        ApparatTyp.Regenhut => $"Δp {PActive("dp_Pa")} Pa",
        ApparatTyp.Leerteil => $"L {PActive("l_mm")} mm",

        ApparatTyp.Filter => $"Δp {PActive("dp_Pa")} Pa",
        ApparatTyp.Geraet => $"Δp {PActive("dp_Pa")} Pa",
        ApparatTyp.Mischbox => $"UML {PActive("uml_pct")} %",
        _ => ""
    };

    /// <summary>
    /// Zweite Kachelzeile des Schalldämpfers: die eingetragene Einfügungsdämpfung bei 250 Hz,
    /// dem Band, in dem Lüftungsgeräusche meist am stärksten stören. Ohne Eintrag keine Zeile –
    /// früher stand dort immer «IL  dB» ohne Zahl.
    /// </summary>
    private string DaempfungsZeile()
    {
        var il = PActive("il_250");
        return string.IsNullOrWhiteSpace(il) ? "" : $"\nIL 250 Hz {il} dB";
    }

    public string TooltipSummary
    {
        get
        {
            var lines = new List<string>();
            lines.Add($"{BlockLabel}  ({MediumShort})");
            if (!string.IsNullOrWhiteSpace(Name) && Name != BlockLabel)
                lines.Add(Name);
            lines.Add("");

            switch (Typ)
            {
                case ApparatTyp.Ventilator:
                    AddLine(lines, "Gesamtwirkungsgrad", P("eta"), "%");
                    if (RequiredDpPa > 0) AddLine(lines, "Druckerhöhung", $"{RequiredDpPa:0}", "Pa");
                    break;
                case ApparatTyp.Lufterhitzer:
                    AddLine(lines, "Austrittstemperatur", PActive("t_out"), "°C");
                    AddLine(lines, "Vorlauf / Rücklauf", $"{P("tw_vl")} / {P("tw_rl")}", "°C");
                    AddLine(lines, "Medium c_p", P("cp_medium"), "kJ/(kg·K)");
                    AddLine(lines, "Medium ρ", P("rho_medium"), "kg/m³");
                    AddLine(lines, "Hydr. Schaltung", P("hydraulic_circuit"), "");
                    break;
                case ApparatTyp.Luftkuehler:
                    AddLine(lines, "Oberflächentemp.", PActive("t_surface"), "°C");
                    AddLine(lines, "Wirkungsgrad ε", P("eps"), "%");
                    AddLine(lines, "Vorlauf / Rücklauf", $"{P("tw_vl")} / {P("tw_rl")}", "°C");
                    AddLine(lines, "Medium c_p", P("cp_medium"), "kJ/(kg·K)");
                    AddLine(lines, "Medium ρ", P("rho_medium"), "kg/m³");
                    AddLine(lines, "Hydr. Schaltung", P("hydraulic_circuit"), "");
                    break;
                case ApparatTyp.Befeuchter:
                    if (IstDampfBefeuchter)
                        AddLine(lines, "Dampf, Δx", PActive("dx_gPerKg"), "g/kg");
                    else
                        AddLine(lines, "Adiabat, r.F. Ziel", BefeuchterZielFeuchte, "%");
                    break;
                case ApparatTyp.Schalldaempfer:
                    AddLine(lines, "Druckverlust", PActive("dp_Pa"), "Pa");
                    AddLine(lines, "Einfügungsdämpfung 250 Hz", PActive("il_250"), "dB");
                    break;
                case ApparatTyp.Filter:
                case ApparatTyp.Geraet:
                case ApparatTyp.Tropfenabscheider:
                case ApparatTyp.Regenhut:
                    AddLine(lines, "Druckverlust", PActive("dp_Pa"), "Pa");
                    break;
                case ApparatTyp.Leerteil:
                    AddLine(lines, "Länge", PActive("l_mm"), "mm");
                    break;
                case ApparatTyp.Mischbox:
                    AddLine(lines, "Umluftanteil", PActive("uml_pct"), "%");
                    break;
            }

            if (InletState is not null || OutletState is not null)
            {
                lines.Add("");
                if (InletState is not null)
                    lines.Add($"Eintritt:  {FormatStateCompact(InletState.Value)}");
                if (OutletState is not null)
                    lines.Add($"Austritt:  {FormatStateCompact(OutletState.Value)}");
            }

            if (!string.IsNullOrWhiteSpace(StatusText) && StatusText != "—")
            {
                lines.Add("");
                lines.Add(StatusText);
            }

            return string.Join("\n", lines);
        }
    }

    private static string FormatStateCompact(AirState s) =>
        $"{s.T_C:0.0} °C  |  {s.Rh_Percent:0} % rF  |  {s.X_gPerKg:0.0} g/kg";

    private static void AddLine(List<string> lines, string label, string? value, string unit)
    {
        if (string.IsNullOrWhiteSpace(value)) return;
        lines.Add($"{label,-22} {value,8} {unit}");
    }


    public void NotifyParamsChanged()
    {
        OnPropertyChanged(nameof(ParamsSummary));
        OnPropertyChanged(nameof(TooltipSummary));
        OnPropertyChanged(nameof(Bauart)); // Schema-Symbol neu zeichnen, wenn Bauart wechselt
    }
    private bool IsSeasonalParam(string key) =>
        ApparatUtilities.IsSeasonalParam(Typ, key);

    public string? GetParamActive(string key)
    {
        if (IsSeasonalParam(key))
        {
            var dict = UseWinterContext ? ParamsWinter : ParamsSummer;
            if (dict.TryGetValue(key, out var v)) return v;
        }
        return Params.TryGetValue(key, out var v2) ? v2 : null;
    }


    // ---------- Change Hooks ----------

    partial void OnTypChanged(ApparatTyp value)
    {
        // Standard-Saisonaktivierung pro Apparattyp:
        // - Lufterhitzer: nur Winter
        // - Luftkühler: nur Sommer
        switch (value)
        {
            case ApparatTyp.Lufterhitzer:
                ActiveSummer = false;
                ActiveWinter = true;
                break;

            case ApparatTyp.Luftkuehler:
                ActiveSummer = true;
                ActiveWinter = false;
                break;

            default:
                ActiveSummer = true;
                ActiveWinter = true;
                break;
        }

        OnPropertyChanged(nameof(TypShort));
        OnPropertyChanged(nameof(BlockLabel));
        OnPropertyChanged(nameof(ShowDeviceFrame));

        // Defaults nur setzen, wenn noch nichts definiert ist (überschreibt keine User-Einstellungen)
        if (!IncludeSound && !SoundIsSource && !SoundIsDamper)
        {
            if (value == ApparatTyp.Schalldaempfer)
            {
                IncludeSound = true;
                SoundIsDamper = true;
                SoundIsSource = false;
            }
            else if (value == ApparatTyp.Ventilator)
            {
                IncludeSound = true;
                SoundIsSource = true;
                SoundIsDamper = false;
            }
            else if (value == ApparatTyp.Geraet)
            {
                IncludeSound = true;
                SoundIsSource = true;
                SoundIsDamper = false;
                SoundMode = SchallBeitragTyp.Erzeugung;
            }

        }

        NotifyParamsChanged();
    }



    partial void OnLinkIdChanged(string? value)
    {
        OnPropertyChanged(nameof(BlockLabel));
    }
    partial void OnTypNumberChanged(int value)
    {
        OnPropertyChanged(nameof(BlockLabel));
    }

    partial void OnXChanged(double value)
    {
        // falls du später live Linien updaten willst: hier wäre ein Hook
    }

    partial void OnYChanged(double value)
    {
        // dito
    }

    partial void OnInletStateChanged(AirState? value)
    {
        OnPropertyChanged(nameof(InletText));
        OnPropertyChanged(nameof(TooltipSummary));
    }

    partial void OnOutletStateChanged(AirState? value)
    {
        OnPropertyChanged(nameof(OutletText));
        OnPropertyChanged(nameof(TooltipSummary));
    }
    partial void OnIncludeSoundChanged(bool value)
    {
        // Gerät (AHU): Wird der Schall eingeschaltet und ist noch keine Rolle gewählt, ist es eine
        // Quelle (Lw). Eine bereits gewählte Rolle bleibt – auch die Zusatzzeilen des Schall-Tabs
        // sind vom Typ «Gerät», und ein Dämpfer darf beim Aus- und Wiedereinschalten nicht zur
        // Quelle werden (seine Dämpfungswerte gälten dann nicht mehr).
        if (Typ == ApparatTyp.Geraet && value && !SoundIsSource && !SoundIsDamper)
        {
            SoundIsSource = true;
            SoundIsDamper = false;

            // optional, aber sauber: Modus konsistent halten
            if (SoundMode != SchallBeitragTyp.Erzeugung)
                SoundMode = SchallBeitragTyp.Erzeugung;
        }
    }

}
