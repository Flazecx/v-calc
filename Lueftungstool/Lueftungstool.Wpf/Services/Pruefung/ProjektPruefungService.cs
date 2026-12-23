using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Models.Pruefung;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Lueftungstool.Wpf.Services.Pruefung;

/// <summary>
/// Zentrale Projektprüfung (Prüfbericht): aggregiert bereits berechneten
/// Warnzustand aus allen Anlagen und dem Raumbuch zu einer einheitlichen
/// Befundliste. Reine Funktion ohne WPF-Abhängigkeit (Muster:
/// <see cref="Regeltechnik.MsrlRecommendationService"/>) — es wird keine
/// Physik neu gerechnet, nur formatiert und klassifiziert.
/// </summary>
public static class ProjektPruefungService
{
    /// <summary>Kondensations-Befund eines Geräts (Luftkühler).</summary>
    public readonly record struct KondensatEintrag(string DeviceName, string WarningText);

    /// <summary>Projektion des Prüf-relevanten Zustands einer Anlage (WPF-frei).</summary>
    public sealed record AnlagenPruefDaten(
        string AnlageId,
        string AnlageName,
        IReadOnlyList<KondensatEintrag> Kondensation,
        // Bewertung des Schalldrucks im Referenzraum gegen den eigenen Grenzwert
        string SoundGrenzwertStatus,
        double SoundGrenzwert,
        // Schalldruck L_p,A im Referenzraum (Zuluft + Abluft) – nicht die Schallleistung am Strangende
        double SchalldruckRaum_dBA,
        IReadOnlyList<MsrlEmpfehlung> MsrlEmpfehlungen,
        string UmluftIssuesText,
        bool HasVdotFallbackWarning,
        string VdotFallbackWarningText,
        bool WrgFrostActive,
        string WrgStatusText,
        // Eigene Werte der Energiebewertung anstelle der übernommenen; leer = alles übernommen
        string EnergieEigeneWerte = "",
        // WRG bei ungleichen Luftmengen: Hinweis zur Wärmebilanz; leer = gleiche Luftmengen
        string WrgBilanzText = "",
        // Die eingegebene Rückwärmzahl ist mit den Luftmengen nicht erreichbar
        bool WrgEpsBegrenzt = false,
        // Wärmerückgewinnung eingeschaltet, aber keine Rückwärmzahl eingetragen
        bool WrgEpsFehlt = false,
        // Zuluft-Sollwert der Detailkarte weicht von dem der Sequenz ab; leer = kein Widerspruch
        string SollwertKonflikt = "",
        // Register, deren Wassertemperaturen die verlangte Luftänderung nicht leisten können
        IReadOnlyList<KondensatEintrag>? Wasserseite = null);

    /// <summary>Projektion einer Raumbuch-Zeile für die Datenqualitätsprüfung.</summary>
    /// <param name="LuftratenFehlen">Der Raum bemisst nach RLQ-Stufe, für die Stufe sind aber keine Luftraten hinterlegt.</param>
    public readonly record struct RaumPruefDaten(string Name, string? Nutzung, double Area_m2, int Persons, bool LuftratenFehlen = false,
        double RoomVolume_m3 = 0, double Ach_1h = 0);

    /// <summary>Gesamteingabe der Projektprüfung.</summary>
    public sealed record ProjektPruefDaten(
        IReadOnlyList<AnlagenPruefDaten> Anlagen,
        IReadOnlyList<RaumPruefDaten> Raeume,
        double AirflowBalanceDelta_m3h,
        bool HasAirflowBalanceWarning,
        string PressureTendencyLabel,
        double TransferChainImbalance_m3h,
        bool HasTransferChainImbalance,
        string? Sachbearbeiter,
        string? AnlagenStandort);

    public static IReadOnlyList<ProjektPruefEintrag> Build(ProjektPruefDaten daten)
    {
        var eintraege = new List<ProjektPruefEintrag>();

        foreach (var anlage in daten.Anlagen)
            CollectAnlage(anlage, eintraege);

        CollectLuftbilanz(daten, eintraege);
        CollectDatenqualitaet(daten, eintraege);

        return eintraege;
    }

    // ── Anlage-Checks ─────────────────────────────────────────────────────────

    private static void CollectAnlage(AnlagenPruefDaten a, List<ProjektPruefEintrag> eintraege)
    {
        // 1) Kondensation (Luftkühler-Oberfläche unter Taupunkt)
        foreach (var k in a.Kondensation)
        {
            if (string.IsNullOrWhiteSpace(k.WarningText)) continue;
            eintraege.Add(new ProjektPruefEintrag(
                PruefSeverity.Warnung, PruefKategorie.Kondensation,
                a.AnlageName, a.AnlageId,
                $"Kondensationsrisiko: {k.DeviceName}",
                k.WarningText.Trim()));
        }

        // 2) Schall-Grenzwert ("Knapp" → Warnung, "Überschritten" → Fehler)
        if (a.SoundGrenzwertStatus == "Überschritten")
        {
            eintraege.Add(new ProjektPruefEintrag(
                PruefSeverity.Fehler, PruefKategorie.Schall,
                a.AnlageName, a.AnlageId,
                "Schall-Grenzwert überschritten",
                $"Schalldruck im Referenzraum {a.SchalldruckRaum_dBA:0.0} dB(A) liegt über dem Grenzwert von {a.SoundGrenzwert:0.0} dB(A)."));
        }
        else if (a.SoundGrenzwertStatus == "Knapp")
        {
            eintraege.Add(new ProjektPruefEintrag(
                PruefSeverity.Warnung, PruefKategorie.Schall,
                a.AnlageName, a.AnlageId,
                "Schall-Grenzwert knapp eingehalten",
                $"Schalldruck im Referenzraum {a.SchalldruckRaum_dBA:0.0} dB(A) liegt weniger als 3 dB unter dem Grenzwert von {a.SoundGrenzwert:0.0} dB(A)."));
        }

        // 3) MSRL-Empfehlungen (Hinweis → Info, Warnung → Warnung)
        foreach (var e in a.MsrlEmpfehlungen)
        {
            eintraege.Add(new ProjektPruefEintrag(
                e.Typ == MsrlEmpfehlungTyp.Warnung ? PruefSeverity.Warnung : PruefSeverity.Info,
                PruefKategorie.Msrl,
                a.AnlageName, a.AnlageId,
                e.Titel,
                e.Beschreibung));
        }

        // 5) Umluft-Verdrahtung (Struktur-Issues aus ValidateUmluftLinks)
        if (!string.IsNullOrWhiteSpace(a.UmluftIssuesText))
        {
            eintraege.Add(new ProjektPruefEintrag(
                PruefSeverity.Warnung, PruefKategorie.Umluft,
                a.AnlageName, a.AnlageId,
                "Umluft-Verdrahtung prüfen",
                a.UmluftIssuesText.Replace("⚠ Umluft-Hinweise:", "").Trim()));
        }

        // 6) Volumenstrom-Fallback (Legacy-Volumenstrom statt Zuluft/Abluft)
        if (a.HasVdotFallbackWarning)
        {
            eintraege.Add(new ProjektPruefEintrag(
                PruefSeverity.Warnung, PruefKategorie.VolumenstromFallback,
                a.AnlageName, a.AnlageId,
                "Volumenstrom-Fallback aktiv",
                string.IsNullOrWhiteSpace(a.VdotFallbackWarningText)
                    ? "Zuluft-/Abluft-Volumenstrom fehlt — Berechnung nutzt den Legacy-Volumenstrom."
                    : a.VdotFallbackWarningText.Trim()));
        }

        // 7) WRG-Frostschutz (Schutz greift = informativ, kein Fehler)
        if (a.WrgFrostActive)
        {
            eintraege.Add(new ProjektPruefEintrag(
                PruefSeverity.Info, PruefKategorie.WrgFrost,
                a.AnlageName, a.AnlageId,
                "WRG-Frostschutz aktiv",
                string.IsNullOrWhiteSpace(a.WrgStatusText)
                    ? "Der Frostschutz der Wärmerückgewinnung ist im Auslegungsfall aktiv (Bypass geöffnet)."
                    : a.WrgStatusText.Trim()));
        }

        // 7b) WRG bei ungleichen Luftmengen: Rückwärmzahl nicht erreichbar = Warnung,
        //     sonst Hinweis, dass die Rückwärmzahl für diese Luftmengen gelten muss
        if (!string.IsNullOrWhiteSpace(a.WrgBilanzText))
        {
            eintraege.Add(new ProjektPruefEintrag(
                a.WrgEpsBegrenzt ? PruefSeverity.Warnung : PruefSeverity.Info,
                PruefKategorie.WrgFrost,
                a.AnlageName, a.AnlageId,
                a.WrgEpsFehlt ? "WRG: Rückwärmzahl fehlt"
                    : a.WrgEpsBegrenzt ? "WRG: Rückwärmzahl nicht erreichbar" : "WRG mit ungleichen Luftmengen",
                a.WrgBilanzText.Trim()));
        }

        // 7b2) Wasserseite eines Registers passt nicht zur Luftseite
        foreach (var w in a.Wasserseite ?? Array.Empty<KondensatEintrag>())
        {
            eintraege.Add(new ProjektPruefEintrag(
                PruefSeverity.Warnung, PruefKategorie.Kondensation,
                a.AnlageName, a.AnlageId,
                $"Wasserseite prüfen: {w.DeviceName}",
                w.WarningText.Trim() + ". Mit diesen Wassertemperaturen kann das Register die Luft nicht so erwärmen bzw. kühlen, wie es die Luftseite verlangt."));
        }

        // 7c) Sollwert oder Grenzwert an zwei Stellen verschieden eingetragen (ältere Projektdatei)
        if (!string.IsNullOrWhiteSpace(a.SollwertKonflikt))
        {
            eintraege.Add(new ProjektPruefEintrag(
                PruefSeverity.Warnung, PruefKategorie.Msrl,
                a.AnlageName, a.AnlageId,
                "Sollwert widersprüchlich",
                "Ein Wert der Regelung ist an zwei Stellen verschieden eingetragen – "
                + a.SollwertKonflikt.Trim()
                + ". Der Funktionsbeschrieb nennt den Wert der Sequenz; eine Eingabe an einer der beiden Stellen gleicht sie ab."));
        }

        // 8) Energiebewertung rechnet mit eigenen statt übernommenen Werten (bewusste Eingabe = informativ)
        if (!string.IsNullOrWhiteSpace(a.EnergieEigeneWerte))
        {
            eintraege.Add(new ProjektPruefEintrag(
                PruefSeverity.Info, PruefKategorie.Energie,
                a.AnlageName, a.AnlageId,
                "Energiebewertung mit eigenen Werten",
                "Die Energiebewertung rechnet nicht mit den Werten der Anlage, sondern mit eigenen: "
                + a.EnergieEigeneWerte.Trim()
                + ". Kennwerte und Energiebedarf gelten für diese Werte."));
        }
    }

    // ── Projekt-Checks ────────────────────────────────────────────────────────

    private static void CollectLuftbilanz(ProjektPruefDaten daten, List<ProjektPruefEintrag> eintraege)
    {
        // 4a) Zuluft/Abluft-Bilanz über alle Räume
        if (daten.HasAirflowBalanceWarning)
        {
            var richtung = daten.AirflowBalanceDelta_m3h > 0 ? "Zuluft-Überschuss" : "Abluft-Überschuss";
            var label = string.IsNullOrWhiteSpace(daten.PressureTendencyLabel)
                ? richtung
                : daten.PressureTendencyLabel.Trim();
            eintraege.Add(new ProjektPruefEintrag(
                PruefSeverity.Warnung, PruefKategorie.Luftbilanz,
                "Raumbuch", null,
                "Luftbilanz nicht ausgeglichen",
                $"{richtung} von {Math.Abs(daten.AirflowBalanceDelta_m3h):0} m³/h ({label})."));
        }

        // 4b) Überström-Kette
        if (daten.HasTransferChainImbalance)
        {
            eintraege.Add(new ProjektPruefEintrag(
                PruefSeverity.Warnung, PruefKategorie.Luftbilanz,
                "Raumbuch", null,
                "Überström-Kette unausgeglichen",
                $"Differenz zwischen Überström-Austritten und -Eintritten: {Math.Abs(daten.TransferChainImbalance_m3h):0} m³/h."));
        }
    }

    private static void CollectDatenqualitaet(ProjektPruefDaten daten, List<ProjektPruefEintrag> eintraege)
    {
        // 8a) Raumbuch-Datenqualität (Sammel-Einträge wie im Dashboard,
        //     Logik bewusst dupliziert — siehe DashboardViewModel.UpdateWarnings)
        AddRaumSammelEintrag(eintraege,
            daten.Raeume.Where(r => string.IsNullOrWhiteSpace(r.Nutzung)).Select(r => r.Name).ToList(),
            "Räume ohne Nutzung",
            "ohne zugewiesene Nutzung — Hygiene-Luftmengen können nicht ermittelt werden");

        AddRaumSammelEintrag(eintraege,
            daten.Raeume.Where(r => r.Area_m2 <= 0).Select(r => r.Name).ToList(),
            "Räume ohne Fläche",
            "ohne Flächenangabe");

        AddRaumSammelEintrag(eintraege,
            daten.Raeume.Where(r => r.Persons <= 0).Select(r => r.Name).ToList(),
            "Räume ohne Personenbelegung",
            "ohne Personenangabe");

        // 8a') Bemessung nach RLQ-Stufe ohne hinterlegte Luftraten: der hygienische Luftbedarf dieser Räume ist 0
        AddRaumSammelEintrag(eintraege,
            daten.Raeume.Where(r => r.LuftratenFehlen).Select(r => r.Name).ToList(),
            "Luftraten für RLQ-Stufe fehlen",
            "nach RLQ-Stufe bemessen, ohne hinterlegte Luftraten — der hygienische Luftbedarf wird mit 0 gerechnet. "
            + "Luftraten unter «Daten → Eigene Vorgaben…» eintragen oder die Methode «Manuell» wählen",
            PruefSeverity.Fehler);

        // 8a'') Luftwechsel-Vorgabe ohne Raumvolumen: Luftmenge = Luftwechsel × Volumen kann nicht gerechnet werden
        AddRaumSammelEintrag(eintraege,
            daten.Raeume.Where(r => r.Ach_1h > 0 && !(r.RoomVolume_m3 > 0)).Select(r => r.Name).ToList(),
            "Luftwechsel-Vorgabe ohne Raumvolumen",
            "mit Luftwechsel-Vorgabe, aber ohne Raumvolumen — die Vorgabe wird nicht berücksichtigt",
            PruefSeverity.Warnung);

        // 8a''') Volumen und Fläche passen nicht zusammen (reine Plausibilität der Eingaben: die Raumhöhe
        //        Volumen ÷ Fläche liegt unter 1.8 m oder über 20 m). Das Volumen geht in den Luftwechsel
        //        und in die Schallrechnung des Referenzraums ein.
        AddRaumSammelEintrag(eintraege,
            daten.Raeume.Where(r => r.Area_m2 > 0 && r.RoomVolume_m3 > 0
                                    && (r.RoomVolume_m3 / r.Area_m2 < 1.8 || r.RoomVolume_m3 / r.Area_m2 > 20.0))
                .Select(r => $"{r.Name} ({r.RoomVolume_m3 / r.Area_m2:0.0} m)").ToList(),
            "Raumvolumen passt nicht zur Fläche",
            "mit einer Raumhöhe (Volumen ÷ Fläche) unter 1.8 m oder über 20 m — Raumvolumen prüfen; es bestimmt den Luftwechsel und die Schallrechnung im Raum");

        // 8b) Projektdaten
        var fehlend = new List<string>();
        if (string.IsNullOrWhiteSpace(daten.Sachbearbeiter)) fehlend.Add("Sachbearbeiter");
        if (string.IsNullOrWhiteSpace(daten.AnlagenStandort)) fehlend.Add("Standort");
        if (fehlend.Count > 0)
        {
            eintraege.Add(new ProjektPruefEintrag(
                PruefSeverity.Info, PruefKategorie.Datenqualitaet,
                "Projekt", null,
                "Projektdaten unvollständig",
                $"Fehlende Angaben: {string.Join(", ", fehlend)}."));
        }
    }

    private static void AddRaumSammelEintrag(
        List<ProjektPruefEintrag> eintraege,
        IReadOnlyList<string> raumNamen,
        string titel,
        string beschreibung,
        PruefSeverity severity = PruefSeverity.Info)
    {
        if (raumNamen.Count == 0) return;

        const int maxNamen = 5;
        var namen = string.Join(", ", raumNamen.Take(maxNamen));
        if (raumNamen.Count > maxNamen)
            namen += $", … (+{raumNamen.Count - maxNamen})";

        eintraege.Add(new ProjektPruefEintrag(
            severity, PruefKategorie.Datenqualitaet,
            "Raumbuch", null,
            titel,
            $"{raumNamen.Count} Raum/Räume {beschreibung}: {namen}."));
    }
}
