namespace Lueftungstool.Wpf.Config;

/// <summary>
/// Authoritative navigation matrix for the application.
/// All tab indices are declared here as a single, authoritative source of truth.
///
/// Primary navigation – top-level TabControl (Projekt + dynamic Anlage tabs):
///   0          – Projekt   (global / project-wide content)
///   1 .. N     – Anlage tabs (one per ventilation system, dynamic)
///
/// Sub-tabs within the Projekt tab:
///   0 – Dashboard  (now also shows Anlagenaufteilung content below)
///   1 – Projektdaten  (formerly Anlageninfo)
///   2 – Grundriss  (floor plan viewer)
///   3 – Raumbuch
///   4 – Anlagenaufteilung  (formerly "Auslegung"; project-wide system sizing)
///   5 – Thermische Behaglichkeit
///   6 – WRG-Analyse
///   7 – Prüfbericht  (zentrale Projektprüfung)
///   8 – Wirtschaftlichkeit  (LCC)
///   9 – Vorblätter  (projektweite Ausschreibungs-Vorblätter; am Ende angehängt → kein Index-Shift)
///
/// Sub-tabs within each Anlage tab (must match <c>AnlageContentVm.SubTabLabels</c>):
///   0  – Anlageninfo
///   1  – Temperaturen
///   2  – Schema
///   3  – HX (T-x)
///   4  – Druckverlust
///   5  – Schall
///   6  – Funktion &amp; Regelung  (vereint Regeltechnik + Funktionsbeschrieb als innere Tabs)
///   7  – Wartungsdokument
///   8  – Inbetriebnahme
///   9  – Material
///   10 – Ausschreibungstexte  (vormals "Ausschreibung")
///   11 – Leitungsnetz  (1-Strich auf dem Grundriss; am Ende angehängt → kein Index-Shift)
///   12 – Schaltschrank  (Anschlussübersicht Schrank ↔ Geräte; am Ende angehängt → kein Index-Shift)
/// </summary>
public static class NavigationIndex
{
    // ── Primary: top-level tab ────────────────────────────────────────────────

    /// <summary>Top-level tab index for the "Projekt" tab (always 0).</summary>
    public const int Projekt = 0;

    // Anlage tabs occupy indices 1 .. N (dynamic, one per item in Anlagenauslegung.Anlagen).

    // ── Sub-tabs: Projekt ─────────────────────────────────────────────────────

    /// <summary>Sub-tab index for "Dashboard" within the Projekt tab.</summary>
    public const int Projekt_Dashboard = 0;

    /// <summary>Sub-tab index for "Projektdaten" within the Projekt tab (formerly "Anlageninfo").</summary>
    public const int Projekt_Projektdaten = 1;

    /// <summary>Sub-tab index for "Grundriss" within the Projekt tab (floor plan viewer).</summary>
    public const int Projekt_Grundriss = 2;

    /// <summary>Sub-tab index for "Raumbuch" within the Projekt tab.</summary>
    public const int Projekt_Raumbuch_Tab = 3;

    /// <summary>Sub-tab index for "Anlagenaufteilung" within the Projekt tab (project-wide system sizing; formerly "Auslegung").</summary>
    public const int Projekt_Anlagenaufteilung = 4;

    /// <summary>Sub-tab index for "Thermische Behaglichkeit" within the Projekt tab.</summary>
    public const int Projekt_ThermalComfort = 5;

    /// <summary>Sub-tab index for "WRG-Analyse" within the Projekt tab.</summary>
    public const int Projekt_WrgAnalysis = 6;

    /// <summary>Sub-tab index for "Prüfbericht" (zentrale Projektprüfung) within the Projekt tab.</summary>
    public const int Projekt_Pruefbericht = 7;

    /// <summary>Sub-tab index for "Wirtschaftlichkeit" (LCC) within the Projekt tab (am Ende angehängt).</summary>
    public const int Projekt_Wirtschaftlichkeit = 8;

    /// <summary>Sub-tab index for "Vorblätter" (projektweite Ausschreibungs-Vorblätter) within the Projekt tab (am Ende angehängt).</summary>
    public const int Projekt_Vorblaetter = 9;

    // ── Sub-tabs: each Anlage tab ─────────────────────────────────────────────

    /// <summary>Sub-tab index for "Anlageninfo" within an Anlage tab.</summary>
    public const int Anlage_Anlageninfo = 0;

    /// <summary>Sub-tab index for "Temperaturen" within an Anlage tab.</summary>
    public const int Anlage_Temperaturen = 1;

    /// <summary>Sub-tab index for "Schema" within an Anlage tab.</summary>
    public const int Anlage_Schema = 2;

    /// <summary>Sub-tab index for "HX (T-x)" within an Anlage tab.</summary>
    public const int Anlage_Hx = 3;

    /// <summary>Sub-tab index for "Druckverlust" within an Anlage tab.</summary>
    public const int Anlage_Druckverlust = 4;

    /// <summary>Sub-tab index for "Schall" within an Anlage tab.</summary>
    public const int Anlage_Schall = 5;

    /// <summary>Sub-tab index for "Funktion &amp; Regelung" within an Anlage tab.</summary>
    public const int Anlage_FunktionRegelung = 6;

    /// <summary>
    /// Sub-tab index for "Regeltechnik" within an Anlage tab.
    /// Regeltechnik lebt heute als innerer Tab in "Funktion &amp; Regelung";
    /// Navigation landet auf dem kombinierten Modul.
    /// </summary>
    public const int Anlage_Regeltechnik = Anlage_FunktionRegelung;

    /// <summary>
    /// Sub-tab index for "Funktionsbeschrieb" within an Anlage tab.
    /// Funktionsbeschrieb lebt heute als innerer Tab in "Funktion &amp; Regelung";
    /// Navigation landet auf dem kombinierten Modul.
    /// </summary>
    public const int Anlage_Funktionsbeschrieb = Anlage_FunktionRegelung;

    /// <summary>Sub-tab index for "Wartungsdokument" within an Anlage tab.</summary>
    public const int Anlage_Wartungsdokument = 7;

    /// <summary>Sub-tab index for "Inbetriebnahme" within an Anlage tab.</summary>
    public const int Anlage_Inbetriebnahme = 8;

    /// <summary>Sub-tab index for "Material" within an Anlage tab.</summary>
    public const int Anlage_Material = 9;

    /// <summary>Sub-tab index for "Ausschreibungstexte" within an Anlage tab (vormals "Ausschreibung").</summary>
    public const int Anlage_Ausschreibungstexte = 10;

    /// <summary>
    /// Legacy: old name for the "Ausschreibungstexte" sub-tab (formerly called "Ausschreibung").
    /// Use <see cref="Anlage_Ausschreibungstexte"/> for new code.
    /// </summary>
    public const int Anlage_Ausschreibung = Anlage_Ausschreibungstexte;

    /// <summary>Sub-tab index for "Leitungsnetz" within an Anlage tab.</summary>
    public const int Anlage_Leitungsnetz = 11;

    /// <summary>Sub-tab index for "Schaltschrank" within an Anlage tab.</summary>
    public const int Anlage_Schaltschrank = 12;

    /// <summary>
    /// Legacy: old sub-tab "Raumbuch" within Projekt.
    /// Raumbuch is now directly accessible at <see cref="Projekt_Raumbuch_Tab"/>.
    /// This alias is retained so that any remaining callers still compile.
    /// </summary>
    public const int Projekt_Raumbuch = Projekt_Raumbuch_Tab;

    /// <summary>
    /// Legacy: old sub-tab "Anlageninfo" within the Projekt tab (index 1).
    /// Use <see cref="Projekt_Projektdaten"/> for new code.
    /// </summary>
    public const int Projekt_Anlageninfo = Projekt_Projektdaten;

    /// <summary>
    /// Legacy: old name for the "Anlagenaufteilung" sub-tab (formerly called "Auslegung").
    /// Use <see cref="Projekt_Anlagenaufteilung"/> for new code.
    /// </summary>
    public const int Projekt_Auslegung = Projekt_Anlagenaufteilung;

    // ── Legacy constants (retained for backward compatibility) ────────────────
    // These reflect the old module-based navigation structure.

    /// <summary>Legacy: old main tab index for "Räume &amp; Anforderungen".</summary>
    public const int RaeumeAnforderungen = 1;

    /// <summary>Legacy: old main tab index for "Auslegung &amp; Luftzustand".</summary>
    public const int AuslegungLuftzustand = 2;

    /// <summary>Legacy: old main tab index for "Schema &amp; Netz".</summary>
    public const int SchemaNetz = 3;

    /// <summary>Legacy: old main tab index for "Nachweise &amp; Technik".</summary>
    public const int NachweiseTechnik = 4;

    /// <summary>Legacy: old main tab index for "Dokumente &amp; Ausgabe".</summary>
    public const int DokumenteAusgabe = 5;

    /// <summary>Legacy: old sub-tab "Anlageninfo" within the old Projekt tab (index 1).</summary>
    public const int Projekt_Anlageninfo_Legacy = 1;

    /// <summary>Legacy: old sub-tab "Raumbuch" within "Räume &amp; Anforderungen".</summary>
    public const int Raeume_Raumbuch = 0;

    /// <summary>Legacy: old sub-tab "Thermische Behaglichkeit" within "Räume &amp; Anforderungen".</summary>
    public const int Raeume_ThermalComfort = 1;

    /// <summary>Legacy: old sub-tab "Anlagenauslegung" within "Auslegung &amp; Luftzustand".</summary>
    public const int Auslegung_Anlagenauslegung = 0;

    /// <summary>Legacy: old sub-tab "Temperaturen" within "Auslegung &amp; Luftzustand".</summary>
    public const int Auslegung_Temperaturen = 1;

    /// <summary>Legacy: old sub-tab "HX (T-x)" within "Auslegung &amp; Luftzustand".</summary>
    public const int Auslegung_Hx = 2;

    /// <summary>Legacy: old sub-tab "Schema" within "Schema &amp; Netz".</summary>
    public const int Schema_Schema = 0;

    /// <summary>Legacy: old sub-tab "Druckverlust" within "Schema &amp; Netz".</summary>
    public const int Schema_Druckverlust = 1;

    /// <summary>Legacy: old sub-tab "Schall" within "Nachweise &amp; Technik".</summary>
    public const int Nachweise_Schall = 0;

    /// <summary>Legacy: old sub-tab "Regeltechnik" within "Nachweise &amp; Technik".</summary>
    public const int Nachweise_Regeltechnik = 1;

    /// <summary>Legacy: old sub-tab "Funktionsbeschrieb" within "Dokumente &amp; Ausgabe".</summary>
    public const int Dokumente_Funktionsbeschrieb = 0;

    /// <summary>Legacy: old sub-tab "Wartungsdokument" within "Dokumente &amp; Ausgabe".</summary>
    public const int Dokumente_Wartungsdokument = 1;

    /// <summary>Legacy: old sub-tab "Inbetriebnahme" within "Dokumente &amp; Ausgabe".</summary>
    public const int Dokumente_Inbetriebnahme = 2;
}
