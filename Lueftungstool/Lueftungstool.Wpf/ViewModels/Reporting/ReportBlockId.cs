namespace Lueftungstool.Wpf.ViewModels.Reporting;

public enum ReportBlockId
{
    ProjectOverview,
    SchemaSnapshot,
    Apparatedaten,
    DuctLoss,
    Sound,
    RoomBook,
    FormulaDuctLoss,
    FormulaSound,
    HxSnapshot,
    Materialauszug,
    Temperaturen,
    Wartungsdokument,
    Inbetriebnahme,
    Druckverlauf,
    HydraulischerAbgleich,
    Funktionsbeschrieb,
    IoList,
    Funktionssequenzen,
    Betriebsstufen,
    Ausschreibung,
    Pruefbericht,
    /// <summary>Energetische Bewertung (SFP je Ventilator, WRG-Energie, WRG-Richtwert) — per Anlage.</summary>
    Energie,
    /// <summary>Wirtschaftlichkeit / LCC — projektweit, in Kombi-Berichten 1× gerendert.</summary>
    Wirtschaftlichkeit,
    /// <summary>Leitungsnetz (1-Strich auf dem Grundriss): Teilstrecken + Stränge — per Anlage.</summary>
    Leitungsnetz,
    /// <summary>Vorblätter zur Ausschreibung (fester Kapitelsatz + eigene Kapitel) — per Anlage.</summary>
    Vorblaetter,
    // später
    // AirStates,
    // FormulaExtract
}