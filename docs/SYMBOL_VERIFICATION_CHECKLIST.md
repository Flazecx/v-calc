# HVAC Symbol Verification Checklist

**Purpose:** Pre-merge stability gate for symbol geometry changes.
Run this checklist before merging any branch that touches symbol geometry, fit modes, device dimensions, renderer transforms, or DXF export.

---

## Automated checks (run first)

```
dotnet test --filter HvacSymbolRegressionTests
```

All tests must pass before proceeding to the manual steps below.

---

## Canonical symbol set

| Symbol | ApparatTyp | Notes |
|---|---|---|
| Ventilator | `Ventilator` | Circle + arrow volute |
| Lufterhitzer | `Lufterhitzer` | Box + diagonal + plus marker |
| Luftkühler | `Luftkuehler` | Box + diagonal + minus marker |
| Filter | `Filter` | Sawtooth zigzag polyline |
| Schalldämpfer | `Schalldaempfer` | Wide rect + 3 vertical dividers |
| Wetterschutzgitter | `Wetterschutzgitter` | Angled louver slats |
| Regenhut | `Regenhut` | Box with duct stub and detached roof |
| Umluftklappe (Mischbox) | `Mischbox` | Single diagonal damper blade |
| Tropfenabscheider | `Tropfenabscheider` | Three chevron polylines |
| Gerät | `Geraet` | Box + X cross |
| Leerteil | `Leerteil` | Plain box |

---

## WPF schema check

Open the application, create a new schema, and add one device of each canonical type.

### General checks (all symbols)

- [ ] Every symbol is visible inside its device slot — no blank/empty cells
- [ ] No device shows a raw box with nothing inside (symbol geometry failure)
- [ ] Symbols are clearly legible at the default track height (~40 px)
- [ ] No extra outer frame appears around a symbol that should not have one (only Geraet and Leerteil should show a full outer box)
- [ ] No double outer frame on any symbol

### Per-symbol visual checks

| Symbol | Expected appearance | Check |
|---|---|---|
| Ventilator | Circle nearly fills the square slot; two diagonal lines meet at the right forming a fan-blade triangle | [ ] |
| Lufterhitzer | Tall rect; one diagonal line from lower-left to upper-right; small `+` sign near upper center | [ ] |
| Luftkühler | Tall rect; one diagonal line from upper-left to lower-right; small `−` near lower center | [ ] |
| Filter | Continuous sawtooth zigzag running left-to-right, three teeth, no outer frame | [ ] |
| Schalldämpfer | Wide rect divided into 4 equal vertical sections by 3 divider lines | [ ] |
| Wetterschutzgitter | Four slightly-angled horizontal slats (louver effect), no outer frame | [ ] |
| Regenhut | Tall rect; duct stub rising from the lower edge, triangular roof above it | [ ] |
| Umluftklappe (Mischbox) | Single diagonal line representing a damper blade, no outer frame | [ ] |
| Tropfenabscheider | Three chevron (V-shaped) polylines pointing right, no outer frame | [ ] |
| Gerät | Full outer box with X cross corner-to-corner | [ ] |
| Leerteil | Plain outer box, no fill | [ ] |

### Scale checks

- [ ] Ventilator circle stays circular (not squashed into an ellipse)
- [ ] Lufterhitzer is not undersized — the box should occupy most of the device slot height
- [ ] Luftkühler is not undersized — same as above
- [ ] Filter zigzag spans most of the device slot width
- [ ] Tropfenabscheider chevrons are spaced and not crowded into one edge

---

## DXF export check

1. With the canonical symbol set loaded, trigger DXF export
2. Open the resulting file in a CAD program or DXF viewer

### DXF general checks

- [ ] File opens without errors in the viewer
- [ ] All devices appear on the DEVICES layer
- [ ] Track lines appear on the TRACKS layer
- [ ] Device labels appear on the LABELS layer

### DXF per-symbol checks

| Symbol | Expected entities | Check |
|---|---|---|
| Ventilator | 1 DxfCircle + 2–3 DxfLines | [ ] |
| Lufterhitzer | 4 DxfLines (box) + 1 diagonal + 2 plus-lines = 7 DxfLines | [ ] |
| Luftkühler | 4 DxfLines (box) + 1 diagonal + 1 minus-line = 6 DxfLines | [ ] |
| Filter | DxfLines (polyline expanded to segments) — 5 segments | [ ] |
| Schalldämpfer | 3 DxfLines (dividers) | [ ] |
| Wetterschutzgitter | 4 DxfLines (slats) | [ ] |
| Regenhut | 4 DxfLines (box) + 3 (roof) + 3 (stub) = 10 DxfLines | [ ] |
| Umluftklappe (Mischbox) | 1 DxfLine | [ ] |
| Tropfenabscheider | DxfLines (3 chevrons × 2 segments = 6 DxfLines) | [ ] |
| Gerät | 4 DxfLines (box) + 2 DxfLines (cross) = 6 DxfLines | [ ] |
| Leerteil | 4 DxfLines (box) | [ ] |

### DXF scale / coordinate checks

- [ ] Symbols are positioned at correct X/Y coordinates matching the schema layout
- [ ] Ventilator circle appears circular in the DXF viewer (not elliptical)
- [ ] Heater/cooler symbols are clearly sized — not tiny slivers
- [ ] Filter and Tropfenabscheider are visible — not collapsed to zero-length segments
- [ ] No geometry at coordinate (0,0) unless a device is actually placed there

---

## Things to watch for (regression indicators)

| Symptom | Likely cause |
|---|---|
| Ventilator appears as an oval | SquareCentered fit mode broken or UniformOnly removed |
| Heater/cooler appears tiny | TallCenteredAspectRatio changed or FillFactor dropped |
| Filter or Tropfenabscheider disappears | Polyline transform returns zero points or wrong count |
| Unexpected outer box around Filter/Schalldämpfer/etc. | AddBox() called inadvertently or FitMode changed to Uniform |
| Symbols overflow their device slot | FillFactor > 1 or padding removed |
| DXF export throws an exception | NaN in transformed coordinates or invalid arc radius |
| Blank DEVICES layer in DXF | Symbol primitives not iterated or zero-length geometry filtered out |

---

## After verification

If all automated tests pass and all checklist items are ticked:

- The symbol geometry is stable for this change
- Mark the PR as ready to merge

If any item fails:

- Do not merge until the regression is fixed
- Add a new automated test that covers the regression before re-verifying
