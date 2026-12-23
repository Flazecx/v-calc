# Ausschreibung PDF Layout – Manuelle QA-Checkliste

Diese Checkliste ist für die manuelle Validierung der visuellen Qualität und Korrektheit des Ausschreibungs-PDFs (LV-Stil) vorgesehen.

Alle Punkte müssen vor einem Release für alle relevanten Ausgabemodi bestätigt werden.

---

## 1. Vorbereitung

Erstelle ein Testprojekt mit folgenden Eigenschaften:

- Mindestens zwei Anlagen (Anlage A, Anlage B)
- Anlage A: Mehrere manuell zugewiesene Ausschreibungspositionen in verschiedenen BKP-Kapiteln
- Anlage B: Mehrere manuell zugewiesene Ausschreibungspositionen
- Mindestens ein langer, mehrzeiliger Ausschreibungstext
- Mindestens ein kurzer Ausschreibungstext
- Mindestens eine Eventualposition (IsOptional = true)
- Mindestens eine deaktivierte Position (IsIncluded = false)
- Mindestens eine Position ohne Preisfelder (ShowPriceFields = false)
- Mindestens eine Position mit Druckbemerkung (PrintRemarks)
- Mindestens eine Position mit internen Bemerkungen (InternalRemarks)

---

## 2. Ausgabemodi

### 2.1 CurrentAnlageOnly

| # | Prüfung | Erwartet | ✓/✗ |
|---|---------|----------|-----|
| A1 | PDF generieren (aktuelle Anlage) | Kein Absturz, PDF wird erstellt | ☐ |
| A2 | Ausschreibungsblock im PDF sichtbar | Überschrift „Ausschreibung" vorhanden | ☐ |
| A3 | Nur Positionen der aktuellen Anlage | Keine Positionen anderer Anlagen | ☐ |

### 2.2 SelectedAnlagenCombinedPdf

| # | Prüfung | Erwartet | ✓/✗ |
|---|---------|----------|-----|
| B1 | Kombinierter Bericht mit Anlage A und B | Kein Absturz, PDF wird erstellt | ☐ |
| B2 | Jede Anlage mit eigenem Ausschreibungsblock | Anlage A und B je mit Positionen | ☐ |
| B3 | Kostenzusammenstellung am Ende | Enthält beide Anlagen | ☐ |
| B4 | Kombinierter Bericht mit einer leeren Anlage | Kein Absturz, leere Anlage zeigt neutralen Text | ☐ |

### 2.3 SelectedAnlagenSeparatePdfs

| # | Prüfung | Erwartet | ✓/✗ |
|---|---------|----------|-----|
| C1 | Separates PDF für Anlage A | Kein Absturz, nur Anlage A Positionen | ☐ |
| C2 | Separates PDF für Anlage B | Kein Absturz, nur Anlage B Positionen | ☐ |
| C3 | Separates PDF für leere Anlage | Kein Absturz, neutraler Hinweistext | ☐ |

---

## 3. Kapitelüberschriften

| # | Prüfung | Erwartet | ✓/✗ |
|---|---------|----------|-----|
| D1 | BKP-Kapitelüberschriften sichtbar | z. B. „244.2.0 Apparate" | ☐ |
| D2 | Konsistente Schriftgrösse | Alle H3-Überschriften gleich | ☐ |
| D3 | Kein orphaner Heading am Seitenende | Heading bleibt mit erstem Positionstitel verbunden | ☐ |
| D4 | Ausreichend Abstand vor Kapitelüberschrift | Klar visuell getrennt von vorherigem Block | ☐ |

---

## 4. Positionstitel

| # | Prüfung | Erwartet | ✓/✗ |
|---|---------|----------|-----|
| E1 | Positionstitel sind fett | Klar visuell hervorgehoben | ☐ |
| E2 | Positionstitel klar vom Ausschreibungstext getrennt | Ausreichend Abstand | ☐ |
| E3 | Positionsnummer wird angezeigt | z. B. „1 Lüftungsanlage EG" | ☐ |
| E4 | Eventualposition als solche markiert | Suffix „(Eventualposition)" sichtbar | ☐ |
| E5 | Schriftgrösse angemessen (10 pt) | Nicht zu gross, nicht zu klein | ☐ |

---

## 5. Ausschreibungstext

| # | Prüfung | Erwartet | ✓/✗ |
|---|---------|----------|-----|
| F1 | Langer Ausschreibungstext wraps korrekt | Kein abgeschnittener Text | ☐ |
| F2 | Kurzer Ausschreibungstext ohne Lücken | Kein übermässiger Leerraum | ☐ |
| F3 | Manuelle Zeilenumbrüche erhalten (wo praktikabel) | Absätze im Text sichtbar | ☐ |
| F4 | Text nicht in schmalen Spalten | Volle Textbreite genutzt | ☐ |

---

## 6. Druckbemerkungen

| # | Prüfung | Erwartet | ✓/✗ |
|---|---------|----------|-----|
| G1 | Druckbemerkungen werden gedruckt | Label „Bemerkung:" sichtbar, Text darunter | ☐ |
| G2 | Positionen ohne Druckbemerkung: kein leeres Label | Kein „Bemerkung:" ohne Inhalt | ☐ |
| G3 | Druckbemerkung klar vom Ausschreibungstext getrennt | Visuell unterscheidbar | ☐ |

---

## 7. Mengen-/Preiszeile

| # | Prüfung | Erwartet | ✓/✗ |
|---|---------|----------|-----|
| H1 | Einheitspreisplatzhalter rechtsbündig | „Fr. .........." rechts in Spalte | ☐ |
| H2 | Gesamtpreisplatzhalter rechtsbündig | „Fr. .........." rechts in Spalte | ☐ |
| H3 | Menge rechtsbündig | Zahl rechts in Mengenspalte | ☐ |
| H4 | Einheit sichtbar | z. B. „St", „m", „m²" | ☐ |
| H5 | Menge ohne überflüssige Dezimalstellen | „5" nicht „5.000", „1.5" nicht „1.500" | ☐ |
| H6 | ShowPriceFields=false: Preisspalten ausgeblendet | Nur Bezeichnung, Einheit, Menge | ☐ |
| H7 | Mengenzeile nicht allein auf Folgeseite | Bleibt mit Positionsblock verbunden | ☐ |

---

## 8. Kapiteltotal-Zeilen

| # | Prüfung | Erwartet | ✓/✗ |
|---|---------|----------|-----|
| I1 | Jedes BKP-Kapitel hat eine Total-Zeile | „Total 244.1.0 Lüftungsanlagen" | ☐ |
| I2 | Platzhalter rechtsbündig | „Fr. .........." rechts | ☐ |
| I3 | Anlage-Total-Zeile vorhanden | „Total Anlage A" fett | ☐ |
| I4 | Kein echter Betrag berechnet | Nur Platzhalter „Fr. .........." | ☐ |

---

## 9. Kostenzusammenstellung

| # | Prüfung | Erwartet | ✓/✗ |
|---|---------|----------|-----|
| J1 | Kostenzusammenstellung sichtbar | Überschrift „Kostenzusammenstellung" | ☐ |
| J2 | Nur Anlagen mit Positionen aufgeführt | Leere Anlagen nicht gelistet | ☐ |
| J3 | Kapitelzeilen eingerückt | Klar unter Anlagenüberschrift | ☐ |
| J4 | „BKP TOTAL BRUTTO exkl. MwSt" vorhanden | Letzte fette Zeile | ☐ |
| J5 | Keine realen Beträge | Nur Platzhalter | ☐ |
| J6 | Keine Leerseiten durch Kostenzusammenstellung | Seiten ohne Inhalt vermieden | ☐ |

---

## 10. Interne Bemerkungen (Datenschutz)

| # | Prüfung | Erwartet | ✓/✗ |
|---|---------|----------|-----|
| K1 | InternalRemarks NICHT im PDF | Geheime Notizen erscheinen nicht | ☐ |
| K2 | InternalRemarks nicht in Kostenzusammenstellung | Keine internen Notizen im Summarteil | ☐ |
| K3 | PDF-Textsuche: kein Inhalt aus InternalRemarks | PDF-Text enthält keinen internen Bemerkungstext | ☐ |

---

## 11. Deaktivierte Positionen

| # | Prüfung | Erwartet | ✓/✗ |
|---|---------|----------|-----|
| L1 | IsIncluded=false Positionen NICHT im PDF | Deaktivierte Positionen erscheinen nicht | ☐ |
| L2 | Kapitel ohne aktive Positionen nicht gedruckt | Leere Kapitel nach Filterung ausgeblendet | ☐ |

---

## 12. Keine Schema-/MSRL-/Material-Vorschläge

| # | Prüfung | Erwartet | ✓/✗ |
|---|---------|----------|-----|
| M1 | Kein automatischer Vorschlag aus Schema | Ausschreibungsblock zeigt keine Schema-Geräte | ☐ |
| M2 | Kein automatischer Vorschlag aus MSRL | Ausschreibungsblock zeigt keine MSRL-Daten | ☐ |
| M3 | Kein automatischer Vorschlag aus Materialauszug | Ausschreibungsblock zeigt keine Materialzeilen | ☐ |
| M4 | Nur manuell zugewiesene Positionen im PDF | Ausschreibung basiert ausschliesslich auf Snapshots | ☐ |

---

## 13. Katalogdatei gelöscht / fehlt

| # | Prüfung | Erwartet | ✓/✗ |
|---|---------|----------|-----|
| N1 | Globale Katalogdatei umbenennen oder löschen | – | ☐ |
| N2 | Bericht erneut generieren | Kein Absturz | ☐ |
| N3 | Manuell zugewiesene Positionen weiterhin im PDF | Snapshots sind katalogdatei-unabhängig | ☐ |

---

## 14. Seitenumbruchverhalten

| # | Prüfung | Erwartet | ✓/✗ |
|---|---------|----------|-----|
| O1 | Kurzer Ausschreibungstext: keine Leerseiten | Kein übermässiger Leerraum | ☐ |
| O2 | Langer Ausschreibungstext: korrekte Umbrüche | Text bricht auf Folgeseite weiter, kein Clip | ☐ |
| O3 | Viele Positionen: kein Heading allein auf Seite | Heading bleibt mit Positionstext verbunden | ☐ |
| O4 | Langer Bericht: keine Leerseiten | Keine leeren Seiten zwischen Blöcken | ☐ |
| O5 | Kombinierter Bericht: jede Anlage lesbar | Anlagen sauber getrennt | ☐ |

---

## 15. Code-Suche (Entwickler)

Diese Prüfungen werden vor dem Merge manuell im Code durchgeführt:

| # | Suchbegriff | Erwartet | ✓/✗ |
|---|------------|----------|-----|
| P1 | `InternalRemarks` in Report-Rendering | Erscheint NICHT in AddTenderSection oder AddTenderQuantityLine | ☐ |
| P2 | `TenderCatalogStore` in MigraDocReportComposer | Kein Verweis | ☐ |
| P3 | `Schema` in Tender-spezifischem Code | Kein Verweis | ☐ |
| P4 | `Msrl` in Tender-spezifischem Code | Kein Verweis | ☐ |
| P5 | `Material` in Tender-spezifischem Code | Nur als plaintext in Ausschreibungstext erlaubt | ☐ |
| P6 | `IOListe`/`IoListe` in Tender-spezifischem Code | Kein Verweis | ☐ |
| P7 | `FunctionAndControl`/`Hx`/`Schall`/`Druckverlust` | Kein Verweis in Tender-Code | ☐ |
| P8 | Externe API-Aufrufe in Tender-Code | Keine | ☐ |

---

*Letzte Aktualisierung: 2026-05 (Issue 12 – Tender PDF Layout QA und Regression)*
