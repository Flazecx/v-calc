# HVAC Symbol Verification Checklist

Run before merging symbol geometry changes.

## Automated checks

    dotnet test --filter "HvacSymbolRegressionTests|SymbolVisualVerificationTests"

All tests must pass.

## Pruefszene

    dotnet test --filter SymbolVisualVerificationTests

Erzeugt: %TEMP%\v-calc_symbol_verification.dxf
Enthaelt 12 Symbole in 3 Reihen (Referenz, Klappen, WRG).

## Klappenfamilie

| Symbol | Geometrie | Merkmal |
|---|---|---|
| Einstellklappe | 1 Diagonale | Einzelblatt |
| Jalousieklappe | 3 Schraeglinien | Lamellenpaket |
| Gleichlauf | 2 parallele Linien | Gleiche Steigung |
| Gegenlauf | 2 konverg. Linien | Chevron-Form |
| Brandschutzklappe | 1 Diagonale + Kreis | Schmelzlot |

## WRG-Familie

| Symbol | Geometrie |
|---|---|
| WRG Platte | Box + Kreuzdiagonalen |
| WRG Rotor | Box + Kreis + Drehpfeil |
| WRG KVS | Box + 2 Register + Pumpenkreis |

## Sichtpruefung WPF

- [ ] Klappen: 5 Typen klar unterscheidbar
- [ ] Gleichlauf vs Gegenlauf: unterschiedliche Neigung erkennbar
- [ ] BSK: Ausloesekreis sichtbar
- [ ] WRG: 3 Typen auf dunklem Hintergrund klar erkennbar
- [ ] WRG Stroke-Kontrast ausreichend
- [ ] Medien-Tags korrekt positioniert
- [ ] Keine Box-in-Box-Optik

## Sichtpruefung DXF

- [ ] DXF fehlerfrei im Viewer
- [ ] Alle Symbole auf korrekten Layern
- [ ] Keine NaN-Koordinaten
- [ ] Kreise/Boegen nicht deformiert
