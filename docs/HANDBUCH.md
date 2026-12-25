# v-calc – Handbuch

Dieses Handbuch beschreibt, wie man mit v-calc arbeitet: Bereich für Bereich, mit den Eingaben,
den Rechenwegen und den Stellen, an denen man aufpassen muss. Es gilt für Version 1.1.2.

Die Installation steht im [README](../README.md#installation). Wer das Programm zum ersten Mal
öffnet, liest am besten zuerst die ersten Kapitel und spielt sie am Beispielprojekt durch.

## Inhalt

**Einstieg**

1. [Normen und eigene Daten](#1-normen-und-eigene-daten)
2. [Arbeitsablauf im Überblick](#2-arbeitsablauf-im-überblick)

**Oberfläche und Projekt**

3. [Programmstart](#3-programmstart)
4. [Aufbau der Oberfläche](#4-aufbau-der-oberfläche)
5. [Menüs](#5-menüs)
6. [Dashboard](#6-dashboard)
7. [Projektdaten](#7-projektdaten)
8. [Einstellungen](#8-einstellungen)
9. [Projektdatei und Sicherung](#9-projektdatei-und-sicherung)
10. [Zahleneingabe](#10-zahleneingabe)
11. [Tastaturkürzel](#11-tastaturkürzel)
12. [Update-Hinweis und KI-Funktionen](#12-update-hinweis-und-ki-funktionen)

**Eigene Daten, Räume und Anlagen**

13. [Eigene Daten](#13-eigene-daten)
14. [Raumbuch](#14-raumbuch)
15. [Grundriss](#15-grundriss)
16. [Anlagenaufteilung](#16-anlagenaufteilung)

**Anlage: Grundlagen, Schema und h-x-Diagramm**

17. [Anlageninfo](#17-anlageninfo)
18. [Temperaturen](#18-temperaturen)
19. [Schema](#19-schema)
20. [h-x-Diagramm](#20-h-x-diagramm)

**Druckverlust, Energie, Leitungsnetz und Schall**

21. [Druckverlust](#21-druckverlust)
22. [Energetische Bewertung](#22-energetische-bewertung)
23. [Leitungsnetz](#23-leitungsnetz)
24. [Schall](#24-schall)

**Regelung und Dokumentation**

25. [Funktion und Regelung](#25-funktion-und-regelung)
26. [Schaltschrank](#26-schaltschrank)
27. [Wartungsdokument](#27-wartungsdokument)
28. [Inbetriebnahme](#28-inbetriebnahme)

**Analyse, Ausschreibung und Bericht**

29. [Thermische Behaglichkeit](#29-thermische-behaglichkeit)
30. [WRG-Analyse](#30-wrg-analyse)
31. [Prüfbericht](#31-prüfbericht)
32. [Wirtschaftlichkeit](#32-wirtschaftlichkeit)
33. [Vorblätter](#33-vorblätter)
34. [Ausschreibungstexte](#34-ausschreibungstexte)
35. [Materialauszug](#35-materialauszug)
36. [Bericht und Export](#36-bericht-und-export)

**Anhang**

37. [Wenn etwas nicht stimmt](#37-wenn-etwas-nicht-stimmt)
38. [Abkürzungen und Formelzeichen](#38-abkürzungen-und-formelzeichen)

## 1 Normen und eigene Daten

v-calc ist ein Rechenwerkzeug für raumlufttechnische Anlagen. Es begleitet ein Projekt von der
Raumaufnahme über die Auslegung der Anlagen bis zum fertigen Bericht.

Normdaten haben im öffentlichen Repository von v-calc nichts zu suchen. Das Programm enthält
deshalb keine Normtexte, keine Tabellenwerte, Klassen und Grenzwerte aus Normen und keine
Herstellerdaten. Für die Arbeit heisst das:

- **Gerechnet wird mit den Verfahren der Physik:** Zustandsänderungen feuchter Luft, Druckverlust,
  Schallausbreitung, Wärmerückgewinnung, Energiebedarf.
- **Normen löst man privat für sich.** Die Werte aus den eigenen Unterlagen trägt man selbst im
  Programm ein: Klimadaten, Nutzungsdaten, Personendaten und die eigenen Vorgaben (Menü «Daten»).
  Sie liegen nur auf dem eigenen Rechner und gelangen nicht ins Repository.
- **Verglichen wird nur mit eigenen Vorgaben.** Grenz- und Richtwerte stehen unter
  «Daten → Eigene Vorgaben…». Wo kein eigener Wert hinterlegt ist, rechnet v-calc, bewertet aber
  nicht.
- **Startwerte sind Startwerte.** Wo das Programm eine Zahl vorbelegt (zum Beispiel eine
  Richtgeschwindigkeit oder einen Sollwert der Regelung), ist sie frei gewählt und für jedes
  Projekt zu prüfen und anzupassen.

> **Haftungshinweis:** v-calc ist ein Hilfsmittel für Fachleute. Alle Berechnungsergebnisse sind
> fachlich zu prüfen. Die Software wird ohne jede Gewährleistung bereitgestellt (siehe
> [LICENSE](../LICENSE), Abschnitte 15 und 16).

## 2 Arbeitsablauf im Überblick

Ein Projekt hat zwei Ebenen: das **Projekt** mit Räumen, Grundriss und den Auswertungen über alle
Anlagen, und die einzelnen **Anlagen** mit Schema, Druckverlust, Schall und Dokumentation. Der
übliche Weg führt von oben nach unten durch diese Tabelle.

| Schritt | Wo | Was dabei entsteht |
|---------|----|--------------------|
| 1. Eigene Daten hinterlegen (einmalig) | Menü «Daten» | Klimadaten, Nutzungsdaten, Personendaten, eigene Vorgaben – für alle Projekte auf diesem Rechner |
| 2. Projekt anlegen | Startfenster «Neues Projekt…», dann «Projekt → Projektdaten» | Projektdaten, Standort, Anlagenhöhe |
| 3. Räume erfassen | «Projekt → Raumbuch», auf Wunsch über «Projekt → Grundriss» | Luftmenge je Raum |
| 4. Räume auf Anlagen aufteilen | «Projekt → Anlagenaufteilung» | Luftmengen je Anlage |
| 5. Grundlagen der Anlage | «Anlageninfo», «Temperaturen» | Bezeichnung der Anlage, Luftzustände für Sommer und Winter |
| 6. Schema aufbauen | «Schema» | Apparate in Luftrichtung, Zustände und Leistungen |
| 7. Zustandsverlauf prüfen | «HX (T-x)» | h-x-Diagramm |
| 8. Druckverlust rechnen | «Druckverlust», auf Wunsch «Leitungsnetz» | Gesamtdruck je Luftseite, energetische Bewertung |
| 9. Schall rechnen | «Schall» | Schalldruckpegel im Referenzraum |
| 10. Regelung beschreiben | «Funktion & Regelung», «Schaltschrank» | Funktionsbeschrieb, I/O-Liste |
| 11. Ausschreiben | «Ausschreibungstexte», «Materialauszug», «Projekt → Vorblätter» | Ausschreibungsunterlagen |
| 12. Prüfen und ausgeben | «Projekt → Prüfbericht», Menü «Datei → Ausgabe / Report…» | Hinweise auf Lücken, PDF-Bericht |

Kein Schritt ist zwingend. Wer nur einen Druckverlust rechnen will, legt eine Anlage an und geht
direkt in den Bereich «Druckverlust».

### Wie die Bereiche zusammenhängen

Die Bereiche rechnen jeder für sich, übernehmen aber einige Werte voneinander. Diese Übergaben
zu kennen, erspart Überraschungen:

- **Raumbuch → Anlage:** Die Luftmengen der zugewiesenen Räume ergeben die Luftmengen der Anlage.
- **Anlagenhöhe → Luftdichte:** Die Anlagenhöhe steht in den Projektdaten und gilt für alle Anlagen
  des Projekts. Aus ihr folgen Luftdruck und Luftdichte, mit denen Raumbuch, Apparate,
  Druckverlust, Energie und Bericht rechnen.
- **Temperaturen → Schema:** Die Luftzustände von Aussenluft und Abluft für Sommer und Winter
  gelten ebenfalls für das ganze Projekt. Mit ihnen beginnt die Rechnung im Schema.
- **Schema → Druckverlust:** Die Apparate des Schemas bringen ihren luftseitigen Druckverlust in
  die Summe «Apparate + WRG» ein. Auch ein saisonal inaktiver Apparat zählt, denn die Luft
  strömt weiter durch ihn.
- **Druckverlust → Schema:** Der Ventilator im Schema zeigt den Gesamtdruck seiner Luftseite. Aus
  Gesamtdruck und Wirkungsgrad folgt die Ventilatorwärme.
- **Schema und Druckverlust → Energie:** Volumenstrom, Gesamtdruck, Rückwärmzahl und Wirkungsgrad
  werden in die energetische Bewertung übernommen. Je Wert steht die Herkunft da; statt der
  Übernahme lässt sich ein eigener Wert setzen.
- **Leitungsnetz → Druckverlust:** Das Ergebnis des gezeichneten Netzes wird auf Knopfdruck in die
  Druckverlusttabelle übernommen, nicht von selbst.
- **Schema → Schall:** Die Schallkette lässt sich aus der Reihenfolge der Apparate im Schema
  aufbauen und danach frei umstellen.
- **Schema → Regelung und Dokumentation:** Funktionsbeschrieb, I/O-Liste, Wartungsdokument und
  Materialauszug entstehen aus der Ausrüstung der Anlage. Beschrieben wird nur, was die Anlage hat.
- **Eigene Vorgaben → Bewertung:** Richtgeschwindigkeiten, Luftraten und Grenzwerte gelten für
  alle Projekte auf dem Rechner. Sie stehen nicht in der Projektdatei.

Nach einer Eingabe rechnet v-calc von selbst neu. Mit Menü «Berechnung → Neu berechnen» (F5)
lässt sich die Rechnung jederzeit von Hand anstossen.

## 3 Programmstart

Nach dem Start fragt v-calc, mit welchem Projekt gearbeitet wird. Danach öffnet sich das
Hauptfenster mit dem Dashboard.

### Startfenster

Das Fenster «v-calc — Projekt wählen» zeigt links die Liste «Zuletzt verwendet» und rechts die
Schaltflächen für den Einstieg.

| Bezeichnung | Bedeutung |
|---|---|
| «Zuletzt verwendet» | Bisher geöffnete Projekte mit «Name», «Pfad» und «Zuletzt geöffnet», das zuletzt geöffnete zuoberst. Ein Doppelklick öffnet das Projekt. |
| «Neues Projekt…» | Öffnet den Dialog «Neues Projekt». |
| «Projekt öffnen…» | Wählt eine Projektdatei auf dem Datenträger. |
| «Ausgewähltes öffnen» | Öffnet das in der Liste markierte Projekt. |
| «Beispielprojekte» | Mitgelieferte Beispiele; ein Klick öffnet eine Arbeitskopie. Der Abschnitt erscheint nur, wenn im Programmordner Beispiele liegen. |
| «Ohne Projekt starten» | Öffnet das Hauptfenster mit einem leeren, noch nicht gespeicherten Projekt. |
| «Beenden» | Beendet v-calc. |

Hinweise:
- Das Startfenster entfällt beim Start über eine Projektdatei (Doppelklick auf eine `.vcalc`-Datei)
  und wenn die Sicherung einer abgebrochenen Sitzung vorliegt (Abschnitt Automatische Sicherung).
- Fehlt die Datei eines Listeneintrags, meldet v-calc das und entfernt den Eintrag.
- Rechtsklick auf einen Eintrag und «Aus Liste entfernen» löscht nur den Eintrag, nicht die Datei.
- Im laufenden Programm öffnet «Datei → Projekte…» dasselbe Fenster unter dem Titel
  «Projekt wechseln». Statt «Beenden» steht dort «Abbrechen», «Ohne Projekt starten» fehlt.

### Neues Projekt anlegen

Der Dialog «Neues Projekt» erfasst die wichtigsten Angaben, bevor das Hauptfenster erscheint.

1. Im Startfenster «Neues Projekt…» wählen.
2. «Projektname:» eintragen. Ohne Namen legt v-calc kein Projekt an.
3. Nach Bedarf «Standort / Ort:», «PLZ:» und «Sachbearbeiter:» ausfüllen. Alles ausser dem Namen
   lässt sich später in den Projektdaten ergänzen.
4. «Projekt anlegen» wählen. v-calc öffnet den Bereich «Projekt → Projektdaten». Eine Datei
   entsteht erst mit «Datei → Speichern».

Die Postleitzahl bewirkt zweierlei:
- Kennt v-calc die Postleitzahl, trägt es den zugehörigen Ort als Standort ein. Ein von Hand
  eingetragener Ort wird dabei ersetzt.
- Ist in den eigenen Klimadaten ein passender Standort hinterlegt, übernimmt v-calc dessen Werte:
  Aussenluft für Sommer und Winter, Anlagenhöhe und Heizgradtage. Übernommen wird nur, was beim
  Standort eingetragen ist. Ohne eigene Klimadaten setzt die Postleitzahl nur den Ort.

### Beispielprojekt öffnen

1. Im Startfenster oder im Dashboard unter «Beispielprojekte» ein Beispiel anklicken.
2. v-calc kopiert die Datei in den Ordner `Dokumente\v-calc\Beispiele` und öffnet die Kopie. Das
   Original bleibt unverändert.

Hinweis: Liegt dort schon eine Kopie mit demselben Namen, öffnet v-calc diese – samt allen früheren
Änderungen. Für einen frischen Stand die alte Kopie vorher löschen oder umbenennen. Eine Kopie, in
der nie etwas geändert wurde, ersetzt v-calc nach einem Update selbst durch das neue Beispiel, auch
wenn sie über «Zuletzt geöffnet» geöffnet wird.

## 4 Aufbau der Oberfläche

Das Hauptfenster besteht aus der Titelzeile mit den Menüs, den Reitern für Projekt und Anlagen, der
Seitenleiste links, dem Arbeitsbereich und der Statuszeile unten.

### Titelzeile

Links stehen der Schriftzug «v-calc» und die Menüs, rechts die Werkzeuge. Was ein Symbol tut, sagt
der Hinweistext beim Überfahren mit der Maus:

- «Schnellsuche / Befehlspalette (Ctrl+K)» öffnet die Schnellsuche.
- «Änderungsprotokoll — wer hat wann was geändert» öffnet das Änderungsprotokoll. Die Zahl am
  Symbol nennt die Anzahl der Einträge.
- «Benachrichtigungsverlauf» klappt die Liste der letzten Meldungen auf. Die rote Zahl nennt die
  ungelesenen Meldungen.

### Reiter und Seitenleiste

Unter der Titelzeile liegen die Reiter: «Projekt» und je Anlage ein Reiter mit dem Namen der Anlage.
«Projekt» enthält alles, was für das ganze Projekt gilt, ein Anlagen-Reiter alles zu dieser einen
Anlage. Die Seitenleiste wählt den Bereich innerhalb des aktiven Reiters. Über dem Arbeitsbereich
steht, wo man sich befindet: der Bereich, in einer Anlage mit vorangestelltem Anlagennamen.

| Reiter | Gruppe | Einträge |
|---|---|---|
| «Projekt» | «Übersicht» | «Dashboard» |
| «Projekt» | «Projekt» | «Projektdaten», «Grundriss», «Raumbuch», «Anlagenaufteilung» |
| «Projekt» | «Analyse» | «Thermische Behaglichkeit», «WRG-Analyse», «Prüfbericht», «Wirtschaftlichkeit» |
| «Projekt» | «Ausschreibung» | «Vorblätter» |
| Anlage | «Grundlagen» | «Anlageninfo», «Temperaturen» |
| Anlage | «Berechnung» | «Schema», «HX (T-x)», «Druckverlust», «Leitungsnetz», «Schall» |
| Anlage | «Dokumentation» | «Funktion & Regelung», «Schaltschrank», «Wartungsdokument», «Inbetriebnahme» |
| Anlage | «Ausschreibung» | «Ausschreibungstexte», «Materialauszug» |

Die Schaltfläche zuoberst in der Seitenleiste klappt sie auf Symbolbreite zusammen und wieder auf.
Zusammengeklappt erscheint die Bezeichnung als Hinweistext am Symbol.

### Statuszeile

| Anzeige | Bedeutung |
|---|---|
| «PROJEKT» und Pfad | Pfad der geöffneten Projektdatei. «(Nicht gespeichert)» heisst: Das Projekt hat noch keine Datei. |
| «BERECHNUNG…» | Erscheint mit einem Laufbalken, solange «Berechnung → Neu berechnen» rechnet. Gleichzeitig liegt die Meldung «Berechnung läuft…» über dem Fenster. |
| «Gespeichert:» und Uhrzeit | Zeitpunkt des letzten Speicherns in dieser Sitzung. |

### Schnellsuche

Die Schnellsuche springt zu einem Bereich, einer Anlage, einem Apparat, einem Datenpunkt oder Raum.

1. Ctrl+K drücken oder das Symbol in der Titelzeile anklicken.
2. Einen Teil des Namens tippen. Gross- und Kleinschreibung spielen keine Rolle.
3. Mit den Pfeiltasten einen Treffer wählen und mit der Eingabetaste öffnen, oder den Treffer
   doppelklicken. Esc oder ein Klick neben das Suchfeld schliesst die Suche.

Hinweise:
- Rechts neben jedem Treffer steht seine Art. Ein Bereich öffnet sich direkt, eine Anlage, ein
  Gerät und ein Datenpunkt (IO) führen ins Schema der zugehörigen Anlage, ein Raum ins Raumbuch.
- Ohne Eingabe zeigt die Liste die Bereiche des Reiters «Projekt». «Wirtschaftlichkeit» und
  «Vorblätter» fehlen darin. Von den Bereichen einer Anlage erreicht die Suche nur das Schema.
- Die Liste zeigt höchstens 30 Treffer. Befehle führt die Schnellsuche nicht aus.

### Benachrichtigungen

v-calc meldet Änderungen an den Komponenten einer Anlage und ihre Auswirkungen auf
«Funktion & Regelung» und das «Wartungsdokument». Die Meldung erscheint kurz oben rechts und
verschwindet von selbst. Das Glockensymbol öffnet die Liste «Benachrichtigungen» mit den letzten
15 Meldungen, die neueste zuoberst. Beim Öffnen gelten alle als gelesen. «Leeren» löscht die Liste.
Sie gehört zur laufenden Sitzung und wird nicht mit dem Projekt gespeichert.

### Änderungsprotokoll

Das Änderungsprotokoll hält fest, wer wann welchen Wert geändert hat. Es wird mit dem Projekt
gespeichert und zeigt die letzten 200 Einträge, den neuesten zuoberst. Die Spalten heissen «Name»,
«Datum/Uhrzeit», «Tab» (der Bereich, in dem geändert wurde), «Feld / Änderung», «Wert alt» und
«Wert neu». Als Name gilt der Eintrag «Bearbeiter / Name» aus den Einstellungen; ist er leer, der
Name des Windows-Kontos.

Hinweise:
- Das Protokoll erfasst nicht jede Eingabe. Aufgezeichnet werden die Felder der Projektdaten,
  Änderungen an den Komponenten einer Anlage und ihre Auswirkungen auf «Funktion & Regelung», das
  Wartungsintervall, im h-x-Diagramm durch Ziehen geänderte Werte der Apparate und die Vorblätter.
  Eingaben im Raumbuch erscheinen nicht.
- Mehrere Änderungen desselben Feldes innerhalb von 30 Sekunden ergeben einen einzigen Eintrag.
  Steht das Feld danach wieder auf dem Wert von vorher, entfällt der Eintrag.
- «Protokoll leeren» löscht alle Einträge ohne Rückfrage. «Datei → Neu» beginnt ein neues Protokoll.
- «Rückgängig» und «Wiederholen» (Symbole in der Titelzeile, Menü «Bearbeiten») gelten für zwei
  Schritte: einen Apparat im Schema löschen und einen Punkt im h-x-Diagramm verschieben. Ein
  gelöschter Apparat kommt samt seinen IO-Punkten an seinen Platz zurück, bei der Umluft das
  ganze Paar. Steht dort inzwischen ein anderer Apparat, rücken die Nachbarn zur Seite. Das
  Hinzufügen eines Apparats nimmt «Rückgängig» nicht zurück; dafür gibt es «Löschen». Der
  Tooltip nennt den Schritt, um den es geht.
- Jede Anlage hat ihre eigene Folge von Schritten. Die Symbole sind nur wählbar, solange der
  Reiter einer Anlage offen ist. Die Folge beginnt neu, wenn man ein Projekt öffnet, die
  Apparatekette durch Assistent oder Vorlage ersetzt oder die Anlagenart ändert.
- Alle übrigen Eingaben lassen sich nur von Hand zurücksetzen. Vor grösseren Umbauten empfiehlt
  sich deshalb «Datei → Speichern unter…».

## 5 Menüs

| Menü | Eintrag | Kürzel | Wirkung |
|---|---|---|---|
| Datei | «Neu» | Ctrl+N | Setzt v-calc auf ein leeres Projekt zurück: ein Raum «Raum 1», eine Anlage «Anlage 1». Bei ungespeicherten Änderungen fragt v-calc vorher nach. |
| Datei | «Öffnen…» | Ctrl+O | Öffnet eine Projektdatei. Bei ungespeicherten Änderungen fragt v-calc nach, bevor man die Datei wählt. |
| Datei | «Speichern» | Ctrl+S | Speichert in die geöffnete Datei. Hat das Projekt noch keine Datei, fragt v-calc nach Ort und Namen. |
| Datei | «Speichern unter…» | Ctrl+Shift+S | Speichert unter neuem Namen. Danach arbeitet v-calc mit der neuen Datei. |
| Datei | «Projekte…» | – | Öffnet das Fenster «Projekt wechseln» mit den zuletzt verwendeten Projekten. |
| Datei | «Ausgabe / Report…» | Ctrl+P | Öffnet die Zusammenstellung des PDF-Berichts. |
| Datei | «Excel exportieren…» | Ctrl+E | Exportiert das Raumbuch als Excel- oder CSV-Datei und öffnet sie. |
| Datei | «Materialauszug exportieren…» | Ctrl+Shift+M | Exportiert den Materialauszug als Excel- oder CSV-Datei und öffnet sie: aus einer Anlage heraus diese Anlage, aus dem Reiter «Projekt» alle Anlagen. |
| Datei | «Einstellungen» | Ctrl+, | Öffnet die Einstellungen. |
| Datei | «Beenden» | – | Beendet v-calc. Bei ungespeicherten Änderungen fragt v-calc vorher nach. |
| Bearbeiten | «Rückgängig», «Wiederholen» | Ctrl+Z, Ctrl+Y | Nimmt das Löschen eines Apparats oder das Verschieben eines Punkts im h-x-Diagramm zurück oder führt es wieder aus (siehe Änderungsprotokoll, Hinweise). |
| Bearbeiten | «Löschen» | – | Entfernt den im Schema gewählten Apparat samt seinen Datenpunkten, ohne Rückfrage. «Rückgängig» holt ihn zurück. |
| Bearbeiten | «Umbenennen…» | – | Öffnet den Dialog «Umbenennen» für den im Schema gewählten Apparat. |
| Daten | «Nutzungsdaten…» | – | Auslegungswerte je Raumnutzung. |
| Daten | «Personendaten…» | – | Wärme- und Feuchteabgabe von Personen je Tätigkeit. |
| Daten | «Apparate-Bibliothek…» | – | Stammdaten der Apparate: mitgelieferte und eigene Einträge. |
| Daten | «Klimadaten…» | – | Eigene Standorte mit Höhe, Aussenluft im Sommer und im Winter und Heizgradtagen. |
| Daten | «Eigene Vorgaben…» | – | Richtgeschwindigkeiten, Luftraten je RLQ-Stufe, Grenzwerte der Behaglichkeit und Richtwert der Wärmerückgewinnung. |
| Berechnung | «Neu berechnen» | F5 | Rechnet die Luftzustände, die aktuelle Anlage und das Dashboard neu. |
| Hilfe | «Online-Hilfe» | F1 | Öffnet die Webseite `https://v-calc.ch` im Standardbrowser. |
| Hilfe | «Tastaturkürzel…» | – | Zeigt die Liste der Tastaturkürzel. |
| Hilfe | «Support» | – | Öffnet die Seite für Fehlermeldungen und Fragen auf GitHub im Standardbrowser. Zum Schreiben braucht es dort ein Konto; was man schreibt, ist öffentlich. |
| Hilfe | «Über v-calc…» | – | Zeigt Version, Webadresse und Lizenzhinweis. |

Hinweise:
- «Löschen» und «Umbenennen…» sind nur wählbar, wenn im Schema der aktuellen Anlage ein Apparat
  markiert ist.
- v-calc rechnet nach jeder Eingabe von selbst. «Neu berechnen» erzwingt die Berechnung der
  aktuellen Anlage. Alle Anlagen zusammen rechnet v-calc beim Öffnen eines Projekts und vor der
  Ausgabe des Berichts.

## 6 Dashboard

Das Dashboard («Projekt → Dashboard») trägt den Titel «Projektübersicht». Es fasst das Projekt
zusammen und führt zu den Stellen, an denen noch etwas fehlt. Es erscheint nach dem Öffnen eines
Projekts und nach «Datei → Neu».

| Bezeichnung | Bedeutung |
|---|---|
| «Projektinformationen» | «Projektdatei:», «Sachbearbeiter:», «Standort:» und «Klimastation:» aus den Projektdaten. |
| «Räume», «Gesamtfläche», «Personen», «Anlagen» | Summen über das Raumbuch und Anzahl der Anlagen. |
| «V̇ Zuluft total:» | Summe der Zuluft aller Räume. |
| «V̇ Abluft an Anlage total:» | Summe der Abluft, die aus den Räumen an eine Anlage geht. Darunter steht die Drucktendenz: Überdruck, Unterdruck oder Neutral. |
| «Δp Zuluft», «Δp Abluft» | Gesamtdruck der Zuluft- und der Abluftseite aus dem Bereich «Druckverlust». Bei mehreren Anlagen der höchste Wert mit dem Namen der Anlage; Druckverluste verschiedener Anlagen werden nicht addiert. |
| «Rückwärmzahl» | Rückwärmzahl, mit der die Einsparung gerechnet ist. Bei mehreren Anlagen mit Wärmerückgewinnung das Mittel, gewichtet mit dem Zuluft-Volumenstrom. Ohne Wärmerückgewinnung steht ein Strich. |
| «Heizeinsparung:», «Ventilatorenergie:» | Summen über alle Anlagen in kWh/a. |

Weichen Zuluft und Abluft um mehr als 1 m³/h voneinander ab, nennt eine rote Zeile die Differenz
ΔV̇ (ZUL−ABL). Eine weitere rote Zeile erscheint, wenn die Überströmungen zwischen den Räumen
nicht ausgeglichen sind.

### Nächste Schritte und Befunde

«Nächste Schritte» ist eine Liste von sechs Punkten. Ein Haken heisst erledigt, ein Kreis offen.
Ein Klick auf einen Punkt springt zur zugehörigen Stelle.

- «Projektdaten erfasst»: Sachbearbeiter und Standort sind eingetragen.
- «Räume angelegt» und «Räume vollständig (Nutzung & Fläche)»: Das Raumbuch enthält mindestens
  einen Raum, und keinem Raum fehlt Nutzung oder Fläche.
- «Anlage(n) angelegt» und «Geräte in jeder Anlage»: Es gibt mindestens eine Anlage, und jede
  enthält Apparate. Der Klick führt ins Schema der ersten Anlage ohne Apparate.
- «Keine offenen Fehler im Prüfbericht»: Der Prüfbericht meldet keine Fehler.

«Befunde» zeigt die Anzahl der «Fehler» und «Warnungen» und die wichtigsten Einträge aus dem
Prüfbericht. Ein Klick auf einen Eintrag springt zur Quelle. Ohne Befunde steht dort
«✓ Keine Fehler oder Warnungen».

Hinweis: v-calc prüft das Projekt jedes Mal, wenn das Dashboard oder der Prüfbericht geöffnet wird.
Der Vermerk «veraltet» neben «Befunde» heisst: Seit der letzten Prüfung hat v-calc eine Änderung
gemeldet. Den Bereich neu öffnen, um die Prüfung zu wiederholen.

### Anlagen und Schnellzugriff

Unter «Anlagen» steht je Anlage eine Karte mit dem Namen, einer Zeile mit Volumenstrom,
Druckverlust und Wärmerückgewinnung und einer Zeile mit der Anzahl der Geräte und Datenpunkte. Die
Schaltflächen «Schema», «HX», «Regelung» und «IBN» öffnen den jeweiligen Bereich dieser Anlage. Ein
Warnzeichen mit Zahl zählt Mängel an den zugewiesenen Räumen: fehlende Nutzung, Fläche oder
Personenzahl.

Rechts liegen drei Karten: «Schnellzugriff» mit «Neu», «Öffnen…», «Speichern» und «Ausgabe…»
(wie die entsprechenden Einträge im Menü «Datei»), «Beispielprojekte» und «Zuletzt geöffnet». Dort
öffnet ein Doppelklick oder «Ausgewähltes Projekt öffnen» das Projekt, «Alle…» das Fenster
«Projekt wechseln».

## 7 Projektdaten

Der Bereich «Projekt → Projektdaten» enthält die Angaben, die für das ganze Projekt gelten.

### Projektidentifikation und Geometrie / Umgebung

| Feld | Bedeutung |
|---|---|
| «Projektname» | Name des Projekts. |
| «PLZ» | Postleitzahl. Setzt den Ort und übernimmt einen passenden Standort aus den eigenen Klimadaten (Abschnitt Neues Projekt anlegen). Unter dem Feld steht, was v-calc gefunden hat. |
| «Standort» | Ort des Projekts. |
| «Sachbearbeiter» | Bearbeiter des Projekts. Wird beim Anlegen einer Revision als Bearbeiter vorgeschlagen. |
| «Anlagenhöhe [m]» | Höhe über Meer. Sie bestimmt den Umgebungsdruck pG und damit die Luftzustände in Raumbuch und Anlagen. |
| «Volumenstrom [m³/h]» | Ersatzwert für Anlagen, denen noch keine Räume zugewiesen sind. Sobald einer Anlage Räume zugewiesen sind, rechnet sie mit deren Luftmengen. |
| «Klimastation» | Name des Standorts, dessen Klimawerte gelten. v-calc trägt ihn ein, wenn ein Standort aus den Klimadaten übernommen wird. |

Das Feld neben «Anlagenhöhe [m]» und «Volumenstrom [m³/h]» zeigt die gelesenen Werte: Höhe, daraus
berechneter Umgebungsdruck und Volumenstrom. Den Umgebungsdruck rechnet v-calc für Höhen von −500
bis 9000 m. Liegt die Eingabe ausserhalb, gilt die Bereichsgrenze; das Feld weist darauf hin.

### Geschosse / lichte Höhe

Die Tabelle führt die Geschosse des Gebäudes. Im Raumbuch stehen genau diese Geschosse zur Auswahl.

1. «Geschoss hinzufügen» wählen.
2. In der Spalte «Geschoss» die Bezeichnung eintragen, in «Lichte Höhe [m]» die lichte Höhe. Die
   Eingabetaste springt ins nächste Feld.
3. Ein Geschoss entfernen: Zeile markieren und «Geschoss löschen» wählen oder die Delete-Taste
   drücken. Das «×» am Zeilenende löscht die Zeile direkt.

Hinweise:
- Geschosse zuerst hier anlegen, dann im Raumbuch zuweisen. Leere Zeilen speichert v-calc nicht.
- Die lichte Höhe wird mit dem Projekt gespeichert. Sie wirkt erst, wenn man sie im Raumbuch mit
  «Extras → Volumen aus lichter Höhe…» in die Raumvolumen übernimmt.

### Revisionsverzeichnis

Das Revisionsverzeichnis hält die Planungsstände fest. Es erscheint auf dem Deckblatt des Berichts.

1. «Revision hinzufügen» wählen. v-calc vergibt den nächsten Buchstaben (A, B, C …), setzt das
   heutige Datum und trägt den Sachbearbeiter als Bearbeiter ein.
2. In der Spalte «Änderung» beschreiben, was sich geändert hat. «Rev.», «Datum» und «Bearbeiter»
   lassen sich überschreiben.
3. Eine Revision entfernen: Zeile markieren und «Revision löschen» wählen, oder das «×» am
   Zeilenende anklicken.

## 8 Einstellungen

Die Einstellungen («Datei → Einstellungen», Ctrl+,) gelten für das Programm auf diesem Rechner,
nicht für ein einzelnes Projekt. «Speichern» übernimmt sie, «Abbrechen» verwirft sie.

| Register | Einstellung | Wirkung |
|---|---|---|
| «Darstellung» | «Sprache» | «Systemsprache», «Deutsch» oder «Englisch». Wirkt nach einem Neustart. Übersetzt ist in dieser Version nur der Dialog «Einstellungen»; die übrige Oberfläche bleibt deutsch. |
| «Darstellung» | «Farbschema» | «Hell», «Dunkel» oder «System». «System» folgt der Einstellung von Windows. |
| «Darstellung» | «Primärfarbe» | Farbe für Kopfbereich, aktive Reiter und Schaltflächen. Wahl über ein Farbfeld oder als Farbwert im Feld «HEX». |
| «Darstellung» | «Akzentfarbe» | Farbe für Hervorhebungen und Statusanzeigen. Wahl wie bei der Primärfarbe. |
| «Darstellung» | «Anzeigegrösse» | Skaliert die ganze Oberfläche samt allen Dialogen von 80 bis 110 % in Schritten von 5 %. Kleinere Werte helfen auf kleinen Bildschirmen. |
| «Darstellung» | «Standardfarben wiederherstellen» | Setzt Farbschema, Primär- und Akzentfarbe auf die Ausgangswerte zurück. |
| «Allgemein» | «Automatisches Speichern (Minuten)» | Abstand der automatischen Sicherung: «Deaktiviert», 5, 10, 15 oder 30 Minuten. Ausgangswert ist 10 Minuten. Eine Änderung wirkt nach dem nächsten Programmstart. |
| «Allgemein» | «Standard-Projektverzeichnis», «Standard-Exportverzeichnis» | Startordner der Dateidialoge, solange das Projekt noch nicht gespeichert ist: das Projektverzeichnis für «Öffnen» und «Speichern unter», das Exportverzeichnis für Exporte (PDF, DXF, Excel, SVG). Der Ordner ist ein Vorschlag; im Dialog lässt sich jeder andere wählen. Bei einem gespeicherten Projekt und bei Importen startet der Dialog im zuletzt benutzten Ordner. Ein Verzeichnis, das es nicht mehr gibt, wird übergangen. |
| «Ausgabe» | «Firmenname», «Adresse», «Telefon», «E-Mail» | Angaben zum Unternehmen für den PDF-Bericht und das Deckblatt. |
| «Ausgabe» | «Bearbeiter / Name» | Name des Bearbeiters für den Bericht. Steht auch in der Spalte «Name» des Änderungsprotokolls. |
| «Ausgabe» | Firmenlogo | «Durchsuchen» wählt eine Bilddatei (PNG, JPG oder BMP), «Entfernen» löscht die Wahl. Darunter erscheint eine Vorschau. |

Hinweise:
- Farbschema, Farben und Anzeigegrösse wirken sofort als Vorschau, bleibend erst mit «Speichern».
- Gespeichert wird der Pfad zum Logo, nicht das Bild. Die Bilddatei muss an ihrem Ort bleiben.

## 9 Projektdatei und Sicherung

Ein Projekt ist eine einzelne Datei mit der Endung `.vcalc`. Sie enthält Text im JSON-Format und
lässt sich kopieren, weitergeben und sichern wie jede andere Datei.

### Speichern und Öffnen

1. «Datei → Speichern» (Ctrl+S) schreibt in die geöffnete Datei. Beim ersten Mal fragt v-calc nach
   Ort und Namen.
2. «Datei → Speichern unter…» legt eine Kopie unter neuem Namen an und arbeitet mit ihr weiter.
3. «Datei → Öffnen…» (Ctrl+O), das Fenster «Projekt wechseln» oder ein Doppelklick auf die Datei im
   Explorer öffnen ein Projekt. Danach rechnet v-calc alle Anlagen und zeigt das Dashboard.

Hinweise:
- Enthält das Projekt ungespeicherte Änderungen, fragt v-calc nach: vor «Neu», vor dem Öffnen
  eines anderen Projekts, vor «Beenden» und beim Schliessen des Fensters. «Speichern» sichert das
  Projekt und fährt dann fort, «Nicht speichern» verwirft die Änderungen, «Abbrechen» bleibt beim
  Projekt. Wird das Speichern abgebrochen oder misslingt es, bleibt das Projekt ebenfalls offen.
- Als Änderung zählt alles, was in der Projektdatei steht, auch ein neuer Eintrag im
  Änderungsprotokoll. Wer einen Wert ändert und innerhalb von 30 Sekunden wieder zurückstellt,
  hinterlässt keinen Eintrag. Wer ihn später zurückstellt, hat zwei Einträge im Protokoll und
  wird deshalb trotzdem gefragt.
- Beim Überschreiben bleibt der vorherige Stand als `Projektname.vcalc.bak` neben der Datei liegen.
  Ältere Projekte mit der Endung `.json` lassen sich weiterhin öffnen.
- Solange ein Projekt geöffnet ist, liegt neben der Datei eine Sperrdatei `Projektname.vcalc.lock`.
  Öffnet man dasselbe Projekt ein zweites Mal, warnt v-calc und nennt, wer es geöffnet hat. Wer
  trotzdem fortfährt, riskiert, dass sich die Änderungen gegenseitig überschreiben.

### Was in der Projektdatei steht

In der Datei stehen alle Eingaben des Projekts: Projektdaten mit Geschossen und Revisionen,
Aussenluft- und Abluftzustände für Sommer und Winter, Raumbuch, Grundriss, alle Anlagen mit Schema,
Leitungsnetz, Regelung, Schaltschrank, Wartungsdokument, Inbetriebnahme, Material und Ausschreibung,
die Vorblätter, die Eingaben zu Behaglichkeit, Wärmerückgewinnung und Wirtschaftlichkeit sowie das
Änderungsprotokoll. Auch die Werte der Räume und die verwendeten Nutzungsdaten stehen in der Datei;
sie werden nach dem Öffnen nicht aus den Listen auf dem Rechner überschrieben.

Nicht in der Datei stehen die Einstellungen des Programms (Farben, Firmenangaben, Logo), die Listen
unter `%AppData%\v-calc` – darunter die eigenen Vorgaben und die Klimadaten – und der
Benachrichtigungsverlauf. Wer ein Projekt weitergibt, gibt deshalb auch die Datei `vorgaben.json`
mit. Nur so wird auf dem anderen Rechner gleich gerechnet und bewertet.

### Automatische Sicherung

Die automatische Sicherung hilft nach einem Absturz. Sie ersetzt das Speichern nicht.

- Im eingestellten Abstand schreibt v-calc den ganzen Projektstand in eine eigene Sicherungsdatei.
  Die Projektdatei selbst bleibt unverändert.
- Beim Speichern und beim regulären Beenden löscht v-calc die Sicherung.
- Meldet man sich von Windows ab oder fährt den Rechner herunter, schreibt v-calc bei
  ungespeicherten Änderungen noch eine Sicherung, auch wenn das automatische Speichern
  ausgeschaltet ist. Eine Rückfrage kommt dann nicht; beim nächsten Start wird der Stand angeboten.
- Findet v-calc beim Start eine Sicherung, fragt es, ob die nicht gespeicherte Sitzung
  wiederhergestellt werden soll. «Ja» lädt den gesicherten Stand, «Nein» löscht die Sicherung.
- Ein wiederhergestelltes Projekt hat keine Datei mehr. Sofort mit «Datei → Speichern» sichern und
  dabei die ursprüngliche Datei wählen oder einen neuen Namen vergeben. Solange das nicht
  geschehen ist, gilt es als ungespeichert, und v-calc fragt beim Schliessen nach.
- Es gibt nur eine Sicherungsdatei. Sie enthält den Stand des zuletzt bearbeiteten Projekts.

### Ablageorte

| Inhalt | Ort |
|---|---|
| Eigene Daten und Liste der zuletzt geöffneten Projekte (`projects.json`) | `%AppData%\v-calc` |
| Einstellungen (`settings.json`) | `%AppData%\Lueftungstool` |
| Automatische Sicherung (`autosave.json`) | `%LocalAppData%\v-calc` |
| Programmprotokolle der letzten 14 Tage | `%LocalAppData%\v-calc\logs` |

## 10 Zahleneingabe

- Dezimalpunkt und Dezimalkomma gelten beide.
- Ein Wert wird mit der Eingabetaste oder beim Verlassen des Feldes übernommen.
- Tausendertrennung mit Apostroph oder Leerzeichen und eine angehängte Einheit versteht v-calc:
  `1'200` und `3000 m3/h` sind gültige Eingaben.
- Was sich nicht eindeutig als Zahl lesen lässt, übernimmt v-calc nicht. Dazu gehören Text vor der
  Zahl (`ca. 20`), zwei Trennzeichen (`1.200,5`) und Bereiche (`5-3`).

## 11 Tastaturkürzel

Die Liste steht auch unter «Hilfe → Tastaturkürzel…». Die Menüs schreiben die Steuerungstaste als
«Strg», Hinweistexte und der Dialog «Tastaturkürzel» als «Ctrl». Gemeint ist dieselbe Taste;
dieses Handbuch schreibt durchgehend Ctrl.

| Kürzel | Wirkung |
|---|---|
| Ctrl+N | Leeres Projekt beginnen |
| Ctrl+O | Projekt öffnen |
| Ctrl+S, Ctrl+Shift+S | Speichern, Speichern unter |
| Ctrl+P | Ausgabe / Report |
| Ctrl+E | Raumbuch nach Excel exportieren |
| Ctrl+Shift+M | Materialauszug exportieren |
| Ctrl+, | Einstellungen |
| Ctrl+K | Schnellsuche |
| F5 | Neu berechnen |
| F1 | Online-Hilfe |
| Ctrl+C, Ctrl+D | Im Raumbuch: Räume kopieren, Raum duplizieren |

## 12 Update-Hinweis und KI-Funktionen

Beide Funktionen sind ausgeschaltet, solange man sie nicht selbst einrichtet. Ohne Einrichtung
stellt v-calc dafür keine Verbindung ins Netz her.

Die Update-Prüfung ist nur aktiv, wenn in `appsettings.json` unter `Update:CheckUrl` oder in der
Umgebungsvariable `VCALC_UPDATE_CHECK_URL` eine Adresse steht. Dann fragt v-calc nach dem Start
dort nach einer neueren Version und übermittelt dabei die eigene Versionsnummer. Gibt es eine,
erscheint der Dialog «Update verfügbar» mit «Ignorieren», «Später» und
«Herunterladen und installieren».

Die KI-Funktionen sind nur sichtbar, wenn die Umgebungsvariable `VCALC_AI_PROXY_URL` auf einen
eigenen Proxy zeigt. Sonst blendet v-calc die zugehörigen Bedienelemente aus.

## 13 Eigene Daten

v-calc bringt keine Klimatabellen und keine Richt- oder Grenzwerte mit. Solche Werte trägt man
einmal im Menü «Daten» ein. Sie liegen danach auf dem Rechner und stehen in jedem Projekt bereit.
Das Menü hat fünf Einträge: Nutzungsdaten, Personendaten, Apparate-Bibliothek, Klimadaten und
Eigene Vorgaben.

### Klimadaten

Eigene Standorte mit Höhe, Auslegungswerten der Aussenluft und Heizgradtagen. Die Liste ist am
Anfang leer.

1. Menü «Daten → Klimadaten…» öffnen. Das Fenster heisst «Klimadaten – eigene Standorte».
2. Mit «＋ Standort» eine Zeile anlegen und ausfüllen. Was man nicht kennt, bleibt leer.
3. Für das geöffnete Projekt: Zeile markieren und «Werte übernehmen» klicken. v-calc setzt die
   Werte, rechnet neu und schliesst das Fenster.
4. «Schliessen» speichert die Liste. Zeilen ohne jede Eingabe fallen dabei weg.

| Bezeichnung | Bedeutung | Einheit |
|-------------|-----------|---------|
| «Land» | Land des Standorts; dient der Suche | – |
| «Standort» | Name des Standorts; wird beim Übernehmen zum Standort des Projekts | – |
| «Höhe [m ü.M.]» | Höhe über Meer; wird zur Anlagenhöhe des Projekts | m |
| «Sommer T [°C]», «Sommer φ [%]» | Temperatur und relative Feuchte der Aussenluft im Sommer | °C, % |
| «Winter T [°C]», «Winter φ [%]» | Temperatur und relative Feuchte der Aussenluft im Winter | °C, % |
| «Heizgradtage [Kd/a]» | Heizgradtage des Standorts für die energetische Bewertung | Kd/a |
| «Eigene Notiz (Herkunft der Werte)» | freier Text, zum Beispiel die Quelle der Werte | – |

«－ Standort» entfernt die markierte Zeile. Das Feld «Suche:» filtert die Liste nach Standort
oder Land.

«Werte übernehmen» setzt nur, was in der Zeile steht: Temperatur und Feuchte der Aussenluft für
Sommer und Winter, die Anlagenhöhe, die Felder «Standort» und «Klimastation» der Projektdaten und
die Heizgradtage aller Anlagen. Leere Felder lassen das Projekt unverändert. Trägt ein
hinterlegter Standort den Namen des Projektorts, übernimmt v-calc seine Werte schon beim Eingeben
der Postleitzahl (Feld «PLZ» in den Projektdaten).

### Nutzungsdaten

Auslegungswerte je Raumnutzung: Luftmengen, Lasten, Schallpegel. Wählt man im Raumbuch eine
Nutzung, überträgt v-calc ihre Werte in den Raum.

Die Nutzungen sind in Sätzen geordnet. Ein Satz ist eine vollständige Liste; das Raumbuch arbeitet
mit dem Satz, der bei «Satz:» gewählt ist. Beim ersten Start gibt es den Satz «Standard» mit
16 Nutzungen und frei gewählten Startwerten. Sie sind nur ein Ausgangspunkt.

1. Menü «Daten → Nutzungsdaten…» öffnen.
2. Bei «Satz:» den Satz wählen.
3. Mit «Zeile +» eine Nutzung anfügen, mit «Zeile -» die markierte Zeile löschen.
4. Werte eintragen. v-calc speichert von selbst, kurz nach jeder Änderung. «Schliessen» beendet
   das Fenster.

| Bezeichnung | Bedeutung | Einheit |
|-------------|-----------|---------|
| «Nutzung» | Name der Nutzung; erscheint im Raumbuch in der Auswahl «Nutzung». Pflichtfeld | – |
| «qV,e,P [m³/h]» | Luftmenge je Person; wird im Raum zu «Luftmenge pro Person» | m³/h je Person |
| «qV,e [m³/(m²·h)]» | Luftmenge je m² Raumfläche; wird im Raum zu «Luftmenge pro Fläche» | m³/(m²·h) |
| «LH [dB(A)]» | zulässiger Schallpegel im Raum; wird zu «Max. Schallpegel». Bleibt das Feld leer, erhält der Raum 35 | dB(A) |
| «Φint [W/m²]» | innere Wärmelast je m² Raumfläche, ohne Personen; wird zu «Leistung pro Fläche» | W/m² |
| «gint [g/(h·m²)]» | Feuchteanfall je m² Raumfläche, ohne Personen | g/(h·m²) |
| «ΦP [W/Pers]» | fühlbare Wärmeabgabe je Person; wird zu «Leistung pro Person» | W je Person |
| «gP [g/h·Pers]» | Feuchteabgabe je Person; wird im Raum zu «gP» | g/h je Person |
| «ΔT Zuluft–Raum [K]» | Temperaturdifferenz zwischen Zuluft und Raumluft. Bleibt das Feld leer, erhält der Raum 6 | K |
| «Bem.» | Bemerkung, freier Text | – |

Die Zahlen dürfen nicht negativ sein. Eine Zeile ohne «Nutzung» wird nicht gespeichert.

| Schaltfläche | Wirkung |
|--------------|---------|
| «Satz +» | legt den Satz «Neuer Satz» mit einer leeren Zeile an |
| «Satz -» | löscht den gewählten Satz nach Rückfrage; der letzte Satz lässt sich nicht löschen |
| «Umbenennen» | gibt dem Satz einen neuen Namen |
| «Duplizieren» | legt eine Kopie mit dem Zusatz «(Kopie)» an und wählt sie. Die Kopie enthält alle Zeilen mit allen Spalten |
| «Export…» | schreibt den gewählten Satz in eine Datei mit der Endung `.nutz.json` |
| «Import…» | liest eine solche Datei (ein Satz oder mehrere) und fügt sie als weitere Sätze an; Projektdateien werden abgewiesen |

### Personendaten

Wärme- und Feuchteabgabe von Personen je Tätigkeit. Wählt man im Raumbuch eine Aktivität,
überträgt v-calc die fühlbare Wärmelast, die Feuchtelast und die Bemerkung in den Raum.

1. Menü «Daten → Personendaten…» öffnen.
2. Bei «Satz:» den Satz wählen. «Satz +» legt einen Satz an, «Satz -» löscht ihn nach Rückfrage,
   «Umbenennen» gibt ihm einen neuen Namen.
3. Mit «Zeile +» eine Tätigkeit anfügen, mit «Zeile -» die markierte Zeile löschen.
4. Werte eintragen. Jede Änderung wird sofort gespeichert; Zeilen ohne «Aktivität» bleiben dabei
   weg. «Schliessen» beendet das Fenster.

| Bezeichnung | Bedeutung | Einheit |
|-------------|-----------|---------|
| «Aktivität» | Name der Tätigkeit; erscheint im Raumbuch in der Spalte «Aktivität». Pflichtfeld | – |
| «Sens. Wärmelast [W/Pers]» | fühlbare Wärmeabgabe einer Person; wird im Raum zu «Leistung pro Person» | W je Person |
| «Feuchtelast [g/h·Pers]» | Wasserdampfabgabe einer Person; wird im Raum zu «gP» | g/h je Person |
| «Metabol. Rate M [W]» | gesamte Wärmeabgabe der Person; nur zur Information | W |
| «clo-Wert [clo]» | Bekleidung; nur zur Information | clo |
| «Bemerkung» | freier Text; wird beim Wählen der Aktivität in die «Notiz» des Raums geschrieben | – |

Der Satz «Standard» enthält am Anfang vier Tätigkeiten: «Sitzend, ruhig», «Leichte Büroarbeit»,
«Stehend, leicht» und «Mittlere Arbeit». Ihre Werte rechnet v-calc selbst (Rechenweg weiter
unten); die Annahmen stehen in der Spalte «Bemerkung».

### Apparate-Bibliothek

Menü «Daten → Apparate-Bibliothek…» zeigt die Einträge der Apparate-Bibliothek in einer Tabelle
mit den Spalten «Typ», «Bezeichnung», «Hersteller» und «Standard». Das Fenster dient nur der
Ansicht; ändern lässt sich darin nichts. «Schliessen» beendet es.

### Eigene Vorgaben

Wonach bemessen und womit verglichen wird, legt man hier selbst fest. v-calc bewertet nichts nach
eingebauten Tabellen.

1. Menü «Daten → Eigene Vorgaben…» öffnen.
2. Die Werte in den sechs Abschnitten eintragen. Ein leeres Feld heisst: keine Vorgabe.
3. «Speichern» setzt die Vorgaben sofort in Kraft und rechnet das geöffnete Projekt neu.
   «Abbrechen» verwirft die Änderungen.

| Abschnitt | Eingaben | Wirkung | Am Anfang |
|-----------|----------|---------|-----------|
| «Richtgeschwindigkeit in Luftleitungen» | Stufen mit «bis Volumenstrom [m³/h]» und «Richtgeschwindigkeit [m/s]»; «＋ Stufe», «－ Stufe», «Startwerte wiederherstellen» | Dimensionierungsvorschlag («Auto-Dim.», Leitungsnetz) und Warnung bei zu hoher Geschwindigkeit | Startwerte des Programms: bis 500 m³/h 2.5 m/s, bis 2000 m³/h 3.5 m/s, bis 5000 m³/h 4.5 m/s, bis 10 000 m³/h 5.5 m/s, darüber 6.0 m/s |
| «Luftraten je RLQ-Stufe» | für die Stufen 1 bis 4 je eine Rate «je Person [m³/h]» und «je Raumfläche [m³/(h·m²)]» | Luftmenge der Räume mit der Methode «Nach RLQ-Stufe» | leer |
| «Thermische Behaglichkeit – eigene Grenzwerte» | «Betrag des PMV höchstens» [–]; in Prozent: «PPD (Anteil Unzufriedener) höchstens», «Zugluftrisiko (DR) höchstens», «Unzufriedene durch Temperaturgradient höchstens», «Unzufriedene durch Fussbodentemperatur höchstens», «Unzufriedene durch Strahlungsasymmetrie höchstens» | «eingehalten» oder «überschritten» im Register «Thermische Behaglichkeit» | leer |
| «Wärmerückgewinnung – eigener Richtwert der Rückwärmzahl» | «Kreislaufverbundsystem mindestens» und «Übrige Systeme (Platte, Rotor …) mindestens», je in Prozent | Vergleich in der energetischen Bewertung und im Bericht | leer |
| «Formstücke und Leitungsnetz – eigene Rechenwerte» | «ζ Bogen 90° (rund)», «ζ T-Stück, abzweigender Ast», «ζ T-Stück, gerade durchgehender Ast», «Druckverlust je Luftauslass» [Pa], «Druckgefälle für den Dimensionsvorschlag höchstens» [Pa/m] | Rechenwerte des Leitungsnetzes; die ζ-Hilfe der Druckverlusttabelle schlägt dieselben Werte vor | leer; es gilt der Startwert des Programms, der neben dem Feld steht |
| «Ausschreibung – Titel der BKP-Kapitel» | Zeilen mit «BKP-Nummer» und «Titel»; «＋ Titel», «－ Titel», «Vorschlag wiederherstellen» | Kapitelüberschrift in der Ausschreibung zur BKP-Nummer der Positionen | Vorschlag des Programms mit eigenen Kurztiteln |

Zu den Stufen der Richtgeschwindigkeit: Ein leeres Feld «bis Volumenstrom [m³/h]» gilt für alle
grösseren Volumenströme. Ohne eine einzige Stufe gibt es keinen Richtwert, also keine Warnung und
keinen Dimensionierungsvorschlag. Bei den ζ-Werten und beim Druckverlust je Luftauslass ist auch
0 ein gültiger eigener Wert. Ohne Titel steht in der Ausschreibung nur die BKP-Nummer.

### Wo die Daten liegen und was in der Projektdatei steht

Die Listen liegen im Benutzerprofil unter `%AppData%\v-calc` (in der Adresszeile des Explorers
eingeben). Der Ordner bleibt beim Aktualisieren und beim Deinstallieren erhalten. Für einen
anderen Rechner kopiert man den Ordner oder einzelne Dateien daraus.

| Daten | Datei auf dem Rechner | In der Projektdatei |
|-------|-----------------------|---------------------|
| Klimadaten | `klimadaten.json` | die übernommenen Werte: Aussenluft, Anlagenhöhe, Standort, Heizgradtage |
| Nutzungsdaten | `nutzungsdaten.json` | Nutzung und Werte jedes Raums, so wie sie beim Speichern standen |
| Personendaten | `personendaten.json` | Aktivität, Wärme- und Feuchteabgabe je Person und Notiz jedes Raums |
| Eigene Vorgaben | `vorgaben.json` | nichts |

Ein Projekt rechnet nach dem Öffnen so wie beim Speichern: Die Werte der Räume stehen in der Datei
und werden beim Öffnen nicht aus den Listen auf dem Rechner überschrieben. Die eigenen Vorgaben
dagegen gelten für alle Projekte auf dem Rechner. Wer ein Projekt weitergibt, gibt deshalb auch
die Datei `vorgaben.json` mit.

### So rechnet v-calc

- **Luftraten je RLQ-Stufe:** Aussenluft = Personen × Rate je Person + Raumfläche × Rate je m².
  Die Stufen 1 bis 4 sind die eigene Einteilung (1 = höchster Anspruch).
- **Startwerte der Personendaten:** aus der Wärmebilanz des Menschen, für 24 °C und 50 % relative
  Feuchte der Raumluft und 1.8 m² Körperoberfläche. Gesamte Wärmeabgabe = Aktivität in met
  × 58.15 W/m² × Körperoberfläche. Der im Wasserdampf gebundene Teil ist die Summe aus
  Hautdiffusion, Schweissverdunstung und feuchter Atmung. Fühlbare Wärmelast = gesamte Wärmeabgabe
  − gebundener Teil. Die vier Tätigkeiten rechnen mit 1.0, 1.2, 1.5 und 2.0 met.
- **Bewertung:** Ein Wert wird nur mit einer Vorgabe verglichen, die eingetragen ist. Ohne Vorgabe
  wird er berechnet, aber nicht bewertet.

### Hinweise

- Eine Änderung an den Nutzungsdaten wirkt sofort auf das geöffnete Projekt: Räume mit dieser
  Nutzung erhalten die neuen Werte. Davon ausgenommen sind Werte, die am Raum von Hand geändert
  wurden. Dasselbe geschieht beim Wechsel des Satzes. «Duplizieren» wählt zwar die Kopie; sie
  enthält aber dieselben Werte, an den Räumen ändert sich dadurch nichts.
- Nach dem Programmstart ist immer der erste Satz der Liste gewählt.
- Der Raum findet seine Nutzung über den Namen. Wer eine Nutzung in der Liste umbenennt, wählt sie
  in den betroffenen Räumen neu.
- Räume mit der Methode «Nach RLQ-Stufe» erhalten ohne hinterlegte Luftraten keine Luftmenge.
- Die Startwerte der Personendaten gelten für behagliche Verhältnisse. Bei schwerer Arbeit in
  warmen Räumen ist die Feuchteabgabe höher und die fühlbare Wärmeabgabe tiefer.
- Es empfiehlt sich, den Ordner `%AppData%\v-calc` in die eigene Datensicherung aufzunehmen.

## 14 Raumbuch

Das Raumbuch (Seitenleiste «Projekt → Raumbuch») führt alle Räume des Projekts und rechnet für
jeden Raum die Luftmenge. Aus den Luftmengen der Räume entstehen später die Luftmengen der Anlagen.

### Räume anlegen

1. «Raum hinzufügen» klicken. Der neue Raum hat die Nutzung «Büro», 20 m² und 1 Person.
2. Schneller geht es unten bei «Schnell-Erfassung:»: Namen tippen, Eingabetaste drücken. Der Raum
   ist angelegt, das Feld ist frei für den nächsten Namen.
3. Zeile ausfüllen: «Raum-Nr.», «Bezeichnung», «Geschoss», «Bereich», «ANR», «Personenanzahl».
4. «Nutzung» wählen. Damit kommen die Werte der Nutzungsdaten in den Raum.
5. «Methode» wählen: «Manuell» oder «Nach RLQ-Stufe».
6. Die Luftmenge des Raums steht in der Spalte «V̇ gewählt».

Die Eingabetaste springt in dieselbe Spalte der nächsten Zeile. Ein Klick auf einen Spaltenkopf
sortiert die Tabelle.

### Spalten der Tabelle

Die ersten Spalten bis «Nutzung» bleiben beim seitlichen Blättern stehen.

| Bezeichnung | Bedeutung | Einheit |
|-------------|-----------|---------|
| «Raum-Nr.» | frei wählbare Raumnummer | – |
| «Bezeichnung» | Name des Raums | – |
| «Geschoss» | Auswahl aus den Geschossen der Projektdaten (Gruppe «Geschosse / lichte Höhe»); freier Text ist möglich | – |
| «Bereich» | Zone des Raums; Auswahl aus den verwalteten Bereichen | – |
| «Nutzung» | Auswahl aus den Nutzungsdaten | – |
| «ANR» | Raumfläche | m² |
| «Personenanzahl» | Anzahl Personen im Raum | – |
| «Methode» | «Manuell» oder «Nach RLQ-Stufe» | – |
| «Aktivität» | Auswahl aus den Personendaten; überträgt Wärme- und Feuchteabgabe je Person und die Notiz | – |
| «Notiz» | freier Text | – |
| «RLQ-Stufe» | Stufe 1 bis 4; nur bei der Methode «Nach RLQ-Stufe» wählbar | – |
| «Luftmenge pro Fläche» | Luftrate je m² Raumfläche; bei «Nach RLQ-Stufe» gesperrt und mit der Rate der Stufe belegt | m³/(m²·h) |
| «Luftmenge pro Person» | Luftrate je Person; bei «Nach RLQ-Stufe» gesperrt und mit der Rate der Stufe belegt | m³/h |
| «Max. Schallpegel» | zulässiger Schallpegel im Raum, als Angabe zum Raum. Den Grenzwert der Schallrechnung trägt man im Bereich «Schall» eigens ein | dB(A) |
| «Leistung pro Fläche» | innere Wärmelast je m² Raumfläche, ohne Personen | W/m² |
| «Leistung pro Person» | fühlbare Wärmeabgabe je Person | W/Pers |
| «gP» | Feuchteabgabe je Person | g/h·Pers |
| «Temperaturdifferenz Zuluft–Raum» | Temperaturunterschied, mit dem die Zuluft die Wärmelast abführt | K |
| «Feuchtedifferenz» | Unterschied im Wassergehalt, mit dem die Zuluft die Feuchte abführt; 0 = keine Bemessung nach Feuchtelast | g/kg |

Die folgenden Spalten rechnet v-calc. Wer den Mauszeiger auf eine Zelle hält, sieht bei mehreren
Spalten den Rechenweg mit den Zahlen des Raums.

| Bezeichnung | Bedeutung | Einheit |
|-------------|-----------|---------|
| «Volumenstrom aus Fläche» | Luftmenge pro Fläche × Raumfläche | m³/h |
| «Volumenstrom aus Personen» | Luftmenge pro Person × Personenanzahl | m³/h |
| «Volumenstrom aus Thermik» | Luftmenge, die die Wärmelast des Raums abführt | m³/h |
| «Volumenstrom aus Feuchtelast» | Luftmenge, die den Feuchteanfall des Raums abführt | m³/h |
| «Volumenstrom aus Luftwechsel» | Luftwechsel-Vorgabe × Raumvolumen | m³/h |
| «Leistung nach Personen sensibel» | Leistung pro Person × Personenanzahl | W |
| «Φ Pers lat» | Feuchteabgabe je Person × Personenanzahl; der Hinweis an der Zelle nennt den Wert auch in Watt | g/h |
| «V̇ prov» | grösster Wert aus hygienischem Bedarf, Thermik, Feuchtelast und Luftwechsel, ungerundet; der Hinweis an der Zelle nennt alle vier Werte | m³/h |
| «V̇ gewählt» | «V̇ prov», aufgerundet auf 10 m³/h. Die Luftmenge des Raums | m³/h |
| «Überstr. ab» | Luft, die in einen anderen Raum überströmt (Eingabe im Detailbereich) | m³/h |
| «Überstr. zu» | Luft, die aus anderen Räumen zuströmt; der Hinweis an der Zelle nennt die Herkunft | m³/h |
| «V̇ req» | gleich «V̇ gewählt»; dieser Wert geht in die Summe und in die Anlage | m³/h |

### Methode: «Manuell» oder «Nach RLQ-Stufe»

- **«Manuell»:** Die Luftraten stehen am Raum, in den Spalten «Luftmenge pro Fläche» und
  «Luftmenge pro Person». Sie kommen aus den Nutzungsdaten und lassen sich überschreiben.
- **«Nach RLQ-Stufe»:** Die Luftraten kommen aus den eigenen Vorgaben, Abschnitt
  «Luftraten je RLQ-Stufe». In der Spalte «RLQ-Stufe» wählt man die Stufe. Die beiden Spalten der
  Luftraten sind gesperrt und zeigen die Raten der Stufe. Sind für die Stufe keine Raten
  hinterlegt, ergibt die Methode keine Luftmenge; der Detailbereich des Raums und der Prüfbericht
  weisen darauf hin.

Ein neuer Raum beginnt mit «Manuell».

### Nutzung und Aktivität wählen

Mit der Wahl der **Nutzung** überträgt v-calc aus den Nutzungsdaten: Luftmenge pro Person,
Luftmenge pro Fläche, Max. Schallpegel, Leistung pro Fläche, den Feuchteanfall je m² («gint»),
Leistung pro Person, «gP» und die Temperaturdifferenz Zuluft–Raum. Alle diese Werte des Raums
werden dabei ersetzt, auch von Hand geänderte.

Mit der Wahl der **Aktivität** überträgt v-calc aus den Personendaten die fühlbare Wärmelast (wird
zu «Leistung pro Person»), die Feuchtelast (wird zu «gP») und die Bemerkung (wird zur «Notiz»).

Jeder übertragene Wert lässt sich in der Zeile oder im Detailbereich überschreiben. Ein von Hand
geänderter Wert bleibt stehen, auch wenn die Liste im Menü «Daten» später geändert wird. Alle
übrigen Werte folgen der Liste.

### Detailbereich

Unter der Tabelle steht für den markierten Raum die Zeile «Detail: …». Ein Klick darauf oder ein
Doppelklick auf die Tabellenzeile klappt den Detailbereich auf.

| Gruppe | Feld | Bedeutung | Einheit |
|--------|------|-----------|---------|
| «Geometrie & Lasten» | «Volumen» | Raumvolumen; Startwert 60, unabhängig von der Fläche | m³ |
| | «Luftwechsel» | Vorgabe: Die Luftmenge beträgt mindestens Luftwechsel × Raumvolumen. 0 = keine Vorgabe. Daneben steht der Luftwechsel, der sich mit der gewählten Luftmenge ergibt | 1/h |
| | «gint» | Feuchteanfall je m² Raumfläche, ohne Personen | g/(h·m²) |
| «Bedarf nach RLQ-Stufe» | «ε_v» | Lüftungseffektivität: Der Bedarf der Stufe wird durch diesen Wert geteilt. 1 = ideale Durchmischung. Gültig: grösser als 0 bis 2 | – |
| | «Aussenluft» | Aussenluftanteil der Zuluft; bei Umluftbetrieb kleiner als 100. Der Bedarf wird durch den Anteil geteilt. Gültig: grösser als 0 bis 100 | % |
| «Personenlasten» | ΦP, gP | Wärme- und Feuchteabgabe je Person (wie in der Tabelle) | W/Pers, g/(h·Pers) |
| | «Φ Pers sens», «Φ Pers lat» | Abgabe aller Personen des Raums | W, g/h |
| «Überströmung» | «Zielraum», «V̇» | Luftmenge, die aus diesem Raum in den Zielraum überströmt | m³/h |
| «Druckverhältnis» | «ΔV̇ Druck» | positiv = Überdruck (mehr Zuluft), negativ = Unterdruck (mehr Abluft), 0 = neutral | m³/h |
| «Raumluftbilanz» | «V̇ Zuluft», «V̇ Abluft lokal», «Überström. ab / ein», «V̇ Abluft an Anlage» | Ergebnis der Bilanz; der Rechenweg steht weiter unten | m³/h |

Die beiden Felder der Gruppe «Bedarf nach RLQ-Stufe» wirken nur bei der Methode
«Nach RLQ-Stufe». Unter den Gruppen stehen die Hinweise zum Raum, zum Beispiel wenn der Zielraum
der Überströmung fehlt oder die Überströmung grösser ist als die Abluft des Raums.

### Mehrere Räume bearbeiten

1. «Auswahl» klicken. Vor jeder Zeile erscheint ein Kästchen, die Leiste zeigt die Befehle für
   die Auswahl.
2. Räume anhaken. Das Kästchen im Kopf einer Gruppe hakt alle Räume der Gruppe an.
3. Befehl wählen:

| Schaltfläche | Wirkung |
|--------------|---------|
| «Duplizieren» | legt von jedem angehakten Raum eine Kopie mit allen Werten und dem Zusatz «(Kopie)» an (auch Ctrl+D) |
| «Kopieren» | legt die angehakten Räume als Text in die Zwischenablage: Name, Nutzung, Fläche, Personen, Volumen, Luftmenge (auch Ctrl+C) |
| «Einfügen» | legt Räume aus der Zwischenablage an |
| «Löschen» | löscht die angehakten Räume; ab zwei Räumen mit Rückfrage. Löschen lässt sich nicht rückgängig machen |
| «Auf Auswahl anwenden…» | setzt «Nutzung», «Geschoss» oder «Bereich» für alle angehakten Räume: im Fenster das Feld anhaken, Wert wählen, «Anwenden» |
| «Auswahl aufheben» | entfernt alle Häkchen und beendet den Auswahl-Modus |

Angehakte Räume lassen sich am Kästchen in eine andere Gruppe ziehen. Sie erhalten Geschoss und
Bereich der Gruppe oder der Zeile, auf die man sie zieht.

### Gruppieren, suchen, Spalten ein- und ausblenden

- «Nach Geschoss / Bereich gruppieren» ordnet die Räume nach Geschoss und darunter nach Bereich.
  Der Kopf jeder Gruppe nennt Geschoss, Bereich und Anzahl Räume und lässt sich zuklappen.
- Das Suchfeld rechts filtert nach Bezeichnung, Nutzung und Raumnummer.
- «Eingaben» und «Berechnungen» blenden die Eingabe- und die Rechenspalten ein und aus. Die Spalte
  «V̇ gewählt» bleibt immer sichtbar.
- «Extras → Volumen aus lichter Höhe…» setzt das Raumvolumen auf Fläche × lichte Höhe des
  Geschosses aus den Projektdaten. Das gilt für alle Räume mit einer Fläche und einem Geschoss, für
  das eine lichte Höhe eingetragen ist. v-calc nennt vorher die Anzahl; bisherige Werte werden
  ersetzt. Ändert sich danach eine Fläche oder eine Höhe, den Befehl erneut ausführen.
- «Extras → Bereiche verwalten…» öffnet die Liste der Bereiche: Namen eintippen und
  «Hinzufügen», einen Bereich markieren und bei «Name:» umbenennen oder mit «Entfernen» löschen,
  dann «Speichern». Umbenennen gilt für alle zugeordneten Räume; Entfernen hebt die Zuordnung auf.
  Die Bereiche werden mit dem Projekt gespeichert.

### In Excel bearbeiten

1. «In Excel bearbeiten» klicken. v-calc schreibt das Raumbuch in eine Arbeitsmappe im temporären
   Ordner des Benutzers und öffnet sie mit dem Tabellenprogramm des Rechners. Im Raumbuch
   erscheint «🔗 Mit Excel verbunden».
2. In der Arbeitsmappe die Eingabezellen ändern. Hinterlegte Zellen sind gesperrt.
3. In Excel speichern. v-calc übernimmt die Änderungen kurz darauf von selbst, die Arbeitsmappe
   darf offen bleiben.
4. «Trennen» beendet die Verbindung.

Änderbar sind: «Raum-Nr.», «Bezeichnung», «Nutzung», «Geschoss», «Bereich», «Fläche [m²]»,
«Personen», «Raumvolumen [m³]», «Luftwechsel [1/h]», «V̇/Person [m³/h]», «V̇/Fläche [m³/(h·m²)]»,
«LH [dB(A)]» und «ΔT (SUP–IDA) [K]». Nur zur Ansicht stehen «RLQ-Stufe», «Aktivität» und
«V̇ gewählt [m³/h]» daneben.

Das Blatt ist ohne Passwort geschützt. v-calc erkennt die Spalten an ihren Überschriften und die
Räume an der ausgeblendeten ersten Spalte; beides muss bleiben. Räume legt man im Raumbuch an und
löscht sie dort: Eine in Excel entfernte Zeile löscht keinen Raum.

### Aus der Zwischenablage einfügen und CSV importieren

«Extras → Aus Zwischenablage einfügen» und «Extras → CSV importieren…» legen Räume aus Text an.
Beide erwarten dasselbe Format:

- eine Zeile je Raum, die Spalten in dieser Reihenfolge: Name, Nutzung, Fläche, Personen;
- Trennzeichen je Zeile: Tabulator, sonst Strichpunkt, sonst Komma;
- die erste Zeile wird als Kopfzeile übersprungen, wenn ihre erste Zelle «Raum», «Name» oder
  «Bezeichnung» lautet;
- Zeilen ohne Name werden übersprungen, fehlende Zahlen gelten als 0;
- Fläche mit Dezimalpunkt oder Dezimalkomma, Personen als ganze Zahl;
- die Datei (`.csv` oder `.txt`) muss in UTF-8 gespeichert sein, sonst stimmen die Umlaute nicht.

```
Name;Nutzung;Fläche;Personen
Büro 1.01;Büro;24.5;2
Sitzung Nord;Sitzungszimmer;32;10
```

Aus einer Tabelle in Excel markiert man die vier Spalten, kopiert sie und fügt sie ein. Eine
fünfte Spalte mit dem Raumvolumen in m³ wird übernommen. Fehlt sie, gilt der Startwert.

### Summenzeile

Unter der Tabelle stehen hinter «Σ» die Anzahl Räume, die Summe der Flächen, die Summe der
Personen und bei «Total V̇ req:» die Summe der Luftmengen. Die Summen zählen immer alle Räume, auch
wenn ein Suchbegriff die Tabelle filtert. Rechts daneben steht die Luftdichte, mit der das
Raumbuch rechnet.

### So rechnet v-calc

```
Hygienischer Bedarf
  «Manuell»:         der grössere der beiden Werte
                     Raumfläche × Luftmenge pro Fläche   und   Personen × Luftmenge pro Person
  «Nach RLQ-Stufe»:  (Personen × Rate je Person + Raumfläche × Rate je m²)
                     ÷ Lüftungseffektivität ÷ Aussenluftanteil

Wärmelast
  Wärmelast [W]       = Leistung pro Fläche × Raumfläche + Leistung pro Person × Personen
  Volumenstrom [m³/h] = Wärmelast ÷ (0.34 × Luftdichte ÷ 1.2 × Temperaturdifferenz)

Feuchtelast
  Feuchteanfall [g/h] = gint × Raumfläche + gP × Personen
  Volumenstrom [m³/h] = Feuchteanfall ÷ (Luftdichte × Feuchtedifferenz)

Luftwechsel
  Volumenstrom [m³/h] = Luftwechsel × Raumvolumen

V̇ prov    = grösster der vier Werte
V̇ gewählt = V̇ prov, aufgerundet auf das nächste Vielfache von 10 m³/h
```

- **Luftdichte:** Luftdruck auf der Anlagenhöhe ÷ (287.058 × 293.15), also trockene Luft bei
  20 °C. Die Anlagenhöhe steht in den Projektdaten («Anlagenhöhe [m]»). Dieselbe Dichte gilt im
  Schema, in der Energie und im Bericht. 0.34 Wh/(m³·K) ist die Wärmekapazität der Luft bei
  1.2 kg/m³; sie wird auf die Dichte der Anlage umgerechnet.
- **Was nicht mitrechnet:** die Wärmelast ohne Temperaturdifferenz, die Feuchtelast ohne
  Feuchtedifferenz, der Luftwechsel ohne Vorgabe oder ohne Raumvolumen.
- **Beispiel:** 20 m², 1 Person, «Manuell» mit 2 m³/(m²·h) und 30 m³/h je Person: Der hygienische
  Bedarf ist der grössere Wert aus 40 und 30, also 40 m³/h. Mit 600 W Wärmelast, 6 K und
  1.2 kg/m³ braucht die Thermik 600 ÷ (0.34 × 6) = 294 m³/h. Massgebend ist die Thermik,
  «V̇ gewählt» = 300 m³/h.
- **Überströmung und Raumluftbilanz:**

```
V̇ Zuluft           = V̇ gewählt + ΔV̇ Druck      (nur bei positivem ΔV̇ Druck)
V̇ Abluft lokal     = V̇ gewählt + |ΔV̇ Druck|    (nur bei negativem ΔV̇ Druck)
V̇ Abluft an Anlage = V̇ Abluft lokal − Überströmung ab + Überströmung zu   (nie unter 0)
```

  Die Überströmung verändert die Zuluft eines Raums nicht. Sie verschiebt nur Abluft: Der Raum,
  aus dem die Luft überströmt, gibt weniger Abluft an die Anlage, der Zielraum mehr.

### Hinweise

- Ein neuer Raum beginnt mit festen Anfangswerten: 30 m³/h je Person, 2 m³/(m²·h), 35 dB(A),
  6 K, keine Lasten. Die Werte der Nutzungsdaten kommen erst mit dem Wechsel der Nutzung in den
  Raum. Das gilt auch für «Büro» und für eingefügte oder importierte Räume: Zeile prüfen.
- Bei «Manuell» zählt der grössere Wert aus Fläche und Personen, bei «Nach RLQ-Stufe» die Summe
  beider Anteile.
- Das Raumvolumen folgt der Fläche nicht von selbst. Wer einen Luftwechsel vorgibt oder den
  Luftwechsel ablesen will, trägt das Volumen im Detailbereich ein oder übernimmt es mit
  «Extras → Volumen aus lichter Höhe…».
- Wärme- und Feuchteabgabe je Person kommen aus zwei Listen. Es gilt, was zuletzt gewählt wurde:
  zuerst die Nutzung, dann die Aktivität wählen. Ändert man danach die Nutzungsdaten oder wechselt
  den Satz, gelten wieder die Werte der Nutzung, solange sie nicht von Hand geändert wurden.
- Wer in Excel nur die Nutzung ändert, behält die Zahlen der Zeile (Luftmengen, Schallpegel,
  Temperaturdifferenz). Sie gelten danach als von Hand geänderte Werte des Raums.
- Bei Komma als Trennzeichen sind Dezimalkommas nicht möglich. Anführungszeichen um Felder werden
  nicht entfernt.
- Weichen Zuluft und Abluft aller Räume voneinander ab, steht ein Hinweis im Dashboard.

## 15 Grundriss

Im Grundriss (Seitenleiste «Projekt → Grundriss») lädt man einen Plan als DXF- oder PDF-Datei,
zeichnet die Räume darauf nach und erhält sie mit ihrer Fläche im Raumbuch. Der Plan ist die
Zeichenunterlage; Räume erkennt v-calc darin nicht von selbst.

### Plan laden

1. «Grundriss importieren» klicken. Es öffnet sich der Assistent «DXF-Grundriss importieren».
2. Schritt 1 von 2: Mit «Datei wählen…» eine DXF- oder PDF-Datei wählen. v-calc liest die Linien
   und zeigt sie als Vorschau. Weiter mit «Weiter».
3. Schritt 2 von 2, «Massstab & Einheiten»: Der Faktor «DXF-Einheiten → mm Skalierung:» sagt, wie
   viele Millimeter in Wirklichkeit einer Zeichnungseinheit entsprechen. Er lässt sich mit dem
   Regler, als Zahl oder mit den Schaltflächen «mm (1:1)», «cm (×10)», «m (×1000)»,
   «Zoll (×25.4)» und «Fuss (×304.8)» setzen.
4. Unter «Berechnete Abmessungen:» Breite und Höhe des Plans in Metern prüfen. Stimmen sie mit dem
   Gebäude überein, stimmt der Massstab.
5. «Fertig» übernimmt den Plan. «Zurück» führt zur Dateiwahl, «Abbrechen» verwirft den Import.

Den Faktor belegt v-calc vor:

| Datei | Vorbelegung |
|-------|-------------|
| DXF mit hinterlegter Einheit | Einheit der Datei: Millimeter, Zentimeter, Meter, Zoll oder Fuss. Der Assistent meldet «Aus Datei erkannt: …» |
| DXF ohne Einheit | Annahme Millimeter (Faktor 1), mit der Bitte zu prüfen |
| PDF | 1 Punkt = 25.4 ÷ 72 = 0.353 mm auf dem Papier |

Bei PDF und bei DXF ohne Einheit sucht v-calc zusätzlich im Plankopf nach einem Massstab der Form
1:N. Findet es ihn, schlägt es Faktor = Papiermass je Einheit × N vor, bei einem PDF also
0.353 × N. Steht im Plankopf auch das Blattformat (Breite/Höhe in Zentimetern) und ist das Blatt
verkleinert ausgegeben, rechnet v-calc die Verkleinerung ein. Der Vorschlag trägt den Zusatz
«bitte prüfen».

Der Massstab wird nur im Assistenten festgelegt. Eine Kalibrierung über eine Strecke im Plan gibt
es nicht.

### Ansicht

Das Mausrad vergrössert und verkleinert an der Stelle des Mauszeigers, die mittlere Maustaste
verschiebt den Plan. «−» und «+» ändern die Grösse schrittweise, «Fit» stellt 100 % ein.
«Beschriftungen» blendet Name und Fläche der Räume ein und aus.

### Räume einzeichnen

1. «Raum zeichnen» klicken.
2. Die Ecken des Raums der Reihe nach anklicken. Der Punkt rastet auf Planlinien ein, zuerst auf
   deren Endpunkte, sonst auf die Linie selbst. Ein roter Kreis zeigt den Fangpunkt.
3. Mit einem Doppelklick auf die letzte Ecke oder mit «Fertig» abschliessen. Es braucht
   mindestens drei Punkte. «Abbrechen» oder Esc verwirft die Zeichnung.
4. Im Fenster «Raum erstellen» steht die gezeichnete Fläche. «Name:» und «Nutzung:» eintragen und
   «Erstellen» klicken.

Der Raum steht jetzt im Raumbuch: mit Name, Nutzung, der Fläche im Massstab des Plans (auf 0.1 m²
gerundet), einer geschätzten Personenzahl und den Werten der Nutzungsdaten. Ein Klick auf einen
Raum im Plan markiert ihn auch im Raumbuch und umgekehrt. Rechts unter «Ausgewählter Raum» stehen
Name, Fläche und Nutzung.

### Räume nachbearbeiten

| Schaltfläche | Wirkung |
|--------------|---------|
| «Form bearbeiten» | Eckpunkte ziehen (rasten ein); ein Doppelklick im Raum fügt einen Punkt ein, ein Rechtsklick auf einen Punkt löscht ihn. Die Fläche wird laufend neu gerechnet und ins Raumbuch übernommen |
| «Teilen» | zwei Punkte klicken; die Trennlinie muss den Raum durchqueren und genau zwei Kanten schneiden. Der zweite Teil wird ein neuer Raum mit dem Zusatz «(2)», gleicher Nutzung und gleichem Geschoss |
| «Verschmelzen» | den zweiten Raum anklicken. Fläche, Volumen und Personen werden zusammengezählt, der zweite Eintrag im Raumbuch entfällt; beide Umrisse bleiben sichtbar |
| «Raum löschen» | löscht den gewählten Raum nach Rückfrage im Plan und im Raumbuch |
| «Entfernen» | entfernt den Plan und alle Umrisse; die Räume im Raumbuch bleiben. Sind Räume eingezeichnet, fragt v-calc vorher nach |

### Geschosse

Der Grundriss hält einen einzigen Plan. Ein weiterer Import ersetzt ihn nach Rückfrage; die Umrisse
des bisherigen Plans verschwinden, die Räume im Raumbuch bleiben. Ein gezeichneter Raum hat noch kein
Geschoss. Man trägt es im Raumbuch ein, für mehrere Räume am schnellsten mit
«Auf Auswahl anwenden…». Die Geschosse selbst legt man in den Projektdaten mit
«Geschoss hinzufügen» an.

### KI-Raumerkennung

Die Schaltfläche «KI-Raumerkennung (Vision)» ist nur sichtbar, wenn ein eigener KI-Dienst
eingerichtet ist und ein Plan geladen ist. Sie schlägt Räume mit Nutzung und Personenzahl vor. Im
Fenster «Raumbuch prüfen» wählt man Geschoss und Geschosshöhe, prüft die Vorschläge und übernimmt
sie mit «Übernehmen». «Import rückgängig» entfernt danach alle Räume dieses Imports in einem
Schritt.

### So rechnet v-calc

- **Fläche:** Fläche des Vielecks in Zeichnungseinheiten × Faktor × Faktor ÷ 1 000 000 = m².
- **Personenzahl beim Einzeichnen:** Raumfläche ÷ Fläche je Person, gerundet, mindestens
  1 Person. Fläche je Person: Büro 12 m², Sitzungszimmer und Schulungsraum 3 m², Aufenthaltsraum
  5 m², Küche 8 m², Empfang 10 m², Labor und alle übrigen Nutzungen 15 m². Diese Zahlen sind frei
  gewählte Annahmen des Programms.
- **Form ändern:** Das Raumvolumen im Raumbuch wird im gleichen Verhältnis wie die Fläche
  angepasst.
- **Teilen:** Die Personen werden nach Fläche auf die beiden Teile verteilt.

### Hinweise

- Ein falscher Faktor verfälscht die Fläche im Quadrat: Faktor 10 zu gross heisst Fläche 100-mal
  zu gross. Abmessungen im Assistenten immer prüfen.
- Aus einer DXF-Datei liest v-calc Linien, Polylinien (LWPOLYLINE) und Texte. Blöcke, Bögen und
  Kreise fehlen im Plan. Aus einer PDF-Datei liest es die geraden Linien der ersten Seite; ein
  eingescannter Plan bleibt leer.
- Die geschätzte Personenzahl im Raumbuch prüfen, besonders bei Räumen ohne ständige Belegung.
- Das Raumvolumen eines gezeichneten Raums ist der Startwert des Raumbuchs. Man trägt es nach oder
  übernimmt es im Raumbuch mit «Extras → Volumen aus lichter Höhe…».
- Name und Nutzung im Plan zeigen den Stand beim Einzeichnen. Spätere Änderungen im Raumbuch
  erscheinen im Plan nicht. Wird ein Raum im Raumbuch gelöscht, bleibt sein Umriss im Plan stehen.
- Plan, Massstab und Umrisse werden mit dem Projekt gespeichert.

## 16 Anlagenaufteilung

In der Anlagenaufteilung (Seitenleiste «Projekt → Anlagenaufteilung», Überschrift
«Anlagenauslegung») legt man die Anlagen des Projekts an und weist jeder ihre Räume zu. Aus den
Luftmengen der zugewiesenen Räume entstehen die Luftmengen der Anlage.

### Anlagen anlegen, umbenennen und entfernen

1. «Anlage hinzufügen» legt eine weitere Anlage an. Sie erscheint in der Liste «Anlagen» und im
   Hauptfenster als eigener Reiter neben «Projekt».
2. Zum Umbenennen die Anlage in der Liste wählen und den Namen bei «Bezeichnung:» überschreiben.
3. «Anlage entfernen» entfernt die gewählte Anlage mit allem, was zu ihr gehört (Schema,
   Druckverlust, Schall und weitere Bereiche), nach Rückfrage. Ihre Räume bleiben im Raumbuch
   und sind wieder frei. Wird die letzte Anlage entfernt, legt v-calc eine leere «Anlage 1» an.

### Räume zuweisen

1. Die Anlage in der Liste wählen.
2. Unter «Raumzuweisung» bei jedem Raum der Anlage das Kästchen in der Spalte «✓» setzen.

Ein Raum gehört höchstens einer Anlage. Ein zugewiesener Raum verschwindet aus den Listen der
anderen Anlagen und erscheint dort wieder, sobald das Kästchen entfernt ist.

| Bezeichnung | Bedeutung | Einheit |
|-------------|-----------|---------|
| «✓» | Raum gehört zu dieser Anlage | – |
| «Bezeichnung», «Nutzung» | Name und Nutzung des Raums aus dem Raumbuch | – |
| «ANR [m²]» | Raumfläche | m² |
| «V̇ ausschl. [m³/h]» | Luftmenge des Raums, gleich «V̇ req» im Raumbuch | m³/h |
| «Gleichzeitigkeitsfaktor f:» | Faktor auf die Summe der Räume; Startwert 1 | – |
| «Total V̇ (Summe zugewiesene Räume):» | Summe der Luftmengen der zugewiesenen Räume | m³/h |
| «Design V̇ (Total × f):» | Summe × Gleichzeitigkeitsfaktor | m³/h |

### So rechnet v-calc

```
Total V̇            = Summe «V̇ req» der zugewiesenen Räume
Design V̇           = Total V̇ × f
Zuluft der Anlage  = Summe «V̇ Zuluft» der zugewiesenen Räume × f
Abluft der Anlage  = Summe «V̇ Abluft an Anlage» der zugewiesenen Räume × f
```

- Zuluft und Abluft der Anlage unterscheiden sich, sobald Räume ein Druckverhältnis oder eine
  Überströmung haben. Ergibt eine der beiden Seiten 0, gilt für sie der Design V̇.
- Ohne zugewiesene Räume rechnet die Anlage auf beiden Seiten mit dem Feld
  «Volumenstrom [m³/h]» der Projektdaten.
- Ändert sich ein Raum, die Zuweisung oder der Faktor, übernimmt die Anlage die neuen Luftmengen
  von selbst.

### Hinweise

- Ein neuer Raum ist keiner Anlage zugewiesen und fehlt in jeder Anlage, bis das Kästchen gesetzt
  ist. Zur Kontrolle «Total V̇ req:» im Raumbuch mit der Summe der Totale aller Anlagen
  vergleichen.
- Der Gleichzeitigkeitsfaktor wirkt auf Zuluft und Abluft gleich. v-calc nimmt Werte von 0 bis 20
  an und rundet auf zwei Stellen.
- Strömt Luft zwischen Räumen verschiedener Anlagen über, zählt die Abluft bei der Anlage des
  Raums, in dem sie abgesaugt wird.
- «Anlage entfernen» lässt sich nicht rückgängig machen. Vorher das Projekt speichern.

## 17 Anlageninfo

Der Bereich hält fest, wie die Anlage heisst und zu welchem Gebäudeteil sie gehört. Daneben zeigt
er den Stand der Anlage in Kennzahlen. Gerechnet wird hier nichts: Die Zahlen stammen aus Raumbuch,
Schema und Druckverlust.

Aufruf: Seitenleiste «Anlage → Anlageninfo» (Gruppe «Grundlagen»).

### Anlage bezeichnen

1. Unter «Anlagenidentifikation» die drei Felder ausfüllen.
2. Die Anzeige neben dem Titel beachten: «❌ Nicht ausgefüllt», der ausgefüllte Anteil in Prozent
   oder «✅ Vollständig».

| Bezeichnung | Bedeutung | Einheit |
|-------------|-----------|---------|
| «ANLAGENNUMMER» | Nummer der Anlage, zum Beispiel 01.01. Wird in den Bericht, den Funktionsbeschrieb, das Wartungsdokument und die Inbetriebnahme übernommen. | Text |
| «GEBÄUDEBEREICH» | Gebäudeteil, den die Anlage versorgt. Wird an Bericht und Wartungsdokument übergeben. | Text |
| «ANLAGENBEZEICHNUNG» | Ausgeschriebener Name der Anlage. Wird in dieselben Dokumente übernommen wie die Nummer. | Text |

### Kennzahlen ablesen

Alle folgenden Anzeigen sind nur lesbar. Wer eine Zahl ändern will, ändert sie an ihrer Quelle.

| Bezeichnung | Bedeutung | Einheit |
|-------------|-----------|---------|
| «m³/h» | Auslegungsluftmenge der Anlage aus den zugewiesenen Räumen | m³/h |
| «Geräte» | Anzahl Apparate im Schema | – |
| «IO-Punkte» | Anzahl IO-Punkte der Anlage | – |
| «Pa (ZUL)» | Gesamtdruck der Zuluftseite aus dem Bereich «Druckverlust» | Pa |
| «WRG» | Rückwärmzahl, mit der die energetische Bewertung rechnet; ein Strich, wenn die WRG nicht aktiv ist | % |
| «Status» | Kurzfassung der Anlage in zwei Zeilen; darunter bei Bedarf die Zahl der «Datenwarnungen in zugewiesenen Räumen» | – |
| «Heizeinsparung» | eingesparte Heizenergie aus der energetischen Bewertung | kWh/a |
| «Ventilatorenergie» | Energiebedarf der Ventilatoren aus der energetischen Bewertung | kWh/a |
| «Zugewiesene Räume» | Räume der Anlage mit ihrer Luftmenge | m³/h |

### So rechnet v-calc

- Ausgefüllter Anteil = Anzahl ausgefüllter Felder / 3.
- Auslegungsluftmenge = Summe der Luftmengen der zugewiesenen Räume × Gleichzeitigkeitsfaktor.
  Für die Rechnung im Schema werden Zuluft und Abluft getrennt geführt: Summe der Zuluft bzw. der
  Abluft der zugewiesenen Räume, je mal Gleichzeitigkeitsfaktor.
- Hat die Anlage keine zugewiesenen Räume mit Luftmenge, gilt ersatzweise das Feld
  «Volumenstrom [m³/h]» aus «Projekt → Projektdaten».
- Eine Datenwarnung zählt je zugewiesenem Raum für jede dieser Lücken: keine Nutzung, Fläche
  nicht grösser als 0, Personenzahl nicht grösser als 0.

### Hinweise

- Volumenstrom, Anlagenhöhe und Standort stehen nicht hier, sondern unter
  «Projekt → Projektdaten» (Felder «Anlagenhöhe [m]», «Volumenstrom [m³/h]», «Standort»).
- Die drei Felder dienen der Dokumentation. Auf die Rechnung haben sie keinen Einfluss.
- Datenwarnungen behebt man im Raumbuch, nicht in diesem Bereich.

## 18 Temperaturen

Hier stehen die Luftzustände von Aussenluft und Abluft für den Sommer- und den Winterfall. Sie
sind die Startpunkte der Rechnung im Schema: Mit dem Aussenluftzustand beginnt der Weg der
Aussenluft, mit dem Abluftzustand der Weg der Abluft.

Aufruf: Seitenleiste «Anlage → Temperaturen» (Gruppe «Grundlagen»).

### Luftzustände eintragen

1. Unter «Sommer» in den Feldern «Sommer – Aussenluft» und «Sommer – Abluft» je Temperatur und
   relative Feuchte eintragen.
2. Unter «Winter» dasselbe für «Winter – Aussenluft» und «Winter – Abluft».
3. Die Ergebniszeile unter jedem Feldpaar prüfen. Sie zeigt Feuchtegehalt x, Enthalpie h und
   Taupunkt Td.
4. Im Schema mit dem Schalter «Saison» wählen, welcher Fall gerechnet wird.

| Bezeichnung | Bedeutung | Einheit |
|-------------|-----------|---------|
| «T [°C]» | Lufttemperatur des Zustands | °C |
| «r.F. [%]» | relative Feuchte des Zustands; Werte ausserhalb 0 bis 100 werden auf diesen Bereich begrenzt | % |
| Ergebniszeile | x in g/kg, h in kJ/kg, Td in °C; «Eingang unvollständig», solange ein Wert fehlt | – |

### Werte aus den Klimadaten übernehmen

1. Menü «Daten → Klimadaten…» öffnen.
2. Den Standort in der Liste wählen. Fehlt er, zuerst mit «＋ Standort» eintragen.
3. «Werte übernehmen» wählen.

Übernommen werden Temperatur und Feuchte der Aussenluft für Sommer und Winter, die Anlagenhöhe,
der Standort, die Klimastation und die Heizgradtage für alle Anlagen des Projekts. Es zählen nur
Werte, die beim Standort eingetragen sind; leere Felder lassen das Projekt unverändert. Danach
rechnet v-calc neu. Trägt ein hinterlegter Standort den Ortsnamen des Projekts, werden seine Werte
schon bei der Eingabe der Postleitzahl übernommen. Die Abluftzustände gehören nicht zu den
Klimadaten und bleiben, wie sie eingetragen sind.

### So rechnet v-calc

1. Luftdruck aus der Anlagenhöhe H nach der barometrischen Höhenformel:
   p = 101 325 Pa × (1 − 0.0065 × H / 287)^5.256. H wird auf −500 bis 9000 m begrenzt.
2. Sättigungsdruck des Wasserdampfs nach der Magnus-Formel:
   p_s = 611.2 Pa × exp(17.62 × T / (243.12 + T)).
3. Dampfdruck: p_D = r.F. / 100 × p_s.
4. Feuchtegehalt: x = 0.62198 × p_D / (p − p_D), umgerechnet in g/kg.
5. Enthalpie: h = 1.006 × T + x × (2501 + 1.86 × T) in kJ/kg, mit x in kg/kg.
6. Taupunkt Td: die Temperatur, bei der Luft mit diesem Dampfdruck gesättigt ist.

### Hinweise

- Es gibt einen einzigen Satz Temperaturen je Projekt. Er gilt für alle Anlagen, auch wenn der
  Bereich unter jeder Anlage erscheint.
- Fehlt ein Wert des gewählten Falls, rechnet das Schema nicht: Die Apparate zeigen «—», das
  h-x-Diagramm bleibt leer.
- Die Anlagenhöhe verändert den Luftdruck und damit x, h und Td bei gleicher Temperatur und
  Feuchte. Sie steht unter «Projekt → Projektdaten».
- Einen Sollwert der Zuluft gibt es hier nicht. Die Zulufttemperatur entsteht im Schema aus den
  Apparaten, zum Beispiel aus «T aus [°C]» des Lufterhitzers.

## 19 Schema

Das Schema ist das Herz der Anlage. Man reiht die Apparate in Luftrichtung auf, und v-calc rechnet
von Apparat zu Apparat den Luftzustand, die Leistungen der Register und die Wärmerückgewinnung.
Aus dem Schema entstehen zudem die Apparateliste für Druckverlust und Schall sowie die Grundlage
für Regelung und Dokumentation.

![v-calc mit dem Anlagenschema des Beispielprojekts](bilder/app-schema.png)

Aufruf: Seitenleiste «Anlage → Schema» (Gruppe «Berechnung»).

### Aufbau der Ansicht

- **Werkzeugleiste** mit drei Registern: «Erzeugen» (Gruppen «Starten», «Vorlagen», «Anlagenart»),
  «Bearbeiten» (Gruppen «Geräte hinzufügen», «WRG», «Saison») und «Darstellung» (Gruppe «Ansicht»).
- **Zeichenfläche:** Die Luftwege sind Linien, mit aktiver Wärmerückgewinnung farbig: Aussenluft
  grün, Zuluft rot, Abluft gelb, Fortluft braun. In der Mitte sitzt die Wärmerückgewinnung. Beim
  Plattenwärmetauscher kreuzen sich die Luftwege: Aussenluft oben links, Zuluft unten rechts, Abluft
  oben rechts, Fortluft unten links. Bei Rotationswärmetauscher und KVS liegen Aussenluft und
  Zuluft oben, Abluft und Fortluft unten. Bei «nur Zuluft» und «nur Abluft» gibt es eine Linie.
- **Rahmen «Luftaufbereitungsgerät»:** dunkelgraues Rechteck um die Apparate. Man verschiebt es am
  Titel und zieht es an den Griffen grösser oder kleiner. «Gerät-Rahmen» blendet es ein oder aus,
  «Auto-Fit» legt es um die aktuelle Apparatekette.
- **Detailspalte rechts:** zeigt zum gewählten Apparat «Medium», «Typ», «Saison», «Parameter» und
  den «Luftzustand» am Eintritt («Ein») und am Austritt («Aus»).
- **«Apparate-Liste»** unter der Zeichenfläche: alle Apparate mit «Ref», «Med», «Name», «Typ» und
  den Häkchen «S» und «W» für Sommer und Winter. Der «Filter:» blendet einzelne Luftwege aus.
- **«Legenden (AUL / ABL / ZUL / FOL / WRG)»:** Ein- und Austrittszustand je Luftweg sowie die
  Druckbilanz.

### Schema erzeugen

Zu einer ersten Apparatekette führen drei Wege. **Mit dem Assistenten:**

1. Im Register «Erzeugen» auf «⚡ Erzeugen» klicken. Es öffnet sich «Anlagen-Schnellstart».
2. Unter «Wärmerückgewinnung» die Bauart wählen: «Keine», «Plattenwärmetauscher»,
   «Rotationswärmetauscher» oder «Kreislaufverbundsystem (KVS)».
3. Unter «Luftbehandlung» ankreuzen, was die Anlage können soll: «Heizen (Lufterhitzer)»,
   «Kühlen (Luftkühler)», «Befeuchten», «Umluft (Abgriff + Mischbox)».
4. Unter «Sicherheit» den «Frostschutz» wählen und mit «Anlage erstellen» abschliessen.

Der Assistent legt immer an, je Luftweg in Luftrichtung:

- **Aussenluft:** Wetterschutzgitter, Schalldämpfer, Filter
- **Zuluft:** Ventilator, Schalldämpfer
- **Abluft:** Filter, Ventilator
- **Fortluft:** Schalldämpfer, Regenhut

Je Luftrichtung gibt es also einen Ventilator. Die gewählten Register und der Befeuchter kommen in
der Zuluft zwischen Ventilator und Schalldämpfer; die Ventilatorwärme erwärmt die Luft damit schon
vor dem Lufterhitzer und dem Luftkühler. Mit «Umluft (Abgriff + Mischbox)» setzt der Assistent ein
verbundenes Paar: die Umluftklappe an den Anfang der Zuluft, vor den Ventilator, den Umluft-Abgriff
in der Abluft an dieselbe Stelle, nach dem Ventilator.

Bei der Anlagenart «nur Zuluft» oder «nur Abluft» legt der Assistent nur die Apparate dieses
Luftwegs an. Was dazu nicht passt, ist im Dialog gesperrt: bei beiden die Wärmerückgewinnung und
die Umluft, bei «nur Abluft» auch die Luftbehandlung und der Frostschutz. Die Anlagenart also
zuerst wählen.

Sind schon Apparate vorhanden, fragt v-calc: «Ja» ersetzt die bestehende Kette, «Nein» hängt die
neuen Apparate an, «Abbrechen» lässt alles, wie es ist.

**Mit einer Vorlage:** In der Gruppe «Vorlagen» eine Vorlage anklicken. «Basic» ist fest
eingebaut; eigene Vorlagen kommen dazu (siehe weiter unten).

**Von Hand:** Apparat für Apparat über das Register «Bearbeiten» (nächster Abschnitt).

Die «Anlagenart» legt fest, welche Luftwege es gibt: «Zu-/Abluft», «nur Zuluft» oder
«nur Abluft». Eine Wärmerückgewinnung gibt es nur bei «Zu-/Abluft». Der Wechsel ist gesperrt,
solange auf dem wegfallenden Luftweg noch Apparate oder Raumanschlüsse liegen.

### Apparate hinzufügen, verschieben, umbenennen, löschen

**Hinzufügen:**

1. Im Register «Bearbeiten», Gruppe «Geräte hinzufügen», den Luftweg wählen: «AUL +», «ABL +»,
   «ZUL +» oder «FOL +».
2. Es öffnet sich «Apparat bearbeiten». Vorgeschlagen ist der nächste Apparat, der auf diesem
   Luftweg noch fehlt, zum Beispiel in der Aussenluft zuerst das Wetterschutzgitter, dann der
   Schalldämpfer, dann der Filter. Unter «Apparat-Typ» lässt sich jede andere Art wählen; danach
   die Felder ausfüllen.
3. Mit «OK» bestätigen. «Abbrechen» verwirft den neuen Apparat wieder. Der Apparat erhält den
   nächsten freien Platz auf seinem Luftweg. In der Aussen- und Fortluft ist das der Platz beim
   Gerät; reicht er nicht, rücken die vorhandenen Apparate nach links. In der Zu- und Abluft
   kommt er rechts aussen dazu. Der Rahmen «Luftaufbereitungsgerät» wächst mit, und die Fühler
   im Kanal rücken nach. Wird der Platz bis zum Blattrand knapp, rücken sie enger zusammen.

**Auswählen und bearbeiten:** Ein Klick wählt den Apparat (oranger Rand), ein Doppelklick öffnet
den Dialog. Das Kontextmenü bietet «Bearbeiten…», «Löschen» und «IO hinzufügen».

**Verschieben:** Den Apparat mit der Maus entlang seines Luftwegs ziehen. Beim Loslassen rechnet
v-calc neu. Massgebend für die Rechnung ist die Reihenfolge der Apparate in Luftrichtung auf der
Zeichenfläche. Die Pfeile ▲ und ▼ in der «Apparate-Liste» ändern nur die Reihenfolge in der Liste.

**Umbenennen:** im Dialog im Feld «Name», mit Doppelklick auf den Namen in der «Apparate-Liste»
(Eingabetaste bestätigt, Esc verwirft) oder über Menü «Bearbeiten → Umbenennen…».

**Löschen:** über das Kontextmenü «Löschen» oder für den gewählten Apparat über Menü
«Bearbeiten → Löschen». Mit dem Apparat verschwinden seine IO-Punkte. «Rückgängig» (Ctrl+Z) holt
beides zurück.

### Apparatetypen

| Apparat | Was v-calc rechnet |
|---------|--------------------|
| «Ventilator» | Erwärmung der Luft durch die Ventilatorwärme. Der Druck stammt aus dem Bereich «Druckverlust». |
| «Lufterhitzer» | Erwärmung auf die Austrittstemperatur bei gleichem Feuchtegehalt; Leistung und Wasservolumenstrom. |
| «Luftkühler» | Abkühlung gegen die Oberflächentemperatur, bei kalter Oberfläche mit Entfeuchtung; Leistung, Wasservolumenstrom, Kondensat. |
| «Befeuchter» | Dampfbefeuchtung oder adiabate Befeuchtung, je nach «Bauart». |
| «Filter», «Schalldämpfer», «Tropfenabscheider», «Regenhut», «Leerteil», «Gerät» | Keine Zustandsänderung. Der Apparat bringt seinen Druckverlust ein. |
| «Wetterschutzgitter» | Keine Zustandsänderung. Im Dialog wird die Gitterfläche ausgelegt. |
| «Umluftklappe» | Mischt der Zuluft Umluft bei. Wird als Paar angelegt: über «UML +» oder im Assistenten. |
| «Umluft-Abgriff» | Entnahmestelle der Umluft in der Abluft. Wird als Paar angelegt: über «UML +» oder im Assistenten. |

### Apparate-Dialog

Diese Felder hat jeder Apparat:

| Bezeichnung | Bedeutung | Einheit |
|-------------|-----------|---------|
| «Apparat-Typ» | Art des Apparats; bestimmt Rechnung und Felder | – |
| «Bibliothek:» | Eintrag aus «Daten → Apparate-Bibliothek…»; füllt die Felder mit dessen Werten vor | – |
| «Name» | Bezeichnung im Schema. Folgt dem Typ, bis man einen eigenen Namen setzt. | Text |
| «Aktiv:» mit «Sommer», «Winter» | in welchem Fall der Apparat wirkt | – |
| «Berechnungen:» mit «Druckverlust», «Schall» | ob der Apparat in die Druckverlust- und in die Schallrechnung eingeht | – |
| «Δp [Pa]» | luftseitiger Druckverlust. Sichtbar, wenn «Druckverlust» angekreuzt ist; nicht beim Ventilator. | Pa |
| «Schall (Oktavband 63–8000 Hz)» | Schalldaten des Apparats als «Quelle (Erzeugung)» oder «Dämpfer (Einfügungsdämpfung)» | dB |

Dazu kommen je nach Typ:

| Bezeichnung | Bedeutung | Einheit |
|-------------|-----------|---------|
| **Ventilator** | | |
| «Gesamtwirkungsgrad η [%]» | Wirkungsgrad für die Ventilatorwärme; wird in die energetische Bewertung übernommen. Startwert 60. | % |
| «Ventilatorwärme» | «rechnen» oder «vernachlässigen» | – |
| «Antriebsart» | «Frequenzumrichter (FU)» oder «EC-Motor»; ohne Einfluss auf den Luftzustand | – |
| **Lufterhitzer** | | |
| «T aus [°C]» | Lufttemperatur nach dem Register; je Saison ein eigener Wert | °C |
| «Wasser VL [°C]», «Wasser RL [°C]» | Vorlauf und Rücklauf des Registers | °C |
| «c_p Medium (leer = Wasser) [kJ/(kg·K)]», «ρ Medium (leer = Wasser) [kg/m³]» | Wärmekapazität und Dichte eines anderen Mediums als Wasser | kJ/(kg·K), kg/m³ |
| «Hydraulische Schaltung» | Schaltung des Registers, Auswahl aus einer Liste | – |
| **Luftkühler** | | |
| «Oberflächentemp. [°C]» | mittlere Oberflächentemperatur des Registers | °C |
| «Wirkungsgrad ε [%]» | Anteil der Luft, der die Oberflächentemperatur erreicht; je Saison ein eigener Wert | % |
| Wasser, Medium, Schaltung | wie beim Lufterhitzer | |
| **Befeuchter** | | |
| «Bauart» | «Dampfbefeuchter» rechnet mit Dampf, alle anderen Bauarten adiabat | – |
| «r.F. Ziel [%]» | Zielfeuchte der adiabaten Befeuchtung | % |
| «Δx [g/kg]» | Feuchtezunahme der Dampfbefeuchtung | g/kg |
| «Dampfenthalpie h_D [kJ/kg]» | Enthalpie des zugeführten Dampfs | kJ/kg |
| **Filter** | | |
| «Bauart», «Filterklasse (laut Datenblatt)» | Angaben zum Filter; ohne Einfluss auf den Luftzustand | Text |
| **Umluftklappe** | | |
| «Umluftanteil [%]» | Anteil der Umluft an der Zuluft | % |
| **Wetterschutzgitter** | | |
| «Volumenstrom (leer = wie Anlage) [m³/h]» | Luftmenge für die Auslegung des Gitters | m³/h |
| «Geschwindigkeit im freien Querschnitt [m/s]» | zugelassene Geschwindigkeit im freien Querschnitt | m/s |
| «Freiflächen-Faktor φ [-]» | freier Querschnitt geteilt durch Bruttofläche, grösser als 0 und höchstens 1 | – |
| «Form», «Vorzugsbreite [m]» | «Rechteckig» oder «Rund»; gewünschte Breite | m |

Beim Wetterschutzgitter zeigt der Kasten «Berechnungsergebnis» die freie Fläche, die Bruttofläche,
die Anströmgeschwindigkeit und die Abmessungen.

Die Felder sind mit Startwerten vorbelegt, etwa einem Druckverlust von 100 Pa beim Filter oder
einer Lufttemperatur von 21 °C nach dem Lufterhitzer. Diese Werte sind frei gewählt und für jedes
Projekt zu ersetzen.

### Sommer und Winter

Der Schalter «Saison» im Register «Bearbeiten» stellt die Rechnung auf «Sommer» oder «Winter». Er
wählt die Startzustände aus dem Bereich «Temperaturen» und bestimmt, welche Apparate wirken.

- Jeder Apparat trägt die Häkchen «Sommer» und «Winter». Ein neuer Lufterhitzer ist nur im Winter
  aktiv, ein neuer Luftkühler nur im Sommer, alle anderen Apparate in beiden Fällen.
- Ein saisonal inaktiver Apparat bleibt im Schema sichtbar. Die Luft strömt unverändert durch ihn;
  seine Anzeige beginnt mit «OFF» und dem Namen der Saison. Sein Druckverlust zählt weiter.
  Ein inaktiver Ventilator bringt weder Druck noch Wärme.
- Einige Felder haben je Saison einen eigenen Wert: «T aus [°C]» des Lufterhitzers,
  «Wirkungsgrad ε [%]» des Luftkühlers sowie «r.F. Ziel [%]», «Δx [g/kg]» und
  «Dampfenthalpie h_D [kJ/kg]» des Befeuchters. Der Dialog bearbeitet den Wert der Saison, die
  beim Öffnen eingestellt ist.

### Wärmerückgewinnung

Die Gruppe «WRG» im Register «Bearbeiten» ist nur bei der Anlagenart «Zu-/Abluft» sichtbar.

| Bezeichnung | Bedeutung | Einheit |
|-------------|-----------|---------|
| «aktiv» | schaltet die Wärmerückgewinnung ein oder aus | – |
| Bauart | «Plattenwärmetauscher», «Rotationswärmetauscher» oder «Kreislaufverbundsystem (KVS)» | – |
| «εT [%]» | Rückwärmzahl der Zuluftseite bei den Luftmengen der Anlage, 0 bis 100. Leer heisst: ohne Wärmerückgewinnung. | % |
| «εx [%]» | Rückfeuchtzahl; nur bei Plattenwärmetauscher und Rotationswärmetauscher | % |
| «Frostschutz» | Frostschutz der Anlage; Voraussetzung für die Frostgrenze der Wärmerückgewinnung | – |
| «FOL min [°C]» | tiefste zugelassene Fortlufttemperatur nach der Wärmerückgewinnung, −20 bis 10 | °C |

Unter den Feldern steht bei ungleichen Luftmengen ein Hinweistext zur Wärmebilanz. Er wird
orange, wenn die Rückwärmzahl fehlt oder mit den Luftmengen nicht erreichbar ist.

Greift beim Plattenwärmetauscher der Frostschutz, steht darunter, was er kostet: der Anteil der
Aussenluft, der über den Bypass geht, die Rückwärmzahl, die dabei noch wirkt, und die Temperatur
nach der Wärmerückgewinnung mit und ohne Frostschutz. Der Prüfbericht nennt dieselben Werte. Für
den Lufterhitzer zählt die Temperatur mit Frostschutz.

### Umluft

1. Im Register «Bearbeiten» auf «UML +» klicken.
2. v-calc setzt ein Paar: einen «Umluft-Abgriff» in die Abluft und eine «Umluftklappe» in die
   Zuluft. Die Umluftklappe sitzt auf der Zuluftlinie: Ihre linke Klappe liegt im Luftstrom, die
   zweite zeigt zur Abluft. Von dieser führt eine orange gestrichelte Linie zur Abluft. Liegt die
   Abluft im Schema unter der Zuluft, steht das Symbol deshalb kopf. Die beiden Antriebe stehen
   über der linken Klappe. Die Umluftklappe kommt an den Anfang der Zuluft, vor die Register;
   Apparate, die dort stehen, rücken nach rechts.
3. Im Dialog der Umluftklappe den «Umluftanteil [%]» eintragen.

Die Umluftklappe führt das Paar: Wer sie verschiebt, verschiebt den Abgriff mit, und ihre
Saison-Häkchen gelten für beide. Wer einen der beiden Apparate löscht, löscht den anderen mit.

Gemischt wird nur in einem verbundenen Paar. «UML +», der Assistent («Umluft (Abgriff +
Mischbox)») und die Vorlagen legen das Paar verbunden an. Ob gemischt wird, zeigt die
Umluftklappe selbst: Ihre Anzeige beginnt dann mit «MIX UML» und dem Anteil.

In Projekten aus älteren Versionen kann ein Paar aus dem Assistenten oder aus einer Vorlage
unverbunden sein. v-calc verbindet es beim Öffnen nicht von selbst, weil sich sonst die
Ergebnisse ohne Zutun änderten, weist aber darauf hin: An der Umluftklappe steht «KEINE UMLUFT
(nicht verbunden)», über der Zeichenfläche erscheint ein oranger Hinweis, und der Prüfbericht
meldet «Umluft-Verdrahtung prüfen». «Paar verbinden» neben dem Hinweis verbindet Umluftklappe und
Abgriff; von da an wird Umluft beigemischt, und die Ergebnisse ändern sich.

### Vorlagen und eigene Symbole

Eine Vorlage hält eine ganze Gerätereihe fest: Anlagenart, die Einstellungen der Gruppe «WRG»
und alle Apparate mit Typ, Feldwerten, Saison-Häkchen, Regelungsart und Symbol. Die Reihenfolge
der Apparate je Luftweg bleibt erhalten, so wie sie von links nach rechts gezeichnet sind, ebenso
die Verbindung eines Umluft-Paars. Die genaue Lage der Apparate, IO-Punkte und Raumanschlüsse
gehören nicht dazu.

**Vorlage speichern:** Das Schema so aufbauen, wie es als Vorlage dienen soll. Dann in der Gruppe
«Vorlagen» auf «+» klicken und einen Namen eingeben.

**Vorlage anwenden:** Vorlage anklicken. Die bestehende Apparatekette wird ersetzt; stehen schon
Apparate im Schema, fragt v-calc vorher nach.

**Vorlage bearbeiten:**

1. Vorlage doppelklicken oder mit der rechten Maustaste anklicken.
2. Im Dialog den «Name:» ändern, Zeilen mit «Symbol hinzufügen» ergänzen, mit ▲ und ▼ umstellen
   oder über «Auswählen» und «Löschen» entfernen.
3. Je Zeile die «Bezeichnung» wählen oder eintippen und bei Bedarf die «Regelung (Optional)»
   eintragen. Leer heisst: keine IO-Punkte.
4. Mit «Speichern» sichern, mit «Übernehmen & anwenden» sichern und gleich aufs Schema
   anwenden. «Vorlage löschen» entfernt die Vorlage.

Wählt man als «Bezeichnung» einen Apparatetyp wie «Ventilator» oder «Lufterhitzer», rechnet die
Zeile wie dieser Apparat. Jede andere Bezeichnung wird als «Gerät» geführt: ein Apparat mit
Druckverlust, aber ohne Zustandsänderung. Bei «Basic» lassen sich Name und Inhalt nicht speichern.

**Eigenes Symbol aus einer DXF-Datei:**

1. Im Vorlagen-Dialog in der Spalte «Symbol» auf die Kachel der Zeile klicken.
2. Die DXF-Datei wählen. Die Symbole müssen darin als benannte Blöcke vorliegen.
3. v-calc übernimmt alle brauchbaren Blöcke der Datei in die Symbolsammlung und weist der Zeile
   den ersten zu. Ein Rechtsklick auf die Kachel stellt das Standardsymbol wieder her.

Vorlagen und Symbole gelten für alle Projekte auf dem Rechner. Sie liegen in `%AppData%\v-calc`
in den Dateien `schema-vorlagen.json` und `schema-symbole.json`, nicht in der Projektdatei. Auf
einem anderen Rechner fehlen sie, solange die beiden Dateien nicht mitgegeben werden.

### Fühler, Stellglieder und Regelkreise

Das Schema zeigt auf Wunsch die IO-Punkte der Regelung. Im Register «Darstellung» wählt man unter
«Ansicht» zwischen «Schema», «IO» und «Schema + IO».

1. Apparat mit der rechten Maustaste anklicken und «IO hinzufügen» wählen.
2. Den Punkt aus der Liste wählen, zum Beispiel «Temperaturfühler», «Feuchtefühler»,
   «Druckfühler», «Differenzdruckfühler», «Frostschutz-Thermostat», «Klappenantrieb» oder
   «Ventilantrieb». Weitere stehen unter «Weitere Fühler» und «Wächter / Thermostate».
3. Im Dialog «IO-Punkt hinzufügen» die Angaben prüfen und bestätigen.

Fühler erscheinen orange, Stellglieder blau. Ein IO-Punkt lässt sich mit der Maus verschieben; ein
Doppelklick öffnet «IO-Punkt bearbeiten». Sein Kontextmenü bietet «Bearbeiten…», «Auto-Position»
und «Löschen». Das Häkchen «Regelkreise» blendet die Wirkketten vom Fühler über den Regler zum
Stellglied ein, «Sollwerte…» öffnet die Sollwerte je Regelkreis. Was daraus für Funktionsbeschrieb
und I/O-Liste folgt, beschreibt das Kapitel zum Bereich «Funktion & Regelung».

### Raumanschlüsse

Ein Raumanschluss zeigt, an welcher Stelle ein Raum an der Zuluft oder an der Abluft hängt. Er
dient dem luftseitigen Abgleich im Bericht und ändert die Luftzustände nicht.

1. Der Anlage in der Anlagenaufteilung mindestens einen Raum zuweisen.
2. Im Register «Bearbeiten» auf «Raum +» klicken, den Raum und «Zuluft» oder «Abluft» wählen und mit
   «OK» bestätigen.

Der Anschluss erscheint als Marke mit dem Namen des Raums am Luftweg, umrandet in dessen Farbe: rot
für Zuluft, gelb für Abluft. Neue Marken setzt v-calc an das Ende des Luftwegs auf der Raumseite.
Man verschiebt sie entlang des Luftwegs und entfernt sie über das Kontextmenü «Raumanschluss
entfernen». Heisst der Raum im Raumbuch neu, übernimmt die Marke den Namen.

### Ergebnisse ablesen

- **Am Apparat:** Kürzel und die wichtigsten Feldwerte. Der Tooltip zeigt eine Zusammenfassung.
- **In der Detailspalte:** Luftzustand am Ein- und Austritt und darunter die Ergebniszeile. Beim
  Lufterhitzer und Luftkühler nennt sie die Leistung Q in kW, die Spreizung des Wassers und den
  Wasservolumenstrom, beim Luftkühler zusätzlich das Kondensat in kg/h und eine Warnung, wenn an
  der Oberfläche Kondensation zu erwarten ist. Beim Ventilator steht die «Ventilatorwärme» in K,
  bei der Umluftklappe «MIX UML» mit dem Anteil.
- **In den Legenden:** je Luftweg der Zustand am Anfang («IN:») und am Ende («OUT:») sowie
  «Δp Vent.», «Δp Verl.» und «Δp Netto» in Pa.

### Zoom, Verschieben und DXF-Export

- **Zoom:** Ctrl gedrückt halten und das Mausrad drehen, oder unten rechts «−» und «+» klicken.
  «100%» setzt den Zoom zurück. Der Bereich reicht von 30 bis 400 %. Ohne Ctrl rollt das Mausrad
  die Ansicht.
- **Verschieben:** mit gedrückter mittlerer Maustaste ziehen.
- **DXF-Export:** Über der Zeichenfläche auf «DXF exportieren» klicken und den Speicherort wählen.
  Die Datei enthält Luftwege, Apparate mit Beschriftung und Legende, Umluft-Verbindungen,
  Raumanschlüsse, IO-Punkte, Wärmerückgewinnung, Regelkreise, Schaltschrank, Zeichnungsrahmen und
  ein Schriftfeld mit Projektname, Anlage, Standort, Sachbearbeiter und Datum. Die Inhalte liegen
  auf eigenen Layern (zum Beispiel `TRACKS`, `DEVICES`, `IO_POINTS`, `WRG`, `SCHRIFTFELD`).

### So rechnet v-calc

**Reihenfolge.** v-calc rechnet die Luftwege nacheinander und jeden Luftweg Apparat für Apparat in
Luftrichtung:

1. Aussenluft, beginnend mit dem Aussenluftzustand der gewählten Saison.
2. Abluft, beginnend mit dem Abluftzustand. Am Umluft-Abgriff wird der Zustand der Umluft
   festgehalten.
3. Wärmerückgewinnung zwischen dem Ende der Aussenluft und dem Ende der Abluft.
4. Zuluft, beginnend mit dem Zustand nach der Wärmerückgewinnung, und Fortluft. Ohne
   Wärmerückgewinnung beginnt die Zuluft mit dem Endzustand der Aussenluft.

Nach jedem Apparat wird der Zustand auf die Sättigung begrenzt: Mehr als 100 % relative Feuchte
gibt es nicht, überschüssiges Wasser fällt aus.

**Luftdichte und Massenstrom.** Die Luftdichte gilt für die Anlagenhöhe und 20 °C:
ρ = p / (287.058 × 293.15), mit dem Luftdruck p aus dem Kapitel «Temperaturen». Der Massenstrom
ist ṁ = V̇ / 3600 × ρ. Mit Umluft führt die Aussenluft die Zuluftmenge abzüglich der Umluft, die
Fortluft die Abluftmenge abzüglich der Umluft.

**Leistung eines Registers.** Q = ṁ × (h_aus − h_ein). Beim Luftkühler steckt die Entfeuchtung
damit in der Leistung. Kondensat = ṁ × (x_ein − x_aus).

**Lufterhitzer.** Die Luft wird auf «T aus [°C]» erwärmt, der Feuchtegehalt bleibt gleich. Liegt
der Eintritt schon höher, ändert sich nichts; kühlen kann der Lufterhitzer nicht.

**Luftkühler.** Mit dem Wirkungsgrad ε und der Oberflächentemperatur T_OF gilt
T_aus = T_OF + (1 − ε) × (T_ein − T_OF). Enthält die eintretende Luft mehr Wasser als gesättigte
Luft bei T_OF, wird entfeuchtet: x_aus = x_OF + (1 − ε) × (x_ein − x_OF), mit x_OF als
Feuchtegehalt gesättigter Luft bei T_OF. Sonst bleibt x gleich. Ist die Oberfläche nicht kälter
als die eintretende Luft, wirkt der Kühler nicht.

**Befeuchter.** Dampf: x_aus = x_ein + Δx und h_aus = h_ein + Δx × h_D; die Temperatur folgt aus
h und x und steigt nur wenig. Adiabat: Die Enthalpie bleibt gleich, die Luft wird befeuchtet und
kühlt dabei ab, bis «r.F. Ziel [%]» erreicht ist. Liegt die Feuchte schon darüber, ändert sich
nichts.

**Umluftklappe.** Mit dem Umluftanteil u gilt für Feuchtegehalt und Enthalpie die Mischung nach
Massenanteil: x_aus = u × x_Umluft + (1 − u) × x_ein, ebenso für h. Die Temperatur folgt aus h
und x.

**Ventilator.** ΔT = Δp / (ρ × c_p × η), mit c_p = 1006 J/(kg·K) und dem Gesamtwirkungsgrad η.
Δp ist der Gesamtdruck der Luftseite aus dem Bereich «Druckverlust», zu gleichen Teilen auf die
aktiven Ventilatoren dieser Luftseite verteilt. Der Feuchtegehalt bleibt gleich. Mit
«vernachlässigen» entfällt die Erwärmung.

**Wärmerückgewinnung.** Die Rückwärmzahl gilt für die Zuluftseite:
t_ZUL = t_AUL + εT × (t_ABL − t_AUL). Die Fortluft folgt aus der Wärmebilanz:
t_FOL = t_ABL − εT × (ṁ_AUL / ṁ_FOL) × (t_ABL − t_AUL). Für den Feuchtegehalt gilt dasselbe mit
εx; beim KVS bleibt der Feuchtegehalt beider Luftströme gleich. Strömt mehr Aussenluft als
Fortluft durch den Tauscher, wird die Rückwärmzahl auf das Erreichbare begrenzt: höchstens
ṁ_FOL / ṁ_AUL. Umluft strömt am Tauscher vorbei. Gerechnet wird trocken, ohne Kondensation in
der Fortluft.

**Frostgrenze «FOL min».** Sie wirkt im Winterfall beim Plattenwärmetauscher, wenn «Frostschutz»
angekreuzt ist. Fällt die Fortluft nach dem Tauscher unter «FOL min [°C]», führt v-calc so viel
Luft am Tauscher vorbei, dass die Fortluft die Grenze einhält. Die Zuluft nach der
Wärmerückgewinnung ist dann die Mischung aus Aussenluft und erwärmter Luft und entsprechend
kälter. Im Schema sind die Luftwege in diesem Fall gestrichelt und dicker gezeichnet.

**Wasservolumenstrom der Register.** ṁ_w = Q / (c_p × ΔT) mit ΔT als Betrag der Differenz von
Vorlauf und Rücklauf; V̇_w = ṁ_w / ρ × 3600 in m³/h. Wärmekapazität und Dichte gelten für Wasser
bei der mittleren Temperatur, solange keine eigenen Werte eingetragen sind. Unter 0.1 K Spreizung
wird kein Volumenstrom ausgegeben.

**Wetterschutzgitter.** Freie Fläche = V̇ / Geschwindigkeit; Bruttofläche = freie Fläche / φ;
Anströmgeschwindigkeit = Geschwindigkeit × φ.

### Hinweise

- Eine Vorlage ersetzt nach Rückfrage die ganze Apparatekette; «Rückgängig» holt sie nicht zurück.
  Das Löschen eines einzelnen Apparats geschieht ohne Rückfrage, lässt sich aber rückgängig machen.
- Die Ventilatorwärme folgt aus dem Gesamtdruck der Luftseite (Bereich «Druckverlust»). Solange
  dort das Kanalnetz fehlt, zählen nur die Apparate, und die Erwärmung fällt zu klein aus.
- Vor dem Bearbeiten saisonaler Felder die Saison prüfen: Der Dialog ändert nur den Wert der
  eingestellten Saison.
- Die Rückwärmzahl muss für die Luftmengen der Anlage gelten. Bei ungleichen Luftmengen den
  Hinweistext in der Gruppe «WRG» lesen.
- Die Wärmerückgewinnung ist trocken gerechnet, ohne Kondensation in der Fortluft.
- Für ein anderes Medium als Wasser im Register Wärmekapazität und Dichte im Dialog eintragen.
- Der DXF-Export liegt über der Zeichenfläche, der Bericht unter Menü «Datei → Ausgabe / Report…».

## 20 h-x-Diagramm

Das Diagramm zeigt den Weg der Luft durch die Anlage als Folge von Zuständen: von der Aussenluft
bis zur Zuluft und von der Abluft bis zur Fortluft. Es stellt dar, was das Schema gerechnet hat,
und erlaubt, einzelne Apparate direkt im Diagramm einzustellen.

Aufruf: Seitenleiste «Anlage → HX (T-x)» (Gruppe «Berechnung»).

### Diagramm lesen

Die waagrechte Achse trägt den Feuchtegehalt x in g/kg, die senkrechte die Temperatur T in °C.
Die Kurven zeigen die relative Feuchte, die schrägen Linien die Enthalpie in kJ/kg. Dargestellt
ist der Bereich von −20 bis 50 °C und von 0 bis 30 g/kg.

| Bezeichnung | Bedeutung | Einheit |
|-------------|-----------|---------|
| Linien in vier Farben | je Luftweg eine Linie: Aussenluft grün, Zuluft rot, Abluft gelb, Fortluft braun | – |
| Punkte | Startzustand jedes Luftwegs und der Zustand nach jedem Apparat, der die Luft verändert | °C, g/kg |
| «WRG-Link» | gepunktete Linie über die Wärmerückgewinnung: von der Aussenluft zur Zuluft, von der Abluft zur Fortluft | – |
| «ADP-Linie Kühler» | gestrichelte Linie vom Austritt des Luftkühlers zum Punkt der Oberflächentemperatur auf der Sättigungslinie | – |
| orange gestrichelte Linie | Umluft: vom Zustand am Abgriff zum Mischpunkt | – |
| «Personenlast (Raum)» | Pfeil von der Zuluft zum Raumzustand, Endpunkt «Raum» | – |

Einen Punkt erhalten Lufterhitzer, Luftkühler, Befeuchter und Umluftklappe, der Ventilator nur,
wenn er die Luft um mindestens 0.05 K erwärmt. Saisonal inaktive Apparate erscheinen nicht.

### Bedienung

1. Mit dem Schalter «Saison» den Fall wählen. Er ist derselbe Schalter wie im Schema; die Marke
   oben rechts im Diagramm nennt den Fall.
2. Zwischen den Darstellungen «Klassisch» und «Modern (D3)» wählen. Beide zeigen dieselben Daten.
3. Mit der Maus auf einen Punkt zeigen. Die Spalte rechts nennt den Apparat, den Zustand am
   Eintritt und am Austritt, seine Feldwerte und Hinweise der Rechnung.
4. «Beschriftungen anzeigen» blendet die Namen an den Punkten ein oder aus.
5. In der Darstellung «Klassisch» vergrössert und verkleinert das Mausrad an der Stelle des
   Mauszeigers, mit Shift nur waagrecht, mit Ctrl nur senkrecht. Ziehen auf einer freien Stelle
   verschiebt den Ausschnitt, ein Rechtsklick stellt den ganzen Bereich wieder her. Die Darstellung
   «Modern (D3)» zeigt immer den ganzen Bereich.

### Apparate im Diagramm einstellen

Der Punkt eines aktiven Lufterhitzers, Luftkühlers, Befeuchters oder einer Umluftklappe lässt sich
mit der Maus ziehen. Er bewegt sich nur auf der Linie, die der Apparat physikalisch zulässt. Beim
Loslassen schreibt v-calc den passenden Wert in den Apparat und rechnet neu.

| Apparat | Bewegung des Punkts | Geändertes Feld |
|---------|---------------------|-----------------|
| Lufterhitzer | waagrecht, nur zu höheren Temperaturen | «T aus [°C]» |
| Luftkühler | auf der Linie vom Eintritt zum Punkt der Oberflächentemperatur | «Wirkungsgrad ε [%]» |
| Befeuchter mit Dampf | entlang der Dampflinie | «Δx [g/kg]» |
| Befeuchter adiabat | entlang der Linie gleicher Enthalpie bis zur Sättigung | «r.F. Ziel [%]» |
| Umluftklappe | auf der Mischlinie zwischen Eintritt und Umluft | «Umluftanteil [%]» |

### Personenlast

Das Häkchen «Personenlast» blendet den Raumzustand ein, der sich aus der Zuluft und den Personen
in den zugewiesenen Räumen ergibt; «Personenlasten anzeigen» daneben schaltet dieselbe Anzeige.
Voraussetzung sind zugewiesene Räume mit Personenlasten und eine Zuluftmenge grösser als 0.

### Export

1. Auf «SVG exportieren» klicken. v-calc wechselt in die Darstellung «Modern (D3)».
2. Speicherort und Namen wählen; vorgeschlagen wird `hx-diagramm.svg`.

Der PDF-Bericht nimmt das Diagramm ebenfalls aus der Darstellung «Modern (D3)» auf und grenzt den
Ausschnitt dabei auf die genutzten Zustände ein.

### So rechnet v-calc

- Das Diagramm rechnet die Zustände nicht selbst. Es zeigt die Austrittszustände aus dem Schema.
- Sättigungslinie und Feuchtekurven gelten für den Luftdruck der Anlagenhöhe.
- Raumzustand der Personenlast: T_Raum = T_ZUL + Φ / (ṁ × c_p) und x_Raum = x_ZUL + g / ṁ. Φ ist
  die sensible Wärmeabgabe aller Personen, g ihre Feuchteabgabe, ṁ der Massenstrom der Zuluft,
  c_p = 1.006 kJ/(kg·K). Andere Lasten des Raums sind nicht enthalten.
- Beim Ziehen eines Punkts wird der Feldwert aus der neuen Lage zurückgerechnet, beim Luftkühler
  zum Beispiel ε = (T_ein − T_aus) / (T_ein − T_OF).

### Hinweise

- Bleibt die Darstellung «Modern (D3)» leer oder erscheint dort
  «Interaktives Hx-Diagramm nicht verfügbar», fehlt die «Microsoft Edge WebView2 Runtime». Sie
  lässt sich über «WebView2 Runtime herunterladen» nachinstallieren; danach v-calc neu starten.
  Die Darstellung «Klassisch» braucht sie nicht, der SVG-Export dagegen schon.
- Ohne Apparate im Schema zeigt der Bereich «Noch keine Luftzustände». Fehlen Werte im Bereich
  «Temperaturen», bleibt das Diagramm leer.
- Ein Punkt lässt sich nur ziehen, wenn sein Apparat in der gewählten Saison aktiv ist. Das
  Ziehen ändert bei saisonalen Feldern den Wert der gewählten Saison.

## 21 Druckverlust

Der Bereich «Druckverlust» rechnet den Druckverlust der Luftleitungen je Luftseite, zählt ihn mit
den Apparaten aus dem Schema zum Gesamtdruck zusammen und übergibt diesen dem Ventilator. Man
öffnet ihn über die Seitenleiste «Anlage → Druckverlust».

Der Bereich hat drei Register: «Druckverlustberechnung», «Hydraulischer Abgleich» und
«Energetische Bewertung». Das dritte hat ein eigenes Kapitel. Solange das Schema keine Apparate
enthält, steht im Bereich der Hinweis «Noch keine Druckverluste».

### Aufbau des Registers «Druckverlustberechnung»

Von oben nach unten:

- Gruppe «Randbedingungen»: Luftzustand und Druckverlust der Wärmerückgewinnung für beide
  Luftseiten.
- Unterregister «Zuluftseite (AUL+ZUL)», «Abluftseite (ABL+FOL)» und «Druckverlauf». Hat die
  Anlage nur eine Luftseite, fehlt das Unterregister der anderen.
- Je Luftseite: Knopfzeile («＋ Zeile», «－ Zeile», «Auto-Dim.»; auf der Zuluftseite zusätzlich
  «Schnellrechner»), Summenzeile, Hinweiszeilen und die Tabelle. Die Hinweiszeilen erscheinen
  nur, wenn es etwas zu melden gibt.

| Bezeichnung | Bedeutung | Einheit |
|-------------|-----------|---------|
| «Apparate in der Tabelle anzeigen» | Blendet die Apparate aus dem Schema in der Tabelle ein oder aus. Reine Anzeige: Die Summen bleiben gleich. | – |
| «t_Luft [°C]:» | Lufttemperatur für Dichte und Viskosität. Startwert 20, zulässig −50 bis 60. | °C |
| «ν [mm²/s]:» | Kinematische Viskosität. Mit «Auto» folgt sie der Temperatur und der Höhe der Anlage. Ein eigener Wert (1 bis 100) schaltet «Auto» aus. | mm²/s |
| «ρ [kg/m³]:» | Luftdichte aus «Anlagenhöhe [m]» der Projektdaten und «t_Luft [°C]:». Nur Anzeige. | kg/m³ |
| «Δp WRG [Pa]:» | Druckverlust der Wärmerückgewinnung je Luftseite. Sichtbar, wenn die Anlage beide Luftseiten und eine eingeschaltete WRG hat. | Pa |

### Vorgehen

1. Im Schema die Apparate anlegen. Im Dialog jedes Apparats «Δp [Pa]» eintragen und das Häkchen
   «Druckverlust» gesetzt lassen.
2. Seitenleiste «Anlage → Druckverlust» öffnen und das Unterregister der Luftseite wählen. Die
   Apparate stehen als graue, kursive Zeilen oben in der Tabelle.
3. Mit «＋ Zeile» für jede Teilstrecke eine Zeile anfügen und in der Spalte «Typ» wählen:
   «Kanal» (rechteckig), «Rohr» (rund) oder «Geraet» (Einzelverlust in Pa).
4. Abmessungen, «L [m]» und «Σζ [-]» eintragen. Eine Zahl gilt mit der Eingabetaste oder beim
   Verlassen der Zelle; Dezimalpunkt und Dezimalkomma sind beide zulässig.
5. Auf Wunsch «Auto-Dim.» drücken: Das Programm setzt die Querschnitte aller Kanal- und
   Rohrzeilen nach der Richtgeschwindigkeit.
6. Summenzeile lesen: «Δp Ventilator benötigt:» ist der Gesamtdruck dieser Luftseite.
7. Die zweite Luftseite gleich bearbeiten.
8. Verzweigt sich das Netz, im Register «Hydraulischer Abgleich» die Stränge festlegen.

### Spalten der Tabelle

Eingaben:

| Bezeichnung | Bedeutung | Einheit |
|-------------|-----------|---------|
| «#» | Zeilennummer. Mit ihr werden die Zeilen den Strängen zugeordnet. | – |
| «V̇ [m³/h]» | Volumenstrom der Zeile. | m³/h |
| «V̇ auto» | Angekreuzt: Die Zeile rechnet mit dem Volumenstrom der Anlage und folgt ihm. Ein von Hand eingetragener Wert (Teilstrecke) schaltet das aus. | – |
| «Typ» | «Kanal», «Rohr» oder «Geraet». | – |
| «Bezeichnung» | Freier Text. | – |
| «b [m]», «h [m]» | Breite und Höhe. Nur bei «Kanal». | m |
| «D [m]» | Durchmesser. Nur bei «Rohr». | m |
| «Material» | Auswahl; setzt die Rauheit. | – |
| «ε [mm]» | Rauheit der Wand. Lässt sich nach der Materialwahl überschreiben. | mm |
| «L [m]» | Länge der Strecke. | m |
| «Σζ [-]» | Summe der Widerstandsbeiwerte der Formstücke. Der kleine Knopf «ζ» öffnet die ζ-Hilfe. | – |
| «Δp Gerät [Pa]» | Fester Druckverlust. Nur bei «Geraet». | Pa |

Ergebnisse (nicht änderbar):

| Bezeichnung | Bedeutung | Einheit |
|-------------|-----------|---------|
| «A [m²]» | Querschnittsfläche. | m² |
| «d_h [m]» | Hydraulischer Durchmesser. | m |
| «w [m/s]» | Luftgeschwindigkeit. Rot, wenn sie über der Richtgeschwindigkeit liegt. | m/s |
| «p_dyn [Pa]» | Dynamischer Druck. | Pa |
| «Re [-]» | Reynolds-Zahl. | – |
| «λ [-]» | Rohrreibungszahl. | – |
| «Δp_R/L [Pa/m]» | Druckgefälle der geraden Strecke. | Pa/m |
| «Δp_R [Pa]» | Reibungsverlust über die Länge. | Pa |
| «Δp_ζ [Pa]» | Verlust der Formstücke. | Pa |
| «Δp_tot [Pa]» | Druckverlust der Zeile. | Pa |
| «ΣΔp [Pa]» | Laufende Summe über die sichtbaren Zeilen. Leer bei Zeilen, die im Gesamtdruck nicht zählen. | Pa |

Die Liste «Material» setzt eigene Anhaltswerte des Programms für die Rauheit: «Glatt» 0.05 mm,
«Wickelfalzrohr» 0.10 mm, «Lüftungskanal Blech» 0.15 mm, «Holz» 0.50 mm,
«Flexible Leitung» 0.60 mm, «Gemauert» 1.00 mm, «Beton» 1.50 mm.

### Zeilen anfügen, löschen und sperren

- «＋ Zeile» fügt unten eine Zeile an. Sie beginnt als «Kanal» aus «Lüftungskanal Blech» mit dem
  Volumenstrom der Anlage und angekreuztem «V̇ auto».
- Die Tabulatortaste in der letzten Eingabezelle der letzten Zeile fügt ebenfalls eine Zeile an.
- «－ Zeile» oder die Delete-Taste löscht die markierte Zeile. Eine Zeile bleibt immer stehen.
- Zeilen lassen sich nicht verschieben. Für die Summe ist die Reihenfolge ohne Bedeutung; sie
  bestimmt nur die laufende Summe und das Bild im Unterregister «Druckverlauf».
- Die Apparate aus dem Schema stehen als Block oben, in Strömungsrichtung. Diese Zeilen sind bis
  auf den Volumenstrom gesperrt und lassen sich hier nicht löschen. Ihr Druckverlust wird im
  Schema geändert.
- Zellen, die zum gewählten «Typ» nicht passen, nehmen keine Eingabe an (zum Beispiel «D [m]»
  bei «Kanal»).

### Summen und Übergabe an den Ventilator

Über der Tabelle stehen je Luftseite drei Summen:

| Bezeichnung | Bedeutung | Einheit |
|-------------|-----------|---------|
| «Kanalnetz (Δp ext.):» | Kanäle, Rohre, Formstücke und von Hand eingetragene Einzelverluste. Ohne Apparate aus dem Schema, ohne WRG. | Pa |
| «Apparate + WRG:» | Apparate aus dem Schema und «Δp WRG [Pa]:». | Pa |
| «Δp Ventilator benötigt:» | Gesamtdruck der Luftseite: Kanalnetz + Apparate + WRG. | Pa |

- Ein Apparat zählt, wenn sein «Δp [Pa]» grösser als 0 und sein Häkchen «Druckverlust» gesetzt
  ist. Ventilatoren zählen nicht als Verlust. Apparate zählen auch dann, wenn sie in der gerade
  gerechneten Jahreszeit nicht in Betrieb sind.
- «Δp WRG [Pa]:» zählt auf jeder der beiden Luftseiten einmal.
- Der Gesamtdruck geht an den Ventilator der Luftseite im Schema; der Ventilator zeigt ihn dort
  als Δp an. Stehen mehrere Ventilatoren einer Luftseite in Betrieb, teilen sie sich den Druck
  zu gleichen Teilen. Ein Ventilator, der in der gerechneten Jahreszeit nicht läuft, erhält 0 Pa.
- Derselbe Gesamtdruck gilt für die energetische Bewertung, auch wenn die Apparate in der
  Tabelle ausgeblendet sind.

### Volumenstrom der Zeilen

Neue Zeilen rechnen mit dem Volumenstrom der Anlage. Für eine Teilstrecke trägt man den
kleineren Wert von Hand ein; das Häkchen «V̇ auto» fällt dann weg. Passt die Tabelle nicht zur
Anlage, meldet eine Hinweiszeile, dass Zeilen mit mehr Luft rechnen, als die Anlage fördert, oder
dass keine Zeile mit dem Volumenstrom der Anlage rechnet. Der Knopf
«Volumenstrom der Anlage übernehmen» stellt die betroffenen Zeilen um. Zeilen aus dem
Leitungsnetz bleiben dabei unverändert.

### «Auto-Dim.» und Richtgeschwindigkeit

«Auto-Dim.» bemisst alle Zeilen der Luftseite vom Typ «Kanal» und «Rohr», die einen
Volumenstrom haben:

- «Rohr»: der kleinste Durchmesser der Rohrreihe des Programms (80 bis 1250 mm), bei dem die
  Richtgeschwindigkeit nicht überschritten wird. Reicht die Reihe nicht, bleibt es beim grössten.
- «Kanal»: der Querschnitt mit der kleinsten ausreichenden Fläche aus den Seitenlängen des
  Programms (100 bis 2000 mm), mit einem Seitenverhältnis von höchstens 4 : 1.

Die Richtgeschwindigkeit stammt aus dem Menü «Daten → Eigene Vorgaben…», Gruppe
«Richtgeschwindigkeit in Luftleitungen». Sie ist nach Volumenstrom gestuft (Spalten
«bis Volumenstrom [m³/h]» und «Richtgeschwindigkeit [m/s]»). Die Startwerte sind frei gewählt:
bis 500 m³/h 2.5 m/s, bis 2000 m³/h 3.5 m/s, bis 5000 m³/h 4.5 m/s, bis 10000 m³/h 5.5 m/s,
darüber 6.0 m/s.

Liegt die Geschwindigkeit einer Zeile über dem Wert ihrer Stufe, erscheint «w [m/s]» rot. Der
Tooltip der Zelle nennt Geschwindigkeit, Richtwert und Volumenstrom. Ist keine Stufe hinterlegt,
ist «Auto-Dim.» gesperrt, und es gibt keine Warnung.

### ζ-Hilfe

Der Knopf «ζ» in der Spalte «Σζ [-]» öffnet den Dialog «Zeta-Wert Hilfe – Formstücke».

1. In der Spalte «Anzahl» eintragen, wie viele Formstücke jeder Art die Strecke hat.
2. Bei Bedarf den Wert in «ζ/Stk.» überschreiben. «ζ-Teilsumme» zeigt Anzahl mal Wert.
3. «Übernehmen» schreibt die Gesamtsumme in «Σζ [-]» der Zeile; «Abbrechen» ändert nichts.

Die Liste führt 15 Formstücke: Bögen für Kanal und Rohr, T-Stück, Erweiterung, Verjüngung,
Lufteinlass, Luftauslass, Klappe, Flexschlauch und «Sonstiges». Die Startwerte (0.20 bis 1.50)
sind grobe, eher vorsichtige Anhaltswerte des Programms. Für «Rohrbogen 90° (r/D = 1,5)»,
«T-Stück Abzweig» und «T-Stück Durchgang» gelten die eigenen Werte aus
«Daten → Eigene Vorgaben…», Gruppe «Formstücke und Leitungsnetz – eigene Rechenwerte», sobald dort
welche eingetragen sind.

### Schnellrechner

«Schnellrechner» (Zuluftseite) öffnet das Fenster «Schnell-Kanaldimensionierung». Es bleibt neben
dem Hauptfenster offen und rechnet einen einzelnen Querschnitt, ohne die Tabelle zu ändern.

- «Dimensionieren» sucht zum «Volumenstrom V̇» und zur «Ziel-Geschwindigkeit» einen Querschnitt,
  bei «Form:» «Eckig» mit «Max. Seitenverhältnis».
- «Prüfen» rechnet einen gegebenen Querschnitt nach: «Breite» und «Höhe» oder «Durchmesser» in mm.
- «Rauheit (k)» in mm; «Lufttemperatur:» und «Höhe ü.M.:» sind mit den Werten der Anlage
  vorbelegt.

Unter «Ergebnis» stehen «Kanalabmessung», «Geschwindigkeit», «Richtgeschwindigkeit»,
«Druckverlust R», «Reynolds-Zahl» und «Bewertung»; darunter der «Berechnungsweg». Die Bewertung
vergleicht mit der eigenen Richtgeschwindigkeit: bis 80 % davon «Gut — komfortable Reserve», bis
100 % «OK — innerhalb des Richtwerts», bis 120 % «Grenzwertig — leicht über dem Richtwert»,
darüber «Zu hoch — deutlich über dem Richtwert».

### Wetterschutzgitter

Das Wetterschutzgitter ist ein Apparat des Schemas (Apparatetyp «Wetterschutzgitter»). Sein Dialog
bemisst die Grösse des Gitters; der Druckverlust wird wie bei jedem Apparat als «Δp [Pa]»
eingetragen und erscheint in der Summe «Apparate + WRG:».

| Bezeichnung | Bedeutung | Einheit |
|-------------|-----------|---------|
| «Volumenstrom (leer = wie Anlage)» | Leer: Es gilt der Volumenstrom, den die Anlage an dieser Stelle führt. | m³/h |
| «Geschwindigkeit im freien Querschnitt» | Startwert 2.5. | m/s |
| «Freiflächen-Faktor φ» | Anteil der freien Fläche an der Gitterfläche. Startwert 0.55. | – |
| «Form» | «Rechteckig» oder «Rund». | – |
| «Vorzugsbreite» | Feste Breite bei rechteckiger Form; ohne Angabe gilt Breite zu Höhe = 1.6 : 1. | m |

Das Feld «Berechnungsergebnis» zeigt den Rechenweg: freie Fläche = V̇ / w, Gitterfläche = freie
Fläche / φ, daraus Durchmesser oder Breite und Höhe sowie die Anströmgeschwindigkeit auf die
Gitterfläche. Weicht ein eigener Volumenstrom von dem der Anlage ab, steht dort eine Warnung.

### Stränge und hydraulischer Abgleich

Die Zeilen einer Luftseite liegen in Reihe. Verzweigt sich das Netz, legt man im Register
«Hydraulischer Abgleich» Stränge an. Stränge sind parallele Wege: Im Gesamtdruck zählt der
ungünstigste, die übrigen werden auf ihn abgeglichen.

1. Register «Hydraulischer Abgleich» öffnen und die Luftseite wählen.
2. Mit «+ Strang» je Weg einen Strang anlegen. Der Name in der Spalte «Strang» ist frei.
3. In «Teilstrecken (Nr.)» die Zeilennummern («#») der Druckverlusttabelle eintragen, einzeln oder
   als Bereich, getrennt durch Komma, Strichpunkt oder Leerzeichen – zum Beispiel «4, 6-9».
4. Ergebnis lesen. «– Strang» entfernt den markierten Strang.

| Bezeichnung | Bedeutung | Einheit |
|-------------|-----------|---------|
| «Σdp [Pa]» | Summe der Druckverluste der eingetragenen Zeilen. | Pa |
| «Abgleich Δp [Pa]» | Differenz zum ungünstigsten Strang. | Pa |
| «Index» | Angekreuzt beim Strang mit dem höchsten Druckverlust. | – |
| «Drossel in» | Zeile, mit deren Luftmenge und Querschnitt die Drossel bemessen ist: der Beginn des Abzweigs. | – |
| «Kv-Wert» | Erforderlicher Kv-Wert der Drosselklappe. | m³/h |
| «Blende [mm]» | Durchmesser einer dünnen, scharfkantigen Blende für den Druckausgleich (flächengleicher Kreis). | mm |
| «ζ erf.» | Erforderlicher Widerstandsbeiwert, bezogen auf den Staudruck der Zeile in «Drossel in». | – |
| «Hinweis» | Meldungen, zum Beispiel zu Zeilennummern, die es nicht gibt. | – |

- Zeilen ohne Strang und die Apparate der Anlage zählen für alle Stränge. Apparatezeilen werden
  in einem Strang nicht mitgerechnet; die Spalte «Hinweis» meldet es.
- Sobald zwei gültige Stränge bestehen, fallen die Zeilen aus dem Gesamtdruck, die nur zu einem
  anderen als dem ungünstigsten Strang gehören. Sie bleiben in der Tabelle stehen, ihre Spalte
  «ΣΔp [Pa]» ist leer. Eine Hinweiszeile über der Tabelle nennt den ungünstigsten Strang und die
  parallelen Zeilen.
- Eine Drossel wird bemessen, wenn ein Strang mehr als 1 Pa unter dem ungünstigsten liegt.
- Werden Zeilen eingefügt oder gelöscht, führt das Programm die Nummern in den Strängen nach.

Der Bericht (Menü «Datei → Ausgabe / Report…») enthält im Kapitel «Hydraulischer Abgleich»
zusätzlich die Tabelle «Apparate je Raumanschluss»: je Raumanschluss des Schemas der Druckverlust
der Apparate zwischen Raumanschluss und Gerät, die «Differenz [Pa]» zum ungünstigsten Anschluss
und die Kennzeichnung «Massgebend». Das Kanalnetz ist darin nicht enthalten. Diese Tabelle gibt es
nur im Bericht.

### Unterregister «Druckverlauf»

Unter «Profil:» wählt man die Luftseite. Das Diagramm zeigt den Druck entlang des Luftwegs, mit
den Bereichen «Lüftungsgerät» und «Leitungsnetz»: Jeder Apparat und jede Strecke senkt den Druck,
der Ventilator hebt ihn so an, dass er am Ende des Wegs bei 0 Pa liegt. Die Tabelle darunter
nennt je Schritt «Bezeichnung», «Δp Beitrag [Pa]» und «p kum. [Pa]».

### So rechnet v-calc

Je Zeile vom Typ «Kanal» oder «Rohr»:

```
Kanal:  A = b · h          d_h = 4 · A / (2 · b + 2 · h)
Rohr:   A = π · D² / 4     d_h = D
w      = V̇ / A
p_dyn  = ρ / 2 · w²
Re     = w · d_h / ν
Δp_R/L = λ / d_h · p_dyn
Δp_tot = Δp_R/L · L + Σζ · p_dyn
```

- Rohrreibungszahl λ: bei Re unter 2320 laminar mit λ = 64 / Re. Darüber turbulent nach der
  Gleichung von Prandtl-Colebrook, `1/√λ = −2 · lg( 2.51 / (Re · √λ) + ε / (3.71 · d_h) )`. Das
  Programm löst sie schrittweise (Startwert aus einer Näherungsformel). Die bezogene Rauheit
  ε / d_h ist auf 0.05 begrenzt.
- Eine Zeile vom Typ «Geraet» trägt ihren Wert aus «Δp Gerät [Pa]» bei.
- Luftdichte: Luftdruck aus der Anlagenhöhe (barometrische Höhenformel), Dichte aus Luftdruck und
  «t_Luft [°C]:» nach dem Gasgesetz für trockene Luft.
- Viskosität: dynamische Viskosität nach der Sutherland-Formel aus der Temperatur, geteilt durch
  die Dichte. Mit ausgeschaltetem «Auto» gilt der eingetragene Wert.
- Reihenschaltung: Die Druckverluste aller Zeilen einer Luftseite werden addiert.
- Parallele Stränge: Je Strang die Summe seiner Zeilen; massgebend ist die grösste. Die Zeilen,
  die nur zu den übrigen Strängen gehören, fallen aus dem Gesamtdruck.
- Drossel: `ζ erf. = Δp_Abgleich / p_dyn` der Drosselzeile. Die Blende ist eine dünne,
  scharfkantige Öffnung mit Strahleinschnürung; das Programm sucht das Flächenverhältnis, das
  diesen Beiwert ergibt, und weist den flächengleichen Kreis aus. Der Kv-Wert ist
  `V̇ [m³/h] / √( Δp [bar] / (ρ / 1000) )`.

### Hinweise

- Ausgeblendete Apparate zählen weiter. «Apparate in der Tabelle anzeigen» ändert nur die Anzeige
  und die laufende Summe, nicht die drei Summen.
- Eine von Hand angelegte Zeile vom Typ «Geraet» zählt zum Kanalnetz, nicht zu den Apparaten.
- «t_Luft [°C]:» gilt für beide Luftseiten und für das Leitungsnetz.
- «Auto-Dim.» überschreibt vorhandene Abmessungen ohne Rückfrage, auch in Zeilen, die aus dem
  Leitungsnetz übernommen sind.
- Die ζ-Hilfe beginnt jedes Mal mit Anzahl 0 und ersetzt den bisherigen Wert in «Σζ [-]».
- Ein einzelner Strang ändert den Gesamtdruck nicht. Die Wirkung beginnt mit zwei gültigen
  Strängen.
- Die Richtgeschwindigkeit und die Rechenwerte der Formstücke gelten für alle Projekte auf diesem
  Rechner und stehen nicht in der Projektdatei.

## 22 Energetische Bewertung

Das Register «Energetische Bewertung» im Bereich «Druckverlust» rechnet den Strombedarf der
Ventilatoren, ihre spezifische Leistung (SFP) und die Heizenergie, die die Wärmerückgewinnung
einspart. Die Rückwärmzahl wird mit dem eigenen Richtwert verglichen.

### Vorgehen

1. Druckverlust beider Luftseiten fertig rechnen.
2. Seitenleiste «Anlage → Druckverlust», Register «Energetische Bewertung» öffnen.
3. «Betriebsstunden [h/a]:» und «Heizgradtage [Kd/a]:» eintragen.
4. Unter «Übernommene Werte» die Herkunft jedes Werts prüfen und bei Bedarf einen eigenen Wert
   eintragen.
5. Ergebnisse rechts lesen. Gerechnet wird bei jeder Änderung von selbst.

### Eingaben

| Bezeichnung | Bedeutung | Einheit |
|-------------|-----------|---------|
| «Betriebsstunden [h/a]:» | Laufzeit der Anlage im Jahr, 0 bis 8760. Startwert 6000. | h/a |
| «Heizgradtage [Kd/a]:» | Heizgradtage des Standorts. Startwert 3400 (runder Startwert, zu ersetzen). Wird mit dem Projekt gespeichert. | Kd/a |

Die Heizgradtage lassen sich auch aus den eigenen Klimadaten holen: Menü «Daten → Klimadaten…»,
Knopf «Werte übernehmen».

Unter «Übernommene Werte» stehen die Grössen, die aus anderen Programmteilen stammen. Zu jeder
gehören ein Zahlenfeld, das Häkchen «übernehmen» und eine Zeile mit der Herkunft.

| Bezeichnung | Herkunft | Einheit |
|-------------|----------|---------|
| «Volumenstrom Zuluft», «Volumenstrom Abluft» | Anlage | m³/h |
| «Gesamtdruck Zuluft», «Gesamtdruck Abluft» | «Δp Ventilator benötigt:» der Luftseite | Pa |
| «Wirkungsgrad Zuluftventilator», «Wirkungsgrad Abluftventilator» | «Gesamtwirkungsgrad η [%]» des Ventilators im Schema. Ohne Ventilator im Schema: Startwert 60 %. | % |
| «Rückwärmzahl» | WRG im Schema. Nur sichtbar, wenn die Anlage eine WRG hat. | % |

- Mit Häkchen «übernehmen» folgt der Wert jeder Änderung an der Quelle.
- Ein von Hand eingetragener Wert schaltet die Übernahme aus. Er gilt nur für diese Bewertung;
  Schema und Druckverlusttabelle bleiben unverändert. Die Herkunftszeile kennzeichnet ihn als
  eigenen Wert und nennt daneben den Wert der Quelle.
- Das Häkchen wieder setzen stellt die Übernahme her.
- Grössen einer Luftseite, die es in der Anlage nicht gibt, sind ausgeblendet.

### Ergebnisse

| Bezeichnung | Bedeutung | Einheit |
|-------------|-----------|---------|
| «Heizenergieeinsparung durch WRG:» | Heizenergie, die die WRG im Jahr zurückgewinnt. | kWh/a |
| «Ventilator-Energiebedarf:» | Strombedarf beider Ventilatoren zusammen. | kWh/a |
| «SFP Zuluftventilator:», «SFP Abluftventilator:» | Elektrische Leistung je Volumenstrom, je Ventilator. | W/(m³/s) |
| «SFP Anlage (beide Ventilatoren):» | Leistung beider Ventilatoren, bezogen auf den grösseren der beiden Volumenströme. | W/(m³/s) |
| «Rückwärmzahl (gerechnet):» | Rückwärmzahl, mit der Einsparung und Vergleich rechnen: der eingetragene Wert, begrenzt auf das, was die Luftmengen hergeben. | % |
| «WRG-Richtwert:» | «ERREICHT», «NICHT ERREICHT» oder «kein Richtwert hinterlegt». | – |
| «Grundlage:» | Volumenstrom und Gesamtdruck je Luftseite, mit denen gerechnet ist. | – |

Der Richtwert der Rückwärmzahl ist eine eigene Vorgabe: Menü «Daten → Eigene Vorgaben…», Gruppe
«Wärmerückgewinnung – eigener Richtwert der Rückwärmzahl». Er lässt sich für
Kreislaufverbundsysteme und für die übrigen Bauarten getrennt hinterlegen. Ohne Eintrag rechnet
das Programm, bewertet aber nicht. Unter den Ergebnissen steht in Worten, womit verglichen und
womit die Einsparung gerechnet ist.

### So rechnet v-calc

```
P        = V̇ [m³/s] · Δp / η                    je Ventilator, in W
E        = (P_ZUL + P_ABL) · Betriebsstunden / 1000    in kWh/a
SFP      = P / V̇ [m³/s]  ( = Δp / η )           je Ventilator
SFP_Anl. = (P_ZUL + P_ABL) / grösserer Volumenstrom [m³/s]
Q_WRG    = V̇_AUL [m³/s] · ρ · c_p · Heizgradtage · 24 · ε · (Betriebsstunden / 8760)
```

- η ist der Gesamtwirkungsgrad von der elektrischen Leistung bis zur Luftleistung. Hat eine
  Luftseite mehrere Ventilatoren, bildet das Programm aus ihren Wirkungsgraden einen Mittelwert.
- Q_WRG ist das Gradtagzahl-Verfahren mit c_p = 1.006 kJ/(kg·K). ρ ist die Luftdichte der Anlage
  bei 20 °C auf Anlagenhöhe. Die Heizgradtage gelten für Dauerbetrieb; bei kürzerer Laufzeit wird
  im Verhältnis der Betriebsstunden zu 8760 h/a gekürzt.
- V̇_AUL ist die Aussenluft: Zuluft ohne den Umluftanteil im Heizbetrieb. Umluft strömt am
  Übertrager vorbei.
- Führt die Anlage mehr Aussenluft als Fortluft durch den Übertrager, ist die Rückwärmzahl auf
  das Verhältnis Fortluft zu Aussenluft begrenzt. Diesen begrenzten Wert zeigt
  «Rückwärmzahl (gerechnet):».
- Der Richtwert gilt als erreicht, wenn die gerechnete Rückwärmzahl mindestens so gross ist wie
  der Richtwert.

### Hinweise

- Die Einsparung ist eine Jahresbilanz über Heizgradtage, keine Stundenrechnung.
- Die Kürzung über die Betriebsstunden nimmt an, dass die Laufzeit gleichmässig über die
  Heizperiode verteilt ist.
- Ohne Ventilator im Schema rechnet das Programm mit dem Startwert 60 %. Die Herkunftszeile zeigt
  das an; besser den Wirkungsgrad des gewählten Ventilators eintragen.
- Ein eigener Wert unter «Übernommene Werte» bleibt stehen, auch wenn sich die Quelle später
  ändert.

## 23 Leitungsnetz

Im Bereich «Leitungsnetz» zeichnet man das Luftleitungsnetz als Strichzeichnung auf den Grundriss.
Das Programm bildet daraus Teilstrecken, schlägt Durchmesser vor, rechnet den Druckverlust je
Strang und nennt den massgebenden Strang. Man öffnet den Bereich über die Seitenleiste
«Anlage → Leitungsnetz». Er setzt einen Grundriss voraus (Seitenleiste «Projekt → Grundriss»).

### Werkzeuge

| Bezeichnung | Bedeutung |
|-------------|-----------|
| «Auswahl» | Knoten anklicken, um Bezeichnung, Volumenstrom und Höhe zu bearbeiten. |
| «Auslass» | Klick in einen Raum setzt einen Auslass. Der Volumenstrom wird aus dem Raumbuch vorgeschlagen. |
| «Festpunkt» | Klick setzt einen Festpunkt (Steigzone oder Geräteanschluss). Er ist der Startpunkt des Netzes. |
| «Zeichnen» | Am ersten Knoten klicken, dann weiterklicken. Die Linien rasten rechtwinklig ein. Rechtsklick beendet die Kette. |
| «Löschen» | Klick auf einen Knoten oder eine Leitung löscht das Element. |
| «Zuluft» / «Abluft» | Wählt das Netz, in dem gezeichnet wird. Jede Luftseite hat ihr eigenes Netz. |
| «Montagehöhe [m]:» | Höhe der neuen Knoten. Startwert 2.8. |
| «3D-Ansicht» | Zeigt das Netz als 3D-Modell zum Drehen und Zoomen. |
| «DXF…» | Speichert die Strichzeichnung als DXF-Datei. |
| «Schächte → Festpunkte» | Setzt im gewählten Netz Festpunkte in die Räume, die «Schacht» oder «Steigzone» im Namen tragen. |
| «Beschriftung» | Blendet Dimension und Volumenstrom an den Teilstrecken ein oder aus. |

### Vorgehen

1. Netz wählen: «Zuluft» oder «Abluft».
2. Mit «Festpunkt» den Startpunkt setzen, dort, wo die Leitung vom Gerät oder aus der Steigzone
   ankommt. Je zusammenhängendes Netz ein Festpunkt.
3. Mit «Auslass» in jeden Raum die Auslässe setzen. Der Vorschlag für den Volumenstrom ist die
   Luftmenge des Raums, abzüglich der Auslässe, die dort schon stehen.
4. Mit «Zeichnen» die Leitungen ziehen: am Festpunkt oder an einem anderen bestehenden Knoten
   beginnen, Zwischenpunkte klicken, an einem Auslass oder Knoten enden, Rechtsklick.
5. Mit «Auswahl» einen Knoten anklicken und unter «Knoten bearbeiten» anpassen: «Bezeichnung»,
   «V̇ [m³/h] (nur Auslass)», «Montagehöhe Z [m]». «Übernehmen» schreibt die Werte.
6. Ergebnis rechts lesen. Das Programm rechnet nach jeder Änderung neu; einen Rechenknopf gibt
   es nicht.
7. Mit «Ergebnis übernehmen» den massgebenden Strang in die Druckverlusttabelle schreiben.

### Ergebnisse

Rechts stehen von oben nach unten: eine Zusammenfassung (Volumenstrom und Druckverlust je
Luftseite, Anzahl Teilstrecken, Leitungslänge), ein Feld mit Meldungen, «Knoten bearbeiten»,
«Stränge», «Durchbrüche» und «Teilstrecken».

Eine Teilstrecke ist ein Leitungsstück mit gleichem Volumenstrom. Sie reicht von einem Festpunkt,
einem Abzweig oder einem Auslass bis zum nächsten.

| Bezeichnung | Bedeutung | Einheit |
|-------------|-----------|---------|
| «Nr» | Nummer der Teilstrecke. | – |
| «Dim» | Vorgeschlagener Durchmesser. | mm |
| «L [m]» | Länge, mit dem Höhenunterschied der Knoten gerechnet. | m |
| «V̇» | Volumenstrom: Summe der Auslässe, die über diese Strecke versorgt werden. | m³/h |
| «v» | Luftgeschwindigkeit. | m/s |
| «Δp [Pa]» | Druckverlust der Teilstrecke samt Bögen, T-Stück und Auslass. | Pa |

Fett gesetzte Teilstrecken gehören zum massgebenden Strang. Rot heisst: Die Geschwindigkeit liegt
über der Richtgeschwindigkeit.

Unter «Stränge» steht je Auslass der Druckverlust vom Festpunkt bis zum Auslass. Der Strang mit
dem höchsten Wert ist der massgebende; bei den übrigen steht der Betrag, um den sie abzugleichen
sind.

Unter «Durchbrüche» führt das Programm jede Stelle auf, an der eine Leitung eine Raumgrenze des
Grundrisses kreuzt. Der Durchmesser der Öffnung ist der Leitungsdurchmesser plus 100 mm,
aufgerundet auf 50 mm. Im Plan sind die Stellen mit einem kleinen Quadrat markiert.

Unter den Teilstrecken steht, mit welchen Werten gerechnet ist. Sie stammen aus
«Daten → Eigene Vorgaben…», Gruppe «Formstücke und Leitungsnetz – eigene Rechenwerte»:

| Bezeichnung | Startwert | Einheit |
|-------------|-----------|---------|
| «ζ Bogen 90° (rund)» | 0.30 | – |
| «ζ T-Stück, abzweigender Ast» | 1.50 | – |
| «ζ T-Stück, gerade durchgehender Ast» | 0.30 | – |
| «Druckverlust je Luftauslass» | 30 | Pa |
| «Druckgefälle für den Dimensionsvorschlag höchstens» | 1.0 | Pa/m |

### Übernahme in die Druckverlusttabelle

«Ergebnis übernehmen» trägt den massgebenden Strang je Luftseite als Zeilen in die
Druckverlusttabelle ein: je Teilstrecke eine Zeile vom Typ «Rohr» mit Länge, Volumenstrom und
Σζ, dazu den Auslass als Zeile vom Typ «Geraet».

- Früher übernommene Zeilen werden ersetzt, eigene Zeilen in der Tabelle bleiben stehen.
- Die Übernahme geschieht nur auf Knopfdruck. Ändert man danach das Netz oder die übernommenen
  Zeilen, meldet die Druckverlusttabelle, dass sie vom Leitungsnetz abweicht.
- Die Strecke vom Gerät bis zum Festpunkt ist im Leitungsnetz nicht enthalten. Man ergänzt sie in
  der Druckverlusttabelle von Hand.
- Teilstrecken ohne Dimension ergeben keine Zeile.

### 3D-Ansicht, DXF, Materialauszug und Bericht

- «3D-Ansicht» baut das Modell beim Einschalten aus dem aktuellen Netz. Nach Änderungen am Netz
  schaltet man die Ansicht aus und wieder ein. Sie braucht die «Microsoft Edge WebView2 Runtime».
- «DXF…» schreibt die Leitungen als Linien in Millimetern mit der Montagehöhe als Höhe, je
  Luftseite auf einem eigenen Layer, dazu Auslässe, Festpunkte, Beschriftung und Durchbrüche.
- Der Materialauszug (Seitenleiste «Anlage → Materialauszug») führt aus dem Leitungsnetz die
  Leitungslängen je Dimension mit Oberfläche, die Bögen, T-Stücke und Auslässe. Leitungen, die in
  die Druckverlusttabelle übernommen sind, zählen dabei nur einmal.
- Der Bericht enthält das Kapitel «Leitungsnetz (1-Strich)» mit Strängen und Teilstrecken.

### So rechnet v-calc

- Volumenstrom: Von den Auslässen her werden die Luftmengen bis zum Festpunkt aufsummiert.
- Dimension: Vorgeschlagen werden runde Leitungen. Gewählt wird der kleinste Durchmesser der
  Rohrreihe, bei dem die Richtgeschwindigkeit eingehalten ist; liegt das Druckgefälle dann über
  dem zulässigen Höchstwert, wird weiter vergrössert. Ohne hinterlegte Richtgeschwindigkeit gibt
  es keinen Vorschlag: Die Teilstrecken bleiben ohne Dimension, und es zählt nur der Druckverlust
  der Auslässe.
- Gerade Strecke: gleiche Reibungsrechnung wie in der Druckverlusttabelle, mit einer Rauheit von
  0.10 mm, mit der Anlagenhöhe und mit «t_Luft [°C]:» aus dem Bereich «Druckverlust».
- Bogen: Jeder Richtungswechsel von mehr als 30° zählt als ein Bogen mit «ζ Bogen 90° (rund)».
- T-Stück: Am Anfang einer Teilstrecke, wo sich das Netz verzweigt. Läuft die Teilstrecke gerade
  weiter (höchstens 30° Abweichung), gilt der Wert für den durchgehenden Ast, sonst der Wert für
  den abzweigenden Ast.
- Auslass: fester Druckverlust je Auslass.
- Strang: Summe der Teilstrecken vom Festpunkt bis zum Auslass. Massgebend ist der Strang mit der
  grössten Summe; der Abgleich der übrigen ist die Differenz dazu.

### Hinweise

- Gerechnet werden nur Baumnetze. Ringe, Netzteile ohne Festpunkt, offene Leitungsenden ohne
  Auslass und Auslässe ohne Volumenstrom meldet das Feld über «Knoten bearbeiten».
- Hat ein zusammenhängendes Netz mehrere Festpunkte, rechnet das Programm vom ersten aus.
- Die Dimension ist immer der Vorschlag des Programms. Eine eigene Dimension trägt man nach der
  Übernahme in der Druckverlusttabelle ein.
- Jeder Richtungswechsel über 30° zählt mit dem vollen Wert eines 90°-Bogens, auch ein flacher.
- Löscht man einen Raum im Raumbuch, verschwinden seine Auslässe und deren Leitungen.
- Die Werte sind pauschal und für den Vorentwurf gedacht.

## 24 Schall

Der Bereich «Schall» rechnet je Strang, wie viel Schallleistung des Geräts am Ende der Leitung
ankommt, und daraus den Schalldruckpegel in einem Referenzraum. Dieser wird mit einem eigenen
Grenzwert verglichen. Man öffnet den Bereich über die Seitenleiste «Anlage → Schall».

### Aufbau

- Kopf «Schallberechnung»: Ergebnis des angezeigten Strangs, Schalldruck im Raum mit Bewertung,
  Feld «Grenzwert:» und rechts die Übersicht der vier Stränge.
- Knopfzeile: Auswahl «Strang:», «+ Zeile», «− Zeile», «▲», «▼», «Reihenfolge aus Schema» und
  «Vorlage einfügen ▾». Darunter eine Zeile, die den Schallweg des Strangs beschreibt.
- Tabelle des gewählten Strangs.
- «Referenzraum – Schalldruck L_p im Raum (realistisch)».
- «Schallberechnung – Additionspyramide»: Pegel vor und nach jeder Zeile als Liste.

| Bezeichnung | Bedeutung | Einheit |
|-------------|-----------|---------|
| «L_w,A Strang» | A-bewertete Schallleistung am Ende des angezeigten Strangs. Wird nicht bewertet. | dB(A) |
| «L_p,A Raum» | A-bewerteter Schalldruck im Referenzraum aus Zuluft- und Abluftstrang, mit Bewertung. | dB(A) |
| «Grenzwert:» | Eigener Grenzwert für den Schalldruck im Raum. 0 heisst: keine Bewertung. | dB(A) |
| «AUL», «ZUL», «ABL», «FOL» | A-bewertete Schallleistung am Ende jedes Strangs. | dB(A) |

### Vorgehen

1. Unter «Strang:» den Strang wählen.
2. In der ersten Zeile, zum Beispiel «Gerät (ZUL)», die Schallleistung des Geräts an diesem
   Stutzen je Oktavband eintragen.
3. Bei den Apparaten des Strangs «Aktiv» ankreuzen, soweit sie mitrechnen sollen, und «Quelle»,
   «Dämpfer» oder «Eigeng.» wählen. Die Werte je Oktavband eintragen.
4. Fehlende Bauteile mit «+ Zeile» oder «Vorlage einfügen ▾» ergänzen.
5. Reihenfolge prüfen und bei Bedarf mit «▲» und «▼» anpassen.
6. In Zuluft und Abluft das Bauteil ankreuzen, das der «Auslass» im Raum ist.
7. Die Schritte 1 bis 6 für die übrigen Stränge wiederholen.
8. Den Referenzraum ausfüllen und «Grenzwert:» eintragen.
9. «L_p,A Raum» und die Bewertung lesen.

### Schallleistung des Geräts je Stutzen

Jeder Strang beginnt mit einer festen Zeile für das Gerät. Ein Gerät strahlt an jedem Stutzen eine
andere Schallleistung ab; die vier Zeilen sind deshalb voneinander unabhängig.

| Zeile | Stutzen | Schallweg |
|-------|---------|-----------|
| «Gerät (AUL)» | Aussenluftstutzen, Saugseite | vom Gerät zur Aussenluftfassung, gegen die Luft |
| «Gerät (ZUL)» | Zuluftstutzen, Druckseite | vom Gerät zum Raum, mit der Luft |
| «Gerät (ABL)» | Abluftstutzen, Saugseite | vom Gerät zum Raum, gegen die Luft |
| «Gerät (FOL)» | Fortluftstutzen, Druckseite | vom Gerät zum Fortluftaustritt, mit der Luft |

Die Gerätezeile lässt sich weder löschen noch verschieben.

### Tabelle des Strangs

Unter der Gerätezeile stehen alle Apparate, die das Schema in diesem Strang führt, und die von
Hand angelegten Zeilen.

| Bezeichnung | Bedeutung | Einheit |
|-------------|-----------|---------|
| «Apparat» | Name. Bei von Hand angelegten Zeilen änderbar. | – |
| «Typ» | Apparatetyp aus dem Schema. | – |
| «Aktiv» | Die Zeile rechnet mit. Entspricht dem Häkchen «Schall» im Apparat-Dialog. | – |
| «Quelle» | Das Bauteil erzeugt Schall: Zeile «Quelle (Lw)». | – |
| «Dämpfer» | Das Bauteil dämpft: Zeile «Dämpfer (IL)» mit der Einfügungsdämpfung. | – |
| «Eigeng.» | Eigengeräusch (Strömungsgeräusch): Zeile «Eigengeräusch (Lw)». | – |
| «Auslass» | Dieses Bauteil ist der Luftauslass im Raum. Nur in Zuluft und Abluft, je Strang eines. | – |
| «Beitrag» | Art der Zeile. Bei von Hand angelegten Zeilen als Auswahl «Quelle» oder «Dämpfer». | – |
| «n [-]» | Anzahl gleicher Bauteile. Wirkt auf Quelle und Eigengeräusch, nicht auf die Dämpfung. | – |
| «63» bis «8k» | Wert je Oktavband: Schallleistung oder Einfügungsdämpfung, je nach Zeile. | dB |
| «L_A vor [dB(A)]» | A-bewerteter Summenpegel vor dem Beitrag der Zeile. | dB(A) |
| «L_A nach [dB(A)]» | A-bewerteter Summenpegel nach dem Beitrag der Zeile. | dB(A) |
| «ΔL_A [dB]» | Änderung durch die Zeile. | dB |

- Ein Apparat des Schemas kann zugleich Quelle und Dämpfer sein und ein Eigengeräusch haben. Er
  belegt dann bis zu drei Zeilen. Beim Schalldämpfer steht die Dämpferzeile zuerst. Eine von Hand
  angelegte Zeile ist entweder Quelle oder Dämpfer.
- Ein leeres Oktavband heisst: kein Pegel beziehungsweise keine Dämpfung. Schallleistungen sind
  auf 0 bis 160 dB begrenzt, Dämpfungen auf 0 bis 80 dB.
- «+ Zeile» legt im gewählten Strang eine Zeile an, die nicht im Schema steht. «− Zeile» oder
  Ctrl+Delete löscht die markierte Zeile dieser Art. Apparate des Schemas löscht man im Schema.
- «Vorlage einfügen ▾» legt eine Zeile mit vorbelegten Werten an: «Lüftungsgerät klein (Richtwert)»,
  «Lüftungsgerät gross (Richtwert)», «Luftauslass (Richtwert)», Schalldämpfer in drei Längen und
  die Aufteilung auf 2, 4 oder 10 gleiche Zweige. Die Richtwerte sind grobe Anhaltswerte des
  Programms und durch die Werte des gewählten Bauteils zu ersetzen.

### Reihenfolge

Schall breitet sich vom Gerät weg aus. Die Vorgabe ordnet die Apparate deshalb nach ihrem Abstand
zum Gerät im Schema: das nächste zuerst. Von Hand angelegte Zeilen folgen danach.

- «▲» schiebt die markierte Zeile näher zum Gerät, «▼» weiter weg.
- Sobald man verschiebt, gilt für diesen Strang eine eigene Reihenfolge. Die Zeile unter den
  Knöpfen zeigt dann «Eigene Reihenfolge – unabhängig vom Schema»; Verschieben im Schema ändert
  die Schallrechnung dieses Strangs nicht mehr.
- «Reihenfolge aus Schema» verwirft die eigene Reihenfolge.

Die Reihenfolge wirkt auf das Ergebnis: Ein Dämpfer mindert nur, was vor ihm in der Kette steht.

### Schalldämpfer und Eigengeräusch

Beim Schalldämpfer trägt man in der Zeile «Dämpfer (IL)» die Einfügungsdämpfung je Oktavband ein.
Sein Strömungsgeräusch gehört in die Zeile «Eigengeräusch (Lw)». Das Eigengeräusch wirkt nach der
Dämpfung und begrenzt sie: Unter den Pegel des eigenen Strömungsgeräuschs kommt man nicht.

### Spalte «Auslass»

Ohne Kennzeichnung rechnet das Programm den ganzen Strang als Schall aus dem Kanal. Ist ein
Bauteil als «Auslass» gekennzeichnet, entsteht sein Geräusch (Quelle und Eigengeräusch) am Auslass
selbst und strahlt direkt in den Raum: ohne Mündungsreflexion und je Auslass, nicht aufgeteilt.
Seine Dämpfung wirkt weiter auf den Schall aus dem Kanal.

- Je Strang gibt es einen Auslass. Eine neue Kennzeichnung hebt die bisherige auf.
- Für den Raum zählt die Anzahl «Auslässe n» des Referenzraums, nicht «n [-]» der Zeile.
- Unter dem Referenzraum steht je Strang, ob mit oder ohne gekennzeichneten Auslass gerechnet ist.
  Dort warnt das Programm auch, wenn der Auslass nicht das letzte Bauteil des Strangs ist oder
  weder Quelle noch Eigengeräusch hat.

### Referenzraum

| Bezeichnung | Bedeutung | Einheit |
|-------------|-----------|---------|
| «Volumen» | Raumvolumen. Startwert 60. | m³ |
| «Auslässe n» | Anzahl gleicher Auslässe im Raum. Startwert 1. | – |
| «Ø Auslass» | Durchmesser der Auslassöffnung, für die Mündungsreflexion. Startwert 160. | mm |
| «Abstand» | Abstand vom nächsten Auslass zum Ohr. Startwert 2. | m |
| «Richtwirkung» | Lage des Auslasses: «1 – frei», «2 – Wand/Decke», «4 – Kante», «8 – Ecke». Startwert 2. | – |
| «Absorption α» | Mittlerer Absorptionsgrad der Raumflächen, grösser als 0 bis 1. Startwert 0.15. | – |

- «Aus Raum übernehmen ▾» setzt das Volumen eines Raums, der dieser Anlage zugewiesen ist. Die
  übrigen Felder und der Grenzwert bleiben, wie sie sind.
- Eine Nachhallzeit wird nicht eingegeben. Die Absorption folgt aus Volumen und «Absorption α»;
  die Absorptionsfläche A steht in m² unter dem Ergebnis.
- Rechts steht «Schalldruck L_p,A» mit der Bewertung. Links zeigt eine Zeile die Anteile von
  Zuluft und Abluft, eine weitere die Pegel je Oktavband.
- Fehlt eine Eingabe oder ist sie unmöglich, rechnet das Programm keinen Schalldruck und nennt
  die fehlende Angabe.

### Bewertung gegen den Grenzwert

Verglichen wird der Schalldruckpegel im Raum, nicht die Schallleistung am Ende des Strangs. Das
Programm rechnet mit einer Reserve von 3 dB:

- «OK»: Der Pegel liegt mindestens 3 dB unter dem Grenzwert.
- «Knapp»: Der Grenzwert ist eingehalten, die Reserve nicht.
- «Überschritten»: Der Pegel liegt über dem Grenzwert.

Ohne Grenzwert oder ohne Pegel gibt es keine Bewertung. Ein knapp eingehaltener oder
überschrittener Grenzwert erscheint auch unter «Projekt → Prüfbericht».

### So rechnet v-calc

Gerechnet wird in acht Oktavbändern von 63 Hz bis 8 kHz mit Schallleistungspegeln.

Kette eines Strangs – am Anfang steht kein Pegel, dann je Bauteil in dieser Reihenfolge:

1. Einfügungsdämpfung vom ankommenden Pegel abziehen, Band für Band.
2. Quelle energetisch addieren.
3. Eigengeräusch energetisch addieren.

```
Addition:     L = 10 · lg( 10^(L1/10) + 10^(L2/10) )
Anzahl n:     L_n = L + 10 · lg(n)
Summenpegel:  L_A = 10 · lg( Σ 10^((L_i + A_i)/10) )
```

A_i sind die festen Korrekturen der A-Bewertung je Oktavband: Tiefe Bänder werden stark
abgewertet, das Band bei 1 kHz bleibt unverändert.

Schalldruck im Raum – für Zuluft und Abluft getrennt, aus dem Pegel am Ende der Kette:

```
Absorptionsfläche:   A = α · 6 · V^(2/3)
Mündungsreflexion:   ΔL = 10 · lg( 1 + ( c / (π · f · D) )² / Q )      c = 343 m/s
je Auslass:          L_w,1 = L_w − ΔL − 10 · lg(n)
Schalldruck:         L_p = L_w,1 + 10 · lg( Q / (4 · π · r²) + n · 4 / A )
```

- V ist das Volumen, D «Ø Auslass», Q die «Richtwirkung», r der «Abstand», n «Auslässe n».
- Die Raumoberfläche wird aus dem Volumen wie bei einem Würfel geschätzt.
- Die Mündungsreflexion dämpft tiefe Bänder stark, hohe kaum.
- Der erste Summand in der Klammer ist das Direktfeld des nächsten Auslasses, der zweite das
  Diffusfeld aller Auslässe.
- Gekennzeichneter Auslass: Sein Geräusch wird aus der Kette genommen und für sich gerechnet,
  `L_p = L_w,Auslass + 10 · lg( Q / (4 · π · r²) + n · 4 / A )`, ohne Mündungsreflexion und ohne
  Aufteilung. Beide Anteile werden energetisch addiert.
- Die Schalldrücke von Zuluft und Abluft werden je Band energetisch addiert und dann A-bewertet.
  Aussenluft und Fortluft münden im Freien und zählen nicht zum Raum.

### Hinweise

- Apparate aus dem Schema rechnen erst mit, wenn «Aktiv» angekreuzt ist.
- Der Grenzwert wird im Bereich «Schall» eingetragen. Der Wert «Max. Schallpegel» des Raumbuchs
  wird nicht übernommen; aus dem Raumbuch kommt nur das Volumen.
- Der Schalldruck im Raum hängt nicht davon ab, welcher Strang gerade angezeigt wird.
- Gerechnet wird mit der ganzen Schallleistung am Ende von Zuluft- und Abluftstrang. Versorgt ein
  Strang mehrere Räume, gelangt nur ein Teil in den Referenzraum. Die Aufteilung trägt man als
  Dämpferzeile ein: Vorlagen «Aufteilung auf … Zweige», allgemein 10 · lg(Luftmenge des Strangs /
  Luftmenge des Raums) dB in jedem Band.
- Werte der Oktavbänder gelten beim Verlassen der Zelle.
- Die Vorlagen ersetzen keine Angaben zum gewählten Bauteil.

## 25 Funktion und Regelung

Der Bereich hält fest, wie die Anlage geregelt und gesteuert wird. Aus dem Schema und wenigen
Angaben entstehen der Funktionsbeschrieb, die I/O-Liste, die Regelkreise und die MSRL-Symbole im
Schema. Man öffnet ihn über die Seitenleiste «Anlage → Funktion & Regelung» (Gruppe
«Dokumentation»).

![Regelkonzept mit Regelungsart je Apparat und I/O-Punkten](bilder/app-regeltechnik.png)

**Der Bereich rechnet nichts.** Er erzeugt Text und Listen für die Dokumentation. Die Zahlen darin
sind Eingaben oder frei gewählte Startwerte und je Anlage anzupassen. Keine Angabe dieses Bereichs
fliesst in eine Berechnung. In der Gegenrichtung zitiert der Funktionsbeschrieb einige Werte der
Auslegung: Volumenströme, Rückwärmzahl und Gesamtdruckverluste im Kapitel «Auslegungsdaten und
Sollwerte» sowie die Frostgrenze der Wärmerückgewinnung, die im Schema im Feld «FOL min [°C]»
steht.

### Aufbau

Im Kopf steht eine Zeile mit «WRG:», «Regelbare Apparate:» und «IO:». Sie zeigt den Zustand der
Wärmerückgewinnung, die Zahl der regelbaren Apparate und die I/O-Punkte nach DI, DO, AI und AO.
Solange es keine Punkte gibt, steht dort «noch keine IO-Punkte».

Der Bereich hat vier Register:

- «Konfiguration»: Regelungsart je Apparat, allgemeine Funktionen und ihre Detailkarten.
- «Sequenzen»: je Apparat ein Editor mit Sollwerten, Grenzwerten und Schaltern.
- «Ausgabe»: die Unterregister «Funktionsbeschrieb» und «I/O-Liste».
- «Komponenten»: Liste aller Bauteile, die in den Dokumenten erscheinen.

Nach einer Änderung erscheint über den Registern der Kasten «Auswirkungen letzter Änderung». Er
listet, was die Änderung an den abgeleiteten Daten bewirkt hat. «✕ Schliessen» blendet ihn aus.

### Vorgehen

1. Im Schema die Apparate anlegen und die Wärmerückgewinnung einstellen. Soll die Anlage einen
   Frostschutz haben, im Schema das Häkchen «Frostschutz» setzen.
2. Register «Konfiguration» öffnen. In der Gruppe «Apparate – Regelungsart & Status» für jeden
   Apparat die «Regelungsart» wählen.
3. In der Gruppe «Allgemeine Funktionen» ankreuzen, was die Anlage hat, und die Detailkarten
   ausfüllen.
4. Register «Sequenzen» öffnen und links unter «AKTIVE MODULE» jedes Modul durchgehen.
5. Register «Ausgabe», Unterregister «Funktionsbeschrieb»: den Anlagenzweck eintragen, die
   Kapitel lesen und bei Bedarf von Hand überschreiben.
6. Unterregister «I/O-Liste»: Punkte prüfen, Texte anpassen, fehlende Punkte ergänzen.
7. Register «Komponenten»: prüfen, welche Bauteile in welchem Dokument erscheinen.
8. Im Schema im Werkzeugregister «Darstellung» die IO-Symbole und die Regelkreise einblenden.
9. Über das Menü «Datei» den Eintrag «Ausgabe / Report…» wählen und die Blöcke für den
   PDF-Bericht ankreuzen.

### Register «Konfiguration»

Oben steht der Titel «MSRL-Konzept» mit dem Anteil der Apparate, die eine Regelungsart haben
(bei allen: «Vollständig»), und den Zählern der I/O-Punkte. Darunter stehen Empfehlungen, zum
Beispiel «Frostschutz empfohlen» oder «Apparate ohne Regelungsart». Der Knopf neben einer
Empfehlung setzt sie direkt um, etwa «Standard-Regelung zuweisen».

#### Gruppe «Apparate – Regelungsart & Status»

Die Tabelle hat die Spalten «Apparat», «Regelungsart» und «Status». Der Status lautet
«Vollständig» oder «Regelungsart fehlt». Die Regelungsart bestimmt, welche I/O-Punkte ein Apparat
erhält. Ohne Regelungsart erhält er keine.

| Bezeichnung | Bedeutung | Einheit |
|-------------|-----------|---------|
| «Direktstart» | Ventilator. Fünf Punkte: Differenzdruckwächter, Revisionsschalter, Betriebsmeldung, Störmeldung (alle DI) und Freigabe (DO). | – |
| «Drehzahlregelung» | Ventilator. Wie «Direktstart», dazu ein AO für die Drehzahl. | – |
| «Druckregelung Staudruck», «Druckregelung Düsenmessung», «Druckregelung Aussendruckfühler» | Ventilator. Wie «Drehzahlregelung», dazu ein AI für den Fühler. Der Funktionsbeschrieb nennt eine Druckregelung, und es entsteht der Regelkreis «Druckregelung Ventilator». | – |
| «Einfache Zulufttemperaturregelung» | Lufterhitzer, Luftkühler. Zulufttemperaturfühler (AI) und Ventil (AO). | – |
| «Kaskadenregelung (Raum/Zuluft)» | Wie oben, dazu ein Raumtemperaturfühler (AI). Der Kapiteltext nennt eine Kaskadenregelung. | – |
| «Raumtemperaturregelung» | Wie oben, dazu ein Raumtemperaturfühler (AI). | – |
| «Witterungsgeführte Regelung» | Wie oben, dazu ein Aussentemperaturfühler (AI). | – |
| «Raumfeuchtesteuerung», «Zuluftfeuchtesteuerung», «Kaskaden-Feuchtesteuerung» | Befeuchter. Befeuchtungsventil (AO) und Feuchtefühler im Raum, in der Zuluft oder an beiden Orten (AI). | – |
| «Stetig (0–10 V)» | Klappen und Mischbox. Stetiger Antrieb (AO), bei der Mischbox zwei. | – |
| «Auf/Zu» | Klappen und Mischbox. Antrieb (DO), bei Klappen dazu ein Endschalter (DI). | – |
| «Antriebslos» | Klappen und Mischbox. Keine Punkte. | – |
| «Motorisch (Federrücklauf)» | Brandschutzklappe. Antrieb (DO) und zwei Rückmeldungen (DI). | – |
| «Antriebslos (Schmelzlot)» | Brandschutzklappe. Keine Punkte. | – |

Ein Filter hat keine Regelungsart. Er erhält immer einen Differenzdruckwächter (DI). Erzeugen
Lufterhitzer und Luftkühler denselben Fühler im selben Luftstrom, steht er nur einmal in der
Liste.

#### Gruppe «Allgemeine Funktionen»

| Bezeichnung | Bedeutung | Einheit |
|-------------|-----------|---------|
| «Betriebsart:» | Auswahl «Betriebsprogramm» oder «Volumenstromstufen». Erscheint in der Kurzvorschau der Gruppe. Kapiteltexte und I/O-Liste ändern sich dadurch nicht. | – |
| «BETRIEBSSTUFEN» | Anzeige, wie viele Stufen bestehen. Bearbeitet werden sie im Register «Sequenzen». | – |
| «VAV (Variable Air Volume)» | Trägt Volumenstromregler in das Register «Komponenten» ein. Keine I/O-Punkte. | – |
| «KVR (Konstantvolumenstrom)» | Wie oben, für Konstantvolumenstromregler. Keine I/O-Punkte. | – |
| «Nacht-Auskühlung» | Wird gespeichert und in der Kurzvorschau gezeigt. Erzeugt keinen I/O-Punkt und keinen Kapiteltext. | – |
| «CO₂-Steuerung» | Erzeugt den CO₂-Sensor (AI) und das Kapitel «CO₂-Regelung». Mit einem Ventilator im Schema entsteht ein Stufenprogramm für das Register «Sequenzen». | – |
| «Bedarfsgeführte Lüftung» | Keine I/O-Punkte. Mit einem Ventilator im Schema entsteht ein Stufenprogramm für das Register «Sequenzen». | – |
| «Anwesenheitserkennung» | Erzeugt den Präsenzmelder (DI) und das Kapitel «Anwesenheitssteuerung». | – |
| «WRG-Steuerung» | Nur wählbar mit Wärmerückgewinnung im Schema. Erzeugt die I/O-Punkte der Wärmerückgewinnung je nach Bauart. Beim Plattenwärmetauscher mit Häkchen «Frostschutz» im Schema gehört ein Fortlufttemperaturfühler (AI) dazu, der «FOL min» überwacht. Das Kapitel «Wärmerückgewinnung» entsteht unabhängig davon. | – |
| «Frostschutzsteuerung» | Erzeugt vier I/O-Punkte. Den «Frostschutzwächter Wasser» gibt es nur mit einem Lufterhitzer, der Wasser oder Dampf führt; sonst sind es drei. Das Kapitel «Frostschutz» hängt am Häkchen «Frostschutz» im Schema, siehe unten. | – |
| «Brandfallsteuerung» | Erzeugt vier I/O-Punkte, das Kapitel «Brandfallsteuerung» und die Brandfall-Sequenz. Derselbe Schalter wie «Brandfallsteuerung aktiv» im Editor «Sicherheit». | – |
| «Freigabe / Nachlauf» | Erzeugt zwei I/O-Punkte. Das Kapitel «Freigabe / Nachlauf» entsteht unabhängig davon. | – |

Eine angekreuzte Funktion klappt ihre Detailkarte auf. Für Lufterhitzer und Luftkühler erscheint
unten je eine Karte, sobald der Apparat im Schema steht.

| Bezeichnung | Bedeutung | Einheit |
|-------------|-----------|---------|
| «Warnschwelle [ppm] – Luftmenge erhöhen» | Karte «CO₂-Steuerung». Steht im Kapitel «CO₂-Regelung». Startwert 1000. | ppm |
| «Alarmschwelle [ppm] – Meldung ausgeben» | Karte «CO₂-Steuerung». Steht im Kapitel «CO₂-Regelung». Startwert 1500. Liegt sie unter der Warnschwelle, erscheint «Die Alarmschwelle liegt unter der Warnschwelle.» | ppm |
| «CO₂-Grenzwert [ppm]» | Karte «VAV (Variable Air Volume)». Eigene Zahl, unabhängig von den beiden Schwellen. Steht im Kapitel «Auslegungsdaten und Sollwerte». | ppm |
| «WRG-Typ» | Karte «WRG-Steuerung». Nur Anzeige: die im Schema gewählte Bauart. | – |
| «Feuchterückgewinnung», «Spülzone», «Drehzahlregelung» | Karte «WRG-Steuerung». Dieselben Schalter wie im Editor «WRG». «Spülzone» erscheint nur beim Rotationswärmetauscher, «Feuchterückgewinnung» nicht beim Kreislaufverbundsystem. | – |
| «Auslösetemperatur [°C]» | Karte «Frostschutzsteuerung». Dieselbe Zahl wie «Grenzwert» in den Editoren «Lufterhitzer» und «Sicherheit». | °C |
| «Heizmedium», «Kühlmedium» | Karten «Lufterhitzer» und «Luftkühler». Freier Text für das Kapitel «Anlagenaufbau». | – |
| «Kühlart» | Karte «Luftkühler». Auswahl für das Kapitel «Anlagenaufbau». | – |
| «Soll-Zulufttemperatur Heizfall [°C]» | Karte «Lufterhitzer». Dieselbe Zahl wie «Zuluft-Sollwert» im Editor «Lufterhitzer». | °C |
| «Soll-Zulufttemperatur Kühlung [°C]» | Karte «Luftkühler». Dieselbe Zahl wie «Zuluft-Sollwert» im Editor «Luftkühler». | °C |

Die Karte «Brandfallsteuerung» hat die Häkchen «Klappen schliessen», «Ventilatoren stoppen» und
«Rückmeldung überwachen». Den Text des Funktionsbeschriebs bestimmen die gleichnamigen Schalter
im Editor «Sicherheit».

### Register «Sequenzen»

Der «Sequenzeditor» zeigt links unter «AKTIVE MODULE» die Module, die zur Anlage passen, und
rechts den Editor des gewählten Moduls. Jedes Feld steht im Kapiteltext des Apparats und, wo es
dazu gehört, in den Funktionssequenzen. Eine Zahl gilt, sobald man das Feld verlässt.

| Bezeichnung | Bedeutung | Einheit |
|-------------|-----------|---------|
| «Ventilator / Betriebsstufen» | Erscheint, wenn ein Stufenprogramm besteht: Ventilator im Schema und «CO₂-Steuerung» oder «Bedarfsgeführte Lüftung». | – |
| «WRG» | Erscheint mit eingeschalteter Wärmerückgewinnung im Schema. | – |
| «Lufterhitzer», «Luftkühler», «Befeuchter» | Erscheinen, wenn der Apparat im Schema steht. | – |
| «Sicherheit» | Immer vorhanden. | – |

#### Modul «Ventilator / Betriebsstufen»

| Bezeichnung | Bedeutung | Einheit |
|-------------|-----------|---------|
| «Führungsgrösse» | Auswahl: CO₂, Druck, Präsenz, Zeitprogramm oder Hand. | – |
| «Sequenztyp» | Auswahl: Stufen, Stufenlos, Konstantdruck oder KVR. | – |
| «Anzahl Stufen» | Bei CO₂ mit Stufen. 1 bis 12, Startwert 4. Neue Stufen schliessen an die letzte an, überzählige fallen am Ende weg. | – |
| «CO₂ min [ppm]», «CO₂ max [ppm]» | Grenzen einer Stufe. Neben «Stufe n» steht ein freier Name. | ppm |
| «Zuluft V̇ [m³/h]», «Abluft V̇ [m³/h]» | Volumenströme einer Stufe. Startwerte sind 25, 50, 75 und 100 % des Volumenstroms der Anlage; sie folgen ihm, bis man einen Wert selbst setzt. | m³/h |
| «CO₂ Start [ppm]», «CO₂ Ende [ppm]» | Bei CO₂ stufenlos: Regelbereich. | ppm |
| «Druck Start [Pa]», «Druck Ende [Pa]» | Bei Druck stufenlos: Regelbereich. | Pa |
| «Zuluft min [m³/h]», «Zuluft max [m³/h]», «Abluft min [m³/h]», «Abluft max [m³/h]» | Bei stufenlosem Betrieb: Volumenströme an den Enden des Regelbereichs. | m³/h |

Ausgearbeitet sind drei Kombinationen: CO₂ mit Stufen, CO₂ stufenlos und Druck stufenlos. Bei
allen anderen steht «Kombination noch nicht implementiert»; die Auswahl wird gespeichert, hat
aber keine Eingabefelder. Die Stufen stehen im Kapitel «Funktionssequenzen» und im Berichtsblock
«Betriebsstufen / Ventilatorsequenz (inkl. Diagramm)».

#### Modul «WRG»

| Bezeichnung | Bedeutung | Einheit |
|-------------|-----------|---------|
| «Priorität» | «Vor Heizregister», «Nach Heizregister» oder «Parallel». Bestimmt mit einem Lufterhitzer den Satz zur Heizsequenz und die Reihenfolge im Regelkreis. | – |
| «Bypass-Umschaltpunkt» | Nur beim Plattenwärmetauscher. Aussentemperatur, über der die Bypassklappe ganz öffnet. Steht im Text nur mit «Bypass-Klappe vorhanden». Startwert 18. | °C |
| «Freigabe-Grenzwert» | Aussentemperatur, unter der die Wärmerückgewinnung freigegeben ist. Gilt mit «Freigabe nach Aussentemperatur». Startwert 18. | °C |
| «Frostgrenze» | Nur Anzeige. Zeigt den Wert «FOL min» aus dem Schema oder den Grund, weshalb keine Grenze gilt. | °C |
| «Sollwert Zuluft» | Nur sichtbar, solange die Anlage weder Lufterhitzer noch Luftkühler hat. Sollwert des Regelkreises «Zulufttemperatur». | °C |
| «Drehzahlregelung (stufenlose Leistungsanpassung)» | Ein: Der Text nennt die stufenlose Anpassung. Aus: Der Text nennt das Ein- und Ausschalten. | – |
| «Feuchterückgewinnung aktiv» | Nicht beim Kreislaufverbundsystem. Fügt den Satz zur Feuchterückgewinnung ein. | – |
| «Spülzone (Geruchsübertragungsschutz)» | Nur beim Rotationswärmetauscher. Fügt den Satz zur Spülzone ein. | – |
| «Bypass-Klappe vorhanden» | Nur beim Plattenwärmetauscher. Fügt den Satz zum Bypass ein; der Text nennt die Bypassklappe als Stellglied. | – |
| «Freigabe nach Aussentemperatur» | Aus: Der Text sagt, dass die Freigabe nicht von der Aussentemperatur abhängt. | – |

Der Editor zeigt nur die Angaben, die es bei der im Schema gewählten Bauart gibt: Eine Bypassklappe
hat der Plattenwärmetauscher, eine Spülzone der Rotationswärmetauscher; im Kreislaufverbundsystem geht
keine Feuchte über. Angaben einer anderen Bauart bleiben gespeichert, stehen aber nicht im Text.

#### Modul «Lufterhitzer»

| Bezeichnung | Bedeutung | Einheit |
|-------------|-----------|---------|
| «Medium» | Wasser, Elektrisch oder Dampf. Bestimmt Ventil oder Leistungssteller im Text. Ein Elektro-Lufterhitzer hat keinen Frostschutz. | – |
| «Zuluft-Sollwert» | Sollwert im Kapitel «Lufterhitzer» und im Regelkreis «Zulufttemperatur». Startwert 20. | °C |
| «Freigabe-Grenzwert» | Aussentemperatur, unter der der Lufterhitzer freigegeben ist. Gilt mit «Freigabe nach Aussentemperatur». Startwert 16. | °C |
| «Max. Vorlauftemperatur» | Nur bei Wasser. Startwert 80. | °C |
| «Froststrategie» | Schutzaktion: «Ventilator Aus», «Vorheizregister» oder «Umluft». Dieselbe Angabe wie «Strategie» im Editor «Sicherheit». | – |
| «Grenzwert» | Frostgrenzwert der Register. Startwert 5. Dieselbe Zahl wie im Editor «Sicherheit» und in der Detailkarte. | °C |
| «Kaskadenregelung (Raumtemperatur führt die Zulufttemperatur)» | Derselbe Schalter wie die Regelungsart «Kaskadenregelung (Raum/Zuluft)». | – |
| «WRG-Vorrang (WRG vor Heizregister nutzen)» | Stellt die «Priorität» der Wärmerückgewinnung. Ohne Wärmerückgewinnung ohne Wirkung. | – |
| «Freigabe nach Aussentemperatur» | Aus: Der Text sagt, dass die Freigabe nicht von der Aussentemperatur abhängt. | – |
| «Frostschutzüberwachung aktiv» | Derselbe Schalter wie «Frostschutz aktiv» im Editor «Sicherheit». | – |

#### Modul «Luftkühler»

| Bezeichnung | Bedeutung | Einheit |
|-------------|-----------|---------|
| «Medium» | Wasser oder DX. Bestimmt Kühlventil oder Kälteanforderung im Text. | – |
| «Zuluft-Sollwert» | Sollwert im Kapitel «Luftkühler». Startwert 18. | °C |
| «Umschaltpunkt» | Aussentemperatur, ab der das Kühlregister freigegeben ist. Startwert 22. | °C |
| «Min. Zulufttemperatur» | Untere Begrenzung der Zulufttemperatur. Startwert 14. | °C |
| «Min. Vorlauftemperatur» | Nur bei Wasser. Startwert 6. | °C |
| «Taupunktbegrenzung aktiv» | Fügt den Satz zur Taupunktbegrenzung ein und erzeugt den Begrenzer im Regelkreis. | – |
| «Grenzwert» | Grenzwert der Taupunktbegrenzung. Startwert 12. | °C |
| «Kaskadenregelung (Raumtemperatur führt die Zulufttemperatur)» | Derselbe Schalter wie die Regelungsart «Kaskadenregelung (Raum/Zuluft)». | – |
| «Freie Kühlung hat Vorrang (Aussenluft vor Kühlregister)» | Ein: Unter dem Umschaltpunkt wird mit Aussenluft gekühlt. | – |

#### Modul «Befeuchter»

| Bezeichnung | Bedeutung | Einheit |
|-------------|-----------|---------|
| «Medium» | Dampf, Spray oder Verdunstung. Bestimmt die Bezeichnung des Befeuchters im Text. | – |
| «Sollwert min.» | Untere Grenze des Feuchtebands. Der Befeuchter hält sie. Startwert 30. | % r.F. |
| «Sollwert max.» | Obere Grenze des Feuchtebands. Startwert 60. | % r.F. |
| «Max. Zuluftfeuchte» | Grenze der Maximalbegrenzung. Gilt mit «Taupunktüberwachung (Begrenzung bei Kondensatgefahr)». Startwert 80. | % r.F. |
| «Hygiene-Spülzyklus aktiv» | Fügt den Satz zum Spülen ein. | – |
| «Intervall» | Abstand der Spülungen. Startwert 24. | h |
| «Freigabe nur im Betrieb (Ventilator läuft)» | Fügt den Satz und die Verriegelung bei Ventilatorstillstand ein. | – |
| «Taupunktüberwachung (Begrenzung bei Kondensatgefahr)» | Fügt den Satz zur Maximalbegrenzung ein und erzeugt den Begrenzer im Regelkreis. | – |

#### Modul «Sicherheit»

| Bezeichnung | Bedeutung | Einheit |
|-------------|-----------|---------|
| «Frostschutz aktiv» | Frostschutz der wasserführenden Register. Voraussetzung ist das Häkchen «Frostschutz» im Schema. | – |
| «Grenzwert» | Frostgrenzwert. Startwert 5. | °C |
| «Strategie» | Schutzaktion: «Ventilator Aus», «Vorheizregister» oder «Umluft». | – |
| «Verzögerung» (Frostschutz) | Auslöseverzögerung. Startwert 30. | s |
| «Brandfallsteuerung aktiv» | Derselbe Schalter wie «Brandfallsteuerung» im Register «Konfiguration». | – |
| «Brandschutzklappen schliessen» | Der Text nennt das Schliessen der Klappen und die Überwachung der Rückmeldung. | – |
| «Ventilatoren stoppen» | Der Text nennt den Stopp der Ventilatoren. | – |
| «Verzögerung» (Brandfall) | 0 bedeutet sofort. Startwert 0. | s |
| «Freigabe-Logik» | «Zeitprogramm», «Externe Freigabe», «Kombiniert» oder «Manuell». Bestimmt den ersten Satz im Kapitel «Freigabe / Nachlauf» und den ersten Schritt der Einschalt-Sequenz. | – |
| «Nachlauf aktiv», «Nachlaufzeit» | Nachlauf der Ventilatoren nach dem Abschalten. Startwert 15. | min |
| «Vorlauf aktiv», «Vorlaufzeit» | Vorlauf vor dem Start der Ventilatoren. Startwert 5. | min |

### Sollwerte: wo welcher Wert steht

| Bezeichnung | Bedeutung | Einheit |
|-------------|-----------|---------|
| Zulufttemperatur Heizfall | Register «Sequenzen», Modul «Lufterhitzer», «Zuluft-Sollwert». Dieselbe Zahl steht in der Detailkarte «Lufterhitzer». | °C |
| Zulufttemperatur Kühlfall | Modul «Luftkühler», «Zuluft-Sollwert». Dieselbe Zahl steht in der Detailkarte «Luftkühler». | °C |
| Zulufttemperatur ohne Register | Modul «WRG», «Sollwert Zuluft». | °C |
| Feuchte | Modul «Befeuchter», «Sollwert min.» und «Sollwert max.». | % r.F. |
| Frostgrenzwert der Register | Modul «Lufterhitzer» oder «Sicherheit», «Grenzwert»; Detailkarte «Frostschutzsteuerung». Eine Zahl an drei Stellen. | °C |
| Frostgrenze der Wärmerückgewinnung | Im Schema, Feld «FOL min [°C]». Hier nur Anzeige. | °C |
| CO₂-Schwellen | Register «Konfiguration», Detailkarte «CO₂-Steuerung». | ppm |
| Stufengrenzen und Volumenströme der Stufen | Register «Sequenzen», Modul «Ventilator / Betriebsstufen». | ppm, m³/h |
| Sollwerte je Betriebsart | Im Schema, Dialog «Regelkreis-Sollwerte je Betriebsart». | je Regelkreis |
| Drucksollwert | Kein Feld. Der Regelkreis «Druckregelung Ventilator» hat keinen Startwert; der Wert wird bei der Inbetriebnahme festgelegt. | Pa |

### Betriebsarten, Betriebsstufen und Zeitprogramm

- **Betriebsstufen** sind die Stufen des Ventilators im Modul «Ventilator / Betriebsstufen». Das
  Programm legt vier Stufen an: 0–800, 800–1000, 1000–1200 und 1200–1500 ppm mit 25, 50, 75 und
  100 % des Volumenstroms der Anlage, für Zuluft und Abluft je für sich. Diese Startwerte folgen
  dem Volumenstrom, solange man keinen Volumenstrom einer Stufe und nicht die Anzahl der Stufen
  ändert; danach gelten die eigenen Werte. Namen und CO₂-Grenzen darf man ändern, ohne dass die
  Stufen aufhören zu folgen. Hat die Anlage noch keinen Volumenstrom, stehen 250, 500, 750 und
  1000 m³/h als Platzhalter. Ein älteres Projekt, das noch genau diese Platzhalter trägt,
  übernimmt beim Öffnen die Anteile seines Volumenstroms.
- **Betriebsarten** mit eigenem Sollwert sind «Komfort», «Reduziert» und «Nacht». Man trägt sie im
  Schema im Dialog «Regelkreis-Sollwerte je Betriebsart» ein. Ein leeres Feld bedeutet: Es gilt
  der Wert der Spalte «Standard».
- **Zeitprogramm**: v-calc erfasst keine Schaltzeiten. Man wählt nur die Art der Freigabe im
  Modul «Sicherheit» unter «Freigabe-Logik». Der Text nennt dann die Freigabe über ein
  Zeitprogramm; die Zeiten selbst werden an der Anlage eingestellt.

### Unterregister «Funktionsbeschrieb»

Der Funktionsbeschrieb ist ein Dokument aus nummerierten Kapiteln. Links steht unter «INHALT»
das Inhaltsverzeichnis, rechts der Text. Die Kapitel entstehen aus der Ausstattung der Anlage:
Es gibt nur Kapitel für das, was die Anlage hat. Nach jeder Änderung am Schema oder in den
Registern baut das Programm die Kapitel neu auf.

| Bezeichnung | Bedeutung | Einheit |
|-------------|-----------|---------|
| «Anlagenzweck» | Immer. Ein Satz mit dem Text aus dem Feld über dem Dokument (Platzhalter «Anlagenzweck, z.B. der Belüftung der Büroräume»). Ohne Eingabe steht ein allgemeiner Satz. | – |
| «Anlagenaufbau» | Liste der Bauteile aus dem Register «Komponenten», die für den Funktionsbeschrieb angekreuzt sind. | – |
| «Auslegungsdaten und Sollwerte» | Volumenströme, Rückwärmzahl und Gesamtdruckverluste aus der Berechnung, dazu die erfassten Sollwerte. | – |
| «Ventilatoren» | Mit Ventilator im Schema. | – |
| «Wärmerückgewinnung» | Mit eingeschalteter Wärmerückgewinnung im Schema. | – |
| «Lufterhitzer», «Luftkühler», «Befeuchter» | Mit dem jeweiligen Apparat im Schema. | – |
| «Frostschutz» | Mit Häkchen «Frostschutz» im Schema und einem Register, das einfrieren kann, oder einer Wärmerückgewinnung. | – |
| «Filterüberwachung» | Mit Filter im Schema. | – |
| «Brandfallsteuerung» | Mit «Brandfallsteuerung». | – |
| «CO₂-Regelung» | Mit «CO₂-Steuerung». | – |
| «Anwesenheitssteuerung» | Mit «Anwesenheitserkennung». | – |
| «Freigabe / Nachlauf» | Immer. | – |
| «Regelkreise» | Sobald mindestens ein Regelkreis besteht. | – |
| «Funktionssequenzen» | Ventilatorsequenz, Einschalt- und Ausschalt-Sequenz, bei Bedarf Frostschutz- und Brandfall-Sequenz. | – |
| «Mess-, Steuer- und Meldepunkte» | Zählung der aktiven I/O-Punkte und Liste der Messpunkte. | – |

Kapitel von Hand ändern:

1. Mit der Maus über das Kapitel fahren. Die Knöpfe erscheinen rechts neben dem Titel.
2. «✎ Bearbeiten» drücken, Titel und Text ändern, «Speichern» drücken. Das Kapitel trägt danach
   die Marke «Überschrieben» und folgt dem Schema nicht mehr.
3. «Zurücksetzen» verwirft die eigene Fassung und zeigt wieder den erzeugten Text.
4. «Ausblenden» nimmt ein Kapitel aus dem PDF. Im Programm bleibt es als ausgeblendet sichtbar;
   «Wieder aufnehmen» holt es zurück.

Ändert sich später der erzeugte Text eines überschriebenen Kapitels, erscheint ein Hinweis mit
zwei Knöpfen: «Manuelle Fassung behalten» und «Generierten Text übernehmen». Unter «Aktuellen
generierten Text anzeigen» lässt sich der neue Text vorher lesen.

Eigene Kapitel: «+ Eigenes Kapitel» fügt am Ende des Dokuments ein Kapitel mit der Marke
«Manuell» an und öffnet es zum Bearbeiten. Ein eigenes Kapitel entfernt man mit «🗑 Löschen».
«Kopieren» legt das ganze Dokument in die Zwischenablage.

KI-Funktionen (nur sichtbar, wenn ein eigener KI-Dienst eingerichtet ist):

- «Mit KI ausformulieren» formuliert alle Kapitel neu. Das Ergebnis wird kapitelweise als
  überschriebener Text übernommen und lässt sich je Kapitel zurücksetzen.
- «✨» am Kapitel formuliert nur dieses Kapitel neu.
- Das Feld «Zusätzliche Hinweise für die KI (optional)…» gibt Vorgaben mit.
- «Fragen zum Projekt» beantwortet Fragen anhand der Anlagedaten und des Dokuments. Die Antwort
  lässt sich mit «Als Kapitel übernehmen» als eigenes Kapitel anfügen.

### Unterregister «I/O-Liste»

Die Liste entsteht automatisch aus den Regelungsarten und den allgemeinen Funktionen. Die Spalte
«Herkunft» zeigt «Auto» (erzeugt), «Editiert» (erzeugt und von Hand angepasst) oder «Manuell»
(von Hand angefügt).

| Bezeichnung | Bedeutung | Einheit |
|-------------|-----------|---------|
| «Nr» | Laufnummer. | – |
| «I/O» | Signalart: DI, DO, AI oder AO. | – |
| «Tag» | Kurzzeichen des Punkts. Änderbar. | – |
| «Bezeichnung» | Klartext. Änderbar. | – |
| «Kategorie» | Zum Beispiel Sensor, Aktor, Freigabe oder Störung. | – |
| «Apparat» | Apparat, zu dem der Punkt gehört. Anlagenweite Punkte haben keinen. | – |
| «Einheit», «Bemerkung» | Änderbar. | – |

Bedienung:

1. Einen Punkt anpassen: in der Zeile «Tag», «Bezeichnung», «Einheit» oder «Bemerkung»
   überschreiben. Die Änderung bleibt erhalten, wenn die Liste neu erzeugt wird.
2. Einen Punkt ergänzen: «+ I/O-Punkt» drücken. Im Dialog «I/O-Punkt hinzufügen» «Tag:»
   (Pflicht), «Bezeichnung:», «Signaltyp:», «Kategorie:», «Apparat:», «Einheit:» und
   «Bemerkung:» ausfüllen und «Hinzufügen» drücken.
3. Einen Punkt weglassen: Rechtsklick auf die Zeile, «Deaktivieren». «Reaktivieren» holt ihn
   zurück. Das Häkchen «Deaktivierte» blendet deaktivierte Punkte ein oder aus.
4. Eigene Anpassungen verwerfen: Rechtsklick, «Übersteuerungen zurücksetzen».
5. Einen von Hand angefügten Punkt entfernen: Rechtsklick, «Löschen».
6. Liste eingrenzen: Suchfeld und Filter «Alle Typen».
7. «Excel…» speichert die Liste als Excel-Datei.

Zählung: Die Marken DI, DO, AI und AO sowie die Angabe «Gesamt:» zählen nur aktive Punkte.
Dieselben Zahlen stehen im Kopf des Bereichs und im Kapitel «Mess-, Steuer- und Meldepunkte». In
der Excel-Datei stehen deaktivierte Punkte durchgestrichen und zählen in der Summe nicht mit.

### Register «Komponenten»

Das Register listet die Bauteile der Anlage. Sie stammen aus dem Schema, aus dem Regelkonzept
(zum Beispiel Fühler und Volumenstromregler), aus dem Raumbuch (Auslässe) oder sind von Hand
angefügt. Die Spalte «Quelle» zeigt die Herkunft, die Spalte «Herkunft / Begründung» den Grund.

| Bezeichnung | Bedeutung | Einheit |
|-------------|-----------|---------|
| Spalte für den Funktionsbeschrieb | Angekreuzt: Das Bauteil steht im Kapitel «Anlagenaufbau». | – |
| «Wartung» | Angekreuzt: Das Bauteil steht in der Apparateliste des Wartungsdokuments. | – |
| «Status» | «Aktiv», «Deaktiviert» oder «Ausgeschlossen». Nur aktive Bauteile erscheinen in den Dokumenten. | – |
| «Wartungsintervall» | Vorschlag je Bauteilart mit der Marke «Auto». Nur Anzeige. | – |

Bedienung: Namen in das Feld «Neue Komponente…» schreiben und «+ Komponente hinzufügen» drücken.
«✕ Entfernen» löscht ein von Hand angefügtes Bauteil. «⊘ Deaktivieren» und «✕ Ausschliessen»
nehmen ein abgeleitetes Bauteil aus den Dokumenten, «Aktivieren» holt es zurück.

### Regelkreise und MSRL-Symbole im Schema

Die I/O-Punkte der Liste erscheinen als Symbole im Schema. Im Werkzeugregister «Darstellung»,
Gruppe «Ansicht», wählt man «Schema», «IO» oder «Schema + IO». Punkte, die baulich im Schrank
sitzen (zum Beispiel Freigabe, Störmeldung, Frequenzumrichter), werden im Schema nicht
gezeichnet; sie stehen in der I/O-Liste und im Bereich «Schaltschrank».

Die Symbole stehen dort, wo sie hingehören: am Apparat, Fühler auf dem Luftkanal ausserhalb des
Geräts. Der Fühler für den Kanaldruck sitzt im Kanal seines Ventilators, der Fühler für die
Luftqualität («Q») in der Abluft. Bei der Wärmerückgewinnung sitzt der Antrieb der Bypassklappe
oder des Rotors auf dem Tauscher und das Regelventil des Kreislaufverbundsystems am Zwischenkreis.
Der Druckwächter für den Vereisungsschutz greift links an der Fortluft und rechts an der Abluft ab;
der Fühler für «FOL min» sitzt in der Fortluft nach dem Gerät. Mehrere Fühler im selben Kanal stehen
vom Gerät weg in der Reihenfolge der I/O-Liste. Der «Frostschutzwächter Wasser» misst den Rücklauf
des Lufterhitzers, nicht die Luft. Er sitzt darum am Lufterhitzer: darunter, oder darüber neben dem
Ventilantrieb, wenn unter dem Erhitzer die Abluft liegt. Ohne Lufterhitzer mit Wasser oder Dampf
gibt es ihn nicht.

- Ein Symbol verschieben: mit der Maus ziehen. Rechtsklick, «Auto-Position» setzt es zurück.
  Druckwächter, die einen Apparat mit zwei Schenkeln überspannen, sind fest.
- Ein Symbol ändern: Doppelklick oder Rechtsklick, «Bearbeiten…». Der Dialog hat die Felder
  «Gerät:», «Name:», «IO-Typ:», «Platzierung:», «Signaltyp:» und «Einheit:».
- Ein Symbol löschen: Rechtsklick, «Löschen». Der zugehörige Punkt der I/O-Liste wird dabei
  deaktiviert, nicht entfernt.
- Ein Symbol von Hand anfügen: Rechtsklick auf einen Apparat, «IO hinzufügen». Ein so
  angefügtes Symbol ist nur Zeichnung. Es steht nicht in der I/O-Liste, zählt nicht mit und
  fehlt im Schaltschrank.

Das Häkchen «Regelkreise» blendet die Regelkreise ein: Fühler, Regler und Stellglied mit ihren
Signallinien. Sie sind aus den Sequenzen abgeleitet.

Die Regler stehen in einer Reihe über dem Gerät, möglichst über ihrem Stellglied. Das Dreieck im
Symbol ist der Eingang und zeigt zum Fühler, die flache Seite ist der Ausgang zum Stellglied.
Regler sind grün, Begrenzer rot. Die Signallinien laufen um Apparate und Symbole herum. Hat ein
Regelkreis keinen passenden Fühler in der I/O-Liste, fehlt die Linie am Eingang.

| Bezeichnung | Bedeutung | Einheit |
|-------------|-----------|---------|
| «Zulufttemperatur» | Mit Lufterhitzer, Luftkühler oder Wärmerückgewinnung. Die Reihenfolge der Stellglieder folgt der «Priorität» der Wärmerückgewinnung. | °C |
| «Zuluftfeuchte» | Mit Befeuchter. Sollwert ist «Sollwert min.». | % |
| «Volumenstrom / Lüftung» | Mit Ventilator und Stufenprogramm. | m³/h |
| «Druckregelung Ventilator» | Mit einer Regelungsart, die mit «Druckregelung» beginnt. Ohne Startwert. | Pa |
| «Frostschutz (überlagert)» | Begrenzer. Mit Frostschutz der Register. | °C |

Weitere Begrenzer entstehen für den Vereisungsschutz der Wärmerückgewinnung, die
Taupunktbegrenzung des Luftkühlers und die Maximalfeuchte des Befeuchters. Regler lassen sich mit
der Maus verschieben; die Linien laufen mit, und die Lage wird mit dem Projekt gespeichert.
Rechtsklick, «Auto-Position» setzt den Regler zurück. Ein Doppelklick auf einen Regler oder der
Knopf «Sollwerte…» öffnet den Dialog «Regelkreis-Sollwerte je Betriebsart» mit den Spalten
«Regelkreis», «Standard», «Komfort», «Reduziert» und «Nacht». Die eingetragenen Werte stehen im
Kapitel «Regelkreise».

### Ausgabe im PDF-Bericht

Im Dialog «Ausgabe (PDF)» stehen unter «Funktion & Regelung (MSRL)» drei Blöcke. Man kreuzt an,
welche in den Bericht kommen.

| Bezeichnung | Bedeutung | Einheit |
|-------------|-----------|---------|
| «Funktionsbeschrieb (inkl. Funktionssequenzen)» | Alle sichtbaren Kapitel mit den eigenen Fassungen. Ausgeblendete Kapitel fehlen. | – |
| «I/O-Liste» | Tabelle der Punkte im Querformat mit Summe, davor die Ventilatorsequenz. Deaktivierte Punkte fehlen. | – |
| «Betriebsstufen / Ventilatorsequenz (inkl. Diagramm)» | Die Stufen als Tabelle und Diagramm. | – |

### Hinweise

- Zwei Schalter für den Frostschutz: «Frostschutzsteuerung» im Register «Konfiguration» erzeugt
  die I/O-Punkte. Das Kapitel «Frostschutz» und der Begrenzer im Regelkreis hängen am Häkchen
  «Frostschutz» im Schema. Beide setzen, wenn die Anlage einen Frostschutz hat.
- «FOL min» gilt als Frostgrenze der Wärmerückgewinnung nur beim Plattenwärmetauscher mit gesetztem
  Häkchen «Frostschutz». Bei anderen Bauarten nennt der Text den Vereisungsschutz ohne Zahl.
- Ein überschriebenes Kapitel folgt dem Schema nicht mehr. Nach Änderungen an der Anlage die
  Kapitel mit der Marke «Überschrieben» prüfen.
- Die Volumenströme der Betriebsstufen sind Startwerte (25, 50, 75 und 100 % des Volumenstroms
  der Anlage) und kein Ergebnis der Berechnung.
- «CO₂-Grenzwert [ppm]» in der Karte «VAV (Variable Air Volume)» ist eine dritte Zahl neben
  Warn- und Alarmschwelle. Sie bleibt im Kapitel «Auslegungsdaten und Sollwerte» stehen, bis man
  das Feld leert.
- «Heizmedium» in der Detailkarte und «Medium» im Editor «Lufterhitzer» sind zwei getrennte
  Eingaben. Beide gleich ausfüllen, sonst widersprechen sich «Anlagenaufbau» und «Lufterhitzer».
- Im Register «Komponenten» gehen Änderungen an abgeleiteten Bauteilen (Status, Häkchen, Namen)
  verloren, sobald das Programm die Liste neu aufbaut, etwa nach einer Änderung am Schema. Von
  Hand angefügte Bauteile bleiben.
- Der Text ist ein Entwurf. Ob Grenzwerte, Zeiten und Schutzaktionen zur Anlage passen, prüft
  die Fachperson.

## 26 Schaltschrank

Der Bereich zeigt als Zeichnung, welche Signale zwischen dem Schaltschrank und den Apparaten
laufen. Er leitet sich vollständig aus der I/O-Liste ab und rechnet nichts. Man öffnet ihn über
die Seitenleiste «Anlage → Schaltschrank».

### Was gezeigt wird

Das Blatt «Anschlussübersicht» zeigt den Schrank und je einen Knoten für jeden
Apparat, der mindestens einen aktiven I/O-Punkt hat. Punkte ohne Apparat hängen am Sammelknoten
«Anlagenweit». Jeder Knoten zeigt die Zahl seiner Anschlüsse nach AI, AO, DI und DO. Die Linie
wird mit der Zahl der Signale dicker, Störmeldungen sind gestrichelt, und bei Ausgängen zeigt
der Pfeil zum Apparat. Das Schriftfeld nennt Anlage, Schrank, Standort, Datum und die Zahl der
Anschlüsse und Apparate. Deaktivierte I/O-Punkte fehlen.

### Vorgehen

1. Im Bereich «Funktion & Regelung» die Regelungsarten und Funktionen festlegen. Ohne I/O-Punkte
   bleibt das Blatt leer.
2. Seitenleiste «Anlage → Schaltschrank» öffnen.
3. In «SCHRANK» den Namen und in «STANDORT» den Aufstellort eintragen. Beide stehen im
   Schriftfeld.
4. Einen Knoten anklicken. Rechts unter «ANSCHLÜSSE» stehen seine Anschlüsse mit Tag, Signalart,
   «Befehl» (Ausgang) oder «Meldung» (Eingang), Bezeichnung und Kategorie.
5. Knoten bei Bedarf mit der Maus verschieben. «Layout zurücksetzen» verwirft alle
   Verschiebungen.

| Bezeichnung | Bedeutung | Einheit |
|-------------|-----------|---------|
| «AI», «AO», «DI», «DO» | Legende und Filter zugleich: Ein Klick blendet die Signalart ein oder aus. | – |
| «Schrankfunktionen» | Zeigt Funktionen, die baulich im Schrank sitzen: Freigabe, Störmeldung, Frequenzumrichter, Schaltuhr. | – |
| «Einzeladern» | Zeichnet jede Ader einzeln statt einer Bündellinie je Apparat. | – |
| «Tags» | Zeigt die Anschlussbezeichnungen an den Leitungen. | – |
| «Raster» | Zeigt das Raster auf dem Blatt. | – |
| «↻» | Leitet das Blatt neu aus der aktuellen I/O-Liste ab. | – |
| «+», «100%» | Vergrössern und Rücksetzen der Ansicht. Das Mausrad zoomt ebenfalls. | – |

### Ausgabe

Der Schaltschrank hat keinen eigenen Block im PDF-Bericht und keinen eigenen Export. Für die
Übergabe dienen die I/O-Liste im PDF-Bericht und die Excel-Datei aus dem Unterregister
«I/O-Liste».

### Hinweise

- Das Blatt ist eine Übersicht der Anschlüsse, kein Stromlaufplan und keine Auslegung des
  Schranks.
- Gespeichert werden der Name, der Standort, der Zustand von «Einzeladern» und die verschobenen
  Knoten. Filter, «Tags» und «Raster» gelten nur für die laufende Sitzung.
- Meldet das Blatt Anschlüsse, die auf ein gelöschtes Gerät zeigen, die I/O-Liste prüfen.
- Stimmt das Blatt nach einer Änderung an der I/O-Liste nicht, «↻» drücken.
- Im Schema von Hand angefügte IO-Symbole erscheinen hier nicht.

## 27 Wartungsdokument

Der Bereich stellt einen Wartungstext für die Anlage zusammen: Kopfangaben, allgemeine Hinweise
und je Apparat eine Liste von Wartungsarbeiten. Er rechnet nichts; die Arbeiten und Intervalle
sind eigene Richtwerte des Programms. Man öffnet ihn über die Seitenleiste
«Anlage → Wartungsdokument».

### Vorgehen

1. In den Projektdaten den Projektnamen eintragen. Ohne Projektnamen bleibt «▶ Dokument
   generieren» gesperrt.
2. Unter «A  Anlagenangaben» das «Wartungsintervall» prüfen und «Verantwortliche Stelle» sowie
   «Datum / Revisionsstand» eintragen.
3. Unter «B  Apparate-Auswahl» ankreuzen, welche Apparate ins Dokument kommen. Mindestens einer
   muss gewählt sein.
4. Einen Apparat anklicken und unter «C  Zusatzangaben (ausgewählter Apparat)» ergänzen.
5. «▶ Dokument generieren» drücken. Der Text erscheint unter «D  Vorschau Wartungsdokument».
6. «⧉ Text kopieren» legt den Text in die Zwischenablage.

### Kopfangaben

| Bezeichnung | Bedeutung | Einheit |
|-------------|-----------|---------|
| «Projektdaten (aus Info-Tab)» | Nur Anzeige: «Projektname», «Anlagennummer», «Anlagenbezeichnung», «Standort», «Gebäudebereich». Geändert werden sie in den Projektdaten und in der Anlageninfo. | – |
| «Wartungsintervall» | Zeigt den Vorschlag und die Marke «Automatisch» oder «Manuell». | – |
| «Manuell überschreiben» | Gibt die Auswahl frei: Monatlich, Quartalsweise, Halbjährlich oder Jährlich. | – |
| «↺ Auf Vorschlag zurücksetzen» | Setzt das Intervall wieder auf den Vorschlag. | – |
| «Verantwortliche Stelle» | Freier Text für den Kopf des Dokuments. | – |
| «Datum / Revisionsstand» | Freier Text. Vorbelegt mit dem heutigen Datum. | – |

Der Vorschlag ist das kürzeste Intervall unter den Bauteilen, die im Register «Komponenten»
aktiv und für die Wartung angekreuzt sind. Filter und Befeuchter zählen als halbjährlich,
Ventilator, Lufterhitzer, Luftkühler und weitere Bauteile als jährlich. Bauteile ohne Vorschlag
zählen nicht mit. Gibt es keinen Vorschlag, gilt jährlich.

### Apparateliste

Die Liste kommt automatisch aus dem Register «Komponenten» des Bereichs «Funktion & Regelung»:
alle aktiven Bauteile mit Häkchen in der Spalte «Wartung». Ist im Schema die Wärmerückgewinnung
aktiv, steht sie zuoberst, mit ihrer Bauart. Alle Apparate sind vorgewählt. «Alle auswählen» und
«Alle abwählen» setzen die Häkchen gesamthaft.

Die Wartungsarbeiten der Wärmerückgewinnung richten sich nach der Bauart: Bypassklappe beim
Plattenwärmetauscher, Antrieb und Lager beim Rotationswärmetauscher, Umwälzpumpe, Regelventil und
Kreislaufflüssigkeit beim Kreislaufverbundsystem.

«+ Apparat» fügt von Hand einen Eintrag «Neuer Apparat» mit allgemeinen Wartungsarbeiten an. In der
Liste heisst er so, wie man ihn unter «Bezeichnung» nennt. Trägt man einen «WRG-Typ» ein, gelten die
Arbeiten einer Wärmerückgewinnung. «Entfernen» löscht den gewählten, von Hand angefügten Eintrag;
Apparate der Anlage wählt man ab.

| Bezeichnung | Bedeutung | Einheit |
|-------------|-----------|---------|
| «Bezeichnung», «Einbauort», «Luftstrang / Medium» | Stehen im Abschnitt des Apparats. | – |
| «Filterklasse» | Nur bei Filtern. Ergänzt eine Wartungszeile. | – |
| «Antriebsart» | Nur bei Ventilatoren. Ergänzt eine Wartungszeile. | – |
| «WRG-Typ» | Nur bei der Wärmerückgewinnung und bei von Hand angefügten Apparaten. Bestimmt die Wartungsarbeiten. | – |
| «Heiz-/Kühlmedium» | Nur bei Lufterhitzer und Luftkühler. Ergänzt eine Wartungszeile. | – |
| «Brandschutzrelevant», «Hygienerelevant» | Ergänzen Sicherheitshinweise. | – |
| «Zugänglichkeit / Revisionsöffnung» | Steht als eigene Zeile im Abschnitt des Apparats. | – |

### Ausgabe

Der erzeugte Text hat vier Teile: Kopf mit den Anlagenangaben, allgemeine Sicherheits- und
Arbeitshinweise, je Apparat einen Abschnitt (Wartungsarbeiten, empfohlenes Intervall, Mess- und
Prüfpunkte, Sicherheitshinweise, Bemerkungen) und den Abschluss mit Freigabe. Mit
«⧉ Text kopieren» lässt er sich in ein anderes Programm übernehmen.

Im Dialog «Ausgabe (PDF)» gibt es unter «Betrieb & Dokumente» den Block «Wartungsdokument».
Er übernimmt die angekreuzten Apparate mit Bezeichnung, Einbauort, Luftstrang und Zugänglichkeit
sowie Wartungsintervall, verantwortliche Stelle und Datum aus diesem Bereich. «▶ Dokument
generieren» braucht es dafür nicht: Der Bericht nimmt den Stand beim Erstellen.

### Hinweise

- Gespeichert werden das von Hand gesetzte Wartungsintervall, die verantwortliche Stelle, das Datum,
  die Auswahl der Apparate, die Zusatzangaben und von Hand angefügte Apparate. Der erzeugte Text
  wird nicht gespeichert; man erzeugt ihn neu.
- Ändert sich das Schema oder das Regelkonzept, passt sich die Apparateliste an. Auswahl und
  Zusatzangaben bleiben beim Apparat. Verloren gehen sie nur, wenn man die ganze Apparatekette durch
  Assistent oder Vorlage ersetzt. Der erzeugte Text folgt nicht von selbst: nach Änderungen erneut
  «▶ Dokument generieren» drücken.
- «↺ Zurücksetzen» setzt Intervall, verantwortliche Stelle und Datum zurück, leert die Vorschau
  und wählt alle Apparate ab.
- Das Wartungsintervall im Kopf und das empfohlene Intervall je Apparat sind zwei getrennte
  Angaben. Das Intervall je Apparat ist ein fester Text je Apparateart.
- Die Wartungsarbeiten sind allgemeine Richtwerte. Massgebend sind die Unterlagen der
  eingebauten Geräte.

## 28 Inbetriebnahme

Der Bereich ist ein Messprotokoll: Je Messpunkt trägt man Sollwert, gemessenen Wert und
einregulierten Wert ein und beurteilt das Ergebnis. Man öffnet ihn über die Seitenleiste
«Anlage → Inbetriebnahme».

### Vorgehen

1. In den Projektdaten den Projektnamen eintragen. Ohne Projektnamen bleibt «▶ Protokoll
   generieren» gesperrt.
2. Unter «A  Projektangaben» «Auftrag-Nr.», «Prüfer / Monteur» und «Datum der Messung»
   eintragen.
3. Unter «B  Messpunkte – Soll / Ist / Einreguliert» mit «+ Messpunkt» für jede Messung eine
   Zeile anlegen. «− Entfernen» löscht die gewählte Zeile.
4. Je Zeile Bezeichnung, Ort und Einheit eintragen, dann «Soll», «Ist» und nach dem Einregulieren
   «Einreg.».
5. In der Spalte «Status» die Beurteilung wählen.
6. Offene Punkte unter «E  Restpunkte / Mängelliste (optional)» notieren.
7. «▶ Protokoll generieren» drücken. Der Text erscheint unter «D  Vorschau Messprotokoll».
8. «⧉ Protokoll kopieren» legt den Text in die Zwischenablage.

### Messpunkte

Messpunkte legt man von Hand an. Das Programm füllt die Tabelle nicht selbst und schlägt keine
Sollwerte vor. Das gilt auch für den Sollwert des Kanaldrucks einer druckgeregelten Anlage: Er
ist nirgends vorbelegt und wird bei der Inbetriebnahme festgelegt und eingetragen.

| Bezeichnung | Bedeutung | Einheit |
|-------------|-----------|---------|
| «Nr» | Laufnummer. | – |
| «Bezeichnung / Messpunkt» | Was gemessen wird. | – |
| «Ort» | Wo gemessen wird. | – |
| «Einheit» | Auswahl, unter anderem m³/h, l/s, Pa, °C, % und m/s. Eine neue Zeile beginnt mit m³/h. | – |
| «Soll» | Sollwert. Aus der Auslegung von Hand übertragen. | wie gewählt |
| «Ist» | Gemessener Wert vor dem Einregulieren. | wie gewählt |
| «Einreg.» | Wert nach dem Einregulieren. | wie gewählt |
| «Status» | Beurteilung, von Hand gewählt: offen, in Ordnung, Abweichung oder Mangel. | – |
| «Ergebnis» | Anzeige zum gewählten Status: «✓ OK», «⚠ Abweichung», «✗ Mangel» oder «–». | – |
| «Bemerkung» | Freier Text. | – |

Unter «Zusammenfassung» zählen drei Felder die Messpunkte mit dem Status in Ordnung, Abweichung
und Mangel.

### So wird die Abweichung berechnet

Das Programm beurteilt nicht selbst. Der Status ist eine Eingabe; es gibt keine Toleranz, gegen
die geprüft wird. Gerechnet wird nur im erzeugten Protokoll, und nur für Messpunkte mit dem
Status Abweichung oder Mangel:

- Abweichung = Messwert − Sollwert, für «Ist» und, wenn eingetragen, für «Einreg.».
- Bei Einheiten mit Verhältnis (zum Beispiel m³/h, Pa, m/s) steht die Abweichung in Prozent:
  (Messwert − Sollwert) / |Sollwert| · 100. Ist der Sollwert 0, steht die Differenz in der
  Einheit.
- Bei Temperatur, Prozentangaben und Schallpegeln steht die Differenz statt einer Prozentzahl:
  bei °C in K, bei % in %-Punkten, bei dB in dB.
- Dezimalpunkt und Dezimalkomma sind beide zulässig. Lässt sich ein Wert nicht als Zahl lesen,
  entfällt die Angabe.

### Ausgabe

Der erzeugte Text enthält die Projektangaben, die Tabelle der Messwerte, die Zusammenfassung, die
Abweichungen und Mängel mit den berechneten Abweichungen und die Restpunkte.

Im Dialog «Ausgabe (PDF)» gibt es unter «Betrieb & Dokumente» den Block «Inbetriebnahme /
Inbetriebnahmeprotokoll». Er enthält die Projektdaten, allgemeine und gerätespezifische
Prüfpunkte zum Ankreuzen, die Tabelle der Messwerte mit Status, einen Abschnitt für Mängel und
die Freigabe. Die berechnete Abweichung steht dort nicht. Ohne Messpunkte druckt der Block ein
leeres Formular; darin sind als Sollwert nur die Volumenströme und Gesamtdrücke der Auslegung
eingetragen.

### Hinweise

- Messpunkte, Projektangaben und Restpunkte werden mit dem Projekt gespeichert.
- «↺ Zurücksetzen» löscht alle Messpunkte und Angaben dieses Bereichs.
- Kein Status entsteht von selbst, auch nicht in Ordnung. Ein Messpunkt ohne gewählten Status gilt
  als offen und zählt in keinem der drei Felder der «Zusammenfassung».
- Eine Prozentabweichung erscheint nur für Messpunkte mit dem Status Abweichung oder Mangel.
- Welche Abweichung zulässig ist, legt die Fachperson fest. Das Programm kennt dafür keinen
  Grenzwert.

## 29 Thermische Behaglichkeit

Der Bereich rechnet für einen Sommer- und einen Winterfall, wie warm oder kühl Personen das
Raumklima empfinden (PMV, PPD) und wie stark Zugluft, Temperaturschichtung, Fussbodentemperatur
und Strahlungsasymmetrie stören (DR, PD). Bewertet wird nur gegen eigene Grenzwerte. Man öffnet
ihn über die Seitenleiste «Projekt → Thermische Behaglichkeit».

### Vorgehen

1. Bereich öffnen. Beim Öffnen wird mit den vorhandenen Eingaben gerechnet.
2. Unter «SOMMERFALL» und «WINTERFALL» die Eingaben der Gruppen «Globale Behaglichkeit» und
   «Lokale Unbehaglichkeit» anpassen.
3. Die Schaltfläche «Berechnen (F5)» anklicken.
4. Ergebnisse in «Ergebnisse – Sommer» und «Ergebnisse – Winter» ablesen. Unter jeder Tabelle
   fasst eine Zeile den Fall zusammen.
5. Für eine Bewertung eigene Grenzwerte hinterlegen: Menü «Daten → Eigene Vorgaben…», Gruppe
   «Thermische Behaglichkeit – eigene Grenzwerte», dann «Speichern».

### Eingaben

Beide Fälle haben dieselben Felder. Die Eingaben werden mit dem Projekt gespeichert.

| Bezeichnung | Bedeutung | Einheit |
|-------------|-----------|---------|
| «Lufttemperatur Ta» | Temperatur der Raumluft. | °C |
| «Strahlungstemperatur Tr» | Mittlere Strahlungstemperatur der Umgebung. | °C |
| «Luftgeschwindigkeit va» | Luftgeschwindigkeit an der Person. Ein negativer Wert zählt als 0. | m/s |
| «Teildampfdruck pv» | Wasserdampf-Teildruck der Raumluft. Die Feuchte wird als Druck eingegeben, nicht als relative Feuchte. | Pa |
| «Metabol. Aktivität M» | Gesamter Energieumsatz der Person. | W |
| «Mechanische Arbeit W» | Nach aussen abgegebene Arbeit. | W |
| «Körperoberfläche A» | Oberfläche des Körpers; muss grösser als 0 sein. | m² |
| «Bekleidungswiderstand R» | Wärmedurchlasswiderstand der Bekleidung. Ein negativer Wert zählt als 0. | m²K/W |
| «Temp. Kleidung tcl (berechnet)» | Oberflächentemperatur der Bekleidung. Ergebnis, keine Eingabe. | °C |
| «Hauttemperatur θp» | Hauttemperatur; geht nur in das Zugluftrisiko ein. | °C |
| «Lok. Lufttemperatur θa,l» | Lufttemperatur an der betrachteten Stelle. | °C |
| «Lok. Luftgeschw. va,l» | Luftgeschwindigkeit an der betrachteten Stelle. | m/s |
| «Turbulenzgrad Tu» | Schwankung der Luftgeschwindigkeit. | % |
| «ΔT Kopf/Knöchel» | Temperaturunterschied der Luft zwischen Kopf und Knöchel. | K |
| «Fussbodentemperatur θf» | Oberflächentemperatur des Fussbodens. | °C |
| «Strahlungsasymm. Decke Δθr» | Strahlungsasymmetrie durch die Decke. | K |
| «Strahlungsasymm. Wand Δθr» | Strahlungsasymmetrie durch eine Wand. | K |
| «Warme Decke», «Warme Wand» | Angehakt: Die Fläche ist warm. Nicht angehakt: Sie ist kühl. Für beide Fälle gilt je eine eigene Kurve. | – |

Die Startwerte eines neuen Projekts sind frei gewählt und an den eigenen Fall anzupassen: im
Sommerfall 26 °C, 0.15 m/s, 1200 Pa und 0.078 m²K/W, im Winterfall 20 °C, 0.10 m/s, 600 Pa und
0.155 m²K/W; in beiden Fällen 126 W Aktivität, keine mechanische Arbeit und 1.8 m²
Körperoberfläche. Die Feldhilfen nennen die Umrechnungen: 1 met = 58 W je m² Körperoberfläche,
1 clo = 0.155 m²K/W.

### Ergebnisse

Die Ergebnistabelle hat die Spalten «Kenngrösse», «Wert» und «Bewertung».

| Bezeichnung | Bedeutung | Einheit |
|-------------|-----------|---------|
| «PMV» | Mittleres Wärmeempfinden: 0 ist neutral, negativ ist kühl, positiv ist warm. Daneben steht das Empfinden in Worten. | – |
| «PPD» | Anteil der Personen, die mit dem Raumklima unzufrieden sind. | % |
| «DR (Zugluft)» | Anteil der Personen, die Zugluft stört. | % |
| «PD Temperaturgradient» | Unzufriedene wegen des Temperaturunterschieds zwischen Kopf und Knöchel. | % |
| «PD Fussboden» | Unzufriedene wegen der Fussbodentemperatur. | % |
| «PD Asymm. Decke/Boden» | Unzufriedene wegen der Strahlungsasymmetrie der Decke. | % |
| «PD Asymm. Wand» | Unzufriedene wegen der Strahlungsasymmetrie der Wand. | % |
| «Gesamt Sommer», «Gesamt Winter» | Gesamturteil des Falls gegen die eigenen Grenzwerte. | – |

Das Empfinden in Worten: «neutral» von −0.5 bis +0.5, «etwas kühl» und «etwas warm» bis ±1.5,
«kühl» und «warm» bis ±2.5, darüber «kalt» und «heiss».

### Bewertung gegen eigene Grenzwerte

Das Programm bringt keine Grenzwerte mit. In der Spalte «Bewertung» steht «✓ eingehalten»,
«✗ überschritten» oder, ohne Grenzwert, ein Strich. Über den Eingaben nennt eine Zeile die
Grenzwerte, die gerade gelten.

| Grenzwert im Dialog «Eigene Vorgaben» | Verglichen wird |
|---------------------------------------|-----------------|
| «Betrag des PMV höchstens» | der Betrag von «PMV» |
| «PPD (Anteil Unzufriedener) höchstens» | «PPD» |
| «Zugluftrisiko (DR) höchstens» | «DR (Zugluft)» |
| «Unzufriedene durch Temperaturgradient höchstens» | «PD Temperaturgradient» |
| «Unzufriedene durch Fussbodentemperatur höchstens» | «PD Fussboden» |
| «Unzufriedene durch Strahlungsasymmetrie höchstens» | «PD Asymm. Decke/Boden» und «PD Asymm. Wand» |

Jeder Grenzwert ist eine Obergrenze: Ein Wert bis und mit Grenzwert gilt als eingehalten. Ein
leeres Feld oder 0 heisst: kein Grenzwert. Das Gesamturteil ist überschritten, sobald eine
Kenngrösse ihren Grenzwert überschreitet. Die Zusammenfassung nennt dann die betroffenen
Kenngrössen; sonst nennt sie, wie viele Kenngrössen ohne Grenzwert geblieben sind.

### So rechnet v-calc

- Aktivität und mechanische Arbeit werden auf die Körperoberfläche bezogen.
- Der PMV folgt aus der Wärmebilanz des Menschen: Der inneren Wärmeerzeugung stehen die
  Wärmeabgabe über die Haut, durch Schwitzen, durch die Atmung sowie durch Strahlung und
  Konvektion an der Bekleidungsoberfläche gegenüber. Schwitzen zählt erst oberhalb von 1 met.
- Die Temperatur der Bekleidungsoberfläche ist keine Eingabe. Strahlung und Konvektion hängen
  von ihr ab und bestimmen sie zugleich. Das Programm löst diese Gleichung schrittweise durch
  Halbieren des Intervalls zwischen der tiefsten und der höchsten der drei Temperaturen Luft,
  Strahlung und Haut. Die Hauttemperatur dieser Bilanz folgt aus der Aktivität.
- Für die Konvektion gilt der grössere Wert aus freier und erzwungener Konvektion.
- Der PPD folgt aus dem PMV. Er ist bei PMV = 0 am kleinsten und höchstens 100 %.
- DR folgt aus dem Unterschied zwischen Haut- und lokaler Lufttemperatur, der lokalen
  Luftgeschwindigkeit und dem Turbulenzgrad. Eine Geschwindigkeit unter 0.05 m/s zählt als
  0.05 m/s; das Ergebnis liegt zwischen 0 und 100 %.
- Die PD-Werte folgen je aus einer Eingabe: Temperaturunterschied Kopf/Knöchel,
  Fussbodentemperatur, Strahlungsasymmetrie von Decke und Wand.

### Hinweise

- Die Ergebnisse folgen den Eingaben nicht von selbst. Nach jeder Änderung die Schaltfläche
  «Berechnen (F5)» anklicken.
- Ist ein Feld leer oder nicht lesbar oder die Körperoberfläche nicht grösser als 0, erscheint
  neben der Schaltfläche «Bitte alle Felder mit gültigen Zahlenwerten füllen.». Die bisherigen
  Ergebnisse bleiben dann stehen.
- Dezimalpunkt und Dezimalkomma sind beide zulässig.
- Die Grenzwerte gelten für alle Projekte auf diesem Rechner. Sie stehen nicht in der
  Projektdatei.
- Der Abschnitt «Referenz – PMV/PPD, DR, PD, Bewertung» am Fuss des Bereichs erklärt die
  Kenngrössen in Kürze.

## 30 WRG-Analyse

Der Bereich vergleicht mehrere Wärmerückgewinnungen für ein Paar von Luftzuständen: Welche
Zuluft ergibt sich, welchen Teil des Bedarfs deckt die WRG und was bleibt für das Register? Der
Vergleich hat eigene Eingaben und rechnet unabhängig von den Anlagen des Projekts. Man öffnet
ihn über die Seitenleiste «Projekt → WRG-Analyse».

### Vorgehen

1. In der Gruppe «Luftzustände» Aussenluft, Abluft, Höhe und Zieltemperatur eintragen.
2. In der Gruppe «WRG-Szenarien» je Szenario einen Namen, «εT =» und «εx =» eintragen. Das
   Häkchen links nimmt ein Szenario in den Vergleich auf.
3. Mit «+ Szenario hinzufügen» weitere Szenarien anlegen; der Knopf «Szenario entfernen» am
   Zeilenende löscht eines. Das letzte Szenario lässt sich nicht entfernen.
4. Der Vergleich rechnet bei jeder Eingabe neu; «Vergleich durchführen» löst ihn von Hand aus.
5. «Ohne WRG (Aussenluft unverändert)», «Szenario-Vergleich» und «Zusammenfassung» lesen.

### Eingaben

| Bezeichnung | Bedeutung | Einheit |
|-------------|-----------|---------|
| «Aussenluft (AUL):» | Temperatur und relative Feuchte der Aussenluft. Startwert 0 °C und 50 %. | °C, % |
| «Abluft (ABL):» | Temperatur und relative Feuchte der Abluft. Startwert 22 °C und 40 %. | °C, % |
| «Höhe:» | Höhe über Meer, mit der der Vergleich rechnet. Startwert 0. | m ü. M. |
| «Zieltemperatur der Zuluft:» | Temperatur, die die Zuluft erreichen soll; bei isothermer Lüftung die Raumtemperatur. Gegen sie wird die Bedarfsdeckung gerechnet. Startwert 20 °C. | °C |
| «εT =» | Rückwärmzahl des Szenarios. | % |
| «εx =» | Rückfeuchtzahl des Szenarios. Ein leeres Feld zählt als 0. | % |

Ein neues Projekt enthält die Szenarien «Sensibel 70%», «Sensibel 80%» und
«Enthalpie 80%/60%»; das dritte ist nicht angehakt. Ein neues Szenario startet mit 75 % und 0 %.
Weicht die Höhe aus den Projektdaten ab, steht neben dem Feld ein Hinweis und der Knopf
«Projekthöhe übernehmen». Die Eingaben werden mit dem Projekt gespeichert.

### Ergebnisse

Die Gruppe «Ohne WRG (Aussenluft unverändert)» zeigt den Vergleichsfall: «Temperatur:»,
«Relative Feuchte:» und «Absolute Feuchte:» der Aussenluft. Die Tabelle «Szenario-Vergleich»
hat je Szenario eine Zeile.

| Bezeichnung | Bedeutung | Einheit |
|-------------|-----------|---------|
| «T_ZUL [°C]» | Temperatur der Zuluft nach der WRG. | °C |
| «φ_ZUL [%]» | Relative Feuchte der Zuluft. | % |
| «x_ZUL [g/kg]» | Absolute Feuchte der Zuluft. | g/kg |
| «ΔT [K]» | Temperaturänderung der Aussenluft durch die WRG. | K |
| «Δh [kJ/kg]» | Änderung der Enthalpie der Aussenluft. | kJ/kg |
| «Δx [g/kg]» | Änderung der absoluten Feuchte der Aussenluft. | g/kg |
| «T_FOL [°C]» | Temperatur der Fortluft nach der WRG. | °C |
| «Bedarf gedeckt» | Anteil der Temperaturdifferenz zwischen Aussenluft und Zieltemperatur, den die WRG überbrückt; höchstens 100 %. | % |
| «Rest bis Ziel [K]» | Zieltemperatur minus «T_ZUL [°C]». Positiv: Das Register heizt nach. Negativ: Die Zuluft liegt über dem Ziel. | K |
| «Hinweis» | Kondensat und Frostgefahr im Übertrager. | – |

Die «Zusammenfassung» nennt für den Heiz- oder Kühlfall das Szenario mit der grössten
Bedarfsdeckung und was nachzuheizen bleibt. Bei gleicher Deckung entscheidet die Enthalpie.

### So rechnet v-calc

- Zulufttemperatur = Aussenlufttemperatur + εT × (Ablufttemperatur − Aussenlufttemperatur).
- Ohne εx behält die Zuluft die absolute Feuchte der Aussenluft. Mit εx nimmt sie den Anteil εx
  des Feuchteunterschieds zwischen Abluft und Aussenluft auf.
- Gerechnet wird trocken und mit gleichen Luftmengen auf beiden Seiten. Die Fortlufttemperatur
  folgt aus der Wärmebilanz.
- Liegt ein Zustand über der Sättigung, wird er auf die Sättigung begrenzt. Die überschüssige
  Feuchte erscheint als Kondensat im Hinweis. Ihre Wärme ist nicht bilanziert; die gerechnete
  Fortluft liegt damit eher zu kalt.
- Der Bedarf ist der Temperaturhub von der Aussenluft zur Zieltemperatur. Angerechnet wird die
  Erwärmung nur bis zur Zieltemperatur. Liegen Aussenluft und Ziel weniger als 0.05 K
  auseinander, besteht kein Bedarf und die Spalte bleibt ohne Zahl.
- Ein negativer Wert in «Bedarf gedeckt» heisst: Die WRG wirkt dem Bedarf entgegen und ist zu
  umgehen (Bypass).
- Fällt auf der Fortluftseite Kondensat an und liegt die Fortluft unter 0 °C, meldet der Hinweis
  «Vereisung des Übertragers möglich».

### Hinweise

- Ungültige Eingaben werden gemeldet, nicht stillschweigend korrigiert. Gerechnet wird zwischen
  −50 und 80 °C, mit 0 bis 100 % relativer Feuchte und zwischen −500 und 9000 m Höhe.
- εT und εx müssen zwischen 0 und 100 % liegen. Ein Szenario mit unbrauchbaren Werten wird
  nicht gerechnet; der Grund steht in der Zeile des Szenarios, zum Beispiel «εT fehlt oder ist
  nicht lesbar».
- Ist kein Szenario angehakt, steht in der Zusammenfassung «Kein Szenario angehakt.».
- Deckt ein Szenario den Bedarf ganz, nennt die Zusammenfassung, um wie viel die Zuluft
  ungeregelt über dem Ziel läge. Die Leistung der WRG ist dann zu begrenzen.
- Der Kasten «So ist die Tabelle zu lesen:» unter der Zusammenfassung fasst diese Regeln im
  Programm zusammen.

## 31 Prüfbericht

Der Prüfbericht sammelt Hinweise zu fehlenden und unplausiblen Eingaben des ganzen Projekts:
aus den Projektdaten, dem Raumbuch und allen Anlagen. Er rechnet nichts neu, sondern trägt
zusammen, was die Berechnung der einzelnen Bereiche bereits meldet. Man öffnet ihn über die
Seitenleiste «Projekt → Prüfbericht».

### Vorgehen

1. Bereich öffnen. Die Liste wird dabei neu aufgebaut.
2. Die Zähler «Fehler», «Warnungen» und «Hinweise» lesen.
3. Die Befunde durchgehen. Sie sind nach Quelle gruppiert: zuerst das Projekt, dann das
   Raumbuch, dann die Anlagen in der Reihenfolge ihrer Reiter. In jeder Gruppe stehen die
   schwersten Befunde zuoberst.
4. Einen Befund anklicken. Das Programm springt an die Stelle, an der er sich beheben lässt.
5. Nach der Korrektur zum Prüfbericht zurückkehren und «Aktualisieren» drücken.

Ohne Befunde steht in der Liste «Keine Befunde — alle Prüfungen bestanden.».

### Was geprüft wird

| Befund | Stufe | Bedeutung |
|--------|-------|-----------|
| «Schall-Grenzwert überschritten» | Fehler | Der Schalldruck im Referenzraum liegt über dem Grenzwert. |
| «Schall-Grenzwert knapp eingehalten» | Warnung | Der Schalldruck liegt weniger als 3 dB unter dem Grenzwert. |
| «Kondensationsrisiko: …» | Warnung | Die Berechnung meldet am genannten Apparat Kondensation. |
| «Wasserseite prüfen: …» | Warnung | Die Wassertemperaturen eines Registers passen nicht zur Luftseite. |
| «Volumenstrom-Fallback aktiv» | Warnung | Der Volumenstrom für Zuluft oder Abluft fehlt; die Anlage rechnet mit einem Ersatzwert. |
| «WRG: Rückwärmzahl fehlt» | Hinweis | Die WRG hat keine Rückwärmzahl. |
| «WRG: Rückwärmzahl nicht erreichbar» | Warnung | Die Rückwärmzahl ist mit den ungleichen Luftmengen nicht erreichbar. |
| «WRG mit ungleichen Luftmengen» | Hinweis | Die Rückwärmzahl muss für diese Luftmengen gelten. |
| «WRG-Frostschutz aktiv» | Hinweis | Der Frostschutz der WRG greift im Auslegungsfall. |
| «Umluft-Verdrahtung prüfen» | Warnung | Umluftklappe und Umluft-Abgriff sind nicht verbunden oder ein Partner fehlt; es wird keine Umluft beigemischt. |
| «Sollwert widersprüchlich» | Warnung | Ein Wert der Regelung ist an zwei Stellen verschieden eingetragen. |
| «Energiebewertung mit eigenen Werten» | Hinweis | Die energetische Bewertung rechnet mit eigenen statt übernommenen Werten. |
| «Luftbilanz nicht ausgeglichen» | Warnung | Zuluft und Abluft über alle Räume gehen nicht auf. |
| «Überström-Kette unausgeglichen» | Warnung | Austritte und Eintritte der Überströmluft sind verschieden gross. |
| «Luftraten für RLQ-Stufe fehlen» | Fehler | Räume sind nach RLQ-Stufe bemessen, ohne dass Luftraten hinterlegt sind; ihr Luftbedarf wird mit 0 gerechnet. |
| «Luftwechsel-Vorgabe ohne Raumvolumen» | Warnung | Die Vorgabe kann ohne Volumen nicht berücksichtigt werden. |
| «Raumvolumen passt nicht zur Fläche» | Hinweis | Volumen ÷ Fläche ergibt eine Raumhöhe unter 1.8 m oder über 20 m. |
| «Räume ohne Nutzung», «Räume ohne Fläche», «Räume ohne Personenbelegung» | Hinweis | Angaben im Raumbuch fehlen. |
| «Projektdaten unvollständig» | Hinweis | Sachbearbeiter oder Standort fehlen. |

Dazu kommen die Empfehlungen der Regelung einer Anlage, je nach Gewicht als Warnung oder als
Hinweis. Befunde zu Räumen nennen bis zu fünf Raumnamen und die Zahl der übrigen.

### Sprung zur Stelle

| Befund | Ziel |
|--------|------|
| Schall | Anlage, Bereich «Schall» |
| Regelung und Sollwerte | Anlage, Bereich «Funktion & Regelung» |
| Energiebewertung | Anlage, Bereich «Druckverlust» |
| übrige Befunde einer Anlage | Anlage, Bereich «Schema» |
| «Projektdaten unvollständig» | «Projektdaten» |
| Befunde des Raumbuchs | «Raumbuch» |

### Hinweise

- Die Marke «veraltet» neben dem Titel erscheint, sobald das Programm seit dem letzten Aufbau
  der Liste eine neue Meldung angezeigt hat. Sie ist ein Anstoss zum Aktualisieren, kein
  lückenloser Änderungsmelder: Nicht jede Eingabe löst eine Meldung aus. Im Zweifel
  «Aktualisieren» drücken.
- Die Karte «Befunde» im «Dashboard» zeigt dieselben Befunde, aber nur Fehler und Warnungen.
  Auch dort führt ein Klick zur Stelle. Ohne solche Befunde steht dort «✓ Keine Fehler oder
  Warnungen». Der Aufruf des Dashboards baut die Liste ebenfalls neu auf.
- Die Karte «Nächste Schritte» im Dashboard führt den Schritt «Keine offenen Fehler im
  Prüfbericht».
- Im PDF-Bericht erscheint der Prüfbericht mit dem Block «Prüfbericht (Plausibilitäts-Checks)»,
  mit Zeitpunkt der Prüfung, den drei Zählern und einer Tabelle aller Befunde.

## 32 Wirtschaftlichkeit

Der Bereich rechnet aus dem Energiebedarf aller Anlagen und eigenen Preisen die jährlichen
Stromkosten der Ventilatoren, die Einsparung durch die Wärmerückgewinnung, deren Amortisation
und die Kosten über einen Betrachtungszeitraum. Man öffnet ihn über die Seitenleiste
«Projekt → Wirtschaftlichkeit».

### Vorgehen

1. Je Anlage im Bereich «Druckverlust», Register «Energetische Bewertung», die Werte
   «Betriebsstunden [h/a]:» und «Heizgradtage [Kd/a]:» prüfen. Von dort stammen die
   Energiemengen.
2. «Projekt → Wirtschaftlichkeit» öffnen und in der Karte «Annahmen» die vier Werte eintragen.
   Ein Wert gilt, sobald man das Feld verlässt.
3. Die vier Kennzahlen und die Tabelle «Je Anlage» lesen.

### Eingaben

| Bezeichnung | Bedeutung | Einheit |
|-------------|-----------|---------|
| «Strompreis [CHF/kWh]» | Preis des Stroms für die Ventilatoren. Startwert 0.25. | CHF/kWh |
| «Wärmepreis [CHF/kWh]» | Preis der Wärme, die die WRG einspart. Startwert 0.12. | CHF/kWh |
| «Betrachtungszeitraum [Jahre]» | Zeitraum für die Kosten über die Jahre. Startwert 15. | Jahre |
| «WRG-Mehrinvestition [CHF]» | Mehrkosten der WRG für das ganze Projekt. Startwert 0. | CHF |

Die Startwerte sind frei gewählte Annahmen. Die Eingaben werden mit dem Projekt gespeichert.

### Ergebnisse

| Bezeichnung | Bedeutung | Einheit |
|-------------|-----------|---------|
| «Ventilator-Stromkosten» | Stromkosten aller Ventilatoren des Projekts. | CHF/a |
| «WRG-Einsparung» | Eingesparte Heizkosten. Darunter stehen der Strom für den Druckverlust der WRG und der Nettonutzen. | CHF/a |
| «Amortisation WRG» | Jahre, bis der Nettonutzen die Mehrinvestition deckt; ohne Ergebnis ein Strich. | Jahre |
| «Netto-LCC (Zeitraum)» | Kosten über den Betrachtungszeitraum. | CHF |

Die Tabelle «Je Anlage» zeigt für jede Anlage «Stromkosten/a», «WRG-Einsparung/a»,
«Strom Δp WRG/a» und «Netto-LCC».

### So rechnet v-calc

- Ventilator-Stromkosten = Ventilatorenergie × Strompreis.
- WRG-Einsparung = eingesparte Heizenergie × Wärmepreis.
- Der Druckverlust der WRG kostet Ventilatorstrom auf beiden Luftseiten. Diese Kosten sind in
  den Ventilator-Stromkosten enthalten.
- Nettonutzen der WRG = WRG-Einsparung − Stromkosten für den Druckverlust der WRG.
- Amortisation = WRG-Mehrinvestition ÷ Nettonutzen. Ohne Mehrinvestition oder ohne
  Nettonutzen gibt es keine Amortisation.
- Netto-LCC = (Stromkosten − WRG-Einsparung) × Jahre + WRG-Mehrinvestition. Teuerung und
  Verzinsung sind nicht berücksichtigt.
- Die Zeilen je Anlage rechnen ohne Mehrinvestition. Sie geht nur in die Summe des Projekts
  ein; die Amortisation gilt für das Projekt als Ganzes.
- Negative Eingaben zählen als 0.

### Hinweise

- Preise und Mehrinvestition sind eigene Annahmen. Das Programm bringt keine Preise mit.
- Die Übersicht rechnet beim Öffnen des Bereichs und bei jeder Eingabe. Sie nimmt die
  Energiemengen so, wie sie je Anlage zuletzt gerechnet wurden. Vor dem PDF-Bericht rechnet
  das Programm alle Anlagen neu.
- Ohne Anlage ist die Tabelle leer; Anlagen entstehen im Bereich «Anlagenaufteilung».
- Im PDF-Bericht erscheint die Übersicht mit dem Block «Wirtschaftlichkeit / LCC (projektweit)».

## 33 Vorblätter

Die Vorblätter sind die Textseiten vor dem Leistungsverzeichnis einer Ausschreibung: Titelblatt,
Vorbedingungen, Adressen, Grundlagen, Anlagenbeschriebe und Kostenzusammenstellung. Sie gelten
für das ganze Projekt. Das Programm liefert die Gliederung, die Texte schreibt man selbst. Man
öffnet den Bereich über die Seitenleiste «Projekt → Vorblätter».

### Vorgehen

1. Links ein Kapitel wählen. Rechts stehen seine Felder.
2. Felder ausfüllen. Felder mit der Marke «Vorschlag verfügbar» übernehmen ihren Wert aus den
   Projektdaten.
3. Soll ein eigener Text gelten, «Manuell überschreiben» anhaken und den Text eintragen.
   «↺ Auf automatischen Wert zurücksetzen» stellt den Vorschlag wieder her.
4. Mit «Im PDF-Export aufnehmen» je Kapitel festlegen, ob es gedruckt wird.
5. Die Struktur bei Bedarf mit «Anpassen» ändern (siehe unten).
6. Im Dialog «Ausgabe (PDF)» den Block «Vorblätter (Ausschreibung, projektweit)» anhaken.

### Kapitel

Der feste Kapitelsatz umfasst 16 Kapitel:

- «Titelblatt»
- Gruppe «Vorbedingungen für Ausschreibung» mit «Bedingungen des Fachingenieurs», «Angaben des
  Unternehmers», «Kommerzielle Bedingungen», «Leistungsabgrenzung Architekt / Ingenieur /
  Unternehmer», «Apparate», «Kanäle und Rohrleitungen», «Armaturen und Instrumente»,
  «Transport, Montage, Inbetriebsetzung», «Isolierungen» und «Ausführung»
- «Adressverzeichnis», «Grundlagen Lüftung», «Übersicht der Anlagen»
- «Anlage- / Funktionsbeschrieb»: ein Abschnitt je Anlage. Automatisch steht dort der
  Funktionsbeschrieb der Anlage; die Abschnitte folgen dem Bestand der Anlagen.
- «Kostenzusammenstellung»: wird aus den Anlagen erzeugt. Jede Anlage erhält einen Block mit
  ihrer Anlagen-Nr. aus der Anlageninfo als BKP-Nummer, festen Unterpositionen und einer
  Totalzeile, je mit leerem Betragsfeld. Eigener Text ist im Feld «Vorbemerkung» möglich.

In der Liste zeigt jedes Kapitel seinen Stand, zum Beispiel die Zahl der ausgefüllten Felder.
Die Marken «Eigenes», «Auto» und «Ausgeblendet» kennzeichnen eigene, automatisch erzeugte und
vom Druck ausgenommene Kapitel.

### Felder des Titelblatts

| Bezeichnung | Bedeutung | Einheit |
|-------------|-----------|---------|
| «Projekt / Bauvorhaben» | Vorschlag: Projektname. | – |
| «Angebotstitel» | Freier Text; vorbelegt. | – |
| «BKP / Gewerk» | Freier Text; vorbelegt. | – |
| «OBJEKT (Adresse)» | Vorschlag: Standort und PLZ aus den Projektdaten. | – |
| «BAUHERRSCHAFT», «ARCHITEKT» | Freier Text. | – |
| «FACHINGENIEUR Lüftung» | Vorschlag: Firma, Adresse, Telefon und E-Mail aus den Einstellungen. | – |
| «Sachbearbeiter» | Vorschlag aus den Projektdaten. | – |
| «Datum / Stand» | Vorschlag: Datum der letzten Revision mit Datum, sonst das heutige Datum. | – |

Alle übrigen Felder sind freie Textfelder.

### Struktur anpassen

Der Schalter «Anpassen» blendet die Werkzeuge für die Struktur ein:

- «+ Kapitel» fügt am Ende ein eigenes Kapitel an. Sein Titel lässt sich rechts ändern.
- «▲» und «▼» verschieben ein eigenes Kapitel (auch Alt+↑ und Alt+↓). Eigene Kapitel stehen
  immer nach den festen.
- «Entfernen» löscht ein eigenes Kapitel (auch Delete). Feste Kapitel lassen sich nur ausblenden.
- Je Feld: «Im PDF» nimmt das Feld in den Druck und in die Zählung auf; die Knöpfe daneben
  verschieben es oder entfernen ein eigenes Feld. Der Name eines eigenen Feldes lässt sich
  ändern.
- «+ Feld hinzufügen» ergänzt ein eigenes Feld.

### Vorlagen

Eine Vorlage hält Kapitel- und Feldstruktur samt Texten fest und gilt für alle Projekte auf dem
Rechner.

1. «Als Vorlage speichern…» wählen, unter «Name der Vorlage» einen Namen eintragen und
   «Speichern» drücken. Eine Vorlage gleichen Namens wird überschrieben.
2. In einem anderen Projekt «Vorlage anwenden…» wählen, unter «Vorlage wählen» eine Vorlage
   markieren und «Anwenden» drücken. Die Rückfrage bestätigen.
3. «Gewählte Vorlage löschen» entfernt eine Vorlage nach Rückfrage endgültig.

### Hinweise

- «Vorlage anwenden…» überschreibt alle Texte und die Feldeinstellungen der Vorblätter dieses
  Projekts. Die Abschnitte je Anlage gehören nicht zur Vorlage und bleiben unberührt.
- Manuell überschriebene Felder folgen den Projektdaten nicht mehr.
- Gedruckt werden nur aufgenommene Kapitel und darin nur aufgenommene, ausgefüllte Felder.
- Im PDF steht das Titelblatt auf einer eigenen Seite; danach folgen die Kapitel und am Schluss
  die Kostenzusammenstellung. Im kombinierten Bericht erscheinen die Vorblätter einmal, ganz
  vorn.
- Änderungen an den Vorblättern lassen sich nicht mit «Rückgängig» zurücknehmen.
- Die Vorlagen liegen in `%AppData%\v-calc\VorblattVorlagen\vorblatt_vorlagen.json`.

## 34 Ausschreibungstexte

Im Bereich stellt man je Anlage die Positionen des Leistungsverzeichnisses aus einem eigenen
Katalog zusammen. Das Programm leitet keine Position und keine Menge aus Schema oder
Materialauszug ab; alles wird von Hand zugewiesen. Man öffnet den Bereich über die Seitenleiste
«Anlage → Ausschreibungstexte».

### Vorgehen

1. «Katalog laden» drücken oder einen Begriff eintragen und «Suchen» drücken. Erst dann füllt
   sich die Liste «Katalogpositionen».
2. Fehlt eine Position: «Neu» drücken, im Dialog «Katalogposition bearbeiten» die Pflichtfelder
   ausfüllen und «Speichern» drücken.
3. Eine Katalogposition markieren und «Zur Anlage hinzufügen» drücken. Sie erscheint unter
   «Zugewiesene Ausschreibungspositionen».
4. Die zugewiesene Position markieren und darunter «Menge:», Texte und Kennzeichen anpassen.
5. Mit «Nach oben» und «Nach unten» die Reihenfolge festlegen.
6. Ausgeben: im Dialog «Ausgabe (PDF)» den Block «Ausschreibung» anhaken.

### Katalog

Der Katalog gilt für alle Projekte auf dem Rechner und ist am Anfang leer; das Programm liefert
keine Positionen mit. «Bearbeiten», «Duplizieren» und «Archivieren» wirken auf die markierte
Katalogposition. Archivierte Positionen zeigt die Liste nur mit «Archivierte Positionen
anzeigen». Die Suche durchsucht alle Textfelder ohne Rücksicht auf Gross- und Kleinschreibung.

| Bezeichnung | Bedeutung | Einheit |
|-------------|-----------|---------|
| «Positionsnummer *» | Nummer der Position. Eine doppelte Nummer löst nur einen Hinweis aus. | – |
| «BKP *» | BKP-Nummer. Sie bestimmt das Kapitel in der Ausgabe. | – |
| «Bezeichnung *» | Titel der Position. | – |
| «Ausschreibungstext *» | Langtext der Position. | – |
| «Einheit *» | Mengeneinheit. | – |
| «Standardmenge» | Menge, mit der die Position einer Anlage zugewiesen wird; leer heisst 1. | – |
| «Kapitel-Hinweis» | Freier Verweis. | – |
| «Mengenbezeichnung» | Text vor der Menge in der Ausgabe; leer heisst: die Einheit. | – |
| «Preisfelder anzeigen» | Druckt Spalten für Einheitspreis und Gesamtpreis. | – |
| «Platzhalter EP», «Platzhalter Total» | Text in den Preisfeldern; leer heisst: eine Punktlinie. | – |
| «Bemerkung für Ausgabe» | Wird unter dem Text der Position gedruckt. | – |
| «Interne Bemerkung» | Bleibt im Programm und wird nicht gedruckt. | – |
| «Tags (kommagetrennt)» | Suchbegriffe. | – |
| «Favorit», «Archiviert» | Kennzeichen in der Katalogliste. | – |

### Zugewiesene Positionen

Eine zugewiesene Position ist eine Kopie der Katalogposition. Spätere Änderungen im Katalog
ändern sie nicht, und Änderungen an ihr ändern den Katalog nicht. Die Tabelle zeigt «Aktiv»,
«Pos.», «BKP», «Bezeichnung», «Menge», «Einheit», «Optional» und «Bemerkung». Die Knöpfe
«Duplizieren», «Aktiv/Inaktiv» und «Entfernen» wirken auf die markierte Zeile. Gedruckt werden
nur aktive Positionen. Eine Position mit «Optional» erhält in der Ausgabe den Zusatz
«(Eventualposition)».

### BKP-Nummern und Kapiteltitel

Die Ausgabe fasst die Positionen nach ihrer BKP-Nummer zu Kapiteln zusammen. Die Titel dieser
Kapitel stehen unter Menü «Daten → Eigene Vorgaben…», Gruppe «Ausschreibung – Titel der
BKP-Kapitel», mit den Spalten «BKP-Nummer» und «Titel». Die Einträge sind ein Vorschlag des
Programms mit eigenen Kurztiteln. Man ändert sie in der Tabelle, ergänzt sie mit «＋ Titel»,
löscht sie mit «－ Titel» oder holt mit «Vorschlag wiederherstellen» den Vorschlag zurück. Die
Nummer einer Position muss genau der Nummer in der Tabelle entsprechen. Positionen ohne
BKP-Nummer stehen im Kapitel «Ohne BKP-Zuordnung».

### Ausgabe

Im PDF-Bericht trägt das Kapitel den Titel «Ausschreibung / Leistungsverzeichnis». Es enthält:

- einen Kopf mit Objekt, Anlage, Datum, Firma und Bearbeiter;
- je BKP-Kapitel die Positionen mit Nummer, Bezeichnung, Text, Bemerkung und einer Zeile mit
  Mengenbezeichnung, Einheit und Menge, auf Wunsch mit den beiden Preisfeldern;
- nach jedem Kapitel und am Schluss der Anlage eine Totalzeile mit leerem Betragsfeld;
- die «Kostenzusammenstellung» mit einer Zeile je Kapitel. Im kombinierten Bericht steht sie
  einmal am Schluss, für alle Anlagen gemeinsam.

Das Programm rechnet keine Preise. Alle Beträge sind leere Felder zum Ausfüllen. Der Knopf
«GAEB exportieren (X83)…» schreibt die aktiven Positionen der Anlage zusätzlich in eine
Austauschdatei mit der Endung `.x83`.

### Hinweise

- Felder mit Stern sind Pflichtfelder. Fehlt eines, meldet der Dialog, welches.
- Die BKP-Kapitel sind nach der Nummer sortiert, die Positionen darin nach der Reihenfolge in
  der Liste.
- Der Katalog liegt in `%AppData%\v-calc\TenderCatalog\tender_catalog.json`, nicht in der
  Projektdatei. Die zugewiesenen Positionen werden mit dem Projekt gespeichert.
- Für eine Anlage ohne aktive Positionen druckt der Bericht einen entsprechenden Vermerk.

## 35 Materialauszug

Der Materialauszug ist die Mengenliste einer Anlage. Ein Teil der Zeilen entsteht aus Schema,
Druckverlusttabelle und Leitungsnetz, ein Teil wird von Hand erfasst oder aus einer Datei
importiert. Man öffnet den Bereich über die Seitenleiste «Anlage → Materialauszug»; die
vollständige Liste liefert Menü «Datei → Materialauszug exportieren…» (Ctrl+Shift+M).

### Woher die Zeilen stammen

In der Exportdatei nennt die Spalte «Quelle» die Herkunft jeder Zeile.

| Quelle | Inhalt |
|--------|--------|
| Schema | Je Apparatetyp und Luftart eine Zeile mit der Stückzahl; die Namen der Apparate stehen in der Bemerkung. Dazu eine Zeile für die Wärmerückgewinnung, wenn die Anlage eine hat. |
| Druckverlusttabelle | Je Material und Dimension die Länge der Leitungen, in der Bemerkung ihre Oberfläche. Dazu die Zeile «Oberfläche Luftleitungen gesamt». |
| Leitungsnetz | Je Dimension und Luftseite die Länge mit Oberfläche, dazu Bögen, T-Stücke und Luftauslässe als Stückzahlen. |
| Manuell | Von Hand erfasste Positionen. |
| Import | Importierte Positionen, soweit sie akzeptiert sind. |

Der Bereich «Materialauszug» selbst zeigt und verwaltet nur die manuellen und die importierten
Positionen. Die drei abgeleiteten Quellen erscheinen erst in der Exportdatei.

### Manuelle Positionen

1. «Manuelle Position hinzufügen» drücken.
2. Im Dialog «Manuelle Materialposition hinzufügen» unter «Komponententyp:» die Art wählen. Je
   nach Art erscheinen unter «Komponentenspezifische Angaben» weitere Felder.
3. Unter «Grundinformationen» mindestens «Menge:» und entweder «Bezeichnung:» oder
   «Hersteller:» beziehungsweise «Typ:» ausfüllen.
4. Mit «OK» übernehmen. Die Position steht im Register «Manuelle Positionen» und lässt sich
   dort mit «Bearbeiten» und «Löschen» pflegen.

| Bezeichnung | Bedeutung | Einheit |
|-------------|-----------|---------|
| «Bezeichnung:» | Text der Position. Bleibt das Feld leer, bildet das Programm ihn aus Art, Typ oder Hersteller, Abmessung und Medium. | – |
| «Hersteller:», «Typ:», «Artikelnummer:» | Angaben zum Produkt; in der Exportdatei stehen sie in der Bemerkung. | – |
| «Menge:» | Menge; muss grösser als 0 sein. | Stk. |
| «Abmessung:» | Freier Text; wird in der Exportdatei an die Bezeichnung angehängt. | – |
| «Medium:» | Luftart. | – |
| «Einbauort:» | Raum oder Beschreibung. | – |
| «Volumenstrom:» | Nur bei einzelnen Arten. | m³/h |
| «Druckverlust:» | Nur bei einzelnen Arten. | Pa |
| «Schall:» | Nur bei einzelnen Arten. | dB(A) |
| «Feuerwiderstand:» | Freier Text; nur bei einzelnen Arten. | – |
| «Antrieb:», «Einbau:» | Auswahl oder freier Text; nur bei einzelnen Arten. | – |
| «Zusätzliche Bemerkungen» | Freier Text. | – |

Die komponentenspezifischen Angaben schreibt das Programm in die Bemerkung der Position.

### Import aus einer Datei

1. «CAD-Excel importieren» drücken und eine Excel-Datei (`.xlsx`) wählen.
2. Das Programm liest das erste Blatt. Die erste belegte Zeile gilt als Kopfzeile, jede weitere
   belegte Zeile wird eine Position.
3. Die Rückfrage nach dem Import bejahen oder später «Import-Review öffnen» drücken.
4. Im Dialog «Importierte Materialpositionen überprüfen» eine Zeile markieren und mit «Markierte
   akzeptieren» oder «Markierte ablehnen» entscheiden. «Alle Ausstehenden akzeptieren» und «Alle
   Ausstehenden ablehnen» entscheiden über alle offenen Zeilen.
5. Mit «Änderungen übernehmen» abschliessen; «Abbrechen» verwirft die Entscheide.

Erkannt werden Spalten, deren Überschrift genau so lautet: Bezeichnung, Menge, Einheit,
Abmessung (auch Dimension oder Durchmesser), Medium, Hersteller, Typ, Artikelnummer, Bemerkung,
Kategorie und Unterkategorie. Fehlt die Menge oder ist sie nicht lesbar, gilt 1. Die Kategorie
leitet das Programm aus Stichwörtern in Bezeichnung, Kategorie und Bemerkung ab.

Eine importierte Position ist zuerst offen (Anzeige «PendingReview»). Sie zählt erst, wenn sie
akzeptiert ist («Accepted»); abgelehnte («Rejected») bleiben in der Liste, zählen aber nicht.
Die Spalte «Mapping-Status» zeigt, wie vollständig eine Zeile zugeordnet werden konnte. Unter
«Details zur ausgewählten Position» stehen «CAD-Kategorie:», «Mapping-Hinweise:» und ein Feld
für «Überprüfungsnotizen:». Das Register «Autoritative Materialliste» zeigt, was gilt: alle
akzeptierten importierten und alle manuellen Positionen.

### Export nach Excel oder CSV

1. Die Anlage wählen, deren Auszug man braucht. Aus dem Reiter «Projekt» heraus enthält die
   Datei alle Anlagen.
2. Menü «Datei → Materialauszug exportieren…» wählen.
3. Dateityp und Namen festlegen: Excel (`.xlsx`) oder CSV (`.csv`). Die Datei wird nach dem
   Schreiben geöffnet.

Die Datei hat die Spalten «Pos.», «Kategorie», «Bezeichnung», «Menge», «Einheit», «Bemerkung»
und «Quelle». In der Excel-Datei erhält jede Anlage ein eigenes Blatt mit ihrem Namen. In der
CSV-Datei stehen die Anlagen untereinander, je mit einer Zeile «# Anlage: …» davor. Sortiert
wird nach Kategorie und Bezeichnung; Zahlen zählen dabei nach ihrem Wert, Ø 80 steht also vor
Ø 100.

### So rechnet v-calc

- Oberfläche einer Leitung = Umfang × Länge: beim Rohr π × Durchmesser × Länge, beim Kanal
  2 × (Breite + Höhe) × Länge. Ohne vollständige Dimension ist die Oberfläche 0.
- Aus der Druckverlusttabelle zählen Kanal- und Rohrzeilen mit einer Länge. Gerätezeilen sind
  keine Leitungen. Zeilen gleichen Materials und gleicher Dimension werden zusammengezählt.
- Formstücke stecken in der Druckverlusttabelle im Summenbeiwert und lassen sich daraus nicht
  zählen. Bögen und T-Stücke liefert nur das Leitungsnetz; dort zählt jeder Richtungswechsel
  als ein Bogen.
- Keine Doppelzählung: Liefert das Leitungsnetz die Leitungen einer Luftseite, zählen die von
  dort in die Druckverlusttabelle übernommenen Zeilen nicht noch einmal.
- Eine Luftseite, die es in der Anlagenart nicht gibt, liefert kein Material.
- Vor dem Export wird das Leitungsnetz neu ausgewertet.

### Hinweise

- Die Zeile «Oberfläche Luftleitungen gesamt» umfasst nur die Leitungen, die aus der
  Druckverlusttabelle gezählt werden, ohne Formstücke. Die Oberflächen der Leitungen aus dem
  Leitungsnetz stehen in deren Bemerkung und sind bei Bedarf dazuzuzählen.
- Leitungen des Leitungsnetzes ohne Dimension oder ohne Berechnung erscheinen mit ihrer Länge
  als eigene Zeilen.
- Der PDF-Bericht führt im Block «Materialauszug» nur die manuellen und die akzeptierten
  importierten Positionen. Die abgeleiteten Mengen stehen nur in der Excel- oder CSV-Datei.
- Mengen sind ein Aufmass ohne Preise.

## 36 Bericht und Export

Der Bericht fasst die Ergebnisse des Projekts in einem PDF zusammen. Man stellt ihn aus Blöcken
zusammen; Reihenfolge und Kapitelnummern legt das Programm fest. Dazu kommen Exporte nach Excel
und DXF.

![Seiten aus dem PDF-Bericht: Deckblatt, h-x-Diagramm, Druckverlust, I/O-Liste, Funktionsbeschrieb](bilder/pdf-bericht.png)

### Bericht zusammenstellen

1. Menü «Datei → Ausgabe / Report…» wählen (Ctrl+P). Der Dialog «Ausgabe (PDF)» erscheint. Im
   Dashboard führt unter «Schnellzugriff» der Knopf «Ausgabe…» zum selben Dialog.
2. In der Gruppe «Blöcke» die gewünschten Blöcke anhaken oder unter «Profil:» mit «Kurz»,
   «Normal» oder «Voll» eine Auswahl setzen.
3. In der Gruppe «Dokumentstruktur» die entstehende Gliederung prüfen.
4. In der Gruppe «Anlagen» den «Ausgabemodus» wählen und die Anlagen anhaken.
5. In der Gruppe «Ausgabe» das Ziel festlegen und «Inhaltsverzeichnis» nach Wunsch setzen.
6. Mit «Vorschau» prüfen, dann «PDF erstellen» drücken. Der Stand steht unter den Optionen.

### Blöcke

Die Blöcke sind im Dialog nach Themen gruppiert. Angehakt sind beim Öffnen die mit ✓ markierten.

| Gruppe | Blöcke |
|--------|--------|
| «Grundlagen» | «Projektübersicht» ✓, «Temperaturen», «Raumbuch» |
| «Berechnung» | «Schema (Snapshot)» ✓, «Apparatedaten (Schema)», «HX (T-x) (Snapshot)» ✓, «Druckverlust (Zuluft/Abluft)» ✓, «Druckverlauf», «Hydraulischer Abgleich», «Leitungsnetz (1-Strich, Teilstrecken + Stränge)», «Energetische Bewertung (SFP / WRG)» |
| «Schall» | «Schall (Oktavbänder + L_A Verlauf)» ✓ |
| «Funktion & Regelung (MSRL)» | «Funktionsbeschrieb (inkl. Funktionssequenzen)», «I/O-Liste», «Betriebsstufen / Ventilatorsequenz (inkl. Diagramm)» |
| «Betrieb & Dokumente» | «Wartungsdokument», «Inbetriebnahme / Inbetriebnahmeprotokoll» |
| «Ausschreibung» | «Vorblätter (Ausschreibung, projektweit)», «Ausschreibung», «Materialauszug» |
| «Nachweise / Formeln» | «Formel-Auszug – Druckverlust» ✓, «Formel-Auszug – Schall» ✓ |
| «Projekt (projektweit)» | «Prüfbericht (Plausibilitäts-Checks)», «Wirtschaftlichkeit / LCC (projektweit)» |

Die Profile setzen die Auswahl neu: «Kurz» wählt Projektübersicht, Schema, HX und Druckverlust
ohne Inhaltsverzeichnis. «Normal» ergänzt Apparatedaten, Druckverlauf und Schall und schaltet
das Inhaltsverzeichnis ein. «Voll» wählt alle Blöcke.

### Reihenfolge und Kapitelnummern

Die Reihenfolge im PDF ist fest und folgt nicht der Reihenfolge des Anhakens: Vorblätter,
Projektübersicht, Temperaturen, Raumbuch, Schema, Apparatedaten, HX, Druckverlust, Druckverlauf,
hydraulischer Abgleich, Leitungsnetz, Schall, energetische Bewertung, Funktionsbeschrieb,
I/O-Liste, Betriebsstufen, Wartungsdokument, Inbetriebnahme, Ausschreibung, Materialauszug,
Formel-Auszüge, Prüfbericht, Wirtschaftlichkeit.

Die gewählten Blöcke werden lückenlos von 1 an nummeriert. Im kombinierten Bericht stehen zuerst
die projektweiten Kapitel Vorblätter und Projektübersicht. Dann erhält jede Anlage ein Kapitel,
ihre Blöcke Unternummern, zum Beispiel 3.1 und 3.2; die Projektübersicht heisst dort
«Anlageninfo». Am Schluss folgen «Kostenzusammenstellung» (wenn der Block «Ausschreibung»
gewählt ist), «Prüfbericht (Projekt)» und «Wirtschaftlichkeit (Projekt)». Die Gruppe
«Dokumentstruktur» zeigt genau diese Gliederung und folgt jeder Änderung der Auswahl.

### Auswahl je Anlage

| Bezeichnung | Bedeutung | Einheit |
|-------------|-----------|---------|
| «Aktuelle Anlage» | Ein PDF für die gerade gewählte Anlage. Ist der Reiter «Projekt» offen, gilt die erste Anlage. | – |
| «Ausgewählte – kombiniertes PDF» | Ein PDF für alle angehakten Anlagen. | – |
| «Ausgewählte – separate PDFs» | Je angehakte Anlage eine eigene Datei im Zielordner. | – |
| «Aktuell», «Alle», «Keine» | Schnellauswahl der Anlagen. | – |
| «Zielpfad» | Datei für ein einzelnes PDF; der Knopf daneben öffnet die Dateiauswahl. Startwert ist der Desktop. | – |
| «Zielordner», «Dateiname (ohne .pdf)» | Nur bei separaten PDFs. Die Dateien heissen Dateiname_Anlage.pdf; bei nur einer Anlage Dateiname.pdf. | – |
| «Inhaltsverzeichnis» | Setzt ein Inhaltsverzeichnis mit Seitenzahlen hinter das Deckblatt. | – |

### Deckblatt und Revisionen

Das Deckblatt nennt Anlage, Erstelldatum und Standort, dazu Firma, Bearbeiter, Adresse, Telefon,
E-Mail und das Firmenlogo. Diese Angaben trägt man unter Menü «Datei → Einstellungen», Register
«Ausgabe», ein. Darunter steht der Block «Freigabe» mit zwei Unterschriftsfeldern: «Erstellt»
ist mit Bearbeiter und Datum vorbelegt, «Geprüft» bleibt frei.

Das Revisionsverzeichnis pflegt man in «Projektdaten», Gruppe «Revisionsverzeichnis»:
«Revision hinzufügen» legt eine Zeile mit «Rev.», «Datum», «Bearbeiter» und «Änderung» an,
«Revision löschen» entfernt die markierte. Sind Revisionen erfasst, erscheint die Tabelle auf
dem Deckblatt, darunter der aktuelle Stand; massgebend ist die letzte Zeile. Jede Seite trägt
eine Kopfzeile mit Projekt, Anlage und Datum und eine Fusszeile mit Firma, Programmversion,
Exportzeitpunkt und Seitenzahl.

### So entsteht das PDF

- Vor «PDF erstellen» und vor «Vorschau» rechnet das Programm alle Anlagen neu. Der Bericht
  druckt damit keine veralteten Werte von Anlagen, die gerade nicht geöffnet sind.
- Für die Blöcke Schema und HX nimmt das Programm Bilder vom Bildschirm auf. Es blendet dazu
  den Dialog kurz aus, wechselt in die betroffenen Bereiche und stellt danach die vorherige
  Ansicht wieder her.
- «Vorschau» schreibt ein vorläufiges PDF und öffnet es im PDF-Programm des Rechners.
- Breite Tabellen (Schall, I/O-Liste, Raumbuch) stehen im Querformat.
- Projektweite Blöcke erscheinen im kombinierten Bericht nur einmal.

### Weitere Exporte

- Menü «Datei → Excel exportieren…» (Ctrl+E) schreibt das Raumbuch als Excel- oder CSV-Datei.
  Sie enthält je Raum: Raum, Nutzung, Fläche, Personen, RLQ-Stufe, Raumvolumen,
  Luftwechsel-Vorgabe, Luftrate je Person und je Fläche, LH in dB(A), ΔT, gewählten Volumenstrom
  und Luftwechsel. Ergebnisse der Anlagen enthält sie nicht.
- Menü «Datei → Materialauszug exportieren…» schreibt den Materialauszug (siehe dort).
- Im Bereich «Schema» einer Anlage schreibt «DXF exportieren» das Schema als DXF-Datei für
  CAD-Programme: Luftwege, Apparate, Beschriftungen und Regelung auf getrennten Layern, dazu
  Rahmen und Schriftfeld mit Projekt, Anlage, Standort, Sachbearbeiter und Datum.
- Im Bereich «Funktion & Regelung», Register «Ausgabe», schreibt «Excel…» die I/O-Liste der
  Anlage. Deaktivierte Punkte stehen durchgestrichen in der Liste; die Summenzeile zählt nur
  die aktiven.

### Hinweise

- Ohne angehakten Block meldet der Dialog «Bitte mindestens einen Block auswählen.», ohne
  angehakte Anlage «Bitte mindestens eine Anlage auswählen.».
- Bei separaten PDFs zeigt die Vorschau nur die erste angehakte Anlage.
- Schlägt bei mehreren Anlagen eine fehl, nennt der Stand die betroffene Anlage und den Grund;
  die übrigen Dateien entstehen trotzdem.
- Im Inhaltsverzeichnis und in der Dokumentstruktur stehen die Namen der Blöcke aus dem Dialog.
  Die Kapitelüberschrift im PDF kann kürzer lauten; die Nummer ist dieselbe.
- Der Block «Funktionsbeschrieb (inkl. Funktionssequenzen)» druckt das Dokument aus «Funktion &
  Regelung». Dort ausgeblendete Kapitel fehlen im PDF.
- Der Block «Materialauszug» enthält nur manuelle und akzeptierte importierte Positionen.

## 37 Wenn etwas nicht stimmt

Zuerst in «Projekt → Prüfbericht» nachsehen: Der Bereich sammelt Hinweise zu fehlenden und
unplausiblen Eingaben des ganzen Projekts und nennt in den meisten Fällen die Ursache.

| Beobachtung | Ursache und Abhilfe |
|-------------|---------------------|
| Ein Raum hat keine Luftmenge. | Methode «Nach RLQ-Stufe», aber unter «Daten → Eigene Vorgaben…» sind keine Luftraten hinterlegt. Raten eintragen oder die Methode «Manuell» wählen. |
| Eine Eingabe springt auf den alten Wert zurück. | Der Wert ist unmöglich (zum Beispiel ein Wirkungsgrad von 0) und wurde nicht übernommen. |
| Es erscheint keine Bewertung («eingehalten», «überschritten»). | Für diese Grösse ist keine eigene Vorgabe hinterlegt. v-calc rechnet dann, bewertet aber nicht. |
| «Auto-Dim.» ist gesperrt, es gibt keine Warnung bei hoher Geschwindigkeit. | Unter «Daten → Eigene Vorgaben…» ist keine Stufe der Richtgeschwindigkeit hinterlegt. |
| Auf einem anderen Rechner rechnet dasselbe Projekt anders. | Die eigenen Vorgaben gelten je Rechner und stehen nicht in der Projektdatei. Die Datei `vorgaben.json` aus `%AppData%\v-calc` mitgeben. |
| Nach einem Programm-Update haben sich Zahlen verschoben. | Die Release-Notizen nennen die berichtigten Rechenwege. Ergebnisse neu prüfen. |
| Das h-x-Diagramm oder die 3D-Ansicht bleibt leer. | Es fehlt die «Microsoft Edge WebView2 Runtime». Sie lässt sich bei Microsoft kostenlos nachinstallieren. |
| Der Funktionsbeschrieb nennt einen Apparat nicht. | Beschrieben wird nur, was im Schema der Anlage vorhanden ist. |
| Die Umluft verändert die Zuluft nicht; an der Umluftklappe steht «KEINE UMLUFT (nicht verbunden)». | Umluftklappe und Umluft-Abgriff sind nicht als Paar verbunden (Projekt aus einer älteren Version). Im Schema neben dem orangen Hinweis «Paar verbinden» klicken. |
| Die Ventilatorwärme ist auffallend klein. | Sie folgt aus dem Gesamtdruck der Luftseite. Solange im Bereich «Druckverlust» das Kanalnetz fehlt, zählen nur die Apparate. |

Fehler im Programm bitte als Issue im Repository melden, mit der Programmversion aus
Menü «Hilfe → Über v-calc…» und wenn möglich einer kleinen Projektdatei ohne vertrauliche Daten
und ohne Normdaten.

## 38 Abkürzungen und Formelzeichen

| Zeichen | Bedeutung |
|---------|-----------|
| AUL, ZUL, ABL, FOL | Aussenluft, Zuluft, Abluft, Fortluft – die vier Luftseiten einer Anlage |
| UML | Umluft |
| WRG | Wärmerückgewinnung |
| KVS | Kreislaufverbundsystem (Bauart der Wärmerückgewinnung) |
| FOL min | tiefste zugelassene Fortlufttemperatur nach der Wärmerückgewinnung (Frostgrenze, wirkt beim Plattenwärmetauscher) |
| RLQ-Stufe | eigene Einteilung der Räume in vier Stufen der Raumluftqualität; die Luftraten je Stufe legt man selbst fest |
| MSRL | Mess-, Steuer-, Regel- und Leittechnik |
| DI, DO, AI, AO | digitaler Eingang, digitaler Ausgang, analoger Eingang, analoger Ausgang |
| IBN | Inbetriebnahme |
| BKP | Nummer, nach der die Positionen der Ausschreibung in Kapitel gegliedert sind; die Kapiteltitel legt man selbst fest |
| SFP | spezifische Ventilatorleistung: elektrische Leistung je Volumenstrom |
| PMV, PPD, DR | Kenngrössen der thermischen Behaglichkeit: mittleres Votum, Anteil Unzufriedener, Zugluftrisiko |
| V̇ | Volumenstrom [m³/h] |
| Δp | Druckverlust, Druckdifferenz [Pa] |
| ζ | Widerstandsbeiwert eines Formstücks [–] |
| ρ | Luftdichte [kg/m³] |
| T, φ | Temperatur [°C], relative Feuchte [%] |
| x | Feuchtegehalt der Luft [g/kg] |
| h | Enthalpie der feuchten Luft [kJ/kg] |
| Φ | Wärmestrom, Leistung [W] |
| Lw, Lp | Schallleistungspegel, Schalldruckpegel [dB] |
