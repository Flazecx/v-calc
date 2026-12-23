# 🔧 Hydraulische Schaltungen - Dokumentation

Willkommen zur umfassenden Dokumentation der hydraulischen Schaltungen für Lufterhitzer und Luftkühler im Lüftungstool.

## 📚 Verfügbare Dokumente

### 1. **SCHALTUNGSDIAGRAMME.md** (Hauptdokumentation)
Ausführliche textuelle Beschreibung aller 6 Schaltungstypen mit ASCII-Diagrammen:
- Detaillierte Schaltpläne
- Merkmale, Vorteile und Nachteile
- Geeignete Anwendungsfälle
- Temperaturwerte und Empfehlungen

**👉 Für Ingenieure und technisches Personal**

### 2. **SCHALTUNGSDIAGRAMME.html** (Interaktive Visualisierung)
Vollständig formatierte HTML-Seite mit:
- SVG-Schaltungsdiagramme für alle 6 Typen
- Lufterhitzer (6 Schaltungen)
- Luftkühler (6 Schaltungen)
- Vergleichstabelle
- Implementierungshinweise

**👉 Im Webbrowser anzeigen für beste Darstellung**

### 3. **SCHALTUNGEN_REFERENZKARTE.md** (Schnellreferenz)
Kompakte Übersichtsseite mit:
- Kurze Beschreibungen aller Schaltungen
- ASCII-Schnelldiagramme
- Vergleichstabelle
- Auswahl-Kriterien
- Häufige Fehler vermeiden

**👉 Zum Ausdrucken oder schnellen Nachschlagen**

### 4. **HydraulicCircuitModels.cs** (Technische Implementierung)
C#-Klassen für die Integration in die Anwendung:
- `HydraulicCircuitType`: Vollständige Datenstruktur
- `HydraulicCircuitFactory`: Alle 6 Schaltungstypen
- `HydraulicCircuitSelector`: Intelligente Auswahl basierend auf Anforderungen
- Temperaturwerte und Komponentenlisten

**👉 Für .NET/C# Integration**

### 5. **HydraulicCircuitViewModel.cs** (WPF Integration)
ViewModel für die WPF-Anwendung:
- Bindung an UI-Controls
- Automatische Empfehlungen
- Schaltungs-Auswahl und -Anzeige

**👉 Für WPF UI-Integration**

---

## 🎯 Schaltungsübersicht

### Alle 6 Schaltungstypen

| # | Name | Heizer | Kühler | Komplexität | Kosten | Regelung | Best für |
|---|------|--------|--------|-------------|--------|----------|----------|
| 1️⃣ | Drosselschaltung | ✓ | ✓ | ⭐ | € | Nein | Kleine Anlagen |
| 2️⃣ | 2-Weg-Einspritzschaltung | ✓ | ✓ | ⭐⭐ | €€ | Gut | Mittlere Anlagen |
| 3️⃣ | Beimischschaltung | ✓ | ✓ | ⭐⭐⭐ | €€ | Sehr gut | Großanlagen |
| 4️⃣ | Feste Vormischung | ✓ | ✓ | ⭐⭐ | €€ | OK | Standard |
| 5️⃣ | Umlenkschaltung | ✓ | ✓ | ⭐ | € | Nein | Konstante Last |
| 6️⃣ | 3-Weg-Einspritzschaltung | ✓ | ✓ | ⭐⭐⭐ | €€€ | Präzise | Premium |

---

## 🚀 Schnelleinstieg

### 1. Schaltung auswählen
- Öffne **SCHALTUNGEN_REFERENZKARTE.md** für Schnellvergleich
- Nutze Auswahl-Kriterien um richtige Schaltung zu finden

### 2. Detailinfos lesen
- Öffne **SCHALTUNGSDIAGRAMME.md** für technische Details
- Lese Vorteile, Nachteile und Anwendungsfälle

### 3. Visualisierung ansehen
- Öffne **SCHALTUNGSDIAGRAMME.html** im Webbrowser
- Sehe SVG-Diagramme mit VL, RL, Pumpe, Ventilen, Bypässen

### 4. Im Code verwenden
- Import `HydraulicCircuitModels.cs` in .NET-Projekt
- Nutze `HydraulicCircuitFactory.GetAllCircuitTypes()` für Schaltungsliste
- Verwende `HydraulicCircuitSelector.RecommendCircuit()` für Empfehlung

### 5. In WPF anzeigen
- Nutze `HydraulicCircuitViewModel.cs` in deinen Views
- Binde an ComboBox für Schaltungs-Auswahl
- Zeige Beschreibung, Vorteile und Visualisierung

---

## 💡 Typische Szenarien

### Szenario 1: Kleine Heizung, niedriges Budget
```
→ BESTE WAHL: Drosselschaltung (1)
✓ Preiswert
✓ Einfach zu installieren
✓ Für konstante Last geeignet
```

### Szenario 2: Mittlere Anlage mit variabler Last
```
→ BESTE WAHL: 2-Weg-Einspritzschaltung (2)
✓ Gutes Kosten-Nutzen-Verhältnis
✓ Thermische Regelung
✓ Energieeffizient
```

### Szenario 3: Große Anlage, hohe Komfortanforderungen
```
→ BESTE WAHL: Beimischschaltung (3)
✓ Präzise Temperaturregelung
✓ Stabil und komfortabel
✓ Variable Last-Anpassung
```

### Szenario 4: Premium-System mit DDC-Steuerung
```
→ BESTE WAHL: 3-Weg-Einspritzschaltung (6)
✓ Maximale Regelgenauigkeit
✓ Elektronisch steuerbar
✓ Höchste Flexibilität
```

---

## 🔌 Lufterhitzer (Heater) - Temperaturwerte

**Typische Bereiche (abhängig von Schaltung):**

| Schaltung | VL Min | VL Max | RL Min | RL Max | Safety Max |
|-----------|--------|--------|--------|--------|-----------|
| Drossel | 70°C | 90°C | 40°C | 60°C | 95°C |
| 2-Weg | 70°C | 85°C | 45°C | 60°C | 95°C |
| Beimischung | 70°C | 90°C | 45°C | 70°C | 95°C |
| Feste Vormischung | 70°C | 85°C | 50°C | 65°C | 95°C |
| Umlenkung | 70°C | 85°C | 55°C | 70°C | 95°C |
| 3-Weg | 70°C | 90°C | 40°C | 70°C | 95°C |

---

## ❄️ Luftkühler (Cooler) - Temperaturwerte

**Typische Bereiche (abhängig von Schaltung):**

| Schaltung | VL Min | VL Max | RL Min | RL Max | Safety Max | ⚠️ Taupunkt |
|-----------|--------|--------|--------|--------|-----------|---|
| Drossel | 5°C | 10°C | 10°C | 15°C | 15°C | >8°C |
| 2-Weg | 6°C | 10°C | 10°C | 14°C | 15°C | >8°C |
| Beimischung | 5°C | 10°C | 8°C | 14°C | 15°C | >8°C |
| Feste Vormischung | 6°C | 10°C | 10°C | 14°C | 15°C | >8°C |
| Umlenkung | 5°C | 10°C | 8°C | 12°C | 15°C | >8°C |
| 3-Weg | 5°C | 10°C | 8°C | 15°C | 15°C | >8°C |

**⚠️ Wichtig:** Bei Luftkühlern muss die RL-Temperatur ÜBER dem Taupunkt der Zuluft liegen, sonst entsteht Kondensat!

---

## 🛠️ Komponenten (Allgemein erforderlich)

### Sicherheit & Schutz
- ✓ **Absperrventile:** An jedem Apparat für Wartung
- ✓ **Druckregelventil:** 2.5-3 bar Systemschutz
- ✓ **Thermostat:** Übertemperaturschutz (max. 95°C für Heizer)
- ✓ **Rückschlagventil:** Nach Pumpe
- ✓ **Ausgleichsbehälter:** Für Volumenausgleich

### Verrohrung & Installation
- ✓ **Rohrisolation:** Polyurethan mindestens 10mm
- ✓ **Entlüftung:** An den höchsten Stellen
- ✓ **Entwässerung:** An den tiefsten Stellen
- ✓ **Strömungspfeile:** Auf Rohren markieren

### Regelung & Sensoren
- ✓ **Temperatursensoren:** PT100 oder Pt1000
- ✓ **Stellantriebe:** Pneumatisch oder elektrisch
- ✓ **Steuerung:** Thermostaten oder elektronisch
- ✓ **Feedback:** Von Out-Sensoren zum Ventil

---

## 📖 Technische Referenzen

### C#/.NET Integrations-Beispiel

```csharp
// Alle Schaltungen abrufen
var circuits = HydraulicCircuitFactory.GetAllCircuitTypes();

// Beste Schaltung für Ihre Anforderungen empfehlen
var recommended = HydraulicCircuitSelector.RecommendCircuit(
	isHeater: true,           // oder false für Kühler
	expectedLoad: 0.7,        // 0.0 = konstant, 1.0 = extrem variabel
	budgetScore: 0.5,         // 0.0 = sehr begrenzt, 1.0 = unbegrenzt
	needsPreciseControl: true,
	requiresElectronicControl: false
);

Console.WriteLine($"Empfohlen: {recommended.Name}");
Console.WriteLine($"Kosten: {new string('€', recommended.CostLevel)}");
Console.WriteLine($"Komplexität: {new string('⭐', recommended.Complexity)}");
```

### WPF Integration Beispiel

```xaml
<!-- In XAML -->
<ComboBox ItemsSource="{Binding AvailableCircuits}" 
		  SelectedItem="{Binding SelectedCircuit}"
		  DisplayMemberPath="Name"/>

<TextBlock Text="{Binding CircuitDescription}"/>

<Button Content="Empfehlung abrufen" 
		Command="{Binding GetRecommendedCircuitCommand}"/>
```

---

## ❓ Häufig gestellte Fragen

**Q: Welche Schaltung ist die beste?**
A: Es gibt keine "beste" - es hängt von Ihren Anforderungen ab:
- Kleines Budget → Drosselschaltung
- Gutes Kosten-Nutzen-Verhältnis → 2-Weg
- Maximum Komfort → Beimischung
- Maximum Flexibilität → 3-Weg

**Q: Kann ich später die Schaltung umstellen?**
A: Ja, aber mit Aufwand. Planung ist wichtig! 3-Weg-Ventile können auch einfacher eingebaut werden, wenn später hochgerüstet wird.

**Q: Was ist besser für Kühler - 2-Weg oder 3-Weg?**
A: Bei Kühlern ist die Kondensatbildung wichtig. 3-Weg gibt präzisere Kontrolle → weniger Kondensat-Risiko.

**Q: Brauche ich elektronische Steuerung?**
A: Thermische Steuerung (ohne Strom) funktioniert auch gut. Elektronische Steuerung ermöglicht aber bessere Integration mit DDC-Systemen.

**Q: Wie oft muss eine Anlage gewartet werden?**
A: Je simpler die Schaltung, desto weniger Wartung:
- Drossel/Umlenkung: Sehr wenig
- 2-Weg: Gelegentliche Ventil-Überprüfung
- 3-Weg/Beimischung: Regelmäßige Wartung

---

## 📞 Support & Weitere Infos

Für technische Fragen:
- Schaltungs-Designer: SCHALTUNGSDIAGRAMME.md
- WPF-Integration: HydraulicCircuitViewModel.cs
- API-Referenz: HydraulicCircuitModels.cs

---

**Stand: 2024 | Version 1.0**
**Entwickelt für: Lüftungstool | Hydraulische Systeme für Lufterhitzer & Luftkühler**
