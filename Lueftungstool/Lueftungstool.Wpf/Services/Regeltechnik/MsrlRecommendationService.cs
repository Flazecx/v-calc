using Lueftungstool.Wpf.Models;
using System.Collections.Generic;
using System.Linq;

namespace Lueftungstool.Wpf.Services.Regeltechnik;

/// <summary>
/// Erzeugt die kontextuellen MSRL-Empfehlungen für den Regeltechnik-Tab aus
/// dem aktuellen Apparate-/Flag-Zustand. Reine Funktion ohne WPF-Abhängigkeit
/// (Muster: <see cref="PlantComponentRegistryBuilder"/>); die Logik stammt
/// unverändert aus <c>SchemaViewModel.RebuildMsrlEmpfehlungen</c>.
/// </summary>
public static class MsrlRecommendationService
{
    /// <summary>Projektion einer Regeltechnik-Zeile (WPF-frei).</summary>
    public readonly record struct Row(ApparatTyp Typ, string DisplayName, bool HasRegelTyp);

    public static IReadOnlyList<MsrlEmpfehlung> Build(
        IReadOnlyList<Row> rows,
        bool wrgEnabled,
        bool reglFrostschutzSteuerung,
        bool reglWrgSteuerung,
        bool reglCo2Steuerung,
        bool reglVav,
        bool reglBrandfall,
        string? reglBetriebsart)
    {
        var empfehlungen = new List<MsrlEmpfehlung>();

        // Empfehlung: Lufterhitzer ohne Frostschutz
        bool hatLufterhitzer = rows.Any(r => r.Typ == ApparatTyp.Lufterhitzer);
        if (hatLufterhitzer && !reglFrostschutzSteuerung)
            empfehlungen.Add(new MsrlEmpfehlung(
                MsrlEmpfehlungTyp.Warnung,
                "Frostschutz empfohlen",
                "Lufterhitzer vorhanden aber keine Frostschutzsteuerung aktiv. Einfrieren von Heizregistern möglich.",
                MsrlFixAction.FrostschutzAktivieren, "Frostschutz aktivieren"));

        // Empfehlung: WRG aktiv → WRG-Steuerung vorschlagen
        if (wrgEnabled && !reglWrgSteuerung)
            empfehlungen.Add(new MsrlEmpfehlung(
                MsrlEmpfehlungTyp.Hinweis,
                "WRG-Steuerung aktivieren?",
                "WRG ist im Schema aktiv. Automatische WRG-Steuerung wird für optimale Energieeffizienz empfohlen.",
                MsrlFixAction.WrgSteuerungAktivieren, "WRG-Steuerung aktivieren"));

        // Empfehlung: Apparate ohne Regelungsart (Ventilator, Erhitzer, Kühler, Befeuchter)
        var ohneRegelung = rows
            .Where(r => !r.HasRegelTyp)
            .Select(r => r.DisplayName)
            .ToList();
        if (ohneRegelung.Any())
            empfehlungen.Add(new MsrlEmpfehlung(
                MsrlEmpfehlungTyp.Warnung,
                "Apparate ohne Regelungsart",
                $"{string.Join(", ", ohneRegelung)} — ohne Regelungsart werden keine I/O-Punkte generiert.",
                MsrlFixAction.StandardRegelTypenZuweisen, "Standard-Regelung zuweisen"));

        // Empfehlung: CO₂-Steuerung + VAV kombinieren
        if (reglCo2Steuerung && !reglVav && rows.Any(r => r.Typ == ApparatTyp.Ventilator))
            empfehlungen.Add(new MsrlEmpfehlung(
                MsrlEmpfehlungTyp.Hinweis,
                "VAV für CO₂-Regelung?",
                "CO₂-Steuerung aktiv. Variable Volumenstromregelung (VAV) ermöglicht stufenlose Anpassung.",
                MsrlFixAction.VavAktivieren, "VAV aktivieren"));

        // Empfehlung: Keine Betriebsart gewählt
        if (string.IsNullOrWhiteSpace(reglBetriebsart) && rows.Any(r => r.HasRegelTyp))
            empfehlungen.Add(new MsrlEmpfehlung(
                MsrlEmpfehlungTyp.Hinweis,
                "Betriebsart wählen",
                "Regelbare Apparate konfiguriert aber keine Betriebsart festgelegt.",
                MsrlFixAction.BetriebsartBetriebsprogramm, "Betriebsprogramm setzen"));

        // Empfehlung: Brandfall bei grösserer Anlage
        if (!reglBrandfall && rows.Count(r => r.Typ == ApparatTyp.Ventilator) >= 2)
            empfehlungen.Add(new MsrlEmpfehlung(
                MsrlEmpfehlungTyp.Hinweis,
                "Brandfallsteuerung?",
                "Mehrere Ventilatoren vorhanden. Brandfallsteuerung gemäss Brandschutzkonzept prüfen.",
                MsrlFixAction.BrandfallAktivieren, "Brandfall aktivieren"));

        return empfehlungen;
    }
}
