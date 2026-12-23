using System.Collections.Generic;
using System.Windows;

namespace Lueftungstool.Wpf.Services.Schema;

public enum SymbolStretchMode
{
    UniformOnly,
    AllowNonUniform
}

public enum SymbolFitMode
{
    Uniform,
    SquareCentered,
    TallCentered,
    WideCentered
}

public enum SymbolBackgroundShape
{
    Rectangle,
    Ellipse
}

public sealed class HvacSymbolData
{
    // Übergangsweise lassen wir 1x1 als Standard-ViewBox,
    // damit die bestehenden 0..1-Symbole weiter funktionieren.
    public double ViewBoxWidth { get; init; } = 1.0;
    public double ViewBoxHeight { get; init; } = 1.0;

    public SymbolStretchMode StretchMode { get; init; } = SymbolStretchMode.UniformOnly;

    // Innenabstände relativ zur Zielbox
    public double PaddingLeft { get; init; } = 0.0;
    public double PaddingRight { get; init; } = 0.0;
    public double PaddingTop { get; init; } = 0.02;
    public double PaddingBottom { get; init; } = 0.02;

    public SymbolFitMode FitMode { get; init; } = SymbolFitMode.Uniform;
    public double FillFactor { get; init; } = 1.0;

    // Ankerpunkte im normierten Symbolraum
    public Point InletAnchor { get; init; } = new(0.0, 0.5);
    public Point OutletAnchor { get; init; } = new(1.0, 0.5);

    // Anschlusspunkt für Verbindungs-/Signallinien (Schaltschrank, Regelkreise): die Mitte des
    // Symbol-„Kopfes" in ViewBox-Koordinaten — beim Fühler der Bubble-Kreis, beim Motor der Kreis
    // im Viereck. Bei null wird automatisch der erste 360°-Bogen (Fühler/Motor) bzw. die Footprint-
    // Mitte genutzt; explizit setzen für kreislose Glyphen (z. B. Differenzdruckwächter-Kasten),
    // damit die Leitung NICHT vom unteren Stiel/Strich, sondern vom Kopf ausgeht.
    public Point? MarkerAnchor { get; init; }

    // Halbe Breite des Symbol-„Kopfes" in ViewBox-Einheiten (für Andocken an die AUSSENKANTE statt
    // ins Zentrum). Bei 360°-Bogen (Fühler/Motor) wird automatisch der Bogenradius genutzt; für
    // kreislose Kästen (Wächter) hier die halbe Kastenbreite setzen. 0 → kleiner Fallback-Versatz.
    public double MarkerHalfWidth { get; init; }

    public bool Rotatable { get; init; } = true;
    public bool Mirrorable { get; init; } = false;

    // Flag für Füllflächen-Rendering (z.B. LE/LK)
    public bool RequiresBackgroundFill { get; init; } = false;

    // Form der weißen Hintergrundfüllung (nur wirksam wenn RequiresBackgroundFill).
    // Ellipse z.B. beim runden Ventilator, damit keine weißen Ecken entstehen.
    public SymbolBackgroundShape BackgroundFillShape { get; init; } = SymbolBackgroundShape.Rectangle;

    // Übergangskompatibilität:
    // Dein bestehendes HvacSymbolGeometry.cs kann damit fast unverändert bleiben.
    public List<SymbolLine> Lines { get; init; } = new();
    public List<SymbolArc> Arcs { get; init; } = new();
    public List<SymbolPolyline> Polylines { get; init; } = new();

    // Beschriftungen (aus DXF-MTEXT); leer bei den klassischen hartcodierten Symbolen.
    public List<SymbolText> Texts { get; init; } = new();

    public IEnumerable<ISymbolPrimitive> Primitives
    {
        get
        {
            foreach (var line in Lines)
                yield return line;

            foreach (var arc in Arcs)
                yield return arc;

            foreach (var polyline in Polylines)
                yield return polyline;
        }
    }
}