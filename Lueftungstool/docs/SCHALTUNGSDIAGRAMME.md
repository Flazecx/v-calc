# Hydraulische Schaltungsdiagramme - Lufterhitzer und Luftkühler

Übersicht der verschiedenen Schaltungstypen mit Zuleitungen (VL/RL), Pumpe, Ventilen und Bypässen.

---

## Lufterhitzer (LE)

### 1. Drosselschaltung

```
	 Heizwasser
		VL
		│
		├─── Absperrventil ───┐
		│                      │
		│                      ▼ Thermostatic Valve
		│              ┌────────────┐
		│              │  Radiator  │
		│              │ (Heater)   │
		│              └────────────┘
		│                      │
		│                      │ Bypass
		│              ┌───────┴─────┐
		│              │             │
		│              └─── Drosselschieber
		│                      │
		│                      │ RL
		│                      ▼
		└─────┬─────────────────┘
			  │
			Pumpe
			  │
			  ▼
		  Rücklauf RL
```

**Merkmale:**
- Einfache, kostengünstige Schaltung
- Drosselventil begrenzt Durchfluss
- Bypass für konstanten Systemdruck
- Keine genaue Temperaturregelung möglich
- **Geeignet für:** Kleinere Anlagen ohne Temperaturregelung

---

### 2. Einspritzschaltung mit 2-Weg-Ventil

```
	 Heizwasser
		VL
		│
		├─── Absperrventil ───┬────────────┐
		│                     │            │
		│                     │            ▼
		│                     │    ┌─── Bypass ─┐
		│                     │    │            │
		│                     ▼    │            │
		│              ┌──────────┴─┐          │
		│              │ 2-Weg-    │          │
		│              │ Ventil    │          │
		│              └──────────┬─┘          │
		│                     │    │            │
		│                     │    └─── Rücklauf
		│                     ▼
		│              ┌────────────┐
		│              │  Radiator  │
		│              │ (Heater)   │
		│              └────────────┘
		│                      │
		│                      │ RL
		│                      ▼
		└─────┬─────────────────┘
			  │
			Pumpe
			  │
			  ▼
		  Rücklauf RL
```

**Merkmale:**
- 2-Weg-Ventil mischt Vorlauf + Rücklauf
- Präzise Temperaturregelung
- Proportional arbeitendes Ventil
- Bypass reguliert Mischung
- **Geeignet für:** Mittlere Anlagen mit Temperaturregelung

---

### 3. Beimischschaltung

```
	 Heizwasser
		VL
		│
		├─── Absperrventil ───┬────────────────┐
		│                     │                │
		│                     ▼                │
		│               pumpe (klein)          │
		│                     │                │
		│        Bypass ──────┴─────┐          │
		│        │                  │          │
		│        │            ┌─────┴───┐     │
		│        │            │         │     │
		│        ▼            ▼         │     │
		│     ┌──────────────────────┐ │     │
		│     │    Mischpunkt        │ │     │
		│     │                      │ │     │
		│     └──────────────────────┘ │     │
		│              │                │     │
		│              ▼                ▼     │
		│     ┌────────────────────────────┐ │
		│     │       Radiator             │ │
		│     │      (Heater)              │ │
		│     └────────────────────────────┘ │
		│              │                      │
		│              │ RL                   │
		└──────┬────────┘                     │
			   │                              │
			 Pumpe (groß)                    │
			   │                              │
			   └──────────────────────────────┘
```

**Merkmale:**
- 3-Weg-Ventil mischt Vorlauf mit Rücklauf
- Thermische Regelung der Mischtemperatur
- Guter Komfort, stabile Temperatur
- Variante mit Durchflussregelung
- **Geeignet für:** Größere, komfortable Anlagen

---

### 4. Beimischschaltung mit fester Vormischung

```
	 Heizwasser
		VL
		│
		├─── Absperrventil ────────┐
		│                          │
		│                    Bypass (fest)
		│                    ┌──────┤
		│                    │      │
		│                    ▼      │
		│              ┌──────────┐ │
		│              │ Feste    │ │
		│              │Mischung  │ │
		│              └──────────┘ │
		│                    │       │
		│                    │ Rücklauf
		│                    ▼ (teil)
		│     ┌──────────────────────┐
		│     │   3-Weg-Ventil       │
		│     │  (Thermisch)         │
		│     └──────────────────────┘
		│              │
		│              ▼
		│     ┌────────────────┐
		│     │  Radiator      │
		│     │ (Heater)       │
		│     └────────────────┘
		│              │ RL
		└──────┬───────┘
			   │
			 Pumpe
			   │
			   ▼
		   Rücklauf RL
```

**Merkmale:**
- Feste Voreinstellung des Mischverhältnisses
- 3-Weg-Ventil mit thermischer Regelung
- Einfacher als freie Beimischung
- Gute Kosteneffizienz
- **Geeignet für:** Standardanlagen mit konstanter Charakteristik

---

### 5. Umlenkschaltung

```
	 Heizwasser
		VL
		│
		├─── Absperrventil ────┬────────┐
		│                      │        │
		│                      │   Bypass
		│                      │    │
		│                      ▼    │
		│              ┌──────────┐ │
		│              │ Umlenk-  │ │
		│              │ Ventil   │ │
		│              │ (2/3)    │ │
		│              └──────────┘ │
		│                      │     │
		│                      │ Rücklauf
		│                      │ (1/3)
		│                      │
		│     ┌────────────────┴──┐
		│     │                   ▼
		│     │  ┌────────────────┐
		│     │  │  Radiator      │
		│     │  │ (Heater)       │
		│     │  └────────────────┘
		│     │
		│     │ (1/3 Vorlauf, 2/3 Rücklauf)
		│     │              │
		└─────┼──────────────┘
			  │
			Pumpe
			  │
			  ▼
		  Rücklauf RL
```

**Merkmale:**
- Umlenkventil teilt Durchfluss
- Konstante Mischquoten
- Keine aktive Regelung nötig
- Einfach aber statisch
- **Geeignet für:** Konstante Lastsituationen, Altanlagen

---

### 6. Einspritzschaltung mit 3-Weg-Ventil

```
	 Heizwasser
		VL
		│
		├─── Absperrventil ───┬────────┐
		│                     │        │
		│                     ▼        │
		│              ┌──────────┐    │
		│              │ 3-Weg-   │    │
		│              │ Ventil   │    │
		│              │(Einspritz)   │
		│              └──────────┘    │
		│                     │        │
		│     Bypass ─────────┴─────┐  │
		│        │                  │  │
		│        ▼                  ▼  │
		│     ┌──────────────────────┐ │
		│     │      Radiator        │ │
		│     │     (Heater)         │ │
		│     └──────────────────────┘ │
		│              │               │
		│              │ RL            │
		└──────┬───────┘               │
			   │                       │
			 Pumpe                    │
			   │                      │
			   └──────────────────────┘
```

**Merkmale:**
- 3-Weg-Ventil mit zwei Ausgängen
- Stellt exakt die Temperatur ein
- Hohe Regelgenauigkeit
- Proportional oder digital steuerbar
- **Geeignet für:** Anlagen mit hohen Anforderungen

---

## Luftkühler (LK)

### 1. Drosselschaltung

```
	  Kühlwasser
		 VL
		 │
		 ├─── Absperrventil ───┐
		 │                      │
		 │                      ▼ Drosselventil
		 │              ┌────────────┐
		 │              │   Cooler   │
		 │              │            │
		 │              └────────────┘
		 │                      │
		 │                      │ Bypass
		 │              ┌───────┴─────┐
		 │              │             │
		 │              └─── Drosselschieber
		 │                      │
		 │                      │ RL
		 │                      ▼
		 └─────┬─────────────────┘
			   │
			 Pumpe
			   │
			   ▼
		   Rücklauf RL
```

**Merkmale:**
- Einfache, kostengünstige Schaltung
- Drosselventil reguliert Durchfluss
- Bypass hält Minimaldruck
- Für kontinuierliche Kühlung
- **Geeignet für:** Einfache Kühlungsanforderungen

---

### 2. Einspritzschaltung mit 2-Weg-Ventil

```
	  Kühlwasser
		 VL
		 │
		 ├─── Absperrventil ───┬────────────┐
		 │                     │            │
		 │                     │            ▼
		 │                     │    ┌─── Bypass ─┐
		 │                     │    │            │
		 │                     ▼    │            │
		 │              ┌──────────┴─┐          │
		 │              │ 2-Weg-    │          │
		 │              │ Ventil    │          │
		 │              └──────────┬─┘          │
		 │                     │    │            │
		 │                     │    └─── Rücklauf
		 │                     ▼
		 │              ┌────────────┐
		 │              │   Cooler   │
		 │              │            │
		 │              └────────────┘
		 │                      │
		 │                      │ RL
		 │                      ▼
		 └─────┬─────────────────┘
			   │
			 Pumpe
			   │
			   ▼
		   Rücklauf RL
```

**Merkmale:**
- 2-Weg-Ventil mischt Vor- und Rücklauf
- Regelt Kühlleistung durch Mischung
- Präzise Temperaturregelung
- Proportion. Stellventil
- **Geeignet für:** Anlagen mit variabler Kühlast

---

### 3. Beimischschaltung

```
	  Kühlwasser
		 VL
		 │
		 ├─── Absperrventil ───┬────────────────┐
		 │                     │                │
		 │                     ▼                │
		 │              Pumpe (klein)          │
		 │                     │                │
		 │        Bypass ──────┴─────┐          │
		 │        │                  │          │
		 │        │            ┌─────┴───┐     │
		 │        │            │         │     │
		 │        ▼            ▼         │     │
		 │     ┌──────────────────────┐ │     │
		 │     │    Mischpunkt        │ │     │
		 │     │                      │ │     │
		 │     └──────────────────────┘ │     │
		 │              │                │     │
		 │              ▼                ▼     │
		 │     ┌────────────────────────────┐ │
		 │     │     Cooler                 │ │
		 │     │                            │ │
		 │     └────────────────────────────┘ │
		 │              │                      │
		 │              │ RL                   │
		 └──────┬────────┘                     │
				│                              │
			  Pumpe (groß)                    │
				│                              │
				└──────────────────────────────┘
```

**Merkmale:**
- 3-Weg-Ventil mischt Vorlauf + Rücklauf
- Kühlung durch Mischtemperatur
- Bessere Regelung als Drosselung
- Stabile Ausgangstemp. möglich
- **Geeignet für:** Anlagen mit variablem Kühlbedarf

---

### 4. Beimischschaltung mit fester Vormischung

```
	  Kühlwasser
		 VL
		 │
		 ├─── Absperrventil ────────┐
		 │                          │
		 │                    Bypass (fest)
		 │                    ┌──────┤
		 │                    │      │
		 │                    ▼      │
		 │              ┌──────────┐ │
		 │              │ Feste    │ │
		 │              │Mischung  │ │
		 │              └──────────┘ │
		 │                    │       │
		 │                    │ Rücklauf
		 │                    ▼ (teil)
		 │     ┌──────────────────────┐
		 │     │   3-Weg-Ventil       │
		 │     │  (Thermisch)         │
		 │     └──────────────────────┘
		 │              │
		 │              ▼
		 │     ┌────────────────┐
		 │     │   Cooler       │
		 │     │                │
		 │     └────────────────┘
		 │              │ RL
		 └──────┬───────┘
				│
			  Pumpe
				│
				▼
			Rücklauf RL
```

**Merkmale:**
- Feste Vormischung des Rücklaufs
- 3-Weg-Ventil für Regelung
- Temperaturstabilisierung
- Wartungsfreundlich
- **Geeignet für:** Standardanlagen

---

### 5. Umlenkschaltung

```
	  Kühlwasser
		 VL
		 │
		 ├─── Absperrventil ────┬────────┐
		 │                      │        │
		 │                      │   Bypass
		 │                      │    │
		 │                      ▼    │
		 │              ┌──────────┐ │
		 │              │ Umlenk-  │ │
		 │              │ Ventil   │ │
		 │              │ (2/3)    │ │
		 │              └──────────┘ │
		 │                      │     │
		 │                      │ Rücklauf
		 │                      │ (1/3)
		 │                      │
		 │     ┌────────────────┴──┐
		 │     │                   ▼
		 │     │  ┌────────────────┐
		 │     │  │   Cooler       │
		 │     │  │                │
		 │     │  └────────────────┘
		 │     │
		 │     │ (1/3 Vorlauf, 2/3 Rücklauf)
		 │     │              │
		 └─────┼──────────────┘
			   │
			 Pumpe
			   │
			   ▼
		   Rücklauf RL
```

**Merkmale:**
- Umlenk- oder Dreiwege-Ventil
- Feste Mischquoten
- Einfache Konstruktion
- Keine aktive Regelung
- **Geeignet für:** Konstante Kühllasten

---

### 6. Einspritzschaltung mit 3-Weg-Ventil

```
	  Kühlwasser
		 VL
		 │
		 ├─── Absperrventil ───┬────────┐
		 │                     │        │
		 │                     ▼        │
		 │              ┌──────────┐    │
		 │              │ 3-Weg-   │    │
		 │              │ Ventil   │    │
		 │              │(Einspritz)   │
		 │              └──────────┘    │
		 │                     │        │
		 │     Bypass ─────────┴─────┐  │
		 │        │                  │  │
		 │        ▼                  ▼  │
		 │     ┌──────────────────────┐ │
		 │     │      Cooler          │ │
		 │     │                      │ │
		 │     └──────────────────────┘ │
		 │              │               │
		 │              │ RL            │
		 └──────┬───────┘               │
				│                       │
			  Pumpe                    │
				│                      │
				└──────────────────────┘
```

**Merkmale:**
- 3-Weg-Ventil mit zwei Ausgängen
- Genaue Temperatureinstellung
- Hohe Regelgenauigkeit
- Variabel steuerbar (analog/digital)
- **Geeignet für:** Anlagen mit hohen Anforderungen

---

## Legende der Symbole

| Symbol | Bedeutung |
|--------|-----------|
| VL | Vorlauf (Supply) |
| RL | Rücklauf (Return) |
| ─── | Rohrleitung |
| ▼ | Fließrichtung |
| Pumpe | Umwälzpumpe |
| Absperrventil | Manual shut-off |
| Bypass | Rückleitung bei niedrigem Druck |
| 2-Weg-Ventil | 2-Position mixing valve |
| 3-Weg-Ventil | 3-Position mixing/diverting valve |
| Drosselventil | Pressure/flow restriction |

---

## Zusammenfassung: Auswahl der Schaltung

| Schaltung | Lufterhitzer | Luftkühler | Komplexität | Kosten | Regelung |
|-----------|---|---|---|---|---|
| **Drosselschaltung** | ✓ Einfach | ✓ Einfach | ⭐ | ⭐ | Nein |
| **2-Weg-Einspritzschaltung** | ✓ Mittel | ✓ Mittel | ⭐⭐ | ⭐⭐ | Thermisch |
| **Beimischschaltung** | ✓ Gut | ✓ Gut | ⭐⭐⭐ | ⭐⭐ | Thermisch |
| **Feste Vormischung** | ✓ Mittel | ✓ Mittel | ⭐⭐ | ⭐⭐ | Begrenzt |
| **Umlenkschaltung** | ✓ Einfach | ✓ Einfach | ⭐ | ⭐ | Nein |
| **3-Weg-Einspritzschaltung** | ✓ Komplett | ✓ Komplett | ⭐⭐⭐ | ⭐⭐⭐ | Präzise |

---

## Hinweise zur Implementierung

### Lufterhitzer
- **VL-Temperatur:** 70-90°C (abhängig von Schaltung)
- **RL-Temperatur:** 40-60°C
- **Pumpengröße:** Abhängig von Wärmeleistung
- **Ventile:** Thermisch oder elektronisch steuerbar

### Luftkühler
- **VL-Temperatur:** 5-10°C
- **RL-Temperatur:** 10-15°C
- **Pumpengröße:** Abhängig von Kühlleistung
- **Ventile:** 2- oder 3-Weg-Ausführung

### Allgemein
- Alle Schaltungen benötigen **Absperrventile** zur Wartung
- **Druckausgleichsbehälter** notwendig
- **Druckregelventil** zum Schutz des Systems
- **Entlüftung** an den höchsten Stellen
- **Entwässerung** an den tiefsten Stellen

