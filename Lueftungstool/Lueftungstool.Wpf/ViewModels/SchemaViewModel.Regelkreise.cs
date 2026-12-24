using CommunityToolkit.Mvvm.ComponentModel;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Persistence;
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

    /// <summary>Manueller Verschiebe-Offset je Regelkreis (Key → Versatz gegenüber Auto-Position); mit dem Projekt gespeichert.</summary>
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

    // Regler-Symbol: längliches Rechteck mit Dreieck-Eingang. Masse müssen zur XAML passen.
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

    /// <summary>
    /// Baut die Regelkreise aus dem abgeleiteten Regelkonzept + den Apparaten neu und berechnet die
    /// Overlay-Geometrie (Regler-Knoten + Signallinien zu Mess- und Stellgliedern). Günstig, wenn der
    /// Layer aus ist (früher Ausstieg).
    /// </summary>
    internal void RebuildRegelkreise()
    {
        // Modelle (für Sollwert-Editor + Funktionsbeschrieb) immer aktuell halten.
        _regelkreisModelle = BuildRegelkreisModelle();
        UpdateRegelkreisGeometry();
    }

    /// <summary>
    /// Berechnet nur die Overlay-Geometrie (Regler-Symbole + orthogonale Signallinien) aus den
    /// AKTUELLEN IO-Punkt-/Geräte-Positionen. Wird bei jeder Positionsänderung aufgerufen
    /// (Apparat ODER Fühler/Aktor verschoben). Linien ankern an den IO-Punkten, damit sie auch beim
    /// separaten Verschieben von Sensoren/Aktoren mitlaufen; Fallback Gerät/WRG-Block.
    /// </summary>
    internal void UpdateRegelkreisGeometry()
    {
        if (!ShowRegelkreise)
        {
            RegelkreisLinks.Clear();
            _linienStand.Clear();
            Regelkreise.Clear();
            return;
        }

        SetzeReglerUndLinien();
    }

    private void RegelkreiseNachfuehren()
    {
        if (ShowRegelkreise) UpdateRegelkreisGeometry();
    }

    /// <summary>Verschiebt den Regler-Knoten eines Kreises manuell (akkumuliert den Offset) und
    /// aktualisiert Knoten + Linien live.</summary>
    public void ApplyRegelkreisDrag(string key, double dx, double dy)
    {
        if (!_reglerAutoLage.TryGetValue(key, out var auto)) return;

        // Am Blattrand begrenzt merken – sonst müsste man erst den Überhang zurückziehen.
        var cur = _regelkreisOffsets.GetValueOrDefault(key);
        var (left, top) = BegrenzeRegler(auto.X + cur.X + dx, auto.Y + cur.Y + dy);
        _regelkreisOffsets[key] = new System.Windows.Point(left - auto.X, top - auto.Y);
        UpdateRegelkreisGeometry();
    }

    /// <summary>Setzt einen von Hand verschobenen Regler zurück auf seinen selbsttätigen Platz.</summary>
    public void ResetRegelkreisLage(string key)
    {
        if (_regelkreisOffsets.Remove(key)) RegelkreiseNachfuehren();
    }

    private List<RegelkreisOffsetDto>? RegelkreisOffsetsToDto()
        => _regelkreisOffsets.Count == 0
            ? null
            : _regelkreisOffsets
                .OrderBy(o => o.Key, System.StringComparer.Ordinal)
                .Select(o => new RegelkreisOffsetDto
                {
                    Key = o.Key,
                    OffsetX = System.Math.Round(o.Value.X, 2),
                    OffsetY = System.Math.Round(o.Value.Y, 2),
                })
                .ToList();

    private void ApplyRegelkreisOffsetsFromDto(List<RegelkreisOffsetDto>? dtos)
    {
        _regelkreisOffsets.Clear();
        foreach (var o in dtos ?? new())
            if (!string.IsNullOrEmpty(o.Key))
                _regelkreisOffsets[o.Key] = new System.Windows.Point(o.OffsetX, o.OffsetY);
        RegelkreiseNachfuehren();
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
