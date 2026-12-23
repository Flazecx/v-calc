using Lueftungstool.Wpf.Models;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Lueftungstool.Wpf.Services.Regeltechnik;

/// <summary>
/// Erstellt die strukturierten Funktionssequenzen (Ein-/Ausschalt-, Frostschutz-,
/// Brandfall-Sequenz) des Regeltechnik-Tabs. Reine Funktion ohne WPF-Abhängigkeit;
/// die Logik stammt unverändert aus <c>SchemaViewModel.UpdateFunktionsSequenzen</c>.
/// </summary>
public static class RegeltechnikSequenceBuilder
{
    public static string Build(
        IReadOnlyList<RegeltechnikRowData> rows,
        FanSequenceDefinition? fanSequence,
        IReadOnlyList<OperatingStageDefinition> operatingStages,
        RegeltechnikFlags flags)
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
        sb.AppendLine("=== Einschalt-Sequenz ===");
        sb.AppendLine("  1. Freigabeprüfung: Zeitprogramm oder Manualbefehl aktiv?");
        sb.AppendLine("  2. Frostschutzprüfung: Frostschutzthermostat OK?");

        var ventNames = rows
            .Where(r => r.Typ == ApparatTyp.Ventilator && !string.IsNullOrWhiteSpace(r.RegelTyp))
            .Select(r => r.DisplayName).ToList();
        if (ventNames.Any())
        {
            sb.AppendLine($"  3. Ventilatoren starten: {string.Join(", ", ventNames)}");
            sb.AppendLine("     Hochlauf über Frequenzumrichter (Soft-Start)");
        }
        else
        {
            sb.AppendLine("  3. Ventilatoren starten");
        }

        var heizRows = rows
            .Where(r => r.Typ == ApparatTyp.Lufterhitzer && !string.IsNullOrWhiteSpace(r.RegelTyp)).ToList();
        if (heizRows.Any())
            sb.AppendLine($"  4. Heizregister freigeben: {string.Join(", ", heizRows.Select(r => r.DisplayName))}");

        var kuhlRows = rows
            .Where(r => r.Typ == ApparatTyp.Luftkuehler && !string.IsNullOrWhiteSpace(r.RegelTyp)).ToList();
        if (kuhlRows.Any())
            sb.AppendLine($"  5. Kühlregister freigeben: {string.Join(", ", kuhlRows.Select(r => r.DisplayName))}");

        var befRows = rows
            .Where(r => r.Typ == ApparatTyp.Befeuchter && !string.IsNullOrWhiteSpace(r.RegelTyp)).ToList();
        if (befRows.Any())
            sb.AppendLine($"  6. Befeuchter freigeben: {string.Join(", ", befRows.Select(r => r.DisplayName))}");

        sb.AppendLine();

        // ── Abschalt-Sequenz ──────────────────────────────────────────────
        sb.AppendLine("=== Ausschalt-Sequenz ===");
        if (befRows.Any())
            sb.AppendLine("  1. Befeuchter sperren");
        if (heizRows.Any())
            sb.AppendLine("  2. Heizregister auf Minimalstellung");
        if (kuhlRows.Any())
            sb.AppendLine("  3. Kühlregister sperren");
        sb.AppendLine("  4. Ventilatoren stoppen");
        if (flags.FreigabeNachlauf)
            sb.AppendLine("     → Nachlaufzeit aktiv (gemäss Einstellung)");
        sb.AppendLine();

        // ── Frostschutz-Sequenz ───────────────────────────────────────────
        if (flags.FrostschutzSteuerung)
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
            sb.AppendLine("=== Brandfall-Sequenz ===");
            sb.AppendLine("  Auslösung: Brandfallsignal von EMA (potentialfreier Kontakt)");
            sb.AppendLine("  1. Alle Ventilatoren sofort stoppen");
            sb.AppendLine("  2. Brandschutzklappen (BSK) schliessen");
            sb.AppendLine("  3. Rückmeldung Klappenstellung überwachen");
            sb.AppendLine("  4. Alarm ausgeben: Brandfall aktiv");
            sb.AppendLine("  Wiederanlauf: Nur nach Quittierung durch Betreiber");
            sb.AppendLine();
        }

        return sb.ToString().TrimEnd();
    }
}
