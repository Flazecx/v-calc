# Mitwirken

Danke für das Interesse an v-calc.

## Ablauf

1. Für grössere Änderungen zuerst ein Issue eröffnen und die Idee kurz beschreiben.
2. Branch erstellen, Änderung umsetzen, Tests ergänzen.
3. Lokal prüfen: `dotnet build Lueftungstool.slnx` und
   `dotnet test Lueftungstool.Tests/Lueftungstool.Tests.csproj` müssen fehlerfrei laufen
   (Warnungen gelten als Fehler).
4. Pull Request nach der Vorlage in `.github/PULL_REQUEST_TEMPLATE.md` eröffnen.

## Regeln

- **Sprache:** Oberfläche, Fachbegriffe und Kommentare sind deutsch.
- **Keine Norminhalte, keine Normnamen und keine Herstellerdaten** einchecken
  (Tabellenwerte, Klassen und Grenzwerte aus Normen, Verweise auf einzelne Normen,
  Herstellerkataloge, fremde Symbolbibliotheken). Rechenverfahren der Physik sind
  frei. Nur eigene
  Richtwerte oder frei lizenzierte Daten mit Quellenangabe.
- **Keine fremden Inhalte ohne passende Lizenz.** Abhängigkeiten müssen mit der
  GPL-3.0 vereinbar sein (z. B. MIT, BSD, Apache-2.0).
- **Keine Zugangsdaten, Schlüssel oder Kundendaten** im Repository.
- Rechenlogik gehört in `Lueftungstool.Core` (ohne WPF-Abhängigkeit) und bekommt Tests.

## Lizenz der Beiträge

Mit einem Pull Request stellen Sie Ihren Beitrag unter die Lizenz des Projekts
(GPL-3.0-or-later) und bestätigen, dass Sie dazu berechtigt sind.
