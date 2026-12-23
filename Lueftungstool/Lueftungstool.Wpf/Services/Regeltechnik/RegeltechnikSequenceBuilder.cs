using Lueftungstool.Wpf.Models;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Lueftungstool.Wpf.Services.Regeltechnik;

/// <summary>
/// Angaben der Sequenz-Editoren, die auch in den Funktionssequenzen stehen.
/// </summary>
/// <param name="Freigabe">Freigabelogik der Anlage.</param>
/// <param name="Vorlaufzeit_min">Vorlaufzeit [min]; <c>null</c> ohne Vorlauf.</param>
/// <param name="Nachlaufzeit_min">Nachlaufzeit [min]; <c>null</c> ohne Nachlauf.</param>
/// <param name="Frost">Frostschutz der Register, so wie er gilt; <c>null</c>, wenn die Anlage keinen hat.</param>
/// <param name="Ventil">Name des Ventils am Lufterhitzer («Heizventil», «Dampfventil»).</param>
/// <param name="BrandfallVentilatorenStop">Im Brandfall stoppen die Ventilatoren.</param>
/// <param name="BrandfallKlappenSchliessen">Im Brandfall schliessen die Brandschutzklappen.</param>
/// <param name="BrandfallVerzoegerung_s">Verzögerung im Brandfall [s]; 0 = sofort.</param>
public sealed record SequenzAngaben(
    StartlogikTyp Freigabe,
    int? Vorlaufzeit_min,
    int? Nachlaufzeit_min,
    RegisterFrostschutz? Frost,
    string Ventil,
    bool BrandfallVentilatorenStop,
    bool BrandfallKlappenSchliessen,
    int BrandfallVerzoegerung_s);

/// <summary>
/// Erstellt die strukturierten Funktionssequenzen (Ein-/Ausschalt-, Frostschutz-,
/// Brandfall-Sequenz) des Regeltechnik-Tabs. Reine Funktion ohne WPF-Abhängigkeit.
/// Mit <see cref="SequenzAngaben"/> nennen die Sequenzen dieselben Zeiten, Grenzwerte und
/// Schutzaktionen wie die Kapitel «Freigabe / Nachlauf», «Frostschutz» und «Brandfallsteuerung».
/// </summary>
public static class RegeltechnikSequenceBuilder
{
    public static string Build(
        IReadOnlyList<RegeltechnikRowData> rows,
        FanSequenceDefinition? fanSequence,
        IReadOnlyList<OperatingStageDefinition> operatingStages,
        RegeltechnikFlags flags,
        SequenzAngaben? angaben = null)
    {
        var sb = new StringBuilder();

        // ── Ventilatorsequenz ─────────────────────────────────────────────────
        if (fanSequence is not null)
        {
            var fuehrungs = FanSequenceDisplay.InputTypeToDisplay(fanSequence.InputType);
            var sequenztyp = FanSequenceDisplay.ModeToDisplay(fanSequence.Mode);
            var unit = fanSequence.InputUnit;

            sb.AppendLine($"=== Ventilatorsequenz / {fuehrungs}-Führung ===");
            sb.AppendLine($"  Führungsgrösse: {fuehrungs}");
            sb.AppendLine($"  Sequenztyp: {sequenztyp}");

            if (fanSequence.Mode == FanSequenceMode.Stufen && fanSequence.Stages.Any())
            {
                foreach (var stage in fanSequence.Stages.OrderBy(s => s.StageNo))
                {
                    var label = string.IsNullOrWhiteSpace(stage.Label)
                        ? $"Stufe {stage.StageNo}"
                        : $"Stufe {stage.StageNo} ({stage.Label})";
                    sb.AppendLine(
                        $"  {label}: {stage.LowerBound:0} bis {stage.UpperBound:0} {unit} " +
                        $"→ Zuluft V̇ {stage.SupplyAirflow_m3h:0} m³/h, " +
                        $"Abluft V̇ {stage.ExtractAirflow_m3h:0} m³/h");
                }
                sb.AppendLine($"  Bei Änderung der {fuehrungs}-Messgrösse erfolgt die Umschaltung automatisch in die zugehörige Betriebsstufe.");
            }
            else if (fanSequence.Mode == FanSequenceMode.Stufenlos)
            {
                sb.AppendLine($"  Regelbereich: {fanSequence.LinearStart:0} bis {fanSequence.LinearEnd:0} {unit}");
                sb.AppendLine($"  Zuluft V̇: {fanSequence.MinAirflowSupply_m3h:0} bis {fanSequence.MaxAirflowSupply_m3h:0} m³/h (linear moduliert)");
                if (fanSequence.MinAirflowExtract_m3h > 0 || fanSequence.MaxAirflowExtract_m3h > 0)
                    sb.AppendLine($"  Abluft V̇: {fanSequence.MinAirflowExtract_m3h:0} bis {fanSequence.MaxAirflowExtract_m3h:0} m³/h (linear moduliert)");
            }
            sb.AppendLine();
        }
        else if (operatingStages.Any())
        {
            sb.AppendLine("=== Betriebsstufen / CO₂-Führung ===");
            sb.AppendLine("  Führungsgrösse: CO₂-Konzentration im Raum");

            foreach (var stage in operatingStages.OrderBy(s => s.StageNo))
            {
                var label = string.IsNullOrWhiteSpace(stage.Label)
                    ? $"Stufe {stage.StageNo}"
                    : $"Stufe {stage.StageNo} ({stage.Label})";

                sb.AppendLine(
                    $"  {label}: {stage.LowerBound:0} bis {stage.UpperBound:0} ppm " +
                    $"→ Zuluft V̇ {stage.SupplyAirflow_m3h:0} m³/h, " +
                    $"Abluft V̇ {stage.ExtractAirflow_m3h:0} m³/h");
            }

            sb.AppendLine("  Bei Änderung der CO₂-Konzentration erfolgt die Umschaltung automatisch in die zugehörige Betriebsstufe.");
            sb.AppendLine();
        }
        // Schritte fortlaufend nummerieren – nur was die Anlage hat, bekommt eine Nummer.
        int nr = 0;
        string Schritt() => $"  {++nr}. ";

        sb.AppendLine("=== Einschalt-Sequenz ===");
        sb.AppendLine(Schritt() + (angaben is null
            ? "Freigabeprüfung: Zeitprogramm oder Manualbefehl aktiv?"
            : angaben.Freigabe switch
            {
                StartlogikTyp.Zeitprogramm    => "Freigabeprüfung: Zeitprogramm aktiv?",
                StartlogikTyp.ExterneFreigabe => "Freigabeprüfung: externes Freigabesignal aktiv?",
                StartlogikTyp.Kombiniert      => "Freigabeprüfung: Zeitprogramm und externes Freigabesignal aktiv?",
                _                             => "Anlage von Hand eingeschaltet",
            }));

        // Die Frostschutzprüfung gibt es nur, wo ein Register einfrieren kann.
        if (angaben is null || angaben.Frost is not null)
            sb.AppendLine(Schritt() + "Frostschutzprüfung: Frostschutzthermostat OK?");

        if (angaben?.Vorlaufzeit_min is int vorlauf)
            sb.AppendLine(Schritt() + $"Vorlaufzeit {vorlauf} min: Luftklappen öffnen, Register vorwärmen");

        var ventNames = rows
            .Where(r => r.Typ == ApparatTyp.Ventilator && !string.IsNullOrWhiteSpace(r.RegelTyp))
            .Select(r => r.DisplayName).ToList();
        if (ventNames.Any())
        {
            sb.AppendLine(Schritt() + $"Ventilatoren starten: {string.Join(", ", ventNames)}");
            sb.AppendLine("     Hochlauf über Frequenzumrichter (Soft-Start)");
        }
        else
        {
            sb.AppendLine(Schritt() + "Ventilatoren starten");
        }

        var heizRows = rows
            .Where(r => r.Typ == ApparatTyp.Lufterhitzer && !string.IsNullOrWhiteSpace(r.RegelTyp)).ToList();
        if (heizRows.Any())
            sb.AppendLine(Schritt() + $"Heizregister freigeben: {string.Join(", ", heizRows.Select(r => r.DisplayName))}");

        var kuhlRows = rows
            .Where(r => r.Typ == ApparatTyp.Luftkuehler && !string.IsNullOrWhiteSpace(r.RegelTyp)).ToList();
        if (kuhlRows.Any())
            sb.AppendLine(Schritt() + $"Kühlregister freigeben: {string.Join(", ", kuhlRows.Select(r => r.DisplayName))}");

        var befRows = rows
            .Where(r => r.Typ == ApparatTyp.Befeuchter && !string.IsNullOrWhiteSpace(r.RegelTyp)).ToList();
        if (befRows.Any())
            sb.AppendLine(Schritt() + $"Befeuchter freigeben: {string.Join(", ", befRows.Select(r => r.DisplayName))}");

        sb.AppendLine();

        // ── Abschalt-Sequenz ──────────────────────────────────────────────
        nr = 0;
        sb.AppendLine("=== Ausschalt-Sequenz ===");
        if (befRows.Any())
            sb.AppendLine(Schritt() + "Befeuchter sperren");
        if (heizRows.Any())
            sb.AppendLine(Schritt() + "Heizregister auf Minimalstellung");
        if (kuhlRows.Any())
            sb.AppendLine(Schritt() + "Kühlregister sperren");
        sb.AppendLine(Schritt() + "Ventilatoren stoppen");
        // Die Nachlaufzeit steht im Sequenz-Editor «Sicherheit»; ohne dessen Angaben gilt die Regelfunktion.
        if (angaben is not null)
        {
            if (angaben.Nachlaufzeit_min is int nachlauf)
                sb.AppendLine($"     → Nachlaufzeit {nachlauf} min, danach Luftklappen schliessen");
        }
        else if (flags.FreigabeNachlauf)
        {
            sb.AppendLine("     → Nachlaufzeit aktiv (gemäss Einstellung)");
        }
        sb.AppendLine();

        // ── Frostschutz-Sequenz ───────────────────────────────────────────
        // Mit den Angaben der Editoren: genau dann, wenn die Anlage einen Frostschutz der
        // Register hat – mit dessen Grenzwert, Verzögerung und Schutzaktion.
        if (angaben is not null)
        {
            if (angaben.Frost is { } frost)
            {
                nr = 0;
                var grenzwert = frost.Grenzwert_C is double g ? $" ({g:F1} °C)" : "";
                var verzoegerung = frost.Verzoegerung_s is int v && v > 0 ? $", Verzögerung {v} s" : "";
                sb.AppendLine("=== Frostschutz-Sequenz ===");
                sb.AppendLine($"  Auslösung: Frostschutzthermostat unterschreitet Grenzwert{grenzwert}{verzoegerung}");
                sb.AppendLine(Schritt() + "Alarm ausgeben: Frostschutz ausgelöst");
                if (frost.AmLufterhitzer)
                    sb.AppendLine(Schritt() + $"{angaben.Ventil} vollständig öffnen (100 %)");
                sb.AppendLine(Schritt() + (frost.Strategie switch
                {
                    FrostrategieTyp.Vorheizregister => "Vorheizregister vollständig aufheizen",
                    FrostrategieTyp.Umluft          => "Anlage auf Umluftbetrieb umstellen",
                    _                               => "Ventilatoren sperren (Verriegelung aktiv)",
                }));
                sb.AppendLine("  Wiederanlauf: Nur nach Quittierung und Temperaturprüfung");
                sb.AppendLine();
            }
        }
        else if (flags.FrostschutzSteuerung)
        {
            sb.AppendLine("=== Frostschutz-Sequenz ===");
            sb.AppendLine("  Auslösung: Frostschutzthermostat unterschreitet Grenzwert");
            sb.AppendLine("  1. Alarm ausgeben: Frostschutz ausgelöst");
            sb.AppendLine("  2. Heizventil vollständig öffnen (100 %)");
            sb.AppendLine("  3. Ventilatoren sperren (Verriegelung aktiv)");
            sb.AppendLine("  Wiederanlauf: Nur nach Quittierung und Temperaturprüfung");
            sb.AppendLine();
        }

        // ── Brandfall-Sequenz ─────────────────────────────────────────────
        if (flags.Brandfall)
        {
            bool stop = angaben?.BrandfallVentilatorenStop ?? true;
            bool klappen = angaben?.BrandfallKlappenSchliessen ?? true;
            var wann = angaben is { BrandfallVerzoegerung_s: > 0 } ? $"nach {angaben.BrandfallVerzoegerung_s} s" : "sofort";

            nr = 0;
            sb.AppendLine("=== Brandfall-Sequenz ===");
            sb.AppendLine("  Auslösung: Brandfallsignal der Brandmeldeanlage (potentialfreier Kontakt)");
            if (stop)
                sb.AppendLine(Schritt() + $"Alle Ventilatoren {wann} stoppen");
            if (klappen)
            {
                sb.AppendLine(Schritt() + (stop
                    ? "Brandschutzklappen (BSK) schliessen"
                    : $"Brandschutzklappen (BSK) {wann} schliessen"));
                sb.AppendLine(Schritt() + "Rückmeldung Klappenstellung überwachen");
            }
            sb.AppendLine(Schritt() + "Alarm ausgeben: Brandfall aktiv");
            sb.AppendLine("  Wiederanlauf: Nur nach Quittierung durch Betreiber");
            sb.AppendLine();
        }

        return sb.ToString().TrimEnd();
    }
}
