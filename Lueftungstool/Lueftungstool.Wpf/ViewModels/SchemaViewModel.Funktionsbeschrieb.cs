using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Lueftungstool.Wpf.ViewModels;

/// <summary>
/// Einheitliches Funktionsbeschrieb-Dokument: EINE Pipeline erzeugt alle Kapitel
/// (Rules + Regelkreise + Zusatz-Kapitel aus <see cref="FunktionsbeschriebChapterBuilder"/>
/// + manuelle Kapitel), auf die Overrides und Deaktivierungen angewendet werden.
/// UI (<c>AusgabeView</c>) und PDF (<c>ReportContextFactory</c>) konsumieren dieselbe Quelle.
/// </summary>
public partial class SchemaViewModel
{
    // ── Injizierte Referenzen (von AnlageContentVm gesetzt) ──────────────────

    /// <summary>
    /// Detailfelder des Funktionsbeschriebs (Medien, WRG-Details, Sollwerte,
    /// Identifikation). Gleiche Instanz wie <c>FunctionalDescriptionViewModel.Options</c>;
    /// wird von <c>AnlageContentVm</c> gesetzt.
    /// </summary>
    public FunctionalDescriptionOptions? FunktionsbeschriebDetails
    {
        get => _funktionsbeschriebDetails;
        set
        {
            _funktionsbeschriebDetails = value;
            // Die Schalter der Wärmerückgewinnung stehen auch im Sequenz-Editor: gleich abgleichen.
            SpiegleSequenzenInDetails();
        }
    }
    private FunctionalDescriptionOptions? _funktionsbeschriebDetails;

    /// <summary>
    /// Zentrale Komponenten-Registry der Anlage (gleiche Instanz wie
    /// <c>AnlageContentVm.PlantComponentRegistry</c>) — Quelle des Aufbau-Kapitels.
    /// </summary>
    public IEnumerable<PlantComponentEntry>? FunktionsbeschriebRegistry { get; set; }

    // ── Manuelle Kapitel ─────────────────────────────────────────────────────

    private readonly List<FunctionTextBlock> _manualTextBlocks = new();

    /// <summary>Read-only Sicht auf die manuell hinzugefügten Kapitel.</summary>
    public IReadOnlyList<FunctionTextBlock> ManualTextBlocks => _manualTextBlocks;

    /// <summary>
    /// Fügt ein manuelles Kapitel ans Dokumentende an (SortOrder 2000+) und
    /// baut die Blockliste neu auf.
    /// </summary>
    public FunctionTextBlock AddManualTextBlock(string heading, string content)
    {
        var block = new FunctionTextBlock
        {
            SectionKey = FunktionsbeschriebChapterBuilder.ManualSectionPrefix + Guid.NewGuid().ToString("N"),
            Heading    = heading,
            Content    = content,
            // Immer hinter dem bisher letzten manuellen Kapitel einreihen —
            // Count reicht nicht, weil Entfernen Lücken hinterlässt.
            SortOrder  = _manualTextBlocks.Count == 0 ? 2000 : _manualTextBlocks.Max(b => b.SortOrder) + 1,
            SourceKey  = "Manual",
            Origin     = FunctionTextBlockOrigin.ManuallyAdded,
        };
        _manualTextBlocks.Add(block);
        RebuildFunctionBlocks();
        return block;
    }

    /// <summary>Aktualisiert Titel/Inhalt eines manuellen Kapitels.</summary>
    public void UpdateManualTextBlock(string sectionKey, string heading, string content)
    {
        var block = _manualTextBlocks.FirstOrDefault(b => b.SectionKey == sectionKey);
        if (block == null) return;
        block.Heading = heading;
        block.Content = content;
        RebuildFunctionBlocks();
    }

    /// <summary>Entfernt ein manuelles Kapitel.</summary>
    public void RemoveManualTextBlock(string sectionKey)
    {
        _manualTextBlocks.RemoveAll(b => b.SectionKey == sectionKey);
        RebuildFunctionBlocks();
    }

    // ── Deaktivieren / Reaktivieren generierter Kapitel ──────────────────────

    /// <summary>
    /// Setzt bzw. löscht die Deaktivierung eines generierten Kapitels und erhält
    /// dabei einen bestehenden Text-Override. Beim Reaktivieren ohne verbleibende
    /// Override-Felder wird der Override komplett entfernt.
    /// </summary>
    public void SetTextBlockDeactivated(string sectionKey, bool deactivated)
    {
        var existing = _textBlockOverrides.FirstOrDefault(o => o.SectionKey == sectionKey);

        if (deactivated)
        {
            if (existing != null)
            {
                existing.IsDeactivated = true;
            }
            else
            {
                SetTextBlockOverride(new TextBlockOverride
                {
                    SectionKey = sectionKey,
                    IsDeactivated = true,
                });
            }
        }
        else if (existing != null)
        {
            if (existing.Heading is null && existing.Content is null)
                _textBlockOverrides.Remove(existing);
            else
                existing.IsDeactivated = false;
        }

        RebuildFunctionBlocks();
    }

    // ── Einheitliche Dokument-Pipeline ───────────────────────────────────────

    /// <summary>
    /// Erzeugt alle generierten Kapitel des Funktionsbeschrieb-Dokuments
    /// (ohne manuelle Kapitel, ohne Overrides), sortiert nach SortOrder:
    /// Rules aus dem Steuerkonzept + Regelkreise + Zusatz-Kapitel
    /// (Anlagenzweck, Aufbau, Auslegungsdaten, Funktionssequenzen, MSR-Punkte).
    /// </summary>
    internal List<FunctionTextBlock> GenerateFunktionsbeschriebBlocks()
    {
        var blocks = new ControlConceptGenerator()
            .Generate(DerivedControlConcept)
            .GeneratedTextBlocks;

        var regelkreise = BuildRegelkreisFunctionBlock();
        if (regelkreise != null)
            blocks.Add(regelkreise);

        var o = FunktionsbeschriebDetails;

        if (o != null && FunktionsbeschriebChapterBuilder.BuildZweck(o) is { } zweck)
            blocks.Add(zweck);

        if (FunktionsbeschriebChapterBuilder.BuildAufbau(FunktionsbeschriebRegistry, o) is { } aufbau)
            blocks.Add(aufbau);

        if (FunktionsbeschriebChapterBuilder.BuildAuslegung(
                SupplyVdot_m3h, ExtractVdot_m3h, Volumenstrom_m3h,
                WrgEnabled, WrgEpsT_text,
                DuctLoss.TotalSupplyPa, DuctLoss.TotalExhaustPa,
                o, DuctLoss.NetworkSupplyPa, DuctLoss.NetworkExhaustPa,
                frostschutzRegister: RegisterFrostschutzAktuell() is not null,
                wrgFolMin_C: Services.Regeltechnik.FrostschutzLogik.WrgFolMin(DerivedControlConcept),
                sequenzHeizen_C: DerivedControlConcept.Functions.HeizregisterEnabled
                    ? DerivedControlConcept.HeaterSequence?.SollwertZuluft_C : null,
                sequenzKuehlen_C: DerivedControlConcept.Functions.KuehlregisterEnabled
                    ? DerivedControlConcept.CoolerSequence?.SollwertZuluft_C : null,
                sequenzFrost_C: RegisterFrostschutzAktuell()?.Grenzwert_C) is { } auslegung)
            blocks.Add(auslegung);

        if (FunktionsbeschriebChapterBuilder.BuildSequenzen(FunktionsSequenzen) is { } sequenzen)
            blocks.Add(sequenzen);

        if (FunktionsbeschriebChapterBuilder.BuildIoSummary(IoList.ToList()) is { } ioSummary)
            blocks.Add(ioSummary);

        blocks.Sort((a, b) => a.SortOrder.CompareTo(b.SortOrder));
        return blocks;
    }

    /// <summary>
    /// Liefert das fertige Dokument für Ausgabe/PDF: generierte Kapitel mit
    /// angewendeten Overrides (deaktivierte Kapitel entfernt) plus manuelle
    /// Kapitel, sortiert nach SortOrder. Einzige Quelle für den PDF-Bericht.
    /// </summary>
    public List<FunctionTextBlock> BuildReportFunctionBlocks()
    {
        var merged = MergeTextBlockOverrides(GenerateFunktionsbeschriebBlocks());
        merged.AddRange(_manualTextBlocks);
        merged.Sort((a, b) => a.SortOrder.CompareTo(b.SortOrder));
        return merged;
    }

    /// <summary>
    /// Das komplette Dokument als nummerierter Fliesstext (für „Kopieren"/Export).
    /// </summary>
    public string BuildFunktionsbeschriebText()
    {
        var sb = new System.Text.StringBuilder();
        int nr = 0;
        foreach (var block in BuildReportFunctionBlocks())
        {
            nr++;
            sb.AppendLine($"{nr}. {block.Heading}");
            sb.AppendLine();
            sb.AppendLine(block.Content);
            sb.AppendLine();
        }
        return sb.ToString().TrimEnd();
    }
}
