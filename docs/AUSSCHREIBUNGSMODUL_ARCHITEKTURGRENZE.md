# Ausschreibungsmodul: Architekturgrenze

> Interner Entwicklerhinweis – kein Benutzer-Feature-Announcement

## Modul-Beschreibung

Das Ausschreibungsmodul (`Lueftungstool.Wpf.ViewModels.Tender`, `Lueftungstool.Core.Domain.Tender`) ist in Version 1 ein **manuelles Positions-/Textbausteinmodul**.

## Architekturgrenze

Das Modul übernimmt **keine Daten** aus folgenden Quellen:

- Schema (Geräte, Ketten, Schaltbilder)
- MSRL-Daten
- I/O-Listen
- Funktions-/Steuerbeschriebe
- Sensoren und Aktuatoren
- Materialdaten / Materialauszug
- Berechnungsmodulen (Druckverlust, Schall, HX, Apparatedaten)

## Erlaubte Ausnahmen

- Der Ausschreibungs-Tab ist innerhalb des Anlage-UI-Containers eingebettet (`AnlageContentVm`).
- Der Report-Builder kann den Ausschreibungsblock einbinden (`ReportContextFactory.BuildTenderSnapshotFromPositions`).
- Das `AnlageContentVm` besitzt die `TenderPositions`-Liste.

## Datenspeicherung

Zugewiesene Ausschreibungspositionen werden **pro Anlage als Snapshot** gespeichert (`AssignedTenderPosition`). Diese Snapshots sind unabhängig vom globalen Ausschreibungskatalog (`TenderCatalogStore`). Damit bleiben Projektdateien auch dann reproduzierbar, wenn die globale Katalogdatei umbenannt, gelöscht oder geändert wird.

## Datenschutz – Pflichtanforderung

Folgende Daten dürfen **nie an externe Dienste übermittelt** werden:

- Katalogpositionen
- Ausschreibungstexte
- Interne Bemerkungen
- Druckbemerkungen
- Zugewiesene Projektpositionen

Das Modul bleibt **ausschliesslich lokal** und darf keine Telemetrie, Cloud-Synchronisation, Remote-Speicherung, KI-Textgenerierung oder externe API-Aufrufe enthalten.

## Zukünftige Erweiterung (informativ)

Materialdaten dürfen in einer **späteren Version** maximal als manuell bestätigte Mengenvorschlagsquelle geprüft werden. Schema- und MSRL-Daten werden **grundsätzlich nicht** als Quelle für Ausschreibungspositionen verwendet.

## Zentrale Klassen

| Klasse | Beschreibung |
|--------|-------------|
| `TenderCatalogPosition` | Globale Katalogeintrag (Domänenmodell) |
| `AssignedTenderPosition` | Projektspezifischer Snapshot pro Anlage |
| `TenderCatalogStore` | JSON-gesicherter Katalog-Datenspeicher |
| `TenderCatalogPositionEditViewModel` | Dialog-ViewModel mit Validierung |
| `TenderWorkspaceViewModel` | Haupt-ViewModel für die Ausschreibungs-Tab |
| `ReportContextFactory.BuildTenderSnapshotFromPositions` | Snapshot-Erstellung für PDF-Output |
| `TenderSnapshots` | Unveränderliche Records für den Report |
