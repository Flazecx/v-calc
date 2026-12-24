using CommunityToolkit.Mvvm.ComponentModel;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services.Regeltechnik;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;

namespace Lueftungstool.Wpf.ViewModels;

public partial class SchemaViewModel
{
    // ── Regelkreis-Overlay (Sensor → Regler → Stellglied), abgeleitet aus den Sequenzen ──

    /// <summary>Schaltet den Regelkreis-Layer im Schema ein/aus.</summary>
    [ObservableProperty] private bool showRegelkreise;

    /// <summary>Regler-Knoten je Regelkreis (Canvas-Overlay).</summary>
    public ObservableCollection<RegelkreisViewModel> Regelkreise { get; } = new();

    /// <summary>Alle Signallinien aller Regelkreise (flach, für die Linien-Ebene).</summary>
    public ObservableCollection<RegelkreisLink> RegelkreisLinks { get; } = new();

    /// <summary>Manueller Verschiebe-Offset je Regelkreis (Key → Versatz gegenüber Auto-Position).</summary>
    private readonly Dictionary<string, System.Windows.Point> _regelkreisOffsets = new();

    /// <summary>Die abgeleiteten Regelkreis-Modelle (für den Sollwert-Editor), immer aktuell.</summary>
    private IReadOnlyList<Regelkreis> _regelkreisModelle = System.Array.Empty<Regelkreis>();
    public IReadOnlyList<Regelkreis> RegelkreisModelle => _regelkreisModelle;

    /// <summary>Aktuelle betriebsartabhängige Sollwert-Overrides (für den Editor vorbelegen).</summary>
    public IReadOnlyList<RegelkreisSollwertOverride> RegelkreisSollwertOverrides
        => _derivedControlConcept.RegelkreisSollwerte;

    partial void OnShowRegelkreiseChanged(bool value)
    {
        if (value) RebuildRegelkreise();
    }

    /// <summary>
    /// Übernimmt die im Editor gesetzten betriebsartabhängigen Sollwerte: schreibt sie in die
    /// Nutzerwerte (überleben Rebuilds + Speichern) und aktualisiert das Overlay/Tooltip.
    /// </summary>
    public void ApplyRegelkreisSollwerte(System.Collections.Generic.List<RegelkreisSollwertOverride> overrides)
    {
        _controlConceptUserValues ??= new ControlConceptDefinition
        {
            Setpoints = _derivedControlConcept.Setpoints,
            OperatingMode = _derivedControlConcept.OperatingMode,
            Safety = _derivedControlConcept.Safety,
            Functions = _derivedControlConcept.Functions,
        };
        _controlConceptUserValues.RegelkreisSollwerte = overrides;
        _derivedControlConcept.RegelkreisSollwerte = overrides;

        OnPropertyChanged(nameof(DerivedControlConcept));
        RebuildRegelkreise();
    }

    /// <summary>
    /// Baut die Regelkreise aus dem abgeleiteten Regelkonzept + den Apparaten neu und berechnet die
    /// Overlay-Geometrie (Regler-Knoten + Signallinien zu Mess- und Stellgliedern). Günstig, wenn der
    /// Layer aus ist (früher Ausstieg).
    /// </summary>
    // Regler-Symbol: längliches Rechteck mit Dreieck-Eingang (links). Masse müssen zur XAML passen.
    private const double ReglerWidth = 48;
    private const double ReglerHeight = 18;

    // ── Schema-Canvas-Geometrie ───────────────────────────────────────────────
    // Das eigentliche Schema (Spuren bei y=50/100/150, Geräte, WRG, IO) lebt unverändert
    // im logischen Band [0..SchemaBandHeight]. Damit die Regler-Knoten in einen Freiraum
    // OBERHALB und UNTERHALB des Schemas gezogen werden können, versetzt die View den gesamten
    // Schema-Inhalt um SchemaContentTop nach unten (Canvas.Top je Ebene) und macht den Canvas
    // entsprechend höher. Die logischen Koordinaten (inkl. gespeicherter Geräte-Positionen)
    // bleiben dadurch unverändert — nur die Regler dürfen ins Polster hinein (negativ bzw. > Band).
    internal const double SchemaBandWidth = 1300;
    internal const double SchemaBandHeight = 200;
    internal const double SchemaTopPad = 130;
    internal const double SchemaBottomPad = 70;

    /// <summary>Vertikaler Versatz des Schema-Inhalts im Canvas (oberer Freiraum) — an die View gebunden.</summary>
    public double SchemaContentTop => SchemaTopPad;
    /// <summary>Gesamthöhe des Schema-Canvas inkl. oberem/unterem Freiraum — an die View gebunden.</summary>
    public double SchemaContentHeight => SchemaTopPad + SchemaBandHeight + SchemaBottomPad;

    internal void RebuildRegelkreise()
    {
        // Modelle (für Sollwert-Editor + Funktionsbeschrieb) immer aktuell halten.
        _regelkreisModelle = BuildRegelkreisModelle();
        UpdateRegelkreisGeometry();
    }

    /// <summary>
    /// Berechnet nur die Overlay-Geometrie (Regler-Symbole + orthogonale Signallinien) aus den
    /// AKTUELLEN IO-Punkt-/Geräte-Positionen. Günstig — daher bei jeder Positionsänderung aufrufbar
    /// (Apparat ODER Fühler/Aktor verschoben). Linien ankern an den IO-Punkten, damit sie auch beim
    /// separaten Verschieben von Sensoren/Aktoren mitlaufen; Fallback Gerät/WRG-Block.
    /// </summary>
    internal void UpdateRegelkreisGeometry()
    {
        // Signallinien dürfen jederzeit komplett neu gebaut werden (kein Drag/Maus-Capture darauf).
        RegelkreisLinks.Clear();
        if (!ShowRegelkreise)
        {
            Regelkreise.Clear();
            return;
        }

        // Regler-Knoten werden NICHT geleert+neu erzeugt, sondern per Key abgeglichen und
        // IN-PLACE aktualisiert. Sonst würde der gerade gezogene Thumb mitten im Drag zerstört
        // → er verliert die Maus-Capture und es bewegt sich nur ~1 px pro Klick.
        var seenKeys = new HashSet<string>();
        var i = 0;
        foreach (var loop in _regelkreisModelle)
        {
            var stellAnchors = loop.Stellglieder.Select(s => ResolveActuatorAnchor(s.DeviceId)).ToList();

            double avgX = stellAnchors.Count > 0 ? stellAnchors.Average(a => a.X) : 650;
            double left = avgX - ReglerWidth / 2.0;
            double top = 6 + i * 26;

            // Manueller Verschiebe-Offset (zum Entzerren) auf die Auto-Position anwenden.
            if (_regelkreisOffsets.TryGetValue(loop.Key, out var off))
            {
                left += off.X;
                top += off.Y;
            }
            left = System.Math.Clamp(left, 0, SchemaBandWidth - ReglerWidth);
            // Regler dürfen ins obere/untere Polster (negativ bzw. über das Band hinaus),
            // damit sie zum Entzerren aus dem Schema heraus nach oben/unten geschoben werden können.
            top = System.Math.Clamp(top, -SchemaTopPad, SchemaBandHeight + SchemaBottomPad - ReglerHeight);

            double cy = top + ReglerHeight / 2.0;
            double inputX = left;                    // Dreieck-/Eingangsseite (links)
            double outputX = left + ReglerWidth;     // flache Ausgangsseite (rechts)

            seenKeys.Add(loop.Key);
            var node = Regelkreise.FirstOrDefault(r => r.Key == loop.Key);
            if (node is null)
            {
                Regelkreise.Add(new RegelkreisViewModel
                {
                    Key = loop.Key,
                    ReglerLeft = left,
                    ReglerTop = top,
                    Kuerzel = loop.ReglerKuerzel,
                    IstBegrenzer = loop.IstBegrenzer,
                    Tooltip = BuildRegelkreisTooltip(loop),
                });
            }
            else
            {
                node.ReglerLeft = left;
                node.ReglerTop = top;
                node.Kuerzel = loop.ReglerKuerzel;
                node.IstBegrenzer = loop.IstBegrenzer;
                node.Tooltip = BuildRegelkreisTooltip(loop);
            }

            // Ausgänge (Stellglieder) verlassen die flache Reglerseite (rechts).
            foreach (var a in stellAnchors)
                RegelkreisLinks.Add(new RegelkreisLink { Points = OrthoPath(outputX, cy, a.X, a.Y, a.R), IstBegrenzer = loop.IstBegrenzer });

            // Eingang (Messgröße) tritt an der Dreieckseite (links) ein.
            if (ResolveSensorAnchor(loop.Messgroesse) is { } s)
                RegelkreisLinks.Add(new RegelkreisLink { Points = OrthoPath(inputX, cy, s.X, s.Y, s.R), IstBegrenzer = loop.IstBegrenzer });

            i++;
        }

        // Knoten entfernen, deren Regelkreis es nicht mehr gibt.
        for (int idx = Regelkreise.Count - 1; idx >= 0; idx--)
            if (!seenKeys.Contains(Regelkreise[idx].Key))
                Regelkreise.RemoveAt(idx);
    }

    /// <summary>Verschiebt den Regler-Knoten eines Kreises manuell (akkumuliert den Offset) und
    /// aktualisiert Knoten + Linien live.</summary>
    public void ApplyRegelkreisDrag(string key, double dx, double dy)
    {
        var cur = _regelkreisOffsets.TryGetValue(key, out var p) ? p : new System.Windows.Point(0, 0);
        _regelkreisOffsets[key] = new System.Windows.Point(cur.X + dx, cur.Y + dy);
        UpdateRegelkreisGeometry();
    }

    /// <summary>Ankerpunkt einer Stellgrösse (X, Y, Kopf-Radius): bevorzugt der Aktor-IO-Punkt, sonst Gerät, sonst WRG-Block.</summary>
    private (double X, double Y, double R) ResolveActuatorAnchor(int? deviceId)
    {
        if (deviceId is int d)
        {
            var io = IoPoints.FirstOrDefault(p => p.AttachedDeviceId == d && !p.IsSensor
                && (p.Type == IoPointType.ValveActuator || p.Type == IoPointType.DamperActuator));
            if (io != null)
            {
                var (x, y) = io.ConnectionAnchor(); // Motor-Viereck/Kreis, nicht der untere Stiel
                return (x, y, io.HeadRadiusX());
            }

            var dev = Devices.FirstOrDefault(x => x.Id == d);
            if (dev != null) return (dev.X + dev.Width / 2.0, dev.Y, 0);
        }
        else if (WrgActuator() is { } antrieb)
        {
            var (x, y) = antrieb.ConnectionAnchor();
            return (x, y, antrieb.HeadRadiusX());
        }
        return (WrgX + WrgWidth / 2.0, WrgY, 0);
    }

    /// <summary>Ankerpunkt der Messgrösse (X, Y, Kopf-Radius): bevorzugt der Sensor-IO-Punkt am Gerät, sonst Gerät.</summary>
    private (double X, double Y, double R)? ResolveSensorAnchor(RegelkreisEndpoint? mess)
    {
        if (mess?.DeviceId is not int d) return null;

        var io = IoPoints.FirstOrDefault(p => p.AttachedDeviceId == d && p.IsSensor);
        if (io != null)
        {
            var (x, y) = io.ConnectionAnchor(); // Fühler-Kreis (oben), nicht der untere Stiel
            return (x, y, io.HeadRadiusX());
        }

        var dev = Devices.FirstOrDefault(x => x.Id == d);
        if (dev != null) return (dev.X + dev.Width / 2.0, dev.Y, 0);
        return null;
    }

    /// <summary>
    /// Orthogonale (Manhattan-)Führung wie in einem üblichen Regelschema: vom Regler-Knoten waagrecht auf
    /// der Grundlinie (Reglerhöhe <paramref name="trunkY"/>) bis über/unter den Sensor/Aktor, dann
    /// senkrecht auf dessen Anschluss. Angedockt wird an die AUSSENKANTE des Kopfes (zur Reglerseite),
    /// damit der senkrechte Teil NEBEN dem Fühlerstiel liegt und ihn nicht verdeckt.
    /// </summary>
    private static System.Windows.Media.PointCollection OrthoPath(
        double nodeX, double trunkY, double deviceX, double deviceY, double headRadius)
    {
        double sign = nodeX >= deviceX ? 1.0 : -1.0;
        double edgeX = deviceX + sign * headRadius;
        return new()
        {
            new System.Windows.Point(nodeX, trunkY),
            new System.Windows.Point(edgeX, trunkY),
            new System.Windows.Point(edgeX, deviceY),
        };
    }

    private IReadOnlyList<Regelkreis> BuildRegelkreisModelle()
    {
        var apparate = Devices.Select(d => new ApparatInfo(d.Id, d.Typ, d.Name)).ToList();
        return RegelkreisBuilder.Build(_derivedControlConcept, apparate);
    }

    /// <summary>
    /// Baut einen Funktionsbeschrieb-Textblock „Regelkreise" aus den abgeleiteten Kreisen.
    /// Wird von <see cref="RebuildFunctionBlocks"/> an die generierten Blöcke angehängt.
    /// Liefert null, wenn keine Regelkreise vorhanden sind.
    /// </summary>
    internal FunctionTextBlock? BuildRegelkreisFunctionBlock()
    {
        var loops = BuildRegelkreisModelle();
        if (loops.Count == 0) return null;

        var sb = new StringBuilder();
        foreach (var loop in loops.Where(l => !l.IstBegrenzer))
            AppendRegelkreisLine(sb, loop);

        var begrenzer = loops.Where(l => l.IstBegrenzer).OrderByDescending(l => l.Vorrang).ToList();
        if (begrenzer.Any())
        {
            sb.AppendLine();
            sb.AppendLine("Überlagerte Begrenzer (Vorrang):");
            foreach (var b in begrenzer)
                AppendRegelkreisLine(sb, b);
        }

        return new FunctionTextBlock
        {
            SortOrder = 900,
            SectionKey = "Regelkreise",
            Heading = "Regelkreise",
            Content = sb.ToString().TrimEnd(),
            Origin = FunctionTextBlockOrigin.Generated,
        };
    }

    private void AppendRegelkreisLine(StringBuilder sb, Regelkreis loop)
    {
        sb.Append("• ").Append(loop.Label).Append(": ").Append(loop.ReglerArt).Append("-Regler");
        if (loop.DefaultSollwert.HasValue)
            sb.Append(", Sollwert ").Append(loop.DefaultSollwert.Value.ToString("0.#")).Append(' ').Append(loop.SollwertEinheit);
        if (loop.Stellglieder.Any())
            sb.Append("; Sequenz ").Append(string.Join(" → ", loop.Stellglieder.OrderBy(s => s.Reihenfolge).Select(s => s.Label)));
        if (loop.KaskadeFuehrung != null)
            sb.Append("; Kaskade-Führung ").Append(loop.KaskadeFuehrung.Label);

        var ovr = _derivedControlConcept.RegelkreisSollwerte.FirstOrDefault(o => o.Key == loop.Key);
        if (ovr is { Werte.Count: > 0 })
            sb.Append("; Betriebsart-Sollwerte: ")
              .Append(string.Join(", ", ovr.Werte.Select(w => $"{w.Betriebsart} {w.Sollwert:0.#} {loop.SollwertEinheit}")));

        sb.AppendLine();
    }

    private string BuildRegelkreisTooltip(Regelkreis loop)
    {
        var sb = new StringBuilder();
        sb.Append(loop.Label);
        sb.Append("  ·  Regler: ").Append(loop.ReglerArt);
        if (loop.DefaultSollwert.HasValue)
            sb.Append("  ·  Sollwert ").Append(loop.DefaultSollwert.Value.ToString("0.#")).Append(' ').Append(loop.SollwertEinheit);
        if (loop.Stellglieder.Any())
        {
            sb.Append('\n').Append("Sequenz: ")
              .Append(string.Join(" → ", loop.Stellglieder.OrderBy(s => s.Reihenfolge).Select(s => s.Label)));
        }
        if (loop.KaskadeFuehrung != null)
            sb.Append('\n').Append("Kaskade-Führung: ").Append(loop.KaskadeFuehrung.Label);

        var ovr = _derivedControlConcept.RegelkreisSollwerte.FirstOrDefault(o => o.Key == loop.Key);
        if (ovr is { Werte.Count: > 0 })
        {
            sb.Append('\n').Append("Sollwerte je Betriebsart: ")
              .Append(string.Join(", ", ovr.Werte.Select(w => $"{w.Betriebsart} {w.Sollwert:0.#} {loop.SollwertEinheit}")));
        }
        return sb.ToString();
    }
}
