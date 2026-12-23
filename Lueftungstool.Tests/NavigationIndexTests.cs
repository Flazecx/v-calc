using Lueftungstool.Wpf.Config;

namespace Lueftungstool.Tests;

/// <summary>
/// Verifies that <see cref="NavigationIndex"/> constants match the expected
/// tab order defined in MainWindow.xaml and that the full navigation matrix
/// is consistent (no gaps, correct sub-tab counts).
/// </summary>
public class NavigationIndexTests
{
    // ── Main areas ────────────────────────────────────────────────────────────

    [Fact]
    public void MainAreaIndices_AreSequential()
    {
        Assert.Equal(0, NavigationIndex.Projekt);
        Assert.Equal(1, NavigationIndex.RaeumeAnforderungen);
        Assert.Equal(2, NavigationIndex.AuslegungLuftzustand);
        Assert.Equal(3, NavigationIndex.SchemaNetz);
        Assert.Equal(4, NavigationIndex.NachweiseTechnik);
        Assert.Equal(5, NavigationIndex.DokumenteAusgabe);
    }

    // ── Sub-tabs: Projekt ─────────────────────────────────────────────────────

    [Fact]
    public void Projekt_SubTabIndices_AreCorrect()
    {
        Assert.Equal(0, NavigationIndex.Projekt_Dashboard);
        Assert.Equal(1, NavigationIndex.Projekt_Projektdaten);
        Assert.Equal(2, NavigationIndex.Projekt_Grundriss);
        Assert.Equal(3, NavigationIndex.Projekt_Raumbuch_Tab);
        Assert.Equal(4, NavigationIndex.Projekt_Anlagenaufteilung);
        Assert.Equal(5, NavigationIndex.Projekt_ThermalComfort);
        Assert.Equal(6, NavigationIndex.Projekt_WrgAnalysis);
        Assert.Equal(7, NavigationIndex.Projekt_Pruefbericht);
        Assert.Equal(8, NavigationIndex.Projekt_Wirtschaftlichkeit);
        Assert.Equal(9, NavigationIndex.Projekt_Vorblaetter);
        // Legacy aliases
        Assert.Equal(NavigationIndex.Projekt_Projektdaten,       NavigationIndex.Projekt_Anlageninfo);
        Assert.Equal(NavigationIndex.Projekt_Anlagenaufteilung,  NavigationIndex.Projekt_Auslegung);
    }

    // ── Sub-tabs: Räume & Anforderungen ──────────────────────────────────────

    [Fact]
    public void Raeume_SubTabIndices_AreCorrect()
    {
        Assert.Equal(0, NavigationIndex.Raeume_Raumbuch);
        Assert.Equal(1, NavigationIndex.Raeume_ThermalComfort);
    }

    // ── Sub-tabs: Auslegung & Luftzustand ─────────────────────────────────────

    [Fact]
    public void Auslegung_SubTabIndices_AreCorrect()
    {
        Assert.Equal(0, NavigationIndex.Auslegung_Anlagenauslegung);
        Assert.Equal(1, NavigationIndex.Auslegung_Temperaturen);
        Assert.Equal(2, NavigationIndex.Auslegung_Hx);
    }

    // ── Sub-tabs: Schema & Netz ───────────────────────────────────────────────

    [Fact]
    public void Schema_SubTabIndices_AreCorrect()
    {
        Assert.Equal(0, NavigationIndex.Schema_Schema);
        Assert.Equal(1, NavigationIndex.Schema_Druckverlust);
    }

    // ── Sub-tabs: Nachweise & Technik ─────────────────────────────────────────

    [Fact]
    public void Nachweise_SubTabIndices_AreCorrect()
    {
        Assert.Equal(0, NavigationIndex.Nachweise_Schall);
        Assert.Equal(1, NavigationIndex.Nachweise_Regeltechnik);
    }

    // ── Sub-tabs: Dokumente & Ausgabe ─────────────────────────────────────────

    [Fact]
    public void Dokumente_SubTabIndices_AreCorrect()
    {
        Assert.Equal(0, NavigationIndex.Dokumente_Funktionsbeschrieb);
        Assert.Equal(1, NavigationIndex.Dokumente_Wartungsdokument);
        Assert.Equal(2, NavigationIndex.Dokumente_Inbetriebnahme);
    }
}

public class NavigationIndexAnlageTests
{
    // ── Sub-tabs: each Anlage tab ─────────────────────────────────────────
    //
    // Wichtig: nicht nur Zahlen einzementieren, sondern gegen die echte
    // Tab-Reihenfolge (AnlageContentVm.SubTabLabels) prüfen — genau diese
    // Kopplung war 2026-07 gebrochen (Konstanten zeigten noch auf die alte
    // Struktur mit getrenntem Regeltechnik/Funktionsbeschrieb-Tab, wodurch
    // z. B. der Dashboard-Button "Inbetriebnahme" im Material-Tab landete).

    private static string LabelAt(int index) =>
        Lueftungstool.Wpf.ViewModels.AnlageContentVm.SubTabLabels[index];

    [Fact]
    public void Anlage_SubTabIndices_MatchRealTabLabels()
    {
        Assert.Equal("Anlageninfo",         LabelAt(NavigationIndex.Anlage_Anlageninfo));
        Assert.Equal("Temperaturen",        LabelAt(NavigationIndex.Anlage_Temperaturen));
        Assert.Equal("Schema",              LabelAt(NavigationIndex.Anlage_Schema));
        Assert.Equal("HX (T-x)",            LabelAt(NavigationIndex.Anlage_Hx));
        Assert.Equal("Druckverlust",        LabelAt(NavigationIndex.Anlage_Druckverlust));
        Assert.Equal("Schall",              LabelAt(NavigationIndex.Anlage_Schall));
        Assert.Equal("Funktion & Regelung", LabelAt(NavigationIndex.Anlage_FunktionRegelung));
        Assert.Equal("Wartungsdokument",    LabelAt(NavigationIndex.Anlage_Wartungsdokument));
        Assert.Equal("Inbetriebnahme",      LabelAt(NavigationIndex.Anlage_Inbetriebnahme));
        Assert.Equal("Material",            LabelAt(NavigationIndex.Anlage_Material));
        Assert.Equal("Ausschreibungstexte", LabelAt(NavigationIndex.Anlage_Ausschreibungstexte));
        Assert.Equal("Leitungsnetz",        LabelAt(NavigationIndex.Anlage_Leitungsnetz));
        Assert.Equal("Schaltschrank",       LabelAt(NavigationIndex.Anlage_Schaltschrank));
    }

    [Fact]
    public void Anlage_Ausschreibung_LandetAufAusschreibungstexte()
    {
        // Alt-Name bleibt als Alias erhalten (Tab wurde in "Ausschreibungstexte" umbenannt).
        Assert.Equal(NavigationIndex.Anlage_Ausschreibungstexte, NavigationIndex.Anlage_Ausschreibung);
    }

    [Fact]
    public void Anlage_RegeltechnikUndFunktionsbeschrieb_LandenAufFunktionRegelung()
    {
        // Beide Alt-Ziele leben heute als innere Tabs im kombinierten Modul.
        Assert.Equal(NavigationIndex.Anlage_FunktionRegelung, NavigationIndex.Anlage_Regeltechnik);
        Assert.Equal(NavigationIndex.Anlage_FunktionRegelung, NavigationIndex.Anlage_Funktionsbeschrieb);
    }

    [Fact]
    public void Anlage_AlleKonstanten_LiegenImGueltigenTabBereich()
    {
        int max = Lueftungstool.Wpf.ViewModels.AnlageContentVm.SubTabLabels.Length - 1;
        foreach (var idx in new[]
        {
            NavigationIndex.Anlage_Anlageninfo, NavigationIndex.Anlage_Temperaturen,
            NavigationIndex.Anlage_Schema, NavigationIndex.Anlage_Hx,
            NavigationIndex.Anlage_Druckverlust, NavigationIndex.Anlage_Schall,
            NavigationIndex.Anlage_FunktionRegelung, NavigationIndex.Anlage_Wartungsdokument,
            NavigationIndex.Anlage_Inbetriebnahme, NavigationIndex.Anlage_Material,
            NavigationIndex.Anlage_Ausschreibungstexte, NavigationIndex.Anlage_Leitungsnetz,
            NavigationIndex.Anlage_Schaltschrank,
        })
        {
            Assert.InRange(idx, 0, max);
        }
    }
}
