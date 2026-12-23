# Hydraulische Schaltungen - Schnellreferenzkarte

## Lufterhitzer (LE) - Schaltungsübersicht

### 1️⃣ Drosselschaltung
```
VL → [Absperr] → [Radiator] → RL
					   ↓
				  [Bypass+Drossel]
					   ↓
					[Pumpe]
```
- ⭐ **Einfach, kostengünstig**
- ❌ Keine Temperaturregelung
- 💡 Für kleine Heizungen

### 2️⃣ Einspritzschaltung 2-Weg
```
VL → [Absperr] ─┬→ [Radiator] → RL
				│       ↑
				└→ [2-Weg-Ventil]
					 ↓
				   [Pump]
```
- ⭐⭐ **Mittlere Komplexität**
- ✓ Gute Temperaturregelung
- 💡 Für mittlere Anlagen

### 3️⃣ Beimischschaltung
```
VL → [Absperr] ─┬→ [kleine Pumpe] ─┐
				│                  ├→ [Radiator] → RL
				└→ [Bypass] ───────┘      ↑
									  [Pumpe]
```
- ⭐⭐⭐ **Komplex, hoher Komfort**
- ✓ Präzise Regelung
- 💡 Für große, komfortable Anlagen

### 4️⃣ Feste Vormischung
```
VL → [Absperr] ─┬→ [fester Bypass]
				│       ↓
				├→ [3-Weg-Ventil] → [Radiator] → RL
				│       ↑
				└──────→ [Pump]
```
- ⭐⭐ **Ausgewogen**
- ✓ Gutes Kosten-/Nutzen-Verhältnis
- 💡 Für Standard-Anlagen

### 5️⃣ Umlenkschaltung
```
VL → [Absperr] → [Umlenk-Ventil] ─┬→ [Radiator] → RL
						↓          │
				   [Bypass] ───────┘
						↓
					 [Pump]
```
- ⭐ **Sehr einfach**
- ❌ Statisch, keine Regelung
- 💡 Für konstante Lasten

### 6️⃣ Einspritzschaltung 3-Weg
```
VL → [Absperr] → [3-Weg-Ventil] ──┬→ [Radiator] → RL
					   ↓           │
				   [Bypass] ───────┘
					   ↓
					[Pump]
```
- ⭐⭐⭐ **Maximum Regelung**
- ✓✓ Sehr präzise, flexibel
- 💡 Für hohe Anforderungen

---

## Luftkühler (LK) - Schaltungsübersicht

*(Analog zu Lufterhitzer, mit Kühlwasser statt Heizwasser)*

### 1️⃣ Drosselschaltung
- VL 5-10°C, RL 10-15°C
- Einfach, kostengünstig
- ❌ Keine Regelung

### 2️⃣ Einspritzschaltung 2-Weg
- Mittlere Komplexität
- Gute Temperaturanpassung
- Für variable Kühllasten

### 3️⃣ Beimischschaltung
- Komplexe Schaltung
- Hohe Regelgenauigkeit
- Für anspruchsvolle Anwendungen

### 4️⃣ Feste Vormischung
- Standardlösung
- Gutes Gleichgewicht
- Wartungsfreundlich

### 5️⃣ Umlenkschaltung
- Einfach, kostengünstig
- Konstante Verhältnisse
- Keine aktive Regelung

### 6️⃣ Einspritzschaltung 3-Weg
- Maximale Flexibilität
- Präziseste Temperaturregelung
- Für höchste Anforderungen

---

## Vergleich: Schaltungen auf einen Blick

| Schaltung | Heizer | Kühler | Komplexität | Kosten | Regelung | Best für |
|-----------|--------|--------|-------------|--------|----------|----------|
| Drossel | ✓ | ✓ | ⭐ | € | Nein | Kleine Anlagen |
| 2-Weg | ✓ | ✓ | ⭐⭐ | €€ | Gut | Mittlere Anlagen |
| Beimischung | ✓ | ✓ | ⭐⭐⭐ | €€ | Sehr gut | Große Anlagen |
| Feste Vormisc. | ✓ | ✓ | ⭐⭐ | €€ | OK | Standard |
| Umlenkung | ✓ | ✓ | ⭐ | € | Nein | Konstante Last |
| 3-Weg | ✓ | ✓ | ⭐⭐⭐ | €€€ | Präzise | Premium |

---

## Legende Komponenten

### Ventile
- **Absperrventil:** Manueller Ein-/Ausschalter (Kugelhahn)
- **2-Weg-Ventil:** Mischt zwei Einlässe in einen Auslass
- **3-Weg-Ventil:** Verteilt einen Einlass in zwei Auslässe (oder umgekehrt)
- **Drosselventil:** Begrenzt den Durchfluss
- **Druckregler:** Hält konstanten Druck

### Komponenten
- **Pumpe (P):** Umwälzpumpe für den Durchfluss
- **Radiator:** Wärmequelle/-senke (Heizer oder Cooler)
- **Bypass:** Rückleitung zum Schutz bei niedrigem Durchfluss
- **VL:** Vorlauf (Zuführung zum Apparat)
- **RL:** Rücklauf (Rückführung vom Apparat)

---

## Temperaturwerte (Richtwerte)

### Lufterhitzer
- **Vorlauf (VL):** 70-90°C (abhängig von Wärmebedarf)
- **Rücklauf (RL):** 40-60°C
- **Mischtemperatur:** 45-70°C (je nach Schaltung)
- **Schutztemperatur:** max. 100°C (meist auf 95°C begrenzt)

### Luftkühler
- **Vorlauf (VL):** 5-10°C (sehr kalt!)
- **Rücklauf (RL):** 10-15°C
- **Mischtemperatur:** 8-12°C (je nach Schaltung)
- **⚠️ Taupunkt:** RL-Temp > Taupunkt der Luft (meist ~8-10°C), sonst Kondensat!

---

## Auswahl-Kriterien

### Wähle **Drosselschaltung** wenn:
- ✓ Budget ist sehr begrenzt
- ✓ Konstante Anlage (keine Regelung nötig)
- ✓ Kleinere Heizung/Kühlung
- ❌ Aber: Energieverschwendung bei Teillast!

### Wähle **2-Weg-Einspritzschaltung** wenn:
- ✓ Gutes Kosten-Nutzen-Verhältnis
- ✓ Variable Lasten, aber nicht extrem
- ✓ Mittlere Anlagen
- ✓ Thermische Regelung ausreichend

### Wähle **Beimischschaltung** wenn:
- ✓ Große Anlagen mit hohem Komfortanspruch
- ✓ Variable Lasten
- ✓ Budget vorhanden
- ✓ Beste Temperaturstabilität

### Wähle **Feste Vormischung** wenn:
- ✓ Standard-Anforderungen
- ✓ Predefined Mischverhältnis ist optimal
- ✓ Gutes Kosten-Nutzen-Verhältnis
- ✓ Wartungsarm

### Wähle **Umlenkschaltung** wenn:
- ✓ Kostenminimierung (mit Regelung)
- ✓ Konstante Lasten
- ✓ Altanlagen (Retrofit)
- ❌ Aber: Wenig Flexibilität

### Wähle **3-Weg-Einspritzschaltung** wenn:
- ✓ Premium-Anforderungen
- ✓ Elektronische Steuerung geplant
- ✓ Maximale Flexibilität
- ✓ Hohe Regelgenauigkeit erforderlich

---

## System-Anforderungen (Alle Schaltungen)

### Sicherheit & Schutz
- [ ] **Absperrventile:** An jedem Apparat
- [ ] **Druckregelventil:** 2.5-3 bar
- [ ] **Thermostat:** Übertemperaturschutz (max. 95°C für Heizer)
- [ ] **Rückschlagventil:** Nach Pumpe
- [ ] **Ausgleichsbehälter:** Für Volumenausgleich

### Verrohrung
- [ ] **Rohre isoliert:** Polyurethan mindestens 10mm
- [ ] **Entlüftung:** An den höchsten Stellen
- [ ] **Entwässerung:** An den tiefsten Stellen
- [ ] **Strömungsrichtung:** Pfeile markieren

### Regelung
- [ ] **Temperatursensoren:** PT100 oder Pt1000
- [ ] **Stellantriebe:** Pneumatisch oder elektrisch
- [ ] **Steuerung:** Thermostaten oder elektronisch
- [ ] **Feedback:** Von Out-Sensoren zum Ventil

---

## Häufige Fehler vermeiden

❌ **NICHT:**
- Bypass ohne Druckregler
- Heizer ohne Übertemperaturschutz
- Kühler ohne Kondensatschutz (RL > Taupunkt!)
- Zu wenig/viel Durchfluss (siehe Herstellerangaben)
- Ungeregeltes 3-Weg-Ventil
- Keine Entlüftung

✅ **SONDERN:**
- Druckregler + Bypass = robustes System
- Thermostat + Übertemperatursicherung
- Temperaturkontrolle für Kondensatbildung
- Pumpe richtig dimensionieren
- Ventile mit Steuerung kombinieren
- System entlüften & spülen

---

**Version 1.0 | Für Lufterhitzer & Luftkühler | Stand: 2024**
