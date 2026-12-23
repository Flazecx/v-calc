using CommunityToolkit.Mvvm.ComponentModel;
using Lueftungstool.Core.Loads;
using Lueftungstool.Core.Psychrometrics;
using Lueftungstool.Wpf.Helpers;
using Lueftungstool.Wpf.Models;
using System;

namespace Lueftungstool.Wpf.ViewModels;

public partial class RoomRowViewModel : ObservableObject
{
    /// <summary>Stable unique identifier for this room (used for Anlagenauslegung assignments).</summary>
    public string RoomId { get; internal set; } = Guid.NewGuid().ToString("N");

    [ObservableProperty] private string raumnummer = "";  // Raum-Nr. (frei, z.B. 1.01 / EG-05)
    [ObservableProperty] private string name = "";
    [ObservableProperty] private string nutzung = "";

    // Struktur (Gruppierung im Raumbuch)
    [ObservableProperty] private string geschoss = "";  // z.B. UG / EG / 1.OG
    [ObservableProperty] private string bereich = "";    // z.B. Lüftungszone / Brandabschnitt

    /// <summary>Häkchen im Auswahl-Modus des Raumbuchs — reiner UI-Zustand,
    /// wird weder persistiert noch beim Duplizieren übernommen.</summary>
    [ObservableProperty] private bool isChecked;

    // Basis
    [ObservableProperty] private double area_m2;     // ANR [m²]
    [ObservableProperty] private int persons;        // P [-]

    // (noch vorhanden, falls du es später wieder brauchst)
    [ObservableProperty] private double roomVolume_m3 = 60;
    // Luftwechsel-Vorgabe [1/h]: Mindest-Luftmenge = Luftwechsel × Raumvolumen (0 = keine Vorgabe)
    [ObservableProperty] private double ach_1h = 0;

    // Defaults aus Nutzungsdaten (Excel-Notation: qV,e,P / qV,e)
    [ObservableProperty] private double vdotPerPerson_m3h = 30; // qV,e,P [m³/h]
    [ObservableProperty] private double vdotPerArea_m3h = 2;    // qV,e   [m³/(m²·h)]

    [ObservableProperty] private bool overrideVdotPerPerson;
    [ObservableProperty] private bool overrideVdotPerArea;

    // NEU: Schall + Lasten + ΔT
    [ObservableProperty] private double lH_dBA = 35;                 // LH [dB(A)]
    [ObservableProperty] private double phiInt_Wm2 = 0;              // Φint [W/m²]
    [ObservableProperty] private double gInt_ghm2 = 0;               // gint [g/(h·m²)]
    [ObservableProperty] private double phiP_Wp = 0;                 // ΦP [W/Pers]
    [ObservableProperty] private double gP_ghp = 0;                  // gP [g/h·Pers]
    [ObservableProperty] private double deltaT_SupIda_K = 6;          // ΔT(SUP–IDA) [K]

    // Altfeld älterer Projektdateien: wird mitgespeichert, aber für keine Rechnung mehr benutzt.
    // Gerechnet wird mit ΦP und gP des Raums.
    [ObservableProperty] private ActivityLevel activityLevel = ActivityLevel.Sitzend;

    // Issue #424: Kopplung an die Personendaten-Bibliothek.
    // PersonenAktivitaet ist eine Name-Referenz auf eine Bibliothekszeile (Katalog).
    // Beim (Neu-)Setzen überträgt RoomsViewModel deren sensible/latente Wärme in
    // ΦP/gP und die Bemerkung in Notiz (Aktivität = Leitwert). Die Werte bleiben als
    // Snapshot am Raum, damit dieser gültig bleibt, auch wenn die Bibliothek sich ändert.
    [ObservableProperty] private string? personenAktivitaet;
    [ObservableProperty] private string? notiz;

    // Room air quality category (Raumluftqualitätsstufe)
    [ObservableProperty] private RoomAirQualityCategory airQualityCategory = RoomAirQualityCategory.Category2;

    // Airflow sizing method: by air quality level or manual (Nutzungsdaten rates)
    [ObservableProperty] private AirflowSizingMethod sizingMethod = AirflowSizingMethod.Manuell;

    // Hygienic airflow correction factors
    [ObservableProperty] private double ventilationEffectiveness = 1.0;  // epsilon_v [-] (neutral default)
    [ObservableProperty] private double outdoorAirFraction = 1.0;        // x_AUL [-] (neutral default)

    // Überströmung (Transfer Air)
    [ObservableProperty] private double transferAirflow_m3h;             // Abluft die an einen anderen Raum geht [m³/h]
    [ObservableProperty] private string? transferTargetRoomId;           // RoomId des Zielraums

    // Druckverhältnis (Phase 7)
    // Vorzeichenkonvention: > 0 = Überdruck (ZUL > ABL), < 0 = Unterdruck (ABL > ZUL), = 0 = neutral
    [ObservableProperty] private double pressureOffsetAirflow_m3h;       // ΔV̇ Druck [m³/h], vorzeichenbehaftet

    /// <summary>Incoming transfer air from other rooms that target this room. Set externally by RoomsViewModel.</summary>
    private double _incomingTransferAir_m3h;
    public double IncomingTransferAir_m3h
    {
        get => _incomingTransferAir_m3h;
        set { if (SetProperty(ref _incomingTransferAir_m3h, value)) { OnPropertyChanged(nameof(VdotRequired_m3h)); } }
    }

    /// <summary>Human-readable summary of incoming transfer air sources. Set by RoomsViewModel.</summary>
    private string _incomingTransferSources = "";
    public string IncomingTransferSources
    {
        get => _incomingTransferSources;
        set => SetProperty(ref _incomingTransferSources, value);
    }

    [ObservableProperty] private bool overrideLH;
    [ObservableProperty] private bool overridePhiInt;
    [ObservableProperty] private bool overrideGInt;
    [ObservableProperty] private bool overridePhiP;
    [ObservableProperty] private bool overrideGP;
    [ObservableProperty] private bool overrideDeltaT;

    // Thermik-Stellgrössen (werden im MainViewModel beim Projekt-Load gesetzt)
    [ObservableProperty] private double deltaT_K = 6.0;      // ΔT(SUP–IDA) [K]
    [ObservableProperty] private double deltaX_gkg = 0.0;    // Δx [g/kg] (optional)

    // Übergang: MainViewModel ruft das beim Projekt-Load auf.
    public void ApplyProjectValues(RoomProjectData data)
    {
        // Basis
        Raumnummer = data.Raumnummer?.Trim() ?? "";
        Name = data.Name?.Trim() ?? "";
        Nutzung = data.Nutzung?.Trim() ?? "";
        Geschoss = data.Geschoss?.Trim() ?? "";
        Bereich = data.Bereich?.Trim() ?? "";

        // Issue #424: früh setzen, damit der OnPersonenAktivitaetChanged-Callback die
        // Override-Flags zurücksetzt, BEVOR sie unten (:145–149) autoritativ aus data
        // gesetzt werden. Der persistierte ΦP/gP-Snapshot bleibt so erhalten (kein
        // Auto-Refill, da der Raum zu diesem Zeitpunkt noch nicht in RoomsViewModel abonniert ist).
        PersonenAktivitaet = data.PersonenAktivitaet;
        Notiz = data.Notiz;

        Area_m2 = data.Area_m2;
        Persons = data.Persons;
        RoomVolume_m3 = data.RoomVolume_m3;
        Ach_1h = data.Ach_1h;

        // Activity level for occupant loads
        ActivityLevel = data.ActivityLevel;

        // Room air quality category
        AirQualityCategory = data.AirQualityCategory;

        // Airflow sizing method
        SizingMethod = data.SizingMethod;

        // Hygienic airflow correction factors
        VentilationEffectiveness = data.VentilationEffectiveness;
        OutdoorAirFraction = data.OutdoorAirFraction;

        // Hygiene-Ansätze
        VdotPerPerson_m3h = data.VdotPerPerson_m3h;
        VdotPerArea_m3h = data.VdotPerArea_m3h;
        OverrideVdotPerPerson = data.OverrideVdotPerPerson;
        OverrideVdotPerArea = data.OverrideVdotPerArea;

        // Migration legacy -> Excel-Felder im RoomRowViewModel
        // LH ≈ LAsoll
        LH_dBA = data.LaSoll_dBA;
        PhiInt_Wm2 = data.QintSens_Wm2;
        PhiP_Wp = data.QpersSens_Wp;

        // latent: W -> g/h (g/h ≈ 1.44 * W)
        static double W_to_gh(double w) => w * 1.44;
        GInt_ghm2 = W_to_gh(data.QintLat_Wm2);
        GP_ghp = W_to_gh(data.QpersLat_Wp);

        // ΔT (SUP–IDA)
        DeltaT_SupIda_K = data.DeltaT_K;

        // optional (falls du's behalten willst)
        DeltaT_K = data.DeltaT_K;
        DeltaX_gkg = data.DeltaX_gkg;

        // Overrides legacy -> neue Override-Flags
        OverrideLH = data.OverrideLAsoll;
        OverridePhiInt = data.OverrideQintSens;
        OverrideGInt = data.OverrideQintLat;
        OverridePhiP = data.OverrideQpersSens;
        OverrideGP = data.OverrideQpersLat;

        // DeltaT-Override: im alten Call nicht vorhanden, deshalb konservativ:
        OverrideDeltaT = true;
    }


    private bool _suppressOverrideTracking;

    public void ApplyStammdaten(
        double perPerson_m3h, double perArea_m3hm2,
        double lh_dBA,
        double phiInt_Wm2, double gInt_ghm2,
        double phiP_Wp, double gP_ghp,
        double deltaT_K,
        bool applyPerson, bool applyArea,
        bool applyLH,
        bool applyPhiInt, bool applyGInt,
        bool applyPhiP, bool applyGP,
        bool applyDeltaT)
    {
        _suppressOverrideTracking = true;

        if (applyPerson)
        {
            VdotPerPerson_m3h = perPerson_m3h;
            OverrideVdotPerPerson = false;
        }
        if (applyArea)
        {
            VdotPerArea_m3h = perArea_m3hm2;
            OverrideVdotPerArea = false;
        }

        if (applyLH)
        {
            LH_dBA = lh_dBA;
            OverrideLH = false;
        }
        if (applyPhiInt)
        {
            PhiInt_Wm2 = phiInt_Wm2;
            OverridePhiInt = false;
        }
        if (applyGInt)
        {
            GInt_ghm2 = gInt_ghm2;
            OverrideGInt = false;
        }
        if (applyPhiP)
        {
            PhiP_Wp = phiP_Wp;
            OverridePhiP = false;
        }
        if (applyGP)
        {
            GP_ghp = gP_ghp;
            OverrideGP = false;
        }
        if (applyDeltaT)
        {
            DeltaT_SupIda_K = deltaT_K;
            OverrideDeltaT = false;
        }

        _suppressOverrideTracking = false;
        RaiseAll();
    }

    /// <summary>
    /// Issue #424: Überträgt die Werte einer Personendaten-Bibliothekszeile in den Raum.
    /// Wird von <see cref="RoomsViewModel"/> aufgerufen (dort ist die Bibliothek bekannt).
    /// ΦP/gP werden ohne Auslösen des Override-Flags gesetzt (wie <see cref="ApplyStammdaten"/>);
    /// die Notiz wird nur bei explizitem Aktivitätswechsel (applyNotiz) überschrieben.
    /// </summary>
    public void ApplyPersonenAktivitaet(
        double phiP_Wp, double gP_ghp, string? notiz,
        bool applyPhiP, bool applyGP, bool applyNotiz)
    {
        _suppressOverrideTracking = true;
        if (applyPhiP)
        {
            PhiP_Wp = phiP_Wp;
            OverridePhiP = false;
        }
        if (applyGP)
        {
            GP_ghp = gP_ghp;
            OverrideGP = false;
        }
        _suppressOverrideTracking = false;

        if (applyNotiz) Notiz = notiz ?? "";

        RaiseAll();
    }

    // --- Abgeleitete Grössen (Excel-Kürzel) ---

    // UI mode indicators
    public bool IsStufenMode => SizingMethod == AirflowSizingMethod.Stufe;

    /// <summary>Hinweis, wenn nach Stufe bemessen wird, für die Stufe aber keine Luftraten hinterlegt sind.</summary>
    public string LuftratenWarningText
        => IsStufenMode && !HygienicAirflowParameters.IsDefined(AirQualityCategory)
            ? $"Für Stufe {(int)AirQualityCategory} sind keine Luftraten hinterlegt – unter «Daten → Eigene Vorgaben…» eintragen."
            : "";

    /// <summary>Rechnet den Raum neu, nachdem sich die hinterlegten Luftraten geändert haben.</summary>
    public void RefreshLuftraten() => RaiseAll();

    // --- Hygienic outdoor-air sizing (category-based) ---

    /// <summary>
    /// Base hygienic outdoor-air volume flow from room air quality category.
    /// Formula: V̇_AUL,hyg,0 = n * q_p + A * q_B
    /// where q_p and q_B are category-dependent parameters.
    /// </summary>
    public double V_AUL_hyg_0_m3h =>
        HygienicAirflowParameters.CalculateBaseOutdoorAirflow(AirQualityCategory, Persons, Area_m2);

    /// <summary>
    /// Hygienic outdoor-air volume flow corrected by ventilation effectiveness.
    /// Formula: V̇_AUL,hyg = V̇_AUL,hyg,0 / epsilon_v
    /// </summary>
    public double V_AUL_hyg_m3h
    {
        get
        {
            var eff = VentilationEffectiveness;
            // Prevent division by zero or negative values
            if (eff <= 0.0) eff = 1.0;
            return V_AUL_hyg_0_m3h / eff;
        }
    }

    /// <summary>
    /// Hygienic supply-air volume flow derived from outdoor-air requirement.
    /// Formula: V̇_ZUL,hyg = V̇_AUL,hyg / x_AUL
    /// </summary>
    public double V_ZUL_hyg_m3h
    {
        get
        {
            var fraction = OutdoorAirFraction;
            // Prevent division by zero or negative values
            if (fraction <= 0.0) fraction = 1.0;
            return V_AUL_hyg_m3h / fraction;
        }
    }

    /// <summary>
    /// Explanation of the hygienic airflow calculation method applied.
    /// </summary>
    public string HygienicMethodLabel
    {
        get
        {
            var hasEffCorrection = Math.Abs(VentilationEffectiveness - 1.0) > 0.001;
            var hasFractionCorrection = Math.Abs(OutdoorAirFraction - 1.0) > 0.001;

            if (hasEffCorrection && hasFractionCorrection)
                return "Hygienisch, mit ε_v und x_AUL korrigiert";
            if (hasEffCorrection)
                return "Hygienisch, mit Lüftungseffektivität korrigiert";
            if (hasFractionCorrection)
                return "Hygienisch, auf Zuluft mit Außenluftanteil umgerechnet";

            return "Hygienisch aus Personen + Fläche";
        }
    }

    /// <summary>Aussenluftanteil der Zuluft in Prozent (Eingabefeld); 100 % = reine Aussenluft.</summary>
    public double AussenluftanteilProzent
    {
        get => OutdoorAirFraction * 100.0;
        set
        {
            if (IstGueltigerAussenluftanteil(value / 100.0)) OutdoorAirFraction = value / 100.0;
            OnPropertyChanged();
        }
    }

    /// <summary>Rechenweg vom Bedarf der Stufe zur Zuluft des Raums, als Text unter den beiden Eingaben.</summary>
    public string HygieneKorrekturText
    {
        get
        {
            if (!IsStufenMode) return "Wirkt nur bei Bemessung nach RLQ-Stufe.";
            if (V_AUL_hyg_0_m3h <= 0.0) return "";

            var text = $"Bedarf {V_AUL_hyg_0_m3h:0} m³/h";
            if (Math.Abs(VentilationEffectiveness - 1.0) > 0.001) text += $" ÷ {VentilationEffectiveness:0.##}";
            if (Math.Abs(OutdoorAirFraction - 1.0) > 0.001) text += $" ÷ {OutdoorAirFraction:0.##}";
            return text + $" = {V_ZUL_hyg_m3h:0} m³/h Zuluft";
        }
    }

    // Luftraten, mit denen gerechnet wird: bei «Manuell» die am Raum eingetragenen, bei
    // «Nach RLQ-Stufe» die für die Stufe hinterlegten Raten. Dieselben Werte stehen in den
    // Spalten «Luftmenge pro Fläche / pro Person» (dort bei Stufen-Bemessung gesperrt).
    public double RateJeFlaecheWirksam
        => IsStufenMode ? HygienicAirflowParameters.GetAreaRate(AirQualityCategory) : VdotPerArea_m3h;

    public double RateJePersonWirksam
        => IsStufenMode ? HygienicAirflowParameters.GetPersonRate(AirQualityCategory) : VdotPerPerson_m3h;

    /// <summary>Spalte «Luftmenge pro Fläche»: zeigt die wirksame Rate; eine Eingabe gilt nur bei «Manuell».</summary>
    public double RateJeFlaecheAnzeige
    {
        get => RateJeFlaecheWirksam;
        set { if (!IsStufenMode) VdotPerArea_m3h = value; }
    }

    /// <summary>Spalte «Luftmenge pro Person»: zeigt die wirksame Rate; eine Eingabe gilt nur bei «Manuell».</summary>
    public double RateJePersonAnzeige
    {
        get => RateJePersonWirksam;
        set { if (!IsStufenMode) VdotPerPerson_m3h = value; }
    }

    // Anteil aus der Fläche: Rate · ANR
    public double Qv_e_ANR_m3h => Area_m2 * RateJeFlaecheWirksam;

    // Anteil aus den Personen: Rate · P
    public double Qv_e_P_P_m3h => Persons * RateJePersonWirksam;

    // sensible Last total (Φint*ANR + ΦP*P)
    public double PhiTot_W => (PhiInt_Wm2 * Area_m2) + (PhiP_Wp * Persons);

    // latente Quelle als Feuchte (für spätere Feuchte-/hx-Logik)
    public double gTot_gh => (GInt_ghm2 * Area_m2) + (GP_ghp * Persons);

    // Issue #427: reine Personen-Wärmelasten (ΦP/gP × Personenzahl), konsistent zu den aus den
    // Personendaten übernommenen Werten (#424) und unabhängig von den internen Lasten (Φint/gint).
    public double PhiPersTot_W => PhiP_Wp * Persons;     // Φ Pers sensibel gesamt [W]
    public double GPersTot_gh => GP_ghp * Persons;       // Φ Pers latent gesamt [g/h]
    public string GPersTot_Tooltip => $"{GPersTot_gh:0} g/h ≈ {GPersTot_gh / 1.44:0} W";

    /// <summary>
    /// Luftdichte im Bezugszustand der Anlage [kg/m³] (Anlagenhöhe, 20 °C). Das Raumbuch
    /// setzt sie aus der Anlagenhöhe; sie bestimmt, wie viel Volumenstrom eine Wärme- oder
    /// Feuchtelast braucht – dieselbe Dichte wie im Schema, in der Energie und im Bericht.
    /// </summary>
    [ObservableProperty] private double airDensity_kgm3 = PlantAir.SeaLevel.DensityKgM3;

    partial void OnAirDensity_kgm3Changed(double value) => RaiseAll();

    // qV,e,C (thermisch, sensibel): Φ / (0.34 · ρ/1.2 · ΔT)
    public double Qv_e_C_m3h
        => (DeltaT_SupIda_K > 0.0001 && AirDensity_kgm3 > 0.0)
            ? (PhiTot_W / (PlantAir.StandardSensibleFactorWhPerM3K * AirDensity_kgm3 / PlantAir.StandardDensityKgM3 * DeltaT_SupIda_K))
            : 0.0;

    // qV,e,X (Feuchte-Volumenstrom): gTot / (ρ · Δx)
    public double Qv_e_X_m3h =>
        (DeltaX_gkg > 0.001 && AirDensity_kgm3 > 0.0)
            ? gTot_gh / (AirDensity_kgm3 * DeltaX_gkg)
            : 0.0;

    // Hygiene-V̇: je nach Auslegungsmethode
    public double Qv_e_Hyg_m3h => SizingMethod switch
    {
        AirflowSizingMethod.Stufe => V_ZUL_hyg_m3h,
        _ => Math.Max(Qv_e_ANR_m3h, Qv_e_P_P_m3h)
    };

    // qV,n (Luftwechsel-Vorgabe): n · V. Ohne Raumvolumen oder ohne Vorgabe kein Beitrag.
    public double Qv_e_Ach_m3h => (Ach_1h > 0.0 && RoomVolume_m3 > 0.0) ? Ach_1h * RoomVolume_m3 : 0.0;

    // qV,prov = max(Hygiene, thermisch, Feuchte, Luftwechsel)  [provisional, unrounded]
    public double QvProv_m3h => Math.Max(
        Math.Max(Qv_e_Hyg_m3h, Qv_e_C_m3h),
        Math.Max(Qv_e_X_m3h, Qv_e_Ach_m3h));

    // qV,red (Platzhalter – im Excel teils identisch, später könnten hier Faktoren rein)  [reduced, unrounded]
    public double QvRed_m3h => QvProv_m3h;

    // qV = roundup auf 10 m³/h wie Excel  [final rounded design value — AUTHORITATIVE]
    public double Qv_m3h => RoundUpTo10(QvRed_m3h);

    // Readability aliases for supply/exhaust
    public double QvSup_m3h => Qv_m3h;

    /// <summary>Luftwechsel, der sich mit der gewählten Luftmenge ergibt [1/h]; 0 ohne Raumvolumen.</summary>
    public double Luftwechsel_1h => RoomVolume_m3 > 0.0 ? Qv_m3h / RoomVolume_m3 : 0.0;

    /// <summary>Raumhöhe, die sich aus Volumen und Fläche ergibt [m]; 0, wenn eine der beiden Angaben fehlt.</summary>
    public double Raumhoehe_m => (Area_m2 > 0.0 && RoomVolume_m3 > 0.0) ? RoomVolume_m3 / Area_m2 : 0.0;

    /// <summary>Hinweis, wenn eine Luftwechsel-Vorgabe ohne Raumvolumen nicht wirken kann.</summary>
    public string LuftwechselHinweisText
        => Ach_1h > 0.0 && !(RoomVolume_m3 > 0.0)
            ? "Luftwechsel-Vorgabe ohne Raumvolumen – sie wird nicht berücksichtigt."
            : RoomVolume_m3 > 0.0 ? $"ergibt {Luftwechsel_1h:0.0} 1/h" : "";

    /// <summary>
    /// Authoritative room airflow used for ALL aggregate totals (room book, Anlage, dashboard).
    /// Equals the final rounded supply airflow – transfer air does NOT reduce supply.
    /// </summary>
    public double VdotRequired_m3h => Qv_m3h;

    // ═══════════════════════════════════════════════════════════════════
    // Phase 1+7: Raumluftbilanz mit Druckverhältnis
    // ═══════════════════════════════════════════════════════════════════

    /// <summary>
    /// Zuluft in den Raum [m³/h].
    /// Bei Überdruck (PressureOffsetAirflow_m3h > 0): Qv_m3h + Offset.
    /// Bei Unterdruck oder neutral: Qv_m3h.
    /// </summary>
    public double SupplyAirflow_m3h => Math.Max(0, Qv_m3h + Math.Max(0, PressureOffsetAirflow_m3h));

    /// <summary>Überströmung die diesen Raum verlässt [m³/h] (≥ 0).</summary>
    public double TransferOutAirflow_m3h => Math.Max(0, TransferAirflow_m3h);

    /// <summary>Überströmung die in diesen Raum einströmt [m³/h] (≥ 0).</summary>
    public double TransferInAirflow_m3h => Math.Max(0, IncomingTransferAir_m3h);

    /// <summary>
    /// Lokale Abluft im Raum [m³/h].
    /// Bei Unterdruck (PressureOffsetAirflow_m3h < 0): Qv_m3h + |Offset|.
    /// Bei Überdruck oder neutral: Qv_m3h.
    /// </summary>
    public double ExtractAirflowLocal_m3h => Math.Max(0, Qv_m3h + Math.Max(0, -PressureOffsetAirflow_m3h));

    /// <summary>
    /// Anlagenwirksame Abluft [m³/h]: Was tatsächlich über das Kanalnetz abgesaugt werden muss.
    /// Formel: max(0, lokale Abluft − Überströmung raus + Überströmung rein)
    /// </summary>
    public double ExtractAirflowToSystem_m3h =>
        Math.Max(0, ExtractAirflowLocal_m3h - TransferOutAirflow_m3h + TransferInAirflow_m3h);

    /// <summary>Drucktendenz dieses Raums [m³/h]. Positiv = Überdruck, negativ = Unterdruck, 0 = neutral.</summary>
    public double PressureDelta_m3h => SupplyAirflow_m3h - ExtractAirflowLocal_m3h;

    /// <summary>Verständliche Drucktendenz-Bezeichnung für die Anzeige.</summary>
    public string PressureTendencyLabel => PressureDelta_m3h switch
    {
        > 0.01  => $"Überdruck (+{PressureDelta_m3h:0} m³/h)",
        < -0.01 => $"Unterdruck ({PressureDelta_m3h:0} m³/h)",
        _       => "Neutral"
    };

    // ═══════════════════════════════════════════════════════════════════════════
    // Phase 4: Überströmungs-Validierung
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary>Available room IDs for transfer target validation. Set externally by RoomsViewModel.</summary>
    private IReadOnlyCollection<string> _availableRoomIds = Array.Empty<string>();
    public IReadOnlyCollection<string> AvailableRoomIds
    {
        get => _availableRoomIds;
        set { _availableRoomIds = value; OnPropertyChanged(nameof(TransferWarningText)); }
    }

    /// <summary>Fachlicher Warntext zur Überströmungskonfiguration (leer = OK).</summary>
    public string TransferWarningText
    {
        get
        {
            // Kein Transfer konfiguriert -> keine Warnung
            if (TransferAirflow_m3h == 0 && string.IsNullOrEmpty(TransferTargetRoomId))
                return "";

            if (TransferAirflow_m3h < 0)
                return "Überströmung darf nicht negativ sein.";

            if (!string.IsNullOrEmpty(TransferTargetRoomId))
            {
                if (TransferTargetRoomId == RoomId)
                    return "Überströmung auf denselben Raum ist nicht zulässig.";

                if (_availableRoomIds.Count > 0 && !_availableRoomIds.Contains(TransferTargetRoomId))
                    return "Zielraum für Überströmung fehlt.";
            }

            if (TransferAirflow_m3h > 0 && string.IsNullOrEmpty(TransferTargetRoomId))
                return "Zielraum für Überströmung fehlt.";

            if (TransferAirflow_m3h > ExtractAirflowLocal_m3h)
                return "Überströmung ist grösser als die lokal verfügbare Abluft.";

            return "";
        }
    }

    // Phase 7: Druckverhältnis-Validierung

    /// <summary>Fachlicher Warntext zum Druck-Offset (leer = OK).</summary>
    public string PressureWarningText
    {
        get
        {
            if (PressureOffsetAirflow_m3h == 0) return "";

            // Offset-Betrag grösser als Basis-Volumenstrom ist physikalisch fragwürdig
            if (Math.Abs(PressureOffsetAirflow_m3h) > Qv_m3h && Qv_m3h > 0)
                return $"Druck-Offset ({PressureOffsetAirflow_m3h:0} m³/h) ist grösser als der Auslegungsvolumenstrom ({Qv_m3h:0} m³/h).";

            return "";
        }
    }

    // Phase 7b: Kombinierte Druck + Überströmung Validierung

    /// <summary>Warntext bei auffälliger Kombination aus Druck-Offset und Überströmung (leer = OK).</summary>
    public string PressureTransferWarningText
    {
        get
        {
            // Nur relevant wenn sowohl Offset als auch Transfer aktiv
            if (PressureOffsetAirflow_m3h == 0 || TransferAirflow_m3h == 0) return "";

            // Überdruckraum mit hoher abgehender Überströmung: ZUL versorgt zwei Pfade
            if (PressureOffsetAirflow_m3h > 0 && TransferOutAirflow_m3h > SupplyAirflow_m3h * 0.5)
                return "Druck-Offset und Überströmung ergeben eine auffällige Raumluftbilanz: Überströmung übersteigt 50 % der Zuluft.";

            // Unterdruckraum mit hoher eingehender Überströmung: ABL wird stark über Transfer erhöht
            if (PressureOffsetAirflow_m3h < 0 && TransferInAirflow_m3h > ExtractAirflowLocal_m3h * 0.5)
                return "Druck-Offset (Unterdruck) und eingehende Überströmung ergeben eine auffällige Raumluftbilanz.";

            return "";
        }
    }

    // --- Tooltip-Properties für berechnete Werte ---
    public string Qv_e_ANR_TooltipText =>
        CalculationTooltipHelper.VdotAreaTooltip(RateJeFlaecheWirksam, Area_m2, Qv_e_ANR_m3h);

    public string QvProv_TooltipText =>
        CalculationTooltipHelper.VdotProvTooltip(
            Qv_e_Hyg_m3h, Qv_e_C_m3h, Qv_e_X_m3h, QvProv_m3h,
            SizingMethod == AirflowSizingMethod.Stufe ? "RLQ-Stufe" : "Manuell",
            Qv_e_Ach_m3h);

    public string Qv_TooltipText =>
        CalculationTooltipHelper.VdotFinalTooltip(QvProv_m3h, Qv_m3h);

    /// <summary>
    /// Rundet den Volumenstrom auf die nächsten 10 m³/h auf. Ein Wert, der rechnerisch genau
    /// auf einer Zehnerstufe liegt, bleibt dort: 50 Personen × 2.2 m³/h ergibt in der
    /// Gleitkomma-Rechnung 110.00000000000001 und darf nicht auf 120 springen.
    /// </summary>
    internal static double RoundUpTo10(double x)
    {
        if (!(x > 0) || double.IsInfinity(x)) return 0;
        return Math.Ceiling(x / 10.0 - 1e-9) * 10.0;
    }

    // --- Change-Callbacks: Override-Tracking + Recalc ---
    partial void OnTransferAirflow_m3hChanged(double value) => RaiseAll();
    partial void OnTransferTargetRoomIdChanged(string? value) => RaiseAll();
    partial void OnPressureOffsetAirflow_m3hChanged(double value) => RaiseAll();

    partial void OnArea_m2Changed(double value) => RaiseAll();
    partial void OnPersonsChanged(int value) => RaiseAll();
    partial void OnRoomVolume_m3Changed(double value) => RaiseAll();
    partial void OnAch_1hChanged(double value) => RaiseAll();
    partial void OnActivityLevelChanged(ActivityLevel value) => RaiseAll();

    // Issue #424: expliziter Wechsel der Personen-Aktivität ist Leitwert →
    // Override-Schutz für ΦP/gP aufheben, damit RoomsViewModel die Werte neu aus der
    // Bibliothek ableiten darf. Die eigentliche Wertübernahme erfolgt in RoomsViewModel
    // (nur dort ist die Personendaten-Bibliothek bekannt). Notiz braucht keinen Callback.
    partial void OnPersonenAktivitaetChanged(string? value)
    {
        if (!_suppressOverrideTracking)
        {
            OverridePhiP = false;
            OverrideGP = false;
        }
        RaiseAll();
    }
    partial void OnAirQualityCategoryChanged(RoomAirQualityCategory value) => RaiseAll();
    // Lüftungseffektivität und Aussenluftanteil: nur physikalisch mögliche Werte. Eine unmögliche
    // Eingabe wird nicht übernommen – das Feld springt auf den bisherigen Wert zurück.
    internal static bool IstGueltigeLueftungseffektivitaet(double wert) => wert > 0.0 && wert <= 2.0;
    internal static bool IstGueltigerAussenluftanteil(double wert) => wert > 0.0 && wert <= 1.0;

    partial void OnVentilationEffectivenessChanged(double oldValue, double newValue)
    {
        if (!IstGueltigeLueftungseffektivitaet(newValue))
        {
            VentilationEffectiveness = IstGueltigeLueftungseffektivitaet(oldValue) ? oldValue : 1.0;
            return;
        }
        RaiseAll();
    }

    partial void OnOutdoorAirFractionChanged(double oldValue, double newValue)
    {
        if (!IstGueltigerAussenluftanteil(newValue))
        {
            OutdoorAirFraction = IstGueltigerAussenluftanteil(oldValue) ? oldValue : 1.0;
            return;
        }
        RaiseAll();
    }
    partial void OnDeltaX_gkgChanged(double value) => RaiseAll();
    partial void OnSizingMethodChanged(AirflowSizingMethod value) => RaiseAll();

    partial void OnVdotPerPerson_m3hChanged(double value)
    {
        if (!_suppressOverrideTracking) OverrideVdotPerPerson = true;
        RaiseAll();
    }

    partial void OnVdotPerArea_m3hChanged(double value)
    {
        if (!_suppressOverrideTracking) OverrideVdotPerArea = true;
        RaiseAll();
    }

    partial void OnLH_dBAChanged(double value)
    {
        if (!_suppressOverrideTracking) OverrideLH = true;
        RaiseAll();
    }

    partial void OnPhiInt_Wm2Changed(double value)
    {
        if (!_suppressOverrideTracking) OverridePhiInt = true;
        RaiseAll();
    }

    partial void OnGInt_ghm2Changed(double value)
    {
        if (!_suppressOverrideTracking) OverrideGInt = true;
        RaiseAll();
    }

    partial void OnPhiP_WpChanged(double value)
    {
        if (!_suppressOverrideTracking) OverridePhiP = true;
        RaiseAll();
    }

    partial void OnGP_ghpChanged(double value)
    {
        if (!_suppressOverrideTracking) OverrideGP = true;
        RaiseAll();
    }

    partial void OnDeltaT_SupIda_KChanged(double value)
    {
        if (!_suppressOverrideTracking) OverrideDeltaT = true;
        RaiseAll();
    }

    void RaiseAll()
    {
        // Hygienic airflow properties
        OnPropertyChanged(nameof(V_AUL_hyg_0_m3h));
        OnPropertyChanged(nameof(V_AUL_hyg_m3h));
        OnPropertyChanged(nameof(V_ZUL_hyg_m3h));
        OnPropertyChanged(nameof(HygienicMethodLabel));
        OnPropertyChanged(nameof(AussenluftanteilProzent));
        OnPropertyChanged(nameof(HygieneKorrekturText));

        // Sizing method UI
        OnPropertyChanged(nameof(IsStufenMode));

        OnPropertyChanged(nameof(RateJeFlaecheWirksam));
        OnPropertyChanged(nameof(RateJePersonWirksam));
        OnPropertyChanged(nameof(RateJeFlaecheAnzeige));
        OnPropertyChanged(nameof(RateJePersonAnzeige));
        OnPropertyChanged(nameof(Qv_e_ANR_m3h));
        OnPropertyChanged(nameof(Qv_e_P_P_m3h));
        OnPropertyChanged(nameof(PhiTot_W));
        OnPropertyChanged(nameof(gTot_gh));
        OnPropertyChanged(nameof(PhiPersTot_W));
        OnPropertyChanged(nameof(GPersTot_gh));
        OnPropertyChanged(nameof(GPersTot_Tooltip));
        OnPropertyChanged(nameof(Qv_e_C_m3h));
        OnPropertyChanged(nameof(Qv_e_X_m3h));
        OnPropertyChanged(nameof(Qv_e_Hyg_m3h));

        OnPropertyChanged(nameof(Qv_e_Ach_m3h));
        OnPropertyChanged(nameof(QvProv_m3h));
        OnPropertyChanged(nameof(Luftwechsel_1h));
        OnPropertyChanged(nameof(Raumhoehe_m));
        OnPropertyChanged(nameof(LuftwechselHinweisText));
        OnPropertyChanged(nameof(QvRed_m3h));
        OnPropertyChanged(nameof(Qv_m3h));

        OnPropertyChanged(nameof(QvSup_m3h));

        OnPropertyChanged(nameof(VdotRequired_m3h));

        // Phase 1: Raumluftbilanz
        OnPropertyChanged(nameof(SupplyAirflow_m3h));
        OnPropertyChanged(nameof(TransferOutAirflow_m3h));
        OnPropertyChanged(nameof(TransferInAirflow_m3h));
        OnPropertyChanged(nameof(ExtractAirflowLocal_m3h));
        OnPropertyChanged(nameof(ExtractAirflowToSystem_m3h));

        // Phase 4: Validierung
        OnPropertyChanged(nameof(LuftratenWarningText));
        OnPropertyChanged(nameof(TransferWarningText));

        // Phase 7: Druckverhältnis
        OnPropertyChanged(nameof(PressureDelta_m3h));
        OnPropertyChanged(nameof(PressureTendencyLabel));
        OnPropertyChanged(nameof(PressureWarningText));

        // Phase 7b: Kombinierte Warnung
        OnPropertyChanged(nameof(PressureTransferWarningText));

        OnPropertyChanged(nameof(Qv_e_ANR_TooltipText));
        OnPropertyChanged(nameof(QvProv_TooltipText));
        OnPropertyChanged(nameof(Qv_TooltipText));
    }

    partial void OnNutzungChanged(string value)
    {
        // Nutzungswechsel -> Stammdaten dürfen wieder greifen
        OverrideVdotPerPerson = false;
        OverrideVdotPerArea = false;

        OverrideLH = false;
        OverridePhiInt = false;
        OverrideGInt = false;
        OverridePhiP = false;
        OverrideGP = false;
        OverrideDeltaT = false;
    }
}
