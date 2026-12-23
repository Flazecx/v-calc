# Ausschreibungsmodul – Manuelle Testmatrix

Dieser Test-Matrix ergänzt die automatisierten Tests für das Ausschreibungsmodul.
Alle manuellen Prüfungen müssen vor einem Release bestätigt werden.

## 1. Katalog-Verwaltung

| # | Prüfung | Erwartet | Bestanden |
|---|---------|----------|-----------|
| 1.1 | App starten ohne Katalogdatei | Kein Absturz, leere Katalogliste, Statustext | ☐ |
| 1.2 | Neue Katalogposition erstellen | Dialog öffnet sich, Pflichtfelder werden geprüft, Position erscheint in der Liste | ☐ |
| 1.3 | Pflichtfeld leer lassen beim Erstellen | Fehlermeldung erscheint, Speichern wird blockiert | ☐ |
| 1.4 | Doppelte Positionsnummer eingeben | **Warnung** erscheint, Speichern **nicht blockiert** | ☐ |
| 1.5 | Bestehende Katalogposition bearbeiten | Änderungen werden gespeichert, bestehende Anlagen-Snapshots bleiben unverändert | ☐ |
| 1.6 | Katalogposition duplizieren | Kopie mit neuem ID und Suffix "(Kopie)" wird erstellt | ☐ |
| 1.7 | Katalogposition archivieren (Bestätigung) | Position verschwindet aus der Standardliste | ☐ |
| 1.8 | Archivierte Positionen anzeigen | Checkbox "Archivierte anzeigen" zeigt archivierte Positionen | ☐ |
| 1.9 | Suche nach Positionsnummer | Korrekte Treffer, Gross-/Kleinschreibung irrelevant | ☐ |
| 1.10 | Suche nach BKP-Code | Korrekte Treffer | ☐ |
| 1.11 | Suche nach Bezeichnung | Korrekte Treffer | ☐ |
| 1.12 | Suche nach Ausschreibungstext | Korrekte Treffer | ☐ |
| 1.13 | Suche nach Tag | Korrekte Treffer | ☐ |
| 1.14 | Suche ergibt keine Treffer | Leere Liste, kein Absturz | ☐ |

## 2. Zuweisung zu Anlage

| # | Prüfung | Erwartet | Bestanden |
|---|---------|----------|-----------|
| 2.1 | Katalogposition zur Anlage hinzufügen | Position erscheint in Anlagen-Liste als Snapshot | ☐ |
| 2.2 | Mehrere Positionen hinzufügen | Alle Positionen in Anlagen-Liste, SortOrder wächst | ☐ |
| 2.3 | Anlagen-Position entfernen | Position verschwindet aus Anlagen-Liste, Katalog unverändert | ☐ |
| 2.4 | Position nach oben/unten verschieben | SortOrder ändert sich korrekt | ☐ |
| 2.5 | Position deaktivieren (IsIncluded = false) | Position bleibt in Liste, wird im Bericht ausgeblendet | ☐ |
| 2.6 | Anlagen-Position duplizieren | Neue Position mit neuem AssignedId wird erstellt | ☐ |
| 2.7 | Snapshot-Unabhängigkeit: Katalogpos. nach Zuweisung bearbeiten | Anlagen-Snapshot bleibt unverändert | ☐ |

## 3. Mehrere Anlagen – Separation

| # | Prüfung | Erwartet | Bestanden |
|---|---------|----------|-----------|
| 3.1 | Anlage A erhält Position X, Anlage B erhält Position Y | Jede Anlage zeigt nur ihre eigenen Positionen | ☐ |
| 3.2 | Zwischen Anlagen wechseln | Korrekte Anlagen-spezifische Positionsliste wird angezeigt | ☐ |
| 3.3 | Anlage A löschen | Anlage B behält ihre Positionen | ☐ |

## 4. Projekt Speichern / Laden

| # | Prüfung | Erwartet | Bestanden |
|---|---------|----------|-----------|
| 4.1 | Projekt mit Ausschreibungspositionen speichern | Datei enthält TenderPositions pro Anlage | ☐ |
| 4.2 | Projekt laden mit Positionen | Positionen werden korrekt wiederhergestellt | ☐ |
| 4.3 | Altes Projekt ohne Ausschreibungsdaten laden | Kein Absturz, leere Ausschreibungsliste | ☐ |
| 4.4 | Projekt laden wenn globale Katalogdatei fehlt | Kein Absturz, Snapshots bleiben intakt | ☐ |

## 5. Bericht – Aktuelle Anlage

| # | Prüfung | Erwartet | Bestanden |
|---|---------|----------|-----------|
| 5.1 | Bericht ohne Ausschreibungspositionen generieren | Kein Absturz, Ausschreibungsblock leer oder absent | ☐ |
| 5.2 | Bericht mit Positionen generieren | Positionen erscheinen gedruckt, nach BKP gruppiert | ☐ |
| 5.3 | Deaktivierte Positionen (IsIncluded=false) im Bericht | Deaktivierte Positionen erscheinen **nicht** | ☐ |
| 5.4 | Interne Bemerkungen im Bericht | Interne Bemerkungen erscheinen **nicht** | ☐ |
| 5.5 | Druckbemerkungen im Bericht | Druckbemerkungen erscheinen | ☐ |
| 5.6 | Optionale Positionen (IsOptional=true) im Bericht | Als optional markiert | ☐ |
| 5.7 | Positionen sortiert nach BKP, dann SortOrder | Korrekte Reihenfolge | ☐ |

## 6. Bericht – Kombinierte Anlagen (PDF)

| # | Prüfung | Erwartet | Bestanden |
|---|---------|----------|-----------|
| 6.1 | Kombinierter Bericht mehrerer Anlagen | Jede Anlage mit eigenem Ausschreibungsblock | ☐ |
| 6.2 | Interne Bemerkungen in kombiniertem Bericht | Erscheinen **nicht** | ☐ |

## 7. Bericht – Separate PDFs pro Anlage

| # | Prüfung | Erwartet | Bestanden |
|---|---------|----------|-----------|
| 7.1 | Separate PDFs für mehrere Anlagen | Jedes PDF enthält nur die Positionen der entsprechenden Anlage | ☐ |
| 7.2 | Globale Katalogdatei löschen, dann separates PDF generieren | Kein Absturz, Snapshots im PDF korrekt | ☐ |

## 8. Datenschutz und Architekturgrenze

| # | Prüfung | Erwartet | Bestanden |
|---|---------|----------|-----------|
| 8.1 | Keine Schema-/MSRL-/Materialvorschläge sichtbar | Im Ausschreibungs-Tab gibt es **keine automatischen Vorschlagslisten** | ☐ |
| 8.2 | Keine externen API-Aufrufe | Netzwerk-Monitor zeigt keine Ausschreibungs-Daten-Übertragung | ☐ |
| 8.3 | Kein Telemetrie-Aufruf mit Ausschreibungstext | Kein Inhalt von Ausschreibungstexten geht ans Netz | ☐ |

## 9. Code-Suche (Entwickler)

| # | Prüfung | Erwartet | Bestanden |
|---|---------|----------|-----------|
| 9.1 | Suche nach `Schema` in Tender-Namespace | Kein Verweis auf SchemaViewModel in TenderWorkspaceViewModel | ☐ |
| 9.2 | Suche nach `Msrl` in Tender-Namespace | Kein Verweis | ☐ |
| 9.3 | Suche nach `Material` in TenderWorkspaceViewModel | Kein Verweis | ☐ |
| 9.4 | Suche nach `InternalRemarks` in Report-Ausgabe | Erscheint **nicht** in TenderPositionSnapshot | ☐ |
| 9.5 | Suche nach automatischer Vorschlagsgenerierung | Keine Methode `GenerateSuggestions`, `AutoSuggest` o.ä. im Tender-Namespace | ☐ |

---

*Letzte Aktualisierung: 2026-05 (Issue 8 – Stabilisierung Ausschreibungsmodul)*
