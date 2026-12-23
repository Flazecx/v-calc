using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lueftungstool.Core.Parsing;
using Lueftungstool.Core.Psychrometrics;
using Lueftungstool.Wpf.Persistence;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Windows.Media;

namespace Lueftungstool.Wpf.ViewModels;

/// <summary>
/// ViewModel für die WRG-Engineering-Analyse.
/// Erlaubt den Vergleich verschiedener WRG-Szenarien zur Unterstützung von Planungsentscheidungen.
/// </summary>
public partial class WrgAnalysisViewModel : ObservableObject
{
    // ── Eingabe: Luftzustände ────────────────────────────────────────────────
    [ObservableProperty] private string outdoorTemp_C = "0";
    [ObservableProperty] private string outdoorRh_Percent = "50";
    [ObservableProperty] private string exhaustTemp_C = "22";
    [ObservableProperty] private string exhaustRh_Percent = "40";
    [ObservableProperty] private string altitude_m = "0";
    [ObservableProperty] private string targetRoomTemp_C = "20";

    // ── Szenarien ────────────────────────────────────────────────────────────
    public ObservableCollection<WrgScenarioInputVm> Scenarios { get; } = new();

    // ── Ergebnisse ───────────────────────────────────────────────────────────
    [ObservableProperty] private string baselineSupplyTemp = "—";
    [ObservableProperty] private string baselineSupplyRh = "—";
    [ObservableProperty] private string baselineSupplyX = "—";

    public ObservableCollection<WrgScenarioResultVm> Results { get; } = new();

    [ObservableProperty] private string summaryText = "";
    [ObservableProperty] private Brush summaryColor = Brushes.Gray;

    // ── Konstruktor ──────────────────────────────────────────────────────────

    public WrgAnalysisViewModel()
    {
        foreach (var szenario in StartSzenarien())
            Scenarios.Add(szenario);

        // Wire up property changes for auto-recalculation
        PropertyChanged += (s, e) =>
        {
            if (e.PropertyName is nameof(OutdoorTemp_C) or nameof(OutdoorRh_Percent)
                or nameof(ExhaustTemp_C) or nameof(ExhaustRh_Percent)
                or nameof(Altitude_m) or nameof(TargetRoomTemp_C))
            {
                Recalculate();
            }

            if (e.PropertyName is nameof(Altitude_m))
                HoehenHinweisMelden();
        };

        foreach (var scenario in Scenarios)
        {
            scenario.PropertyChanged += SzenarioGeaendert;
        }

        Scenarios.CollectionChanged += (s, e) =>
        {
            if (e.NewItems != null)
            {
                foreach (WrgScenarioInputVm item in e.NewItems)
                {
                    item.PropertyChanged += SzenarioGeaendert;
                }
            }
            Recalculate();
        };

        // Die Startwerte sind gültige Eingaben: Das Register zeigt von Anfang an ihr Ergebnis.
        Recalculate();
    }

    /// <summary>
    /// Eine Eingabe am Szenario rechnet neu. Der Hinweis am Szenario ist ein Ergebnis der
    /// Rechnung und löst keine weitere aus.
    /// </summary>
    private void SzenarioGeaendert(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(WrgScenarioInputVm.Hinweis)) return;
        Recalculate();
    }

    // ── Startwerte, Speichern, Laden ─────────────────────────────────────────

    private const string StartOutdoorTemp_C = "0";
    private const string StartOutdoorRh_Percent = "50";
    private const string StartExhaustTemp_C = "22";
    private const string StartExhaustRh_Percent = "40";
    private const string StartAltitude_m = "0";
    private const string StartTargetRoomTemp_C = "20";

    /// <summary>Die drei Szenarien, mit denen ein neues Projekt beginnt (frei gewählte Beispiele).</summary>
    private static IEnumerable<WrgScenarioInputVm> StartSzenarien()
    {
        yield return new WrgScenarioInputVm { Name = "Sensibel 70%", SensibleEfficiency = "70", LatentEfficiency = "0", IsEnabled = true };
        yield return new WrgScenarioInputVm { Name = "Sensibel 80%", SensibleEfficiency = "80", LatentEfficiency = "0", IsEnabled = true };
        yield return new WrgScenarioInputVm { Name = "Enthalpie 80%/60%", SensibleEfficiency = "80", LatentEfficiency = "60", IsEnabled = false };
    }

    /// <summary>Eingaben für die Projektdatei.</summary>
    public WrgVergleichDto ToDto() => new()
    {
        OutdoorTemp_C = OutdoorTemp_C,
        OutdoorRh_Percent = OutdoorRh_Percent,
        ExhaustTemp_C = ExhaustTemp_C,
        ExhaustRh_Percent = ExhaustRh_Percent,
        Altitude_m = Altitude_m,
        TargetRoomTemp_C = TargetRoomTemp_C,
        Szenarien = Scenarios.Select(s => new WrgSzenarioDto
        {
            Name = s.Name,
            SensibleEfficiency = s.SensibleEfficiency,
            LatentEfficiency = s.LatentEfficiency,
            IsEnabled = s.IsEnabled,
        }).ToList(),
    };

    /// <summary>
    /// Übernimmt die Eingaben einer Projektdatei. Ohne Angabe (null) gelten die Startwerte eines
    /// neuen Projekts; eine Datei ohne Szenarien erhält die Start-Szenarien.
    /// </summary>
    public void ApplyDto(WrgVergleichDto? dto)
    {
        OutdoorTemp_C = dto?.OutdoorTemp_C ?? StartOutdoorTemp_C;
        OutdoorRh_Percent = dto?.OutdoorRh_Percent ?? StartOutdoorRh_Percent;
        ExhaustTemp_C = dto?.ExhaustTemp_C ?? StartExhaustTemp_C;
        ExhaustRh_Percent = dto?.ExhaustRh_Percent ?? StartExhaustRh_Percent;
        Altitude_m = dto?.Altitude_m ?? StartAltitude_m;
        TargetRoomTemp_C = dto?.TargetRoomTemp_C ?? StartTargetRoomTemp_C;

        var szenarien = dto?.Szenarien is { Count: > 0 } liste
            ? liste.Select(s => new WrgScenarioInputVm
            {
                Name = s.Name ?? "",
                SensibleEfficiency = s.SensibleEfficiency ?? "",
                LatentEfficiency = s.LatentEfficiency ?? "",
                IsEnabled = s.IsEnabled,
            })
            : StartSzenarien();

        Scenarios.Clear();
        foreach (var szenario in szenarien.ToList())
            Scenarios.Add(szenario);       // meldet sich über CollectionChanged zur Neuberechnung an
    }

    // ── Höhe des Projekts ────────────────────────────────────────────────────

    private double? _projektHoehe_m;

    /// <summary>
    /// Höhe über Meer aus den Projektdaten; null, wenn dort keine eingetragen ist. Der Vergleich
    /// rechnet mit seiner eigenen Höhe – diese Angabe dient nur dem Hinweis und der Übernahme
    /// auf Knopfdruck, damit ein gespeicherter Vergleich sein Ergebnis behält.
    /// </summary>
    public double? ProjektHoehe_m
    {
        get => _projektHoehe_m;
        set
        {
            if (SetProperty(ref _projektHoehe_m, value))
                HoehenHinweisMelden();
        }
    }

    /// <summary>Wahr, wenn das Projekt eine andere Höhe nennt als dieser Vergleich.</summary>
    public bool HoeheWeichtAb
        => ProjektHoehe_m is double projekt
           && Parse.DoubleOrNull(Altitude_m) is double hier
           && Math.Abs(projekt - hier) > 0.5;

    /// <summary>Hinweis auf die abweichende Höhe des Projekts; leer, wenn beide gleich sind.</summary>
    public string HoehenHinweis
        => HoeheWeichtAb && ProjektHoehe_m is double projekt
            ? $"Das Projekt liegt auf {Zahl(projekt, 0)} m ü. M."
            : "";

    private void HoehenHinweisMelden()
    {
        OnPropertyChanged(nameof(HoeheWeichtAb));
        OnPropertyChanged(nameof(HoehenHinweis));
    }

    [RelayCommand]
    private void ProjektHoeheUebernehmen()
    {
        if (ProjektHoehe_m is double projekt)
            Altitude_m = projekt.ToString("0.#", CultureInfo.InvariantCulture);
    }

    // ── Commands ─────────────────────────────────────────────────────────────

    [RelayCommand]
    private void AddScenario()
    {
        var newScenario = new WrgScenarioInputVm
        {
            Name = $"Szenario {Scenarios.Count + 1}",
            SensibleEfficiency = "75",
            LatentEfficiency = "0",
            IsEnabled = true
        };
        Scenarios.Add(newScenario);
    }

    [RelayCommand]
    private void RemoveScenario(WrgScenarioInputVm scenario)
    {
        if (Scenarios.Count > 1)
        {
            Scenarios.Remove(scenario);
        }
    }

    [RelayCommand]
    private void Calculate()
    {
        Recalculate();
    }

    // ── Berechnung ───────────────────────────────────────────────────────────

    /// <summary>Tiefste Lufttemperatur, mit der gerechnet wird [°C].</summary>
    internal const double MinTemperatur_C = -50.0;

    /// <summary>Höchste Lufttemperatur, mit der gerechnet wird [°C].</summary>
    internal const double MaxTemperatur_C = 80.0;

    private void Recalculate()
    {
        try
        {
            if (!TryParseInputs(out var outdoorAir, out var exhaustAir, out var height, out var targetTemp, out var fehler))
            {
                ClearResults();
                foreach (var s in Scenarios) s.Hinweis = "";
                SummaryText = fehler;
                SummaryColor = Brushes.Orange;
                return;
            }

            // Szenarien prüfen: Ein Szenario mit unbrauchbarer Eingabe wird nicht gerechnet und
            // sagt am Szenario selbst, warum.
            var enabledScenarios = new List<WrgScenarioInput>();
            var nichtGerechnet = 0;
            foreach (var s in Scenarios)
            {
                if (!s.IsEnabled)
                {
                    s.Hinweis = "";
                    continue;
                }

                s.Hinweis = PruefeSzenario(s, out var epsT, out var epsX);
                if (s.Hinweis.Length > 0)
                {
                    nichtGerechnet++;
                    continue;
                }

                enabledScenarios.Add(new WrgScenarioInput(
                    ScenarioName: s.Name,
                    OutdoorAir: outdoorAir,
                    ExhaustAir: exhaustAir,
                    SensibleEfficiency_Percent: epsT,
                    LatentEfficiency_Percent: epsX,
                    Height_m: height));
            }

            if (enabledScenarios.Count == 0)
            {
                ClearResults();
                SummaryText = nichtGerechnet > 0
                    ? "Kein Szenario mit brauchbaren Wirkungsgraden – siehe Hinweis am Szenario."
                    : "Kein Szenario angehakt.";
                SummaryColor = Brushes.Orange;
                return;
            }

            // Run comparison
            var request = new WrgComparisonRequest(enabledScenarios, targetTemp);
            var result = WrgAnalyzer.CompareScenarios(request);

            // Update baseline
            BaselineSupplyTemp = Zahl(result.Baseline.SupplyAir.T_C, 1);
            BaselineSupplyRh = Zahl(result.Baseline.SupplyAir.Rh_Percent, 1);
            BaselineSupplyX = Zahl(result.Baseline.SupplyAir.X_gPerKg, 2);

            // Update results
            Results.Clear();
            foreach (var scenarioResult in result.ScenarioResults)
            {
                Results.Add(new WrgScenarioResultVm
                {
                    ScenarioName = scenarioResult.ScenarioName,
                    SupplyTemp_C = Zahl(scenarioResult.SupplyAir.T_C, 1),
                    SupplyRh_Percent = Zahl(scenarioResult.SupplyAir.Rh_Percent, 1),
                    SupplyX_gPerKg = Zahl(scenarioResult.SupplyAir.X_gPerKg, 2),
                    TemperatureLift_K = Zahl(scenarioResult.TemperatureLift_K, 1),
                    EnthalpyGain_kJPerKg = Zahl(scenarioResult.EnthalpyGain_kJPerKg, 1),
                    MoistureGain_gPerKg = Zahl(scenarioResult.MoistureGain_gPerKg, 2),
                    ExhaustTemp_C = Zahl(scenarioResult.ExhaustOutlet.T_C, 1),
                    Coverage = scenarioResult.DemandCoverage_Percent is double deckung
                        ? Zahl(deckung, 0) + " %"
                        : "–",
                    RemainingToTarget_K = Zahl(scenarioResult.RemainingToTarget_K, 1),
                    Hinweis = scenarioResult.Note ?? "",
                });
            }

            // Update summary
            SummaryText = (result.Summary ?? "")
                + (nichtGerechnet == 1 ? " Ein Szenario ist nicht gerechnet – siehe Hinweis am Szenario."
                    : nichtGerechnet > 1 ? $" {nichtGerechnet} Szenarien sind nicht gerechnet – siehe Hinweis am Szenario."
                    : "");
            SummaryColor = result.Beneficial ? Brushes.Green : Brushes.Orange;
        }
        catch (Exception ex)
        {
            ClearResults();
            SummaryText = $"Fehler bei der Berechnung: {ex.Message}";
            SummaryColor = Brushes.Red;
        }
    }

    private bool TryParseInputs(
        out AirState outdoorAir,
        out AirState exhaustAir,
        out double height,
        out double targetTemp,
        out string fehler)
    {
        outdoorAir = default;
        exhaustAir = default;
        height = 0.0;
        targetTemp = 20.0;

        fehler = PruefeEingaben(out var tOut, out var rhOut, out var tExh, out var rhExh, out height, out targetTemp);
        if (fehler.Length > 0)
            return false;

        outdoorAir = Psychrometrics.StateFrom_TRh(tOut, rhOut, height);
        exhaustAir = Psychrometrics.StateFrom_TRh(tExh, rhExh, height);

        return true;
    }

    /// <summary>
    /// Liest die sechs Eingaben und nennt die erste, mit der sich nicht rechnen lässt. Werte
    /// ausserhalb des Rechenbereichs werden gemeldet, nicht stillschweigend begrenzt.
    /// </summary>
    private string PruefeEingaben(
        out double tOut, out double rhOut, out double tExh, out double rhExh,
        out double hoehe, out double tZiel)
    {
        tOut = rhOut = tExh = rhExh = hoehe = tZiel = 0.0;

        string? f;
        if ((f = Temperatur(OutdoorTemp_C, "Temperatur der Aussenluft", out tOut)) != null) return f;
        if ((f = Feuchte(OutdoorRh_Percent, "Feuchte der Aussenluft", out rhOut)) != null) return f;
        if ((f = Temperatur(ExhaustTemp_C, "Temperatur der Abluft", out tExh)) != null) return f;
        if ((f = Feuchte(ExhaustRh_Percent, "Feuchte der Abluft", out rhExh)) != null) return f;

        if (Parse.DoubleOrNull(Altitude_m) is not double h)
            return "Eingabe fehlt oder ist nicht lesbar: Höhe.";
        if (h < Psychrometrics.MinHeight_m || h > Psychrometrics.MaxHeight_m)
            return $"Die Höhe muss zwischen {Zahl(Psychrometrics.MinHeight_m, 0)} und {Zahl(Psychrometrics.MaxHeight_m, 0)} m liegen.";
        hoehe = h;

        if ((f = Temperatur(TargetRoomTemp_C, "Zieltemperatur der Zuluft", out tZiel)) != null) return f;

        return "";

        static string? Temperatur(string? text, string feld, out double wert)
        {
            wert = 0.0;
            if (Parse.DoubleOrNull(text) is not double t)
                return $"Eingabe fehlt oder ist nicht lesbar: {feld}.";
            if (t < MinTemperatur_C || t > MaxTemperatur_C)
                return $"{feld}: Gerechnet wird zwischen {Zahl(MinTemperatur_C, 0)} und {Zahl(MaxTemperatur_C, 0)} °C.";
            wert = t;
            return null;
        }

        static string? Feuchte(string? text, string feld, out double wert)
        {
            wert = 0.0;
            if (Parse.DoubleOrNull(text) is not double rh)
                return $"Eingabe fehlt oder ist nicht lesbar: {feld}.";
            if (rh < 0.0 || rh > 100.0)
                return $"{feld}: Die relative Feuchte liegt zwischen 0 und 100 %.";
            wert = rh;
            return null;
        }
    }

    /// <summary>
    /// Prüft die Wirkungsgrade eines Szenarios. Leerer Rückgabetext = brauchbar. Ein leeres
    /// Feld εx bedeutet «keine Feuchteübertragung».
    /// </summary>
    internal static string PruefeSzenario(WrgScenarioInputVm vm, out double epsT, out double epsX)
    {
        epsT = 0.0;
        epsX = 0.0;

        if (Parse.DoubleOrNull(vm.SensibleEfficiency) is not double t)
            return "εT fehlt oder ist nicht lesbar";
        if (t < 0.0 || t > 100.0)
            return "εT muss zwischen 0 und 100 % liegen";

        if (!string.IsNullOrWhiteSpace(vm.LatentEfficiency))
        {
            if (Parse.DoubleOrNull(vm.LatentEfficiency) is not double x)
                return "εx ist nicht lesbar";
            if (x < 0.0 || x > 100.0)
                return "εx muss zwischen 0 und 100 % liegen";
            epsX = x;
        }

        epsT = t;
        return "";
    }

    private void ClearResults()
    {
        BaselineSupplyTemp = "—";
        BaselineSupplyRh = "—";
        BaselineSupplyX = "—";
        Results.Clear();
        SummaryText = "";
        SummaryColor = Brushes.Gray;
    }

    /// <summary>Zahl mit Dezimalpunkt wie in den Eingabefeldern; kein «-0.0».</summary>
    private static string Zahl(double wert, int stellen)
    {
        var gerundet = Math.Round(wert, stellen, MidpointRounding.AwayFromZero);
        if (gerundet == 0.0) gerundet = 0.0;      // −0 → 0
        return gerundet.ToString("F" + stellen, CultureInfo.InvariantCulture);
    }
}

/// <summary>
/// ViewModel für ein einzelnes WRG-Szenario (Input).
/// </summary>
public partial class WrgScenarioInputVm : ObservableObject
{
    [ObservableProperty] private string name = "";
    [ObservableProperty] private string sensibleEfficiency = "75";
    [ObservableProperty] private string latentEfficiency = "0";
    [ObservableProperty] private bool isEnabled = true;

    /// <summary>
    /// Warum dieses Szenario nicht gerechnet wird (leer = wird gerechnet). Ergebnis der
    /// Prüfung, keine Eingabe; steht nicht in der Projektdatei.
    /// </summary>
    [ObservableProperty] private string hinweis = "";
}

/// <summary>
/// ViewModel für das Ergebnis eines WRG-Szenarios (Output).
/// </summary>
public partial class WrgScenarioResultVm : ObservableObject
{
    [ObservableProperty] private string scenarioName = "";
    [ObservableProperty] private string supplyTemp_C = "";
    [ObservableProperty] private string supplyRh_Percent = "";
    [ObservableProperty] private string supplyX_gPerKg = "";
    [ObservableProperty] private string temperatureLift_K = "";
    [ObservableProperty] private string enthalpyGain_kJPerKg = "";
    [ObservableProperty] private string moistureGain_gPerKg = "";

    /// <summary>Fortlufttemperatur nach dem Übertrager [°C].</summary>
    [ObservableProperty] private string exhaustTemp_C = "";

    /// <summary>Anteil des Heiz- bzw. Kühlbedarfs, den die WRG deckt; «–» ohne Bedarf.</summary>
    [ObservableProperty] private string coverage = "";

    /// <summary>Zieltemperatur − Zulufttemperatur [K]: positiv = nachheizen, negativ = über dem Ziel.</summary>
    [ObservableProperty] private string remainingToTarget_K = "";

    /// <summary>Hinweise zu Kondensat und Vereisung.</summary>
    [ObservableProperty] private string hinweis = "";
}
