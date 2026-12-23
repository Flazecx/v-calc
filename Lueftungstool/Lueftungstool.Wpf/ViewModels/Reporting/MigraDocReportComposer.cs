using Lueftungstool.Core.Acoustics;
using Lueftungstool.Core.Domain.Tender;
using Lueftungstool.Core.PressureLoss;
using Lueftungstool.Wpf.Helpers;
using Lueftungstool.Wpf.Metadata;
using Lueftungstool.Wpf.Models;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using System.Collections.Generic;
using System;
using System.IO;
using MigraDoc.DocumentObjectModel.Shapes;

namespace Lueftungstool.Wpf.ViewModels.Reporting;

public static class MigraDocReportComposer
{
    public static Document Build(ReportContext ctx, IReadOnlyList<ReportBlockSpec> selected, bool includeToc)
    {
        // Kanonische Dokumentreihenfolge + Kapitelnummern — zentral für alle Aufrufer
        // (Einzel/Kombi/Separat/Vorschau/Tests), unabhängig von der Übergabe-Reihenfolge.
        selected = ReportBlockOrder.Sort(selected);
        var plan = ReportDocumentPlan.CreateSingle(selected);
        var nums = new ReportNumberingContext(plan.NumberByBookmark);

        var doc = new Document();
        SetupStyles(doc);
        SetDocumentInfo(doc, ctx, combined: false);

        // Erste Section (Portrait)
        var first = doc.AddSection();
        first.PageSetup.Orientation = Orientation.Portrait;
        SetupSection(first, ctx, suppressFirstPage: true);

        Section current = first;

        // Deckblatt
        var title = first.AddParagraph("v-calc / Lüftungstool", "Title");
        var subtitle = first.AddParagraph("Berechnungsbericht", "Subtitle");

        if (!string.IsNullOrWhiteSpace(ctx.AnlageName))
            first.AddParagraph(ctx.AnlageName, "Subtitle");

        var meta = first.AddParagraph();
        meta.Style = "Meta";
        meta.AddText($"Erstellt: {ctx.CreatedAt:yyyy-MM-dd HH:mm}");
        if (!string.IsNullOrWhiteSpace(ctx.AnlagenStandort))
            meta.AddLineBreak();
        if (!string.IsNullOrWhiteSpace(ctx.AnlagenStandort))
            meta.AddText($"Standort: {ctx.AnlagenStandort}");
        if (!string.IsNullOrWhiteSpace(ctx.FirmaName))
        {
            meta.AddLineBreak();
            meta.AddText($"Firma: {ctx.FirmaName}");
        }
        if (!string.IsNullOrWhiteSpace(ctx.BearbeiterName))
        {
            meta.AddLineBreak();
            meta.AddText($"Bearbeiter: {ctx.BearbeiterName}");
        }
        if (!string.IsNullOrWhiteSpace(ctx.Adresse))
        {
            meta.AddLineBreak();
            meta.AddText($"Adresse: {ctx.Adresse}");
        }
        if (!string.IsNullOrWhiteSpace(ctx.Phone))
        {
            meta.AddLineBreak();
            meta.AddText($"Telefon: {ctx.Phone}");
        }
        if (!string.IsNullOrWhiteSpace(ctx.Email))
        {
            meta.AddLineBreak();
            meta.AddText($"E-Mail: {ctx.Email}");
        }

        // Firmenlogo
        if (!string.IsNullOrWhiteSpace(ctx.LogoPfad) && File.Exists(ctx.LogoPfad))
        {
            try
            {
                var logoPara = first.AddParagraph();
                logoPara.Format.SpaceBefore = "6pt";
                var img = logoPara.AddImage(ctx.LogoPfad);
                img.Height = "30mm";
                img.LockAspectRatio = true;
            }
            catch { /* Logo ignorieren falls nicht ladbar */ }
        }

        // Trennlinie
        var rule = first.AddParagraph();
        rule.Format.Borders.Bottom.Width = "1pt";
        rule.Format.Borders.Bottom.Color = new Color(0, 90, 158);
        rule.Format.SpaceAfter = "12pt";

        // Freigabe-/Unterschriftsblock (Erstellt / Geprüft / Datum)
        AddSignatureBlock(first, ctx);

        // Revisionsverzeichnis (Planungsstände) aufs Deckblatt
        AddRevisionsverzeichnis(first, ctx);

        if (includeToc) AddTableOfContents(first, plan);

        foreach (var spec in selected)
        {
            RenderBlock(doc, ref current, ctx, spec, GetBookmarkName(spec.Id), nums);
        }
        return doc;
    }

    // ── Nummerierte Überschriften (zentral — hält Nummern, Bookmarks und TOC synchron) ──

    /// <summary>Kapitelüberschrift mit Nummer + Bookmark; setzt den Unterkapitel-Zähler zurück.</summary>
    private static Paragraph AddChapterHeading(
        Section section, ReportNumberingContext nums, string title, string bookmark, string style = "H2")
    {
        var h = section.AddParagraph(nums.Chapter(bookmark, title), style);
        h.AddBookmark(bookmark);
        return h;
    }

    /// <summary>Block-interne Unterüberschrift mit N.M-Nummer (unter top-level Kapiteln).</summary>
    private static Paragraph AddSubHeading(
        Section section, ReportNumberingContext nums, string title, string style = "H3")
        => section.AddParagraph(nums.Sub(title), style);

    /// <summary>
    /// Builds a single combined document for multiple Anlagen:
    /// one title page, one table of contents, and each Anlage separated by an H1 heading.
    /// </summary>
    public static Document BuildCombined(
        IReadOnlyList<(ReportContext ctx, string anlageName)> contexts,
        IReadOnlyList<ReportBlockSpec> selected,
        bool includeToc)
    {
        if (contexts == null || contexts.Count == 0)
            throw new ArgumentException("BuildCombined requires at least one context.", nameof(contexts));

        // Kanonische Dokumentreihenfolge + Kapitelnummern (Single Source of Truth
        // für Render-Reihenfolge, Überschriften, TOC und Dialog-Vorschau).
        selected = ReportBlockOrder.Sort(selected);
        var plan = ReportDocumentPlan.CreateCombined(
            contexts.Select(c => c.anlageName).ToList(), selected);
        var nums = new ReportNumberingContext(plan.NumberByBookmark);

        var doc = new Document();
        SetupStyles(doc);

        var first = doc.AddSection();
        first.PageSetup.Orientation = Orientation.Portrait;
        SetupSection(first, contexts[0].ctx, suppressFirstPage: true);

        Section current = first;

        // ── Cover page ──────────────────────────────────────────────────────
        var firstCtx = contexts[0].ctx;
        SetDocumentInfo(doc, firstCtx, combined: true);

        first.AddParagraph("v-calc / Lüftungstool", "Title");
        first.AddParagraph("Berechnungsbericht", "Subtitle");
        first.AddParagraph("Kombinierter Bericht", "Subtitle");

        foreach (var (_, name) in contexts)
        {
            var ap = first.AddParagraph($"· {name}");
            ap.Format.Font.Bold = true;
            ap.Format.SpaceBefore = "2pt";
            ap.Format.SpaceAfter = "0pt";
        }

        var meta = first.AddParagraph();
        meta.Style = "Meta";
        meta.Format.SpaceBefore = "12pt";
        meta.AddText($"Erstellt: {firstCtx.CreatedAt:yyyy-MM-dd HH:mm}");
        if (!string.IsNullOrWhiteSpace(firstCtx.FirmaName))
        {
            meta.AddLineBreak();
            meta.AddText($"Firma: {firstCtx.FirmaName}");
        }
        if (!string.IsNullOrWhiteSpace(firstCtx.BearbeiterName))
        {
            meta.AddLineBreak();
            meta.AddText($"Bearbeiter: {firstCtx.BearbeiterName}");
        }
        if (!string.IsNullOrWhiteSpace(firstCtx.Adresse))
        {
            meta.AddLineBreak();
            meta.AddText($"Adresse: {firstCtx.Adresse}");
        }
        if (!string.IsNullOrWhiteSpace(firstCtx.Phone))
        {
            meta.AddLineBreak();
            meta.AddText($"Telefon: {firstCtx.Phone}");
        }
        if (!string.IsNullOrWhiteSpace(firstCtx.Email))
        {
            meta.AddLineBreak();
            meta.AddText($"E-Mail: {firstCtx.Email}");
        }

        if (!string.IsNullOrWhiteSpace(firstCtx.LogoPfad) && File.Exists(firstCtx.LogoPfad))
        {
            try
            {
                var logoPara = first.AddParagraph();
                logoPara.Format.SpaceBefore = "6pt";
                var img = logoPara.AddImage(firstCtx.LogoPfad);
                img.Height = "30mm";
                img.LockAspectRatio = true;
            }
            catch { /* Logo ignorieren falls nicht ladbar */ }
        }

        var rule = first.AddParagraph();
        rule.Format.Borders.Bottom.Width = "1pt";
        rule.Format.Borders.Bottom.Color = new Color(0, 90, 158);
        rule.Format.SpaceAfter = "12pt";

        // Freigabe-/Unterschriftsblock (Erstellt / Geprüft / Datum)
        AddSignatureBlock(first, firstCtx);

        // Revisionsverzeichnis (Planungsstände) aufs Deckblatt
        AddRevisionsverzeichnis(first, firstCtx);

        if (includeToc)
            AddTableOfContents(first, plan);

        // ── Frontmatter: Vorblätter (projektweit, 1×) ────────────────────────
        // Die Vorblätter zur Ausschreibung sind das Submissions-Frontmatter —
        // ganz vorn rendern, im Per-Anlage-Loop überspringen.
        if (selected.Any(s => s.Id == ReportBlockId.Vorblaetter))
            AddVorblaetter(current, firstCtx, ReportDocumentPlan.BookmarkVorblaetter, nums);

        // ── Global Projektdaten (once) ───────────────────────────────────────
        // Render global project data once if ProjectOverview is selected
        var hasProjectOverview = selected.Any(s => s.Id == ReportBlockId.ProjectOverview);
        if (hasProjectOverview)
        {
            current.AddPageBreak();
            var h = AddChapterHeading(current, nums, "Projektübersicht", ReportDocumentPlan.BookmarkProjektdaten);

            var t = current.AddTable();
            t.Borders.Width = 0.25;

            t.AddColumn("45mm");
            t.AddColumn("120mm");

            void Row(string k, string v)
            {
                var r = t.AddRow();
                r.Cells[0].AddParagraph(k).Format.Font.Bold = true;
                r.Cells[1].AddParagraph(v);
            }

            if (!string.IsNullOrWhiteSpace(firstCtx.ProjectTitle))
                Row(FieldCatalog.ReportLabel(FieldId.ProjektName), firstCtx.ProjectTitle);
            Row(FieldCatalog.ReportLabel(FieldId.AnlagenStandort), firstCtx.AnlagenStandort);
            Row(FieldCatalog.ReportLabel(FieldId.KlimaStation), firstCtx.KlimaStation);
            Row(FieldCatalog.ReportLabel(FieldId.AnlagenHoehe), $"{firstCtx.Anlagenhoehe_m:0.0} {FieldCatalog.Unit(FieldId.AnlagenHoehe)}");
            // Volumenstrom: bei mehreren Anlagen jede Anlage und die Summe – nicht nur die erste.
            foreach (var (bezeichnung, wert) in ProjektVolumenstromZeilen(contexts))
                Row(bezeichnung, wert);

            current.AddParagraph().Format.SpaceAfter = "4pt";
        }

        // ── Per-Anlage content ───────────────────────────────────────────────
        var hasTender = selected.Any(s => s.Id == ReportBlockId.Ausschreibung);

        for (int i = 0; i < contexts.Count; i++)
        {
            var (ctx, anlageName) = contexts[i];

            // Ensure portrait orientation for the Anlage separator heading
            if (current.PageSetup.Orientation != Orientation.Portrait)
            {
                current = doc.AddSection();
                current.PageSetup.Orientation = Orientation.Portrait;
                SetupSection(current, ctx);
            }

            current.AddPageBreak();

            var anlageBookmark = ReportDocumentPlan.AnlageBookmark(i);
            var anlageH = AddChapterHeading(current, nums, anlageName, anlageBookmark, style: "H1");

            foreach (var spec in selected)
            {
                // Projektweite Blöcke wurden bereits global gerendert.
                if (spec.Id is ReportBlockId.Pruefbericht or ReportBlockId.Wirtschaftlichkeit
                    or ReportBlockId.Vorblaetter)
                    continue;

                // Replace ProjectOverview with Anlageninfo in per-anlage sections
                if (spec.Id == ReportBlockId.ProjectOverview)
                    AddAnlageninfo(
                        current,
                        ctx,
                        ReportDocumentPlan.AnlageBlockBookmark(i, spec.Id),
                        nums,
                        addPageBreak: false,
                        headingStyle: "H2");
                else if (spec.Id == ReportBlockId.Ausschreibung)
                {
                    if (ctx.Tender is not null && ctx.Tender.Chapters.Count > 0)
                    {
                        current = doc.AddSection();
                        current.PageSetup.Orientation = Orientation.Portrait;
                        SetupTenderSection(current, ctx);
                        AddTenderSection(current, ctx, ReportDocumentPlan.AnlageBlockBookmark(i, spec.Id), nums,
                            includeCostSummary: false, needsPageBreak: false);
                        current = doc.AddSection();
                        current.PageSetup.Orientation = Orientation.Portrait;
                        SetupSection(current, ctx);
                    }
                    else
                    {
                        AddTenderSection(current, ctx, ReportDocumentPlan.AnlageBlockBookmark(i, spec.Id), nums,
                            includeCostSummary: false);
                    }
                }
                else
                    RenderBlock(doc, ref current, ctx, spec, ReportDocumentPlan.AnlageBlockBookmark(i, spec.Id), nums);
            }
        }

        // ── Endmatter (projektweit, 1×) ──────────────────────────────────────
        // Kostenzusammenstellung → Prüfbericht → Wirtschaftlichkeit, nach den
        // Per-Anlage-Kapiteln (Reihenfolge = ReportDocumentPlan.CreateCombined).
        if (hasTender)
        {
            // Ensure portrait for the summary section
            if (current.PageSetup.Orientation != Orientation.Portrait)
            {
                current = doc.AddSection();
                current.PageSetup.Orientation = Orientation.Portrait;
                SetupSection(current, firstCtx);
            }

            current.AddPageBreak();

            var allSnapshots = new System.Collections.Generic.List<TenderSnapshot>();
            foreach (var (ctx, _) in contexts)
            {
                if (ctx.Tender is not null)
                    allSnapshots.Add(ctx.Tender);
            }

            AddTenderCostSummary(current, allSnapshots, ReportDocumentPlan.BookmarkKostenzusammenstellung, nums);
        }

        if (selected.Any(s => s.Id == ReportBlockId.Pruefbericht))
        {
            EnsurePortrait(doc, ref current, firstCtx);
            AddPruefbericht(current, firstCtx, ReportDocumentPlan.BookmarkPruefbericht, nums);
        }

        if (selected.Any(s => s.Id == ReportBlockId.Wirtschaftlichkeit))
        {
            EnsurePortrait(doc, ref current, firstCtx);
            AddWirtschaftlichkeit(current, firstCtx, ReportDocumentPlan.BookmarkWirtschaftlichkeit, nums);
        }

        return doc;
    }

    /// <summary>Wechselt bei Bedarf in eine neue Portrait-Section (Endmatter nach Landscape-Blöcken).</summary>
    private static void EnsurePortrait(Document doc, ref Section current, ReportContext ctx)
    {
        if (current.PageSetup.Orientation == Orientation.Portrait)
            return;
        current = doc.AddSection();
        current.PageSetup.Orientation = Orientation.Portrait;
        SetupSection(current, ctx);
    }

    private static void RenderBlock(Document doc, ref Section current, ReportContext ctx, ReportBlockSpec spec, string bookmark, ReportNumberingContext nums)
    {
        // Breite Tabellen-Blöcke (>180 mm) laufen im Hochformat über den rechten
        // Rand. Sie werden im Querformat gerendert (267 mm nutzbar).
        var required = (spec.Id == ReportBlockId.Sound
                        || spec.Id == ReportBlockId.IoList
                        || spec.Id == ReportBlockId.RoomBook)
            ? Orientation.Landscape
            : Orientation.Portrait;

        if (current.PageSetup.Orientation != required)
        {
            current = doc.AddSection();
            current.PageSetup.Orientation = required;
            SetupSection(current, ctx);
        }

        switch (spec.Id)
        {
            case ReportBlockId.ProjectOverview:
                AddProjectOverview(current, ctx, bookmark, nums);
                break;
            case ReportBlockId.Temperaturen:
                AddTemperaturen(current, ctx, bookmark, nums);
                break;
            case ReportBlockId.DuctLoss:
                AddDuctLoss(current, ctx, bookmark, nums);
                break;
            case ReportBlockId.Druckverlauf:
                AddDruckverlauf(current, ctx, bookmark, nums);
                break;
            case ReportBlockId.HydraulischerAbgleich:
                AddHydraulischerAbgleich(current, ctx, bookmark, nums);
                break;
            case ReportBlockId.SchemaSnapshot:
                AddSchemaSnapshot(current, ctx, bookmark, nums);
                break;
            case ReportBlockId.Apparatedaten:
                AddApparatedaten(current, ctx, bookmark, nums);
                break;
            case ReportBlockId.HxSnapshot:
                AddHxSnapshot(current, ctx, bookmark, nums);
                break;
            case ReportBlockId.Sound:
                AddSound(current, ctx, bookmark, nums);
                break;
            case ReportBlockId.RoomBook:
                AddRoomBook(current, ctx, bookmark, nums);
                break;
            case ReportBlockId.FormulaDuctLoss:
                AddFormulaDuctLoss(current, ctx, bookmark, nums);
                break;
            case ReportBlockId.FormulaSound:
                AddFormulaSound(current, ctx, bookmark, nums);
                break;
            case ReportBlockId.Materialauszug:
                AddMaterialauszug(current, ctx, bookmark, nums);
                break;
            case ReportBlockId.Wartungsdokument:
                AddWartungsdokument(current, ctx, bookmark, nums);
                break;
            case ReportBlockId.Inbetriebnahme:
                AddInbetriebnahme(current, ctx, bookmark, nums);
                break;
            case ReportBlockId.Funktionsbeschrieb:
                AddFunktionsbeschrieb(current, ctx, bookmark, nums);
                break;
            case ReportBlockId.IoList:
                AddMsrlIoList(current, ctx, bookmark, nums);
                break;
            case ReportBlockId.Funktionssequenzen:
                AddFunktionssequenzen(current, ctx, bookmark, nums);
                break;
            case ReportBlockId.Betriebsstufen:
                AddBetriebsstufen(current, ctx, bookmark, nums);
                break;
            case ReportBlockId.Pruefbericht:
                AddPruefbericht(current, ctx, bookmark, nums);
                break;
            case ReportBlockId.Energie:
                AddEnergie(current, ctx, bookmark, nums);
                break;
            case ReportBlockId.Wirtschaftlichkeit:
                AddWirtschaftlichkeit(current, ctx, bookmark, nums);
                break;
            case ReportBlockId.Leitungsnetz:
                AddLeitungsnetz(current, ctx, bookmark, nums);
                break;
            case ReportBlockId.Vorblaetter:
                AddVorblaetter(current, ctx, bookmark, nums);
                break;
            case ReportBlockId.Ausschreibung:
                if (ctx.Tender is not null && ctx.Tender.Chapters.Count > 0)
                {
                    current = doc.AddSection();
                    current.PageSetup.Orientation = Orientation.Portrait;
                    SetupTenderSection(current, ctx);
                    AddTenderSection(current, ctx, bookmark, nums, needsPageBreak: false);
                    current = doc.AddSection();
                    current.PageSetup.Orientation = Orientation.Portrait;
                    SetupSection(current, ctx);
                }
                else
                {
                    AddTenderSection(current, ctx, bookmark, nums);
                }
                break;
        }
    }

    // ── Energetische Bewertung (per Anlage) ───────────────────────────────

    private static void AddEnergie(Section section, ReportContext ctx, string bookmark, ReportNumberingContext nums)
    {
        section.AddPageBreak();
        var h = AddChapterHeading(section, nums, "Energetische Bewertung", bookmark);

        var e = ctx.Energie;
        if (e is null)
        {
            var p0 = section.AddParagraph("Keine Energiedaten vorhanden.");
            p0.Format.Font.Size = 9;
            return;
        }

        AddSubHeading(section, nums, "Annahmen");
        var at = section.AddTable();
        at.Borders.Width = 0.25;
        at.Format.Font.Size = 9;
        at.AddColumn("70mm");
        at.AddColumn("100mm");

        void ARow(string k, string v)
        {
            var r = at.AddRow();
            r.Cells[0].AddParagraph(k).Format.Font.Bold = true;
            r.Cells[1].AddParagraph(v);
        }

        ARow("Betriebsstunden", $"{e.OperatingHoursPerA:0} h/a");
        ARow("Heizgradtage", $"{e.Hdd_KdPerA:0} Kd/a");
        if (!string.IsNullOrWhiteSpace(e.Basis))
            ARow("Volumenstrom und Gesamtdruck", e.Basis);
        // Offen ausweisen, wo die Bewertung nicht mit dem Wert der Anlage rechnet.
        if (!string.IsNullOrWhiteSpace(e.EigeneWerte))
            ARow("Eigene Werte statt Übernahme", e.EigeneWerte);
        // Ein Gesamtwirkungsgrad je Ventilator (Ventilator × Motor × Antrieb); nur vorhandene Luftseiten
        if (e.EtaSupplyPercent > 0)
            ARow("Gesamtwirkungsgrad Zuluftventilator", $"{e.EtaSupplyPercent:0.#} %");
        if (e.EtaExhaustPercent > 0)
            ARow("Gesamtwirkungsgrad Abluftventilator", $"{e.EtaExhaustPercent:0.#} %");
        ARow("Wärmerückgewinnung", e.WrgEnabled
            ? $"{e.WrgTyp} – Rückwärmzahl {e.WrgEfficiencyPercent:0} %"
            : "keine");

        section.AddParagraph().Format.SpaceAfter = "4pt";

        AddSubHeading(section, nums, "Ergebnisse");
        var rt = section.AddTable();
        rt.Borders.Width = 0.25;
        rt.Format.Font.Size = 9;
        rt.AddColumn("70mm");
        rt.AddColumn("100mm");

        void RRow(string k, string v, bool bold = false)
        {
            var r = rt.AddRow();
            r.Cells[0].AddParagraph(k).Format.Font.Bold = true;
            var p = r.Cells[1].AddParagraph(v);
            if (bold) p.Format.Font.Bold = true;
        }

        RRow("Eingesparte Heizenergie (WRG)", $"{e.HeatingEnergySaved_kWhPerA:N0} kWh/a");
        RRow("Ventilator-Strombedarf", $"{e.FanEnergy_kWhPerA:N0} kWh/a");
        RRow("SFP-Wert Zuluftventilator", e.SfpSupply);
        RRow("SFP-Wert Abluftventilator", e.SfpExhaust);
        RRow("SFP-Wert Anlage (beide Ventilatoren)", $"{e.SfpValue_WPerM3s:N0} W/(m³/s)");
        if (e.WrgEnabled && e.WrgEfficiencyPercent > 0 && e.WrgTargetDefined)
        {
            RRow("WRG-Richtwert",
                (e.WrgTargetMet ? "erreicht" : "nicht erreicht")
                + (string.IsNullOrWhiteSpace(e.WrgTargetRemark) ? "" : $" – {e.WrgTargetRemark}"),
                bold: !e.WrgTargetMet);
        }
        else if (e.WrgEnabled && e.WrgEfficiencyPercent > 0)
        {
            // Ohne eigenen Richtwert wird die Rückwärmzahl genannt, aber nicht bewertet.
            RRow("WRG-Richtwert", string.IsNullOrWhiteSpace(e.WrgTargetRemark)
                ? "kein eigener Richtwert hinterlegt"
                : e.WrgTargetRemark);
        }
        else
        {
            RRow("WRG-Richtwert", "– (keine Wärmerückgewinnung)");
        }

        var note = section.AddParagraph(
            "Vereinfachtes Gradtagzahl-Verfahren, Einsparung im Verhältnis der Betriebsstunden zum "
            + "Dauerbetrieb; SFP-Wert je Ventilator. "
            + Lueftungstool.Core.Energy.EnergyCalc.WrgTargetNote + " "
            + "Die Werte dienen der energetischen Grobbewertung "
            + "und ersetzen keinen normativen Energienachweis.");
        note.Format.Font.Size = 8;
        note.Format.Font.Italic = true;
        note.Format.SpaceBefore = "4pt";

        section.AddParagraph().Format.SpaceAfter = "6pt";
    }

    // ── Wirtschaftlichkeit / LCC (projektweit) ─────────────────────────────

    private static void AddWirtschaftlichkeit(Section section, ReportContext ctx, string bookmark, ReportNumberingContext nums)
    {
        section.AddPageBreak();
        var h = AddChapterHeading(section, nums, "Wirtschaftlichkeit (Projekt)", bookmark);

        var w = ctx.Wirtschaftlichkeit;
        if (w is null)
        {
            var p0 = section.AddParagraph("Keine Wirtschaftlichkeitsdaten vorhanden.");
            p0.Format.Font.Size = 9;
            return;
        }

        AddSubHeading(section, nums, "Annahmen");
        var at = section.AddTable();
        at.Borders.Width = 0.25;
        at.Format.Font.Size = 9;
        at.AddColumn("70mm");
        at.AddColumn("100mm");

        void ARow(string k, string v)
        {
            var r = at.AddRow();
            r.Cells[0].AddParagraph(k).Format.Font.Bold = true;
            r.Cells[1].AddParagraph(v);
        }

        ARow("Strompreis", $"{w.StrompreisChfPerKwh:0.00} CHF/kWh");
        ARow("Wärmepreis", $"{w.WaermepreisChfPerKwh:0.00} CHF/kWh");
        ARow("Betrachtungszeitraum", $"{w.BetrachtungszeitraumJahre} Jahre");
        ARow("WRG-Mehrinvestition", $"{w.WrgMehrinvestitionChf:N0} CHF");

        section.AddParagraph().Format.SpaceAfter = "4pt";

        AddSubHeading(section, nums, "Ergebnisse je Anlage");
        var t = section.AddTable();
        t.Borders.Width = 0.25;
        t.Format.Font.Size = 9;
        t.AddColumn("55mm");
        t.AddColumn("38mm");
        t.AddColumn("38mm");
        t.AddColumn("38mm");

        var th = t.AddRow();
        th.Shading.Color = Colors.LightGray;
        th.Format.Font.Bold = true;
        th.HeadingFormat = true;
        th.Cells[0].AddParagraph("Anlage");
        th.Cells[1].AddParagraph("Stromkosten [CHF/a]");
        th.Cells[2].AddParagraph("WRG-Einsparung [CHF/a]");
        th.Cells[3].AddParagraph("LCC [CHF]");

        foreach (var row in w.Rows)
        {
            var tr = t.AddRow();
            tr.Cells[0].AddParagraph(row.AnlageName);
            tr.Cells[1].AddParagraph($"{row.StromkostenChfPerA:N0}");
            tr.Cells[2].AddParagraph($"{row.EinsparungChfPerA:N0}");
            tr.Cells[3].AddParagraph($"{row.LccChf:N0}");
        }

        var sum = t.AddRow();
        sum.Format.Font.Bold = true;
        sum.Cells[0].AddParagraph("Projekt gesamt");
        sum.Cells[1].AddParagraph($"{w.TotalStromkostenChfPerA:N0}");
        sum.Cells[2].AddParagraph($"{w.TotalEinsparungChfPerA:N0}");
        sum.Cells[3].AddParagraph($"{w.TotalLccChf:N0}");

        var amort = section.AddParagraph(
            w.AmortisationJahre is { } a
                ? $"Amortisation der WRG-Mehrinvestition: {a:0.0} Jahre"
                : "Amortisation: nicht ausweisbar (kein Nettonutzen der WRG oder keine Mehrinvestition erfasst)");
        amort.Format.Font.Size = 9;
        amort.Format.Font.Bold = true;
        amort.Format.SpaceBefore = "4pt";

        // Womit die Amortisation rechnet: Einsparung abzüglich des Stroms für den Druckverlust der WRG
        if (w.TotalWrgStromkostenChfPerA > 0)
        {
            var netto = section.AddParagraph(
                $"WRG-Einsparung {w.TotalEinsparungChfPerA:N0} CHF/a abzüglich Stromkosten für den Druckverlust der WRG "
                + $"{w.TotalWrgStromkostenChfPerA:N0} CHF/a = Nettonutzen {w.TotalEinsparungChfPerA - w.TotalWrgStromkostenChfPerA:N0} CHF/a.");
            netto.Format.Font.Size = 9;
        }

        var note = section.AddParagraph(
            "Preise und Investition sind Nutzereingaben; Ergebnisse sind eine Lebenszykluskosten-Abschätzung "
            + "auf Basis der energetischen Grobbewertung je Anlage.");
        note.Format.Font.Size = 8;
        note.Format.Font.Italic = true;
        note.Format.SpaceBefore = "4pt";

        section.AddParagraph().Format.SpaceAfter = "6pt";
    }

    // ── Leitungsnetz (1-Strich auf dem Grundriss) ──────────────────────────

    private static void AddLeitungsnetz(Section section, ReportContext ctx, string bookmark, ReportNumberingContext nums)
    {
        section.AddPageBreak();
        var h = AddChapterHeading(section, nums, "Leitungsnetz (1-Strich)", bookmark);

        var ln = ctx.Leitungsnetz;
        if (ln is null || ln.Teilstrecken.Count == 0)
        {
            var p0 = section.AddParagraph("Kein Leitungsnetz gezeichnet.");
            p0.Format.Font.Size = 9;
            return;
        }

        var sum = section.AddParagraph(ln.SummaryText);
        sum.Format.Font.Size = 9;
        sum.Format.Font.Bold = true;
        sum.Format.SpaceAfter = "6pt";

        if (ln.Straenge.Count > 0)
        {
            AddSubHeading(section, nums, "Stränge");
            foreach (var s in ln.Straenge)
            {
                var ps = section.AddParagraph(s.Text);
                ps.Format.Font.Size = 9;
                ps.Format.Font.Bold = s.IsMassgebend;
                ps.Format.SpaceAfter = "1pt";
            }
            section.AddParagraph().Format.SpaceAfter = "4pt";
        }

        AddSubHeading(section, nums, "Teilstrecken");
        var t = section.AddTable();
        t.Borders.Width = 0.25;
        t.Format.Font.Size = 9;
        t.AddColumn("28mm");  // Nr
        t.AddColumn("28mm");  // Dimension
        t.AddColumn("22mm");  // Länge
        t.AddColumn("26mm");  // V̇
        t.AddColumn("22mm");  // v
        t.AddColumn("24mm");  // Δp

        var th = t.AddRow();
        th.Shading.Color = Colors.LightGray;
        th.Format.Font.Bold = true;
        th.HeadingFormat = true;
        th.Cells[0].AddParagraph("Nr");
        th.Cells[1].AddParagraph("Dimension");
        th.Cells[2].AddParagraph("L [m]");
        th.Cells[3].AddParagraph("V̇ [m³/h]");
        th.Cells[4].AddParagraph("v [m/s]");
        th.Cells[5].AddParagraph("Δp [Pa]");

        foreach (var ts in ln.Teilstrecken)
        {
            var tr = t.AddRow();
            tr.Format.Font.Bold = ts.IsMassgebend;
            tr.Cells[0].AddParagraph(ts.Id);
            tr.Cells[1].AddParagraph(ts.Dimension);
            tr.Cells[2].AddParagraph($"{ts.LengthM:0.0}");
            tr.Cells[3].AddParagraph($"{ts.Vdot_m3h:0}");
            tr.Cells[4].AddParagraph($"{ts.VelocityMps:0.0}");
            tr.Cells[5].AddParagraph($"{ts.DpPa:0.0}");
        }

        var note = section.AddParagraph(
            "Fett = massgebender Strang. Dimensionsvorschläge nach der eigenen Richtgeschwindigkeit "
            + "(runde Rohrreihe). Einzelwiderstände und Auslässe mit pauschalen Rechenwerten – "
            + "Vorentwurfs-Charakter."
            + (string.IsNullOrWhiteSpace(ln.Annahmen) ? "" : " " + ln.Annahmen));
        note.Format.Font.Size = 8;
        note.Format.Font.Italic = true;
        note.Format.SpaceBefore = "4pt";

        section.AddParagraph().Format.SpaceAfter = "6pt";
    }

    // ── Prüfbericht (projektweite Plausibilitäts-Checks) ──────────────────

    private static void AddPruefbericht(Section section, ReportContext ctx, string bookmark, ReportNumberingContext nums)
    {
        section.AddPageBreak();
        var h = AddChapterHeading(section, nums, "Prüfbericht (Projekt)", bookmark);

        var pruef = ctx.Pruefbericht;
        if (pruef is null)
        {
            var p0 = section.AddParagraph("Keine Prüfdaten vorhanden.");
            p0.Format.Font.Italic = true;
            p0.Format.SpaceAfter = "4pt";
            return;
        }

        var fehler = pruef.Eintraege.Count(e => e.Severity == "Fehler");
        var warnungen = pruef.Eintraege.Count(e => e.Severity == "Warnung");
        var hinweise = pruef.Eintraege.Count(e => e.Severity == "Info");

        var summary = section.AddParagraph(
            $"Geprüft: {pruef.ErstelltAm:dd.MM.yyyy HH:mm}  ·  " +
            $"Fehler: {fehler}  ·  Warnungen: {warnungen}  ·  Hinweise: {hinweise}");
        summary.Format.Font.Bold = true;
        summary.Format.SpaceAfter = "8pt";

        if (pruef.Eintraege.Count == 0)
        {
            var p = section.AddParagraph("Keine Befunde — alle Prüfungen bestanden.");
            p.Format.Font.Italic = true;
            p.Format.SpaceAfter = "4pt";
            return;
        }

        var t = section.AddTable();
        t.Borders.Width = 0.25;
        t.Format.Font.Size = 9;

        t.AddColumn("20mm"); // Schwere
        t.AddColumn("32mm"); // Quelle
        t.AddColumn("42mm"); // Befund (Titel)
        t.AddColumn("81mm"); // Meldung

        var hr = t.AddRow();
        hr.Shading.Color = Colors.LightGray;
        hr.Format.Font.Bold = true;
        hr.Cells[0].AddParagraph("Schwere");
        hr.Cells[1].AddParagraph("Quelle");
        hr.Cells[2].AddParagraph("Befund");
        hr.Cells[3].AddParagraph("Meldung");

        foreach (var e in pruef.Eintraege)
        {
            var row = t.AddRow();

            var sevCell = row.Cells[0].AddParagraph(e.Severity == "Info" ? "Hinweis" : e.Severity);
            sevCell.Format.Font.Bold = true;
            sevCell.Format.Font.Color = e.Severity switch
            {
                "Fehler" => new Color(192, 0, 0),
                "Warnung" => new Color(204, 102, 0),
                _ => new Color(0, 90, 158),
            };

            row.Cells[1].AddParagraph(e.Quelle).Format.Font.Size = 8;
            row.Cells[2].AddParagraph(e.Titel);
            row.Cells[3].AddParagraph(e.Meldung).Format.Font.Size = 8;
        }

        section.AddParagraph().Format.SpaceAfter = "4pt";
    }

    // ── Druckverlauf (kumulierter Druckverlust entlang der Stränge) ───────

    private static void AddDruckverlauf(Section section, ReportContext ctx, string bookmark, ReportNumberingContext nums)
    {
        section.AddPageBreak();
        var h = AddChapterHeading(section, nums, "Druckverlauf", bookmark);

        var hasSupply = ctx.DuctLoss.Supply.Count > 0;
        var hasExhaust = ctx.DuctLoss.Exhaust.Count > 0;

        if (!hasSupply && !hasExhaust)
        {
            var p = section.AddParagraph("Keine Druckverlustsegmente definiert.");
            p.Format.Font.Italic = true;
            p.Format.SpaceAfter = "4pt";
            return;
        }

        section.AddParagraph(
            "Der Druckverlauf zeigt den kumulierten Druckverlust entlang jedes Strangs. " +
            "Geräte-Druckabfälle werden als Sprünge dargestellt."
        ).Format.SpaceAfter = "6pt";

        if (hasSupply)
        {
            AddSubHeading(section, nums, "Zuluftseite (AUL \u2192 ZUL)");
            AddDruckverlaufTable(section, ctx.DuctLoss.Supply);
            var pTotal = section.AddParagraph(FormatDuctTotal("Gesamtdruckverlust Zuluft", ctx.DuctLoss.NetworkSupplyPa, ctx.DuctLoss.DeviceSupplyPa, ctx.DuctLoss.TotalSupplyPa));
            pTotal.Format.Font.Bold = true;
            pTotal.Format.SpaceAfter = "8pt";
            AddStrangHinweis(section, ctx.DuctLoss.StrangHinweisSupply);
        }

        if (hasExhaust)
        {
            AddSubHeading(section, nums, "Abluftseite (ABL \u2192 FOL)");
            AddDruckverlaufTable(section, ctx.DuctLoss.Exhaust);
            var pTotal = section.AddParagraph(FormatDuctTotal("Gesamtdruckverlust Abluft", ctx.DuctLoss.NetworkExhaustPa, ctx.DuctLoss.DeviceExhaustPa, ctx.DuctLoss.TotalExhaustPa));
            pTotal.Format.Font.Bold = true;
            pTotal.Format.SpaceAfter = "8pt";
            AddStrangHinweis(section, ctx.DuctLoss.StrangHinweisExhaust);
        }
    }

    /// <summary>
    /// Vermerk unter der Tabelle einer Luftseite, wenn Zeilen paralleler Stränge im
    /// Gesamtdruck nicht zählen (ΣΔp bleibt dort leer). Ohne solche Zeilen nichts.
    /// </summary>
    private static void AddStrangHinweis(Section section, string? hinweis)
    {
        if (string.IsNullOrWhiteSpace(hinweis)) return;

        var p = section.AddParagraph(hinweis);
        p.Format.Font.Size = 8;
        p.Format.Font.Italic = true;
        p.Format.SpaceAfter = "6pt";
    }

    private static void AddDruckverlaufTable(Section section, IReadOnlyList<DuctRow> rows)
    {
        var table = section.AddTable();
        table.Borders.Width = 0.25;
        table.Format.Font.Size = 9;

        table.AddColumn("8mm");    // Nr
        table.AddColumn("48mm");   // Bezeichnung
        table.AddColumn("18mm");   // Typ
        table.AddColumn("16mm");   // l [m]
        table.AddColumn("16mm");   // Σζ
        table.AddColumn("18mm");   // Δp_R [Pa]
        table.AddColumn("18mm");   // Δp_ζ [Pa]
        table.AddColumn("18mm");   // Δp_tot [Pa]
        table.AddColumn("18mm");   // ΣΔp [Pa]

        var header = table.AddRow();
        header.Shading.Color = Colors.LightGray;
        header.Format.Font.Bold = true;
        header.Cells[0].AddParagraph("#");
        header.Cells[1].AddParagraph("Bezeichnung");
        header.Cells[2].AddParagraph("Typ");
        header.Cells[3].AddParagraph("l [m]");
        header.Cells[4].AddParagraph("\u03A3\u03B6");
        AddSymText(header.Cells[5].AddParagraph(), "\u0394p_R [Pa]");
        AddSymText(header.Cells[6].AddParagraph(), "\u0394p_\u03B6 [Pa]");
        AddSymText(header.Cells[7].AddParagraph(), "\u0394p_tot [Pa]");
        header.Cells[8].AddParagraph("\u03A3\u0394p [Pa]");

        foreach (var r in rows)
        {
            var row = table.AddRow();
            row.Cells[0].AddParagraph(r.Nr.ToString());
            row.Cells[1].AddParagraph(r.Label);
            row.Cells[2].AddParagraph(r.ItemType.ToString());
            row.Cells[3].AddParagraph($"{r.Length_m:0.0}");
            row.Cells[3].Format.Alignment = ParagraphAlignment.Right;
            row.Cells[4].AddParagraph($"{r.ZetaSum:0.00}");
            row.Cells[4].Format.Alignment = ParagraphAlignment.Right;
            row.Cells[5].AddParagraph(r.dpR_Pa.HasValue ? $"{r.dpR_Pa:0.0}" : "\u2014");
            row.Cells[5].Format.Alignment = ParagraphAlignment.Right;
            row.Cells[6].AddParagraph(r.dpZeta_Pa.HasValue ? $"{r.dpZeta_Pa:0.0}" : "\u2014");
            row.Cells[6].Format.Alignment = ParagraphAlignment.Right;
            row.Cells[7].AddParagraph(r.dpTot_Pa.HasValue ? $"{r.dpTot_Pa:0.0}" : "\u2014");
            row.Cells[7].Format.Alignment = ParagraphAlignment.Right;
            row.Cells[8].AddParagraph(r.sumDp_Pa.HasValue ? $"{r.sumDp_Pa:0.0}" : "\u2014");
            row.Cells[8].Format.Alignment = ParagraphAlignment.Right;

            if (r.ItemType == DuctItemType.Geraet)
                row.Shading.Color = new Color(245, 245, 255);
        }

        section.AddParagraph().Format.SpaceAfter = "4pt";
    }

    // ── Hydraulischer Abgleich ────────────────────────────────────────────

    private static void AddHydraulischerAbgleich(Section section, ReportContext ctx, string bookmark, ReportNumberingContext nums)
    {
        section.AddPageBreak();
        var h = AddChapterHeading(section, nums, "Hydraulischer Abgleich", bookmark);

        var snap = ctx.HydraulicBalancing;
        var zuluft = snap?.SupplyStraenge ?? Array.Empty<HydraulicStrangSnapshot>();
        var abluft = snap?.ExhaustStraenge ?? Array.Empty<HydraulicStrangSnapshot>();
        var anschluesse = snap?.Branches ?? Array.Empty<HydraulicBranchSnapshot>();

        if (zuluft.Count == 0 && abluft.Count == 0 && anschluesse.Count == 0)
        {
            var p = section.AddParagraph(
                "Keine Str\u00e4nge festgelegt. Im Tab \u00abDruckverlust \u2192 Hydraulischer Abgleich\u00bb je Strang " +
                "die Teilstrecken eintragen, um den Abgleich zu rechnen.");
            p.Format.Font.Italic = true;
            p.Format.SpaceAfter = "4pt";
            return;
        }

        // 1) Stränge aus der Druckverlusttabelle – dieselbe Rechnung wie im Tab
        if (zuluft.Count > 0 || abluft.Count > 0)
        {
            section.AddParagraph(
                "Die Str\u00e4nge einer Luftseite liegen parallel. Der Strang mit dem h\u00f6chsten Druckverlust " +
                "(Indexstrang) bestimmt den Druck, den der Ventilator aufbringen muss; die \u00fcbrigen Str\u00e4nge " +
                "werden um die Differenz gedrosselt. Die Drossel ist mit Luftmenge und Querschnitt der " +
                "genannten Zeile der Druckverlusttabelle bemessen."
            ).Format.SpaceAfter = "6pt";

            if (zuluft.Count > 0)
            {
                AddSubHeading(section, nums, "Zuluftseite (AUL + ZUL)");
                AddStrangTable(section, zuluft);
            }

            if (abluft.Count > 0)
            {
                AddSubHeading(section, nums, "Abluftseite (ABL + FOL)");
                AddStrangTable(section, abluft);
            }
        }

        // 2) Apparate je Raumanschluss aus dem Schema – ohne Kanalnetz
        if (anschluesse.Count == 0) return;

        AddSubHeading(section, nums, "Apparate je Raumanschluss");
        section.AddParagraph(
            "Druckverlust der Apparate, die im Schema zwischen Raumanschluss und Ger\u00e4t liegen, und die " +
            "Differenz zum ung\u00fcnstigsten Anschluss. Das Kanalnetz ist darin nicht enthalten."
        ).Format.SpaceAfter = "6pt";

        var t = section.AddTable();
        t.Borders.Width = 0.25;
        t.Format.Font.Size = 9;

        t.AddColumn("55mm");  // Raum
        t.AddColumn("30mm");  // Medium
        t.AddColumn("35mm");  // Δp Apparate
        t.AddColumn("35mm");  // Differenz
        t.AddColumn("25mm");  // Massgebend

        var hr = t.AddRow();
        hr.Shading.Color = Colors.LightGray;
        hr.Format.Font.Bold = true;
        hr.Cells[0].AddParagraph("Raum");
        hr.Cells[1].AddParagraph("Medium");
        hr.Cells[2].AddParagraph("\u0394p Apparate [Pa]");
        hr.Cells[2].Format.Alignment = ParagraphAlignment.Right;
        hr.Cells[3].AddParagraph("Differenz [Pa]");
        hr.Cells[3].Format.Alignment = ParagraphAlignment.Right;
        hr.Cells[4].AddParagraph("Massgebend");
        hr.Cells[4].Format.Alignment = ParagraphAlignment.Center;

        foreach (var b in anschluesse)
        {
            var row = t.AddRow();
            row.Cells[0].AddParagraph(b.RoomName);
            row.Cells[1].AddParagraph(b.Medium);
            row.Cells[2].AddParagraph($"{b.DpStrang_Pa:0.0}");
            row.Cells[2].Format.Alignment = ParagraphAlignment.Right;
            row.Cells[3].AddParagraph($"{b.DpVentil_Pa:0.0}");
            row.Cells[3].Format.Alignment = ParagraphAlignment.Right;
            row.Cells[4].AddParagraph(b.IsCritical ? "\u25CF" : "");
            row.Cells[4].Format.Alignment = ParagraphAlignment.Center;

            if (b.IsCritical)
            {
                row.Format.Font.Bold = true;
                row.Shading.Color = new Color(255, 248, 230);
            }
        }

        section.AddParagraph().Format.SpaceAfter = "6pt";
    }

    /// <summary>Tabelle der Stränge einer Luftseite mit Abgleichdruck und Drosselbemessung.</summary>
    private static void AddStrangTable(Section section, IReadOnlyList<HydraulicStrangSnapshot> straenge)
    {
        var t = section.AddTable();
        t.Borders.Width = 0.25;
        t.Format.Font.Size = 9;

        t.AddColumn("36mm");  // Strang
        t.AddColumn("28mm");  // Teilstrecken
        t.AddColumn("18mm");  // Σdp
        t.AddColumn("20mm");  // Abgleich
        t.AddColumn("12mm");  // Index
        t.AddColumn("16mm");  // Drossel in
        t.AddColumn("17mm");  // Kv
        t.AddColumn("17mm");  // Blende
        t.AddColumn("16mm");  // ζ

        var hr = t.AddRow();
        hr.Shading.Color = Colors.LightGray;
        hr.Format.Font.Bold = true;
        hr.Cells[0].AddParagraph("Strang");
        hr.Cells[1].AddParagraph("Teilstrecken (#)");
        hr.Cells[2].AddParagraph("\u03A3\u0394p [Pa]");
        hr.Cells[3].AddParagraph("Abgleich [Pa]");
        hr.Cells[4].AddParagraph("Index");
        hr.Cells[5].AddParagraph("Drossel in");
        hr.Cells[6].AddParagraph("Kv [m\u00B3/h]");
        hr.Cells[7].AddParagraph("Blende [mm]");
        hr.Cells[8].AddParagraph("\u03B6 erf.");
        for (var i = 2; i <= 8; i++)
            hr.Cells[i].Format.Alignment = i == 4 ? ParagraphAlignment.Center : ParagraphAlignment.Right;

        foreach (var s in straenge)
        {
            var row = t.AddRow();
            row.Cells[0].AddParagraph(s.Name);
            row.Cells[1].AddParagraph(s.Zeilen);
            row.Cells[2].AddParagraph($"{s.DpTotal_Pa:0}");
            row.Cells[3].AddParagraph($"{s.DpBalance_Pa:0}");
            row.Cells[4].AddParagraph(s.IsIndex ? "\u25CF" : "");
            row.Cells[5].AddParagraph(s.ThrottleRowNr > 0 ? $"#{s.ThrottleRowNr}" : "\u2014");
            row.Cells[6].AddParagraph(s.NeedsThrottling && s.RequiredKv > 0 ? $"{s.RequiredKv:0.0}" : "\u2014");
            row.Cells[7].AddParagraph(s.NeedsThrottling && s.OrificeDiameter_mm > 0 ? $"{s.OrificeDiameter_mm:0}" : "\u2014");
            row.Cells[8].AddParagraph(s.NeedsThrottling && s.RequiredZeta > 0 ? $"{s.RequiredZeta:0.0}" : "\u2014");
            for (var i = 2; i <= 8; i++)
                row.Cells[i].Format.Alignment = i == 4 ? ParagraphAlignment.Center : ParagraphAlignment.Right;

            if (s.IsIndex)
            {
                row.Format.Font.Bold = true;
                row.Shading.Color = new Color(255, 248, 230);
            }
        }

        // Was an einer Eingabe nicht verwertet werden konnte, gehört auch in den Bericht
        foreach (var s in straenge.Where(s => !string.IsNullOrWhiteSpace(s.Hinweis)))
        {
            var p = section.AddParagraph($"Strang \u00ab{s.Name}\u00bb: {s.Hinweis}");
            p.Format.Font.Size = 8;
            p.Format.Font.Italic = true;
        }

        section.AddParagraph().Format.SpaceAfter = "6pt";
    }

    // ── Wartungsdokument ──────────────────────────────────────────────────

    private static void AddWartungsdokument(Section section, ReportContext ctx, string bookmark, ReportNumberingContext nums)
    {
        section.AddPageBreak();
        var h = AddChapterHeading(section, nums, "Wartungsdokument", bookmark);

        // Projektdaten-Kopf
        AddSubHeading(section, nums, "Anlagedaten");

        var meta = section.AddTable();
        meta.Borders.Width = 0.25;
        meta.Format.Font.Size = 9;
        meta.AddColumn("50mm");
        meta.AddColumn("120mm");

        void MetaRow(string k, string v)
        {
            if (string.IsNullOrWhiteSpace(v)) return;
            var r = meta.AddRow();
            r.Cells[0].AddParagraph(k).Format.Font.Bold = true;
            r.Cells[1].AddParagraph(v);
        }

        MetaRow("Anlage", ctx.AnlageName);
        MetaRow("Anlagennummer", ctx.AnlagenNummer);
        MetaRow("Standort", ctx.AnlagenStandort);
        MetaRow("Geb\u00e4udebereich", ctx.GebaeudeBereich);
        MetaRow("Firma", ctx.FirmaName);
        MetaRow("Bearbeiter", ctx.BearbeiterName);
        MetaRow("Datum", ctx.CreatedAt.ToString("yyyy-MM-dd"));

        section.AddParagraph().Format.SpaceAfter = "6pt";

        // Allgemeine Sicherheitshinweise
        AddSubHeading(section, nums, "Allgemeine Sicherheits- und Arbeitshinweise");
        var safetyItems = new[]
        {
            "Vor Beginn jeder Wartungsarbeit Anlage sicherheitsm\u00e4ssig ausser Betrieb setzen.",
            "Spannungsfreiheit sicherstellen und gegen Wiedereinschalten sichern (LOTO-Verfahren).",
            "Hygienische Anforderungen an raumlufttechnische Anlagen einhalten.",
            "Pers\u00f6nliche Schutzausr\u00fcstung (PSA) tragen: Atemschutz, Handschuhe, Schutzbrille.",
            "Protokollierung aller ausgef\u00fchrten Arbeiten und festgestellten M\u00e4ngel."
        };
        foreach (var item in safetyItems)
        {
            var pi = section.AddParagraph($"\u2022 {item}");
            pi.Format.Font.Size = 9;
            pi.Format.LeftIndent = "6mm";
            pi.Format.SpaceAfter = "1pt";
        }
        section.AddParagraph().Format.SpaceAfter = "4pt";

        // Geräteliste aus Apparatedaten
        var snap = ctx.Apparatedaten;
        if (snap is null || snap.Medien.All(m => m.Apparate.Count == 0))
        {
            var p = section.AddParagraph("Keine Apparate definiert \u2013 bitte Ger\u00e4te im Schema hinzuf\u00fcgen.");
            p.Format.Font.Italic = true;
            p.Format.SpaceAfter = "4pt";
        }
        else
        {
            AddSubHeading(section, nums, "Apparatespezifische Wartungspositionen");

            int idx = 1;
            foreach (var medium in snap.Medien)
            {
                foreach (var apparat in medium.Apparate)
                {
                    var pTitle = section.AddParagraph($"{idx}. {apparat.Name} [{apparat.TypLabel}] \u2013 {medium.MediumCode}");
                    pTitle.Format.Font.Bold = true;
                    pTitle.Format.Font.Size = 10;
                    pTitle.Format.SpaceBefore = "6pt";
                    pTitle.Format.SpaceAfter = "2pt";

                    var wartungsItems = GetWartungsItems(apparat.TypLabel);
                    foreach (var wi in wartungsItems)
                    {
                        var pw = section.AddParagraph($"\u2610 {wi}");
                        pw.Format.Font.Size = 9;
                        pw.Format.LeftIndent = "8mm";
                        pw.Format.SpaceAfter = "1pt";
                    }

                    var pBem = section.AddParagraph("Bemerkungen: _______________________________________________");
                    pBem.Format.Font.Size = 9;
                    pBem.Format.LeftIndent = "8mm";
                    pBem.Format.SpaceBefore = "3pt";
                    pBem.Format.SpaceAfter = "4pt";

                    idx++;
                }
            }
        }

        // Abschluss / Freigabe
        AddSubHeading(section, nums, "Abschluss / Freigabe");
        var signOff = new[]
        {
            "Arbeiten ausgef\u00fchrt durch: ________________________________",
            "Firma / Abteilung: ________________________________",
            "Datum der Ausf\u00fchrung: ________________________________",
            "N\u00e4chster Wartungstermin: ________________________________",
            "",
            "Festgestellte M\u00e4ngel: ________________________________",
            "",
            "Unterschrift / Freigabe: ________________________________"
        };
        foreach (var line in signOff)
        {
            var ps = section.AddParagraph(line);
            ps.Format.Font.Size = 9;
            ps.Format.SpaceAfter = "2pt";
        }

        section.AddParagraph().Format.SpaceAfter = "6pt";
    }

    private static string[] GetWartungsItems(string typLabel)
    {
        return typLabel.ToLowerInvariant() switch
        {
            "filter" => new[]
            {
                "Sichtkontrolle auf Verschmutzung und Besch\u00e4digung",
                "Druckverlust \u00fcber Filter messen und mit Grenzwert vergleichen",
                "Filterwechsel bei \u00dcberschreitung des max. Differenzdrucks",
                "Filtergeh\u00e4use innen reinigen",
                "Einbaurichtung (Str\u00f6mungsrichtung) beachten"
            },
            "ventilator" => new[]
            {
                "Laufrad auf Verschmutzung und Unwucht pr\u00fcfen",
                "Lagerger\u00e4usche kontrollieren",
                "Schwingungen messen / kontrollieren",
                "Motor und Antrieb visuell pr\u00fcfen",
                "Drehzahl und Volumenstrom messen und mit Soll vergleichen"
            },
            "lufterhitzer" => new[]
            {
                "Registerfl\u00e4chen auf Verschmutzung pr\u00fcfen und reinigen",
                "Dichtheit der Anschl\u00fcsse und Rohrleitungen pr\u00fcfen",
                "Frostschutz- und Temperaturf\u00fchler auf Funktion pr\u00fcfen",
                "Ventile und Regelorgane auf Funktion und Leckage kontrollieren"
            },
            "luftk\u00fchler" or "luftkuehler" => new[]
            {
                "Registerfl\u00e4chen reinigen",
                "Kondensatwanne reinigen und auf Dichtheit pr\u00fcfen",
                "Kondensatablauf und Siphon auf Funktion pr\u00fcfen",
                "Hygienischen Zustand bewerten"
            },
            "befeuchter" => new[]
            {
                "Hygienische Pr\u00fcfung",
                "Wasserqualit\u00e4t pr\u00fcfen (Leitf\u00e4higkeit, pH-Wert)",
                "D\u00fcsen / Spr\u00fchelemente auf Verstopfung pr\u00fcfen",
                "Tropfenabscheider kontrollieren und reinigen"
            },
            "schalld\u00e4mpfer" or "schalldaempfer" => new[]
            {
                "Sichtpr\u00fcfung auf Besch\u00e4digung der Kulissen",
                "Kulissen auf Verschmutzung und Faserflucht pr\u00fcfen",
                "Druckverlust \u00fcber Schalld\u00e4mpfer messen"
            },
            _ => new[]
            {
                "Sichtpr\u00fcfung auf Verschmutzung, Korrosion und mechanische Sch\u00e4den",
                "Befestigungen und Verbindungen pr\u00fcfen",
                "Funktion gem\u00e4ss Betriebsanleitung kontrollieren",
                "Geh\u00e4use auf Dichtheit und Zustand pr\u00fcfen"
            }
        };
    }

    // ── Inbetriebnahme ────────────────────────────────────────────────────

    private static void AddInbetriebnahme(Section section, ReportContext ctx, string bookmark, ReportNumberingContext nums)
    {
        section.AddPageBreak();
        var h = AddChapterHeading(section, nums, "Inbetriebnahmeprotokoll", bookmark);

        AddSubHeading(section, nums, "Projektdaten");
        var meta = section.AddTable();
        meta.Borders.Width = 0.25;
        meta.Format.Font.Size = 9;
        meta.AddColumn("50mm");
        meta.AddColumn("120mm");

        void Row(string k, string v)
        {
            var r = meta.AddRow();
            r.Cells[0].AddParagraph(k).Format.Font.Bold = true;
            r.Cells[1].AddParagraph(string.IsNullOrWhiteSpace(v) ? "________________________________" : v);
        }

        var ibn = ctx.Inbetriebnahme;

        Row("Anlage", ctx.AnlageName);
        Row("Anlagennummer", ctx.AnlagenNummer);
        Row("Standort", ctx.AnlagenStandort);
        if (!string.IsNullOrWhiteSpace(ibn?.AuftragNummer))
            Row("Auftragsnummer", ibn!.AuftragNummer);
        Row("Datum", ibn?.DatumMessung ?? "");
        Row("Inbetriebnehmer", ibn?.Pruefer ?? "");

        section.AddParagraph().Format.SpaceAfter = "6pt";

        AddSubHeading(section, nums, "Allgemeine Pr\u00fcfpunkte");
        var generalChecks = new[]
        {
            "Montage aller Komponenten gem\u00e4ss Planungsunterlagen gepr\u00fcft",
            "Kanalf\u00fchrung auf Dichtheit gepr\u00fcft (Sichtpr\u00fcfung / Drucktest)",
            "Elektrische Anschl\u00fcsse und Verdrahtung gepr\u00fcft",
            "Regelungstechnik / DDC parametriert und funktionsbereit",
            "Brandschutzklappen auf korrekte Einbaulage und Funktion gepr\u00fcft",
            "Sicherheitseinrichtungen (NOT-AUS, Frostschutz) getestet",
            "Drehrichtung aller Ventilatoren gepr\u00fcft",
            "Volumenstrom Zuluft / Abluft gemessen und einreguliert",
            "Druckverlust \u00fcber Gesamtanlage gemessen"
        };
        foreach (var check in generalChecks)
        {
            var pc = section.AddParagraph($"\u2610 {check}");
            pc.Format.Font.Size = 9;
            pc.Format.LeftIndent = "6mm";
            pc.Format.SpaceAfter = "1pt";
        }
        section.AddParagraph().Format.SpaceAfter = "4pt";

        var snap = ctx.Apparatedaten;
        if (snap is not null && snap.Medien.Any(m => m.Apparate.Count > 0))
        {
            AddSubHeading(section, nums, "Ger\u00e4tespezifische Pr\u00fcfpunkte");

            foreach (var medium in snap.Medien)
            {
                foreach (var apparat in medium.Apparate)
                {
                    var pDev = section.AddParagraph($"{apparat.Name} [{apparat.TypLabel}] \u2013 {medium.MediumCode}");
                    pDev.Format.Font.Bold = true;
                    pDev.Format.Font.Size = 9.5;
                    pDev.Format.SpaceBefore = "4pt";
                    pDev.Format.SpaceAfter = "2pt";

                    var checks = GetInbetriebnahmeChecks(apparat.TypLabel);
                    foreach (var c in checks)
                    {
                        var pc = section.AddParagraph($"\u2610 {c}");
                        pc.Format.Font.Size = 9;
                        pc.Format.LeftIndent = "8mm";
                        pc.Format.SpaceAfter = "1pt";
                    }
                }
            }
        }

        section.AddParagraph().Format.SpaceAfter = "4pt";

        AddSubHeading(section, nums, "Messwerte");

        if (ibn is not null && ibn.Messpunkte.Count > 0)
        {
            // Erfasste Messpunkte aus dem Inbetriebnahme-Tab (Soll/Ist/Einreguliert + Status).
            var mt = section.AddTable();
            mt.Borders.Width = 0.25;
            mt.Format.Font.Size = 8;
            mt.AddColumn("8mm");   // Nr
            mt.AddColumn("40mm");  // Bezeichnung
            mt.AddColumn("26mm");  // Messpunkt/Ort
            mt.AddColumn("14mm");  // Einheit
            mt.AddColumn("17mm");  // Soll
            mt.AddColumn("17mm");  // Ist
            mt.AddColumn("17mm");  // Einreguliert
            mt.AddColumn("18mm");  // Status
            mt.AddColumn("23mm");  // Bemerkung

            var mh = mt.AddRow();
            mh.Shading.Color = Colors.LightGray;
            mh.Format.Font.Bold = true;
            mh.HeadingFormat = true;
            mh.Cells[0].AddParagraph("Nr");
            mh.Cells[1].AddParagraph("Bezeichnung");
            mh.Cells[2].AddParagraph("Messpunkt / Ort");
            mh.Cells[3].AddParagraph("Einheit");
            mh.Cells[4].AddParagraph("Soll");
            mh.Cells[5].AddParagraph("Ist");
            mh.Cells[6].AddParagraph("Einreguliert");
            mh.Cells[7].AddParagraph("Status");
            mh.Cells[8].AddParagraph("Bemerkung");

            foreach (var mp in ibn.Messpunkte)
            {
                var mr = mt.AddRow();
                mr.Cells[0].AddParagraph(mp.Nr.ToString());
                mr.Cells[1].AddParagraph(mp.Bezeichnung);
                mr.Cells[2].AddParagraph(mp.MesspunktOrt);
                mr.Cells[3].AddParagraph(mp.Einheit);
                mr.Cells[4].AddParagraph(mp.SollWert);
                mr.Cells[5].AddParagraph(mp.IstWert);
                mr.Cells[6].AddParagraph(mp.EinreguliertWert);
                var st = mr.Cells[7].AddParagraph(mp.StatusLabel);
                if (mp.StatusLabel is "Mangel" or "Abweichung")
                    st.Format.Font.Bold = true;
                mr.Cells[8].AddParagraph(mp.Bemerkung);
            }

            var summary = section.AddParagraph(
                $"{ibn.Messpunkte.Count} Messpunkte \u2013 " +
                $"{ibn.AnzahlInOrdnung} i.O., " +
                $"{ibn.AnzahlAbweichungen} Abweichung(en), " +
                $"{ibn.AnzahlMaengel} Mangel/M\u00e4ngel");
            summary.Format.Font.Size = 9;
            summary.Format.Font.Bold = true;
            summary.Format.SpaceBefore = "4pt";
        }
        else
        {
            // Noch keine Messpunkte erfasst: Blanko-Formular zum Ausf\u00fcllen vor Ort.
            var mt = section.AddTable();
            mt.Borders.Width = 0.25;
            mt.Format.Font.Size = 9;
            mt.AddColumn("60mm");
            mt.AddColumn("40mm");
            mt.AddColumn("40mm");
            mt.AddColumn("40mm");

            var mh = mt.AddRow();
            mh.Shading.Color = Colors.LightGray;
            mh.Format.Font.Bold = true;
            mh.Cells[0].AddParagraph("Messgr\u00f6sse");
            mh.Cells[1].AddParagraph("Soll");
            mh.Cells[2].AddParagraph("Ist");
            mh.Cells[3].AddParagraph("Abweichung");

            // Soll-Werte je Luftseite. Eine Luftseite, die es in der Anlage nicht gibt
            // (nur Zuluft / nur Abluft), erscheint nicht.
            var hasSupplySide = ctx.HasSupplyAir;
            var hasExhaustSide = ctx.HasExhaustAir;
            var vSupply = ctx.SupplyVdot_m3h ?? ctx.Volumenstrom_m3h;
            var vExhaust = ctx.ExtractVdot_m3h ?? ctx.Volumenstrom_m3h;

            var messgroessen = new List<(string, string)>();
            if (hasSupplySide) messgroessen.Add(("Volumenstrom Zuluft [m\u00b3/h]", $"{vSupply:0}"));
            if (hasExhaustSide) messgroessen.Add(("Volumenstrom Abluft [m\u00b3/h]", $"{vExhaust:0}"));
            if (hasSupplySide) messgroessen.Add(("Gesamtdruck Zuluft [Pa]", $"{ctx.DuctLoss.TotalSupplyPa:0}"));
            if (hasExhaustSide) messgroessen.Add(("Gesamtdruck Abluft [Pa]", $"{ctx.DuctLoss.TotalExhaustPa:0}"));
            if (hasSupplySide) messgroessen.Add(("Zulufttemperatur [\u00b0C]", ""));
            if (hasExhaustSide) messgroessen.Add(("Ablufttemperatur [\u00b0C]", ""));
            foreach (var (label, soll) in messgroessen)
            {
                var mr = mt.AddRow();
                mr.Cells[0].AddParagraph(label);
                mr.Cells[1].AddParagraph(soll);
                mr.Cells[2].AddParagraph("");
                mr.Cells[3].AddParagraph("");
            }
        }

        section.AddParagraph().Format.SpaceAfter = "6pt";

        // Erfasste M\u00e4ngel aus dem Tab (falls vorhanden) vor dem Freigabeblock ausweisen.
        if (!string.IsNullOrWhiteSpace(ibn?.MaengelListe))
        {
            AddSubHeading(section, nums, "M\u00e4ngel / Feststellungen");
            var pm = section.AddParagraph(ibn!.MaengelListe);
            pm.Format.Font.Size = 9;
            pm.Format.SpaceAfter = "6pt";
        }

        AddSubHeading(section, nums, "Freigabe");
        var signoff = new List<string>
        {
            $"Inbetriebnahme durchgef\u00fchrt durch: {FillIn(ibn?.Pruefer)}",
            $"Datum: {FillIn(ibn?.DatumMessung)}",
            "Ergebnis: \u2610 Bestanden  \u2610 Bedingt bestanden  \u2610 Nicht bestanden",
            "Unterschrift: ________________________________"
        };
        if (string.IsNullOrWhiteSpace(ibn?.MaengelListe))
            signoff.Insert(3, "M\u00e4ngel: _______________________________________________");
        foreach (var line in signoff)
        {
            var ps = section.AddParagraph(line);
            ps.Format.Font.Size = 9;
            ps.Format.SpaceAfter = "3pt";
        }

        section.AddParagraph().Format.SpaceAfter = "6pt";
    }

    /// <summary>Erfasster Wert oder Ausf\u00fcll-Linie f\u00fcrs Blanko-Protokoll.</summary>
    private static string FillIn(string? value)
        => string.IsNullOrWhiteSpace(value) ? "________________________________" : value;

    private static string[] GetInbetriebnahmeChecks(string typLabel)
    {
        return typLabel.ToLowerInvariant() switch
        {
            "filter" => new[]
            {
                "Filter eingebaut und korrekt fixiert",
                "Str\u00f6mungsrichtung korrekt",
                "Differenzdruck Anfangswert gemessen und dokumentiert"
            },
            "ventilator" => new[]
            {
                "Drehrichtung gepr\u00fcft",
                "Drehzahl gemessen und dokumentiert",
                "Volumenstrom einreguliert",
                "Motorstrom gemessen und mit Typenschild verglichen",
                "Schwingungsmessung durchgef\u00fchrt"
            },
            "lufterhitzer" => new[]
            {
                "Hydraulischer Anschluss dicht",
                "Frostschutzfunktion getestet",
                "Regelventil auf Funktion gepr\u00fcft",
                "Temperatur nach Register gemessen"
            },
            "luftk\u00fchler" or "luftkuehler" => new[]
            {
                "Hydraulischer Anschluss dicht",
                "Kondensatablauf funktioniert",
                "Regelventil auf Funktion gepr\u00fcft",
                "Temperatur nach Register gemessen"
            },
            _ => new[]
            {
                "Einbaulage und Befestigung gepr\u00fcft",
                "Funktion gem\u00e4ss Herstellerangaben getestet"
            }
        };
    }

    // ── Funktionsbeschrieb (standalone) ───────────────────────────────────

    private static void AddFunktionsbeschrieb(Section section, ReportContext ctx, string bookmark, ReportNumberingContext nums)
    {
        section.AddPageBreak();
        var h = AddChapterHeading(section, nums, "Funktionsbeschrieb", bookmark);

        // Block-basierter Funktionsbeschrieb (inkl. manueller Overrides) — einzige Quelle.
        var blocks = ctx.Msrl.FunctionBlocks;
        if (blocks is not { Count: > 0 })
        {
            var p = section.AddParagraph(
                "Kein Funktionsbeschrieb erfasst. Bitte im MSRL-Tab den Funktionsbeschrieb hinterlegen.");
            p.Format.Font.Italic = true;
            p.Format.SpaceAfter = "4pt";
            return;
        }

        foreach (var block in blocks)
        {
            if (!string.IsNullOrWhiteSpace(block.Heading))
            {
                var bh = section.AddParagraph(block.Heading, "H3");
                bh.Format.SpaceBefore = "6pt";
            }
            if (!string.IsNullOrWhiteSpace(block.Content))
            {
                var bc = section.AddParagraph(block.Content);
                bc.Format.SpaceAfter = "6pt";
            }
        }
    }

    // ── Funktionssequenzen (standalone) ───────────────────────────────────

    private static void AddFunktionssequenzen(Section section, ReportContext ctx, string bookmark, ReportNumberingContext nums)
    {
        section.AddPageBreak();
        var h = AddChapterHeading(section, nums, "Funktionssequenzen", bookmark);

        if (string.IsNullOrWhiteSpace(ctx.Msrl.FunktionsSequenzen))
        {
            var p = section.AddParagraph(
                "Keine Funktionssequenzen erfasst. Bitte im MSRL-Tab die Funktionssequenzen hinterlegen.");
            p.Format.Font.Italic = true;
            p.Format.SpaceAfter = "4pt";
            return;
        }

        var fs = section.AddParagraph(ctx.Msrl.FunktionsSequenzen);
        fs.Format.Font.Size = 9.5;
        fs.Format.Font.Name = "Courier New";
        fs.Format.SpaceAfter = "6pt";
    }

    // ── Betriebsstufen (standalone) ──────────────────────────────────────

    private static void AddBetriebsstufen(Section section, ReportContext ctx, string bookmark, ReportNumberingContext nums)
    {
        section.AddPageBreak();
        var h = AddChapterHeading(section, nums, "Betriebsstufen", bookmark);

        if (ctx.Msrl.FanSequence is not null)
        {
            AddFanSequenceSection(section, ctx.Msrl.FanSequence, nums);
            return;
        }

        if (ctx.Msrl.OperatingStages.Count == 0)
        {
            var p = section.AddParagraph(
                "Keine Betriebsstufen definiert. Bitte im MSRL-Tab die Ventilatorsequenz konfigurieren.");
            p.Format.Font.Italic = true;
            p.Format.SpaceAfter = "4pt";
            return;
        }

        var st = section.AddTable();
        st.Borders.Width = 0.25;
        st.Format.Font.Size = 9;

        st.AddColumn("14mm");
        st.AddColumn("40mm");
        st.AddColumn("26mm");
        st.AddColumn("26mm");
        st.AddColumn("35mm");
        st.AddColumn("35mm");

        var hr = st.AddRow();
        hr.Shading.Color = Colors.LightGray;
        hr.Format.Font.Bold = true;
        hr.Cells[0].AddParagraph("Stufe");
        hr.Cells[1].AddParagraph("Bezeichnung");
        hr.Cells[2].AddParagraph("CO\u2082 min [ppm]");
        hr.Cells[3].AddParagraph("CO\u2082 max [ppm]");
        hr.Cells[4].AddParagraph("Zuluft V\u0307 [m\u00b3/h]");
        hr.Cells[5].AddParagraph("Abluft V\u0307 [m\u00b3/h]");

        foreach (var s in ctx.Msrl.OperatingStages)
        {
            var row = st.AddRow();
            row.Cells[0].AddParagraph($"{s.StageNo}");
            row.Cells[0].Format.Alignment = ParagraphAlignment.Center;
            row.Cells[1].AddParagraph(string.IsNullOrWhiteSpace(s.Label) ? "-" : s.Label);
            row.Cells[2].AddParagraph($"{s.LowerBound:0}");
            row.Cells[2].Format.Alignment = ParagraphAlignment.Right;
            row.Cells[3].AddParagraph($"{s.UpperBound:0}");
            row.Cells[3].Format.Alignment = ParagraphAlignment.Right;
            row.Cells[4].AddParagraph($"{s.SupplyAirflow_m3h:0}");
            row.Cells[4].Format.Alignment = ParagraphAlignment.Right;
            row.Cells[5].AddParagraph($"{s.ExtractAirflow_m3h:0}");
            row.Cells[5].Format.Alignment = ParagraphAlignment.Right;
        }

        section.AddParagraph().Format.SpaceAfter = "6pt";
    }

    private static void AddProjectOverview(Section section, ReportContext ctx, string bookmark, ReportNumberingContext nums)
    {
        section.AddPageBreak();
        var h = AddChapterHeading(section, nums, "Projektübersicht", bookmark);

        var t = section.AddTable();
        t.Borders.Width = 0.25;

        t.AddColumn("45mm");
        t.AddColumn("120mm");

        void Row(string k, string v)
        {
            var r = t.AddRow();
            r.Cells[0].AddParagraph(k).Format.Font.Bold = true;
            r.Cells[1].AddParagraph(v);
        }

        Row(FieldCatalog.ReportLabel(FieldId.AnlagenStandort), ctx.AnlagenStandort);
        Row(FieldCatalog.ReportLabel(FieldId.KlimaStation), ctx.KlimaStation);
        Row(FieldCatalog.ReportLabel(FieldId.AnlagenHoehe), $"{ctx.Anlagenhoehe_m:0.0} {FieldCatalog.Unit(FieldId.AnlagenHoehe)}");
        Row(FieldCatalog.ReportLabel(FieldId.DesignVolumeFlow), VolumenstromText(ctx));

        section.AddParagraph().Format.SpaceAfter = "4pt";

        var hInfo = section.AddParagraph("Anlageninfo", "H3");
        hInfo.Format.SpaceBefore = "4pt";
        hInfo.Format.SpaceAfter = "2pt";

        AddAnlageninfoTable(section, ctx);

        section.AddParagraph().Format.SpaceAfter = "4pt";
    }

    private static void AddAnlageninfoTable(Section section, ReportContext ctx)
    {
        var t = section.AddTable();
        t.Borders.Width = 0.25;

        t.AddColumn("45mm");
        t.AddColumn("120mm");

        void Row(string k, string v)
        {
            var r = t.AddRow();
            r.Cells[0].AddParagraph(k).Format.Font.Bold = true;
            r.Cells[1].AddParagraph(v);
        }

        if (!string.IsNullOrWhiteSpace(ctx.AnlageName))
            Row("Anlage", ctx.AnlageName);
        if (!string.IsNullOrWhiteSpace(ctx.AnlagenNummer))
            Row(FieldCatalog.ReportLabel(FieldId.AnlagenNummer), ctx.AnlagenNummer);
        if (!string.IsNullOrWhiteSpace(ctx.AnlagenBezeichnung))
            Row(FieldCatalog.ReportLabel(FieldId.AnlagenBezeichnung), ctx.AnlagenBezeichnung);
        if (!string.IsNullOrWhiteSpace(ctx.GebaeudeBereich))
            Row(FieldCatalog.ReportLabel(FieldId.GebaeudeBereich), ctx.GebaeudeBereich);
    }

    /// <summary>
    /// Renders per-anlage metadata (Anlageninfo) section.
    /// This is intended for combined reports where each Anlage needs its own identification block.
    /// </summary>
    private static void AddAnlageninfo(
        Section section,
        ReportContext ctx,
        string bookmark,
        ReportNumberingContext nums,
        bool addPageBreak = true,
        string headingStyle = "H2")
    {
        if (addPageBreak)
            section.AddPageBreak();

        var h = section.AddParagraph("Anlageninfo", headingStyle);
        h.Format.SpaceBefore = "6pt";
        h.Format.SpaceAfter = "4pt";
        h.Format.OutlineLevel = OutlineLevel.Level2;
        if (!string.IsNullOrWhiteSpace(bookmark))
            h.AddBookmark(bookmark);

        AddAnlageninfoTable(section, ctx);
        section.AddParagraph().Format.SpaceAfter = "4pt";
    }

    private static void AddDuctLoss(Section section, ReportContext ctx, string bookmark, ReportNumberingContext nums)
    {
        section.AddPageBreak();
        var h = AddChapterHeading(section, nums, "Druckverlust", bookmark);

        // Guard clause: check if there are any meaningful duct segments
        var hasSupply = ctx.DuctLoss.Supply.Count > 0;
        var hasExhaust = ctx.DuctLoss.Exhaust.Count > 0;

        if (!hasSupply && !hasExhaust)
        {
            var p = section.AddParagraph("Keine Druckverlustsegmente definiert. Bitte im Schema Kanalnetzabschnitte anlegen.");
            p.Format.Font.Italic = true;
            p.Format.SpaceAfter = "4pt";
            return;
        }

        if (hasSupply)
        {
            AddSubHeading(section, nums, "Zuluftseite (AUL + ZUL)");
            AddDuctTable(section, ctx.DuctLoss.Supply);
            section.AddParagraph(FormatDuctTotal("Total Zuluft", ctx.DuctLoss.NetworkSupplyPa, ctx.DuctLoss.DeviceSupplyPa, ctx.DuctLoss.TotalSupplyPa)).Format.SpaceAfter = "6pt";
            AddStrangHinweis(section, ctx.DuctLoss.StrangHinweisSupply);
        }

        if (hasExhaust)
        {
            AddSubHeading(section, nums, "Abluftseite (ABL + FOL)");
            AddDuctTable(section, ctx.DuctLoss.Exhaust);
            section.AddParagraph(FormatDuctTotal("Total Abluft", ctx.DuctLoss.NetworkExhaustPa, ctx.DuctLoss.DeviceExhaustPa, ctx.DuctLoss.TotalExhaustPa)).Format.SpaceAfter = "6pt";
            AddStrangHinweis(section, ctx.DuctLoss.StrangHinweisExhaust);
        }
    }

    private static void AddRoomBook(Section section, ReportContext ctx, string bookmark, ReportNumberingContext nums)
    {
        section.AddPageBreak();
        var h = AddChapterHeading(section, nums, "Raumbuch", bookmark);

        // Guard clause: check if there are any rooms defined
        if (ctx.RoomBook.Rows.Count == 0)
        {
            var p = section.AddParagraph("Keine Räume definiert. Bitte Räume im Raumbuch-Tab hinzufügen.");
            p.Format.Font.Italic = true;
            p.Format.SpaceAfter = "4pt";
            return;
        }

        if (!string.IsNullOrWhiteSpace(ctx.RoomBook.Hinweis))
        {
            var pHinweis = section.AddParagraph(ctx.RoomBook.Hinweis);
            pHinweis.Format.Font.Italic = true;
            pHinweis.Format.SpaceAfter = "3pt";
        }

        var pTot = section.AddParagraph(
            $"Total qV,prov: {ctx.RoomBook.Total_qV_Prov_m3h:0} m³/h    " +
            $"Total qV (auf 10 gerundet): {ctx.RoomBook.Total_qV_Rounded10_m3h:0} m³/h"
        );
        pTot.Format.Font.Bold = true;
        pTot.Format.SpaceAfter = "4pt";

        var t = section.AddTable();
        t.Borders.Width = 0.25;
        t.Format.Font.Size = 8;

        // Columns: Added V̇_AUL,hyg and V̇_ZUL,hyg
        // Total width adjusted to fit new columns
        t.AddColumn("38mm"); // Raum
        t.AddColumn("34mm"); // Nutzung
        t.AddColumn("14mm"); // ANR
        t.AddColumn("10mm"); // P
        t.AddColumn("14mm"); // RLQ
        t.AddColumn("20mm"); // qV,e ANR
        t.AddColumn("20mm"); // qV,e P
        t.AddColumn("20mm"); // qV,e C
        t.AddColumn("20mm"); // qV,prov
        t.AddColumn("20mm"); // qV (10er)
        t.AddColumn("22mm"); // V̇_AUL,hyg
        t.AddColumn("22mm"); // V̇_ZUL,hyg

        var hr = t.AddRow();
        hr.Shading.Color = Colors.LightGray;
        hr.Format.Font.Bold = true;

        hr.Cells[0].AddParagraph("Raum");
        hr.Cells[1].AddParagraph("Nutzung");
        hr.Cells[2].AddParagraph("ANR [m²]");
        hr.Cells[3].AddParagraph("P [-]");
        hr.Cells[4].AddParagraph("RLQ");
        hr.Cells[5].AddParagraph("qV,e,ANR [m³/h]");
        hr.Cells[6].AddParagraph("qV,e,P [m³/h]");
        hr.Cells[7].AddParagraph("qV,e,C [m³/h]");
        hr.Cells[8].AddParagraph("qV,prov [m³/h]");
        hr.Cells[9].AddParagraph("qV (10er) [m³/h]");
        hr.Cells[10].AddParagraph("V̇AUL,hyg [m³/h]");
        hr.Cells[11].AddParagraph("V̇ZUL,hyg [m³/h]");

        foreach (var r in ctx.RoomBook.Rows)
        {
            var row = t.AddRow();

            row.Cells[0].AddParagraph(r.Name);
            row.Cells[1].AddParagraph(r.Nutzung);

            row.Cells[2].AddParagraph($"{r.ANR_m2:0.0}");
            row.Cells[2].Format.Alignment = ParagraphAlignment.Right;

            row.Cells[3].AddParagraph($"{r.Persons:0}");
            row.Cells[3].Format.Alignment = ParagraphAlignment.Right;

            row.Cells[4].AddParagraph(r.NachStufe ? $"{(int)r.AirQualityCategory}" : "–");
            row.Cells[4].Format.Alignment = ParagraphAlignment.Center;

            row.Cells[5].AddParagraph($"{r.qV_e_ANR_m3h:0}");
            row.Cells[5].Format.Alignment = ParagraphAlignment.Right;

            row.Cells[6].AddParagraph($"{r.qV_e_P_m3h:0}");
            row.Cells[6].Format.Alignment = ParagraphAlignment.Right;

            row.Cells[7].AddParagraph($"{r.qV_e_C_m3h:0}");
            row.Cells[7].Format.Alignment = ParagraphAlignment.Right;

            row.Cells[8].AddParagraph($"{r.qV_Prov_m3h:0}");
            row.Cells[8].Format.Alignment = ParagraphAlignment.Right;

            row.Cells[9].AddParagraph($"{r.qV_Rounded10_m3h:0}");
            row.Cells[9].Format.Alignment = ParagraphAlignment.Right;

            row.Cells[10].AddParagraph($"{r.V_AUL_hyg_m3h:0}");
            row.Cells[10].Format.Alignment = ParagraphAlignment.Right;

            row.Cells[11].AddParagraph($"{r.V_ZUL_hyg_m3h:0}");
            row.Cells[11].Format.Alignment = ParagraphAlignment.Right;
        }

        // qV,prov ist das Maximum aller Ansätze; wo ein Ansatz massgebend ist, der in der Tabelle
        // keine Spalte hat, steht er hier.
        var bemerkungen = ctx.RoomBook.Rows.Where(r => !string.IsNullOrWhiteSpace(r.Bemerkung)).ToList();
        if (bemerkungen.Count > 0)
        {
            var pLegende = section.AddParagraph(
                "qV,prov = Maximum aus Hygiene, Thermik (qV,e,C), Feuchtelast und Luftwechsel-Vorgabe.");
            pLegende.Format.Font.Size = 8;
            pLegende.Format.SpaceBefore = "3pt";
            foreach (var r in bemerkungen)
            {
                var pB = section.AddParagraph($"{r.Name}: {r.Bemerkung}");
                pB.Format.Font.Size = 8;
            }
        }

        section.AddParagraph().Format.SpaceAfter = "4pt";
    }

    private static void AddSchemaSnapshot(Section section, ReportContext ctx, string bookmark, ReportNumberingContext nums)
    {
        section.AddPageBreak();
        var h = AddChapterHeading(section, nums, "Schema", bookmark);

        if (ctx.SchemaSnapshotPng is null || ctx.SchemaSnapshotPng.Length == 0)
        {
            var p = section.AddParagraph("Kein Schema-Snapshot verfügbar.");
            p.Format.Font.Italic = true;
            p.Format.SpaceAfter = "4pt";
            return;
        }

        var dir = Path.Combine(Path.GetTempPath(), "v-calc-report");
        Directory.CreateDirectory(dir);

        var filePath = Path.Combine(dir, $"schema_{DateTime.Now:yyyyMMdd_HHmmss}_{Guid.NewGuid():N}.png");
        File.WriteAllBytes(filePath, ctx.SchemaSnapshotPng);

        var pImg = section.AddParagraph();
        pImg.Format.Alignment = ParagraphAlignment.Center;
        pImg.Format.SpaceBefore = "10pt";

        var img = pImg.AddImage(filePath);

        // Verfügbare Breite innerhalb der normalen Seitenränder berechnen
        img.LockAspectRatio = true;
        img.Width = Unit.FromMillimeter(180);

        section.AddParagraph().Format.SpaceAfter = "6pt";
    }

    private static void AddFormulaDuctLoss(Section section, ReportContext ctx, string bookmark, ReportNumberingContext nums)
    {
        section.AddPageBreak();
        var head = AddChapterHeading(section, nums, "Formel–Auszug – Druckverlust", bookmark);

        section.AddParagraph(
            "Hinweis: Alle Eingangsgrössen werden im Tool physikalisch plausibel geklemmt: " +
            "l ≥ 0 m, Σζ ≥ 0, Δp_Gerät ≥ 0 Pa. " +
            "Volumenstrom wird in m³/h geführt, intern für w in m³/s umgerechnet."
        ).Format.SpaceAfter = "4pt";

        // ---------- Symbol-/Einheiten-Tabelle ----------
        AddSubHeading(section, nums, "Symbole und Einheiten");

        var sym = section.AddTable();
        sym.Borders.Width = 0.25;
        sym.AddColumn("25mm");
        sym.AddColumn("95mm");
        sym.AddColumn("25mm");

        var h = sym.AddRow();
        h.Shading.Color = Colors.LightGray;
        h.Format.Font.Bold = true;
        h.Cells[0].AddParagraph("Symbol");
        h.Cells[1].AddParagraph("Bedeutung");
        h.Cells[2].AddParagraph("Einheit");

        void Sym(string s, string desc, string unit)
        {
            var r = sym.AddRow();
            var p = r.Cells[0].AddParagraph();
            p.Format.Font.Bold = true;
            AddSymText(p, s);
            r.Cells[1].AddParagraph(desc);
            r.Cells[2].AddParagraph(unit);
        }

        Sym("V̇", "Volumenstrom", "m³/h");
        Sym("A", "Querschnittsfläche", "m²");
        Sym("b, h", "Kanalbreite / -höhe", "m");
        Sym("D", "Rohrdurchmesser", "m");
        Sym("d_h", "hydraulischer Durchmesser", "m");
        Sym("w", "Strömungsgeschwindigkeit", "m/s");
        Sym("ρ", "Luftdichte", "kg/m³");
        Sym("p_dyn", "dynamischer Druck", "Pa");
        Sym("ν", "kinematische Viskosität", "m²/s");
        Sym("Re", "Reynolds-Zahl", "—");
        Sym("ε", "Rauhigkeit", "m");
        Sym("λ", "Rohrreibungszahl (Darcy)", "—");
        Sym("l", "Streckenlänge", "m");
        Sym("ζ", "Widerstandsbeiwert", "—");
        Sym("Δp_R", "Rohrreibungsverlust", "Pa");
        Sym("Δp_ζ", "Formteil-/Einzelverlust", "Pa");
        Sym("Δp_tot", "Gesamtverlust Teilstrecke", "Pa");
        Sym("ΣΔp", "kumulierte Summe", "Pa");

        section.AddParagraph().Format.SpaceAfter = "4pt";

        // ---------- Formeln ----------
        AddSubHeading(section, nums, "Grundformeln");

        void F(string title, params string[] lines)
        {
            var p = section.AddParagraph(title);
            p.Format.Font.Bold = true;
            foreach (var l in lines)
            {
                var q = section.AddParagraph();
                q.AddText("  ");
                AddSymText(q, l);
                q.Format.SpaceAfter = "0pt";
            }
            section.AddParagraph().Format.SpaceAfter = "2pt";
        }

        F("1) Querschnittsfläche",
          "Kanal: A = b · h",
          "Rohr:  A = π · (D/2)²");

        F("2) Hydraulischer Durchmesser (wie im Tool: dₕ = 4A / Umfang)",
          "Kanal: dh = 4A / (2b + 2h)",
          "Rohr:  dh = D");

        F("3) Strömungsgeschwindigkeit",
          "V̇_s = V̇ / 3600  (Umrechnung m³/h → m³/s)",
          "w = V̇_s / A");

        F("4) Dynamischer Druck",
          "p_dyn = ½ · ρ · w²");

        F("5) Reynolds-Zahl",
          "ν in m²/s  (Eingabe in mm²/s, mal 10⁻⁶)",
          "Re = w · dₕ / ν");

        F("6) Rohrreibungszahl λ (Darcy)",
          "laminar (Re < 2320): λ = 64 / Re",
          "turbulent: 1/sqrt(λ) = −2 · log10( 2.51 / (Re · sqrt(λ)) + k / 3.71 )  mit k = ε / dₕ",
          "Die Gleichung gilt für glatte und raue Wand und wird schrittweise gelöst; k ist auf 0.05 begrenzt.");

        F("7) Rohrreibungsverlust",
          "Δp_per_m = (λ / dₕ) · p_dyn   [Pa/m]",
          "Δp_R = l · Δp_per_m");

        F("8) Formteilverlust",
          "Δp_ζ = Σζ · p_dyn");

        F("9) Gesamtverlust",
          "Δp_tot = Δp_R + Δp_ζ",
          "Gerätezeile: Δp_tot = max(0, Δp_Gerät)",
          "ΣΔp = Σ(Δp_tot) der Zeilen, die hintereinander liegen",
          "Parallele Stränge (hydraulischer Abgleich): Im Gesamtdruck zählt der mit dem höchsten Druckverlust.");

        // ---------- Beispiel ----------
        AddSubHeading(section, nums, "Beispiel (aus aktueller Tabelle)");

        var ex = PickExampleRow(ctx.DuctLoss.Supply) ?? PickExampleRow(ctx.DuctLoss.Exhaust);
        if (ex is null)
        {
            section.AddParagraph("Keine geeignete Teilstrecke für Beispiel gefunden.");
            return;
        }

        section.AddParagraph($"Beispiel-Teilstrecke: #{ex.Nr} – {ex.Label} ({ex.ItemType})");

        var t = section.AddTable();
        t.Borders.Width = 0.25;
        t.AddColumn("55mm");
        t.AddColumn("120mm");

        void R(string k, string v)
        {
            var r = t.AddRow();
            var p = r.Cells[0].AddParagraph();
            p.Format.Font.Bold = true;
            AddSymText(p, k);
            r.Cells[1].AddParagraph(v);
        }

        R("V̇", $"{ex.Vdot_m3h:0} m³/h");
        R("A", ex.Area_m2.HasValue ? $"{ex.Area_m2:0.####} m²" : "—");
        R("dₕ", ex.Dh_m.HasValue ? $"{ex.Dh_m:0.####} m" : "—");
        R("w", ex.w_mps.HasValue ? $"{ex.w_mps:0.00} m/s" : "—");
        R("p_dyn", ex.pDyn_Pa.HasValue ? $"{ex.pDyn_Pa:0.0} Pa" : "—");
        R("Re", ex.Re.HasValue ? $"{ex.Re:0}" : "—");
        R("λ", ex.Lambda.HasValue ? $"{ex.Lambda:0.0000}" : "—");
        R("l", $"{ex.Length_m:0.0} m");
        R("Σζ", $"{ex.ZetaSum:0.00}");
        R("Δp_R", ex.dpR_Pa.HasValue ? $"{ex.dpR_Pa:0.0} Pa" : "—");
        R("Δp_ζ", ex.dpZeta_Pa.HasValue ? $"{ex.dpZeta_Pa:0.0} Pa" : "—");
        R("Δp_tot", ex.dpTot_Pa.HasValue ? $"{ex.dpTot_Pa:0.0} Pa" : "—");
        R("ΣΔp", ex.sumDp_Pa.HasValue ? $"{ex.sumDp_Pa:0.0} Pa" : "—");

        section.AddParagraph().Format.SpaceAfter = "6pt";
    }

    private static void AddFormulaSound(Section section, ReportContext ctx, string bookmark, ReportNumberingContext nums)
    {
        section.AddPageBreak();
        var head = AddChapterHeading(section, nums, "Formel-Auszug – Schall", bookmark);

        section.AddParagraph(
            "Hinweis: Pegel werden energetisch summiert. Einfügungsdämpfung wird als IL ≥ 0 dB geführt " +
            "(keine Verstärkung). A-Bewertung über die Oktavmittenfrequenzen 63…8000 Hz."
        ).Format.SpaceAfter = "4pt";

        // ---------- Symbole / Einheiten ----------
        AddSubHeading(section, nums, "Symbole und Einheiten");

        var sym = section.AddTable();
        sym.Borders.Width = 0.25;
        sym.AddColumn("35mm");
        sym.AddColumn("105mm");
        sym.AddColumn("20mm");

        var h = sym.AddRow();
        h.Shading.Color = Colors.LightGray;
        h.Format.Font.Bold = true;
        h.Cells[0].AddParagraph("Symbol");
        h.Cells[1].AddParagraph("Bedeutung");
        h.Cells[2].AddParagraph("Einheit");

        void Sym(string s, string desc, string unit)
        {
            var r = sym.AddRow();
            var p = r.Cells[0].AddParagraph();
            p.Format.Font.Bold = true;
            AddSymText(p, s);
            r.Cells[1].AddParagraph(desc);
            r.Cells[2].AddParagraph(unit);
        }

        Sym("L_i", "Pegel im Oktavband i", "dB");
        Sym("Lw_i", "Schallleistung (Quelle) im Oktavband i", "dB");
        Sym("IL_i", "Einfügungsdämpfung (Dämpfer) im Oktavband i", "dB");
        Sym("n", "Anzahl gleicher Quellen", "—");
        Sym("L_out,i", "Pegel nach Dämpfer/Quelle im Oktavband i", "dB");
        Sym("A_i", "A-Korrektur im Oktavband i", "dB");
        Sym("L_A", "A-bewerteter Summenpegel", "dB(A)");

        section.AddParagraph().Format.SpaceAfter = "4pt";

        // ---------- A-Korrekturen ----------
        AddSubHeading(section, nums, "A-Korrekturwerte (Oktavbandmitten)");

        // 63, 125, 250, 500, 1000, 2000, 4000, 8000
        var hz = SoundMath.OctaveHz;
        var A = SoundMath.ACorrection;      // dieselben Werte, mit denen gerechnet wird

        var at = section.AddTable();
        at.Borders.Width = 0.25;
        at.AddColumn("22mm");
        foreach (var _ in hz) at.AddColumn("14mm");

        var ah = at.AddRow();
        ah.Shading.Color = Colors.LightGray;
        ah.Format.Font.Bold = true;
        ah.Cells[0].AddParagraph("f [Hz]");
        for (int i = 0; i < hz.Length; i++)
            ah.Cells[1 + i].AddParagraph(hz[i].ToString());

        var ar = at.AddRow();
        AddSymText(ar.Cells[0].AddParagraph(), "A_i [dB]");
        for (int i = 0; i < A.Length; i++)
            ar.Cells[1 + i].AddParagraph($"{A[i]:0.0}");

        section.AddParagraph().Format.SpaceAfter = "4pt";

        // ---------- Grundformeln ----------
        AddSubHeading(section, nums, "Grundformeln");

        void F(string title, params string[] lines)
        {
            var p = section.AddParagraph(title);
            p.Format.Font.Bold = true;
            foreach (var l in lines)
            {
                var q = section.AddParagraph();
                q.AddText("  ");
                AddSymText(q, l);
            }
            section.AddParagraph().Format.SpaceAfter = "2pt";
        }

        F("1) Energetische Summation mehrerer Pegel",
          "L_sum = 10 · log10( Σ 10^(L_k/10) )");

        F("2) Anzahl gleicher Quellen (n)",
          "Lw_i,n = Lw_i + 10 · log10(n)");

        F("3) Einfügungsdämpfung (Dämpfer), IL_i ≥ 0 dB",
          "L_out,i = L_in,i − IL_i");

        F("4) A-Bewertung über Oktavbänder",
          "L_A = 10 · log10( Σ 10^((L_i + A_i)/10) )");

        // ---------- Beispiel (aus Snapshot) ----------
        AddSubHeading(section, nums, "Beispiel (aus aktueller Berechnung)");

        // Medium wählen, das überhaupt Bands hat (Quelle oder Dämpfer)
        var med = ctx.Sound.Media.FirstOrDefault(m => m.Bands.Count > 0);
        if (med is null)
        {
            section.AddParagraph("Keine Schalldaten vorhanden.");
            return;
        }

        section.AddParagraph($"Strang: {med.MediumCode}");

        var src = med.Bands.FirstOrDefault(b => b.Kind == SoundRowKind.Source);
        var dam = med.Bands.FirstOrDefault(b => b.Kind == SoundRowKind.Damper);

        // wir nehmen Band 1000 Hz (Index 4) als gut interpretierbares Beispiel
        const int i1000 = 4;

        if (src is not null)
        {
            var Lw1000 = src.Values[i1000];
            var n = Math.Max(1, src.Count);
            var LwCounted = SoundMath.ApplyCount(Lw1000, n);

            var t = section.AddTable();
            t.Borders.Width = 0.25;
            t.AddColumn("55mm");
            t.AddColumn("120mm");

            void R(string k, string v)
            {
                var r = t.AddRow();
                var p = r.Cells[0].AddParagraph();
                p.Format.Font.Bold = true;
                AddSymText(p, k);
                r.Cells[1].AddParagraph(v);
            }

            R("Quelle", $"{src.Name} ({src.Typ})");
            R("Lw_1000", FormatDb(Lw1000));
            R("n", n.ToString());
            R("Lw_1000,n = Lw_1000 + 10·log10(n)", FormatDb(LwCounted));

            section.AddParagraph().Format.SpaceAfter = "4pt";
        }

        if (dam is not null && med.Steps.Count > 0)
        {
            // IL-Beispiel bei 1000 Hz
            var IL1000 = dam.Values[i1000];

            // Wir nehmen einen Schritt, wo vorher schon ein Spektrum existieren könnte:
            var step = med.Steps.LastOrDefault(s => !double.IsNegativeInfinity(s.LA_Out_dBA)) ?? med.Steps.Last();

            var t2 = section.AddTable();
            t2.Borders.Width = 0.25;
            t2.AddColumn("55mm");
            t2.AddColumn("120mm");

            void R2(string k, string v)
            {
                var r = t2.AddRow();
                var p = r.Cells[0].AddParagraph();
                p.Format.Font.Bold = true;
                AddSymText(p, k);
                r.Cells[1].AddParagraph(v);
            }

            R2("Dämpfer", $"{dam.Name} ({dam.Typ})");
            R2("IL_1000", $"{IL1000:0.0} dB");
            R2("Endpegel L_A (aus Rechenkette)", SoundFormatting.FormatDbA(step.LA_Out_dBA));

            section.AddParagraph().Format.SpaceAfter = "6pt";
        }
    }

    private static string FormatDb(double v)
        => double.IsNegativeInfinity(v) || double.IsNaN(v) || double.IsInfinity(v) ? "—" : $"{v:0.0} dB";

    private static DuctRow? PickExampleRow(IReadOnlyList<DuctRow> rows)
    {
        if (rows is null || rows.Count == 0) return null;

        // bevorzugt: echte Netzstrecke (nicht Gerät) mit berechneter Fläche
        var best = rows
            .Where(r => r.ItemType != DuctItemType.Geraet && r.Area_m2.HasValue && r.Area_m2.Value > 0)
            .OrderByDescending(r => r.dpTot_Pa ?? 0)
            .FirstOrDefault();

        return best ?? rows.FirstOrDefault();
    }
    /// <summary>
    /// Summenzeile des Druckverlusts. Der Gesamtdruck enthält immer Kanalnetz und Apparate;
    /// sind Apparate dabei, wird die Aufteilung mit ausgewiesen (Kanalnetz = Δp ext.).
    /// </summary>
    /// <summary>
    /// Volumenstrom einer Anlage als Text: ein Wert, wenn Zu- und Abluft gleich sind, sonst je
    /// Luftseite. Eine Luftseite, die es in der Anlage nicht gibt, erscheint nicht.
    /// </summary>
    internal static string VolumenstromText(ReportContext ctx)
    {
        var einheit = FieldCatalog.Unit(FieldId.DesignVolumeFlow);
        var zul = ctx.SupplyVdot_m3h ?? ctx.Volumenstrom_m3h;
        var abl = ctx.ExtractVdot_m3h ?? ctx.Volumenstrom_m3h;

        if (ctx.HasSupplyAir && ctx.HasExhaustAir)
            return Math.Abs(zul - abl) < 0.5
                ? $"{zul:0} {einheit}"
                : $"Zuluft {zul:0} {einheit} · Abluft {abl:0} {einheit}";
        if (ctx.HasSupplyAir) return $"Zuluft {zul:0} {einheit}";
        if (ctx.HasExhaustAir) return $"Abluft {abl:0} {einheit}";
        return $"{ctx.Volumenstrom_m3h:0} {einheit}";
    }

    /// <summary>
    /// Zeilen «Volumenstrom» der Projektübersicht. Eine Anlage: ihr Volumenstrom. Mehrere Anlagen:
    /// jede Anlage mit ihrem Volumenstrom und die Summe je Luftseite.
    /// </summary>
    internal static List<(string Bezeichnung, string Wert)> ProjektVolumenstromZeilen(
        IReadOnlyList<(ReportContext ctx, string anlageName)> contexts)
    {
        var zeilen = new List<(string, string)>();
        if (contexts.Count == 1)
        {
            zeilen.Add((FieldCatalog.ReportLabel(FieldId.DesignVolumeFlow), VolumenstromText(contexts[0].ctx)));
            return zeilen;
        }

        var einheit = FieldCatalog.Unit(FieldId.DesignVolumeFlow);
        double summeZul = 0, summeAbl = 0;
        foreach (var (ctx, name) in contexts)
        {
            zeilen.Add(($"Volumenstrom {name}", VolumenstromText(ctx)));
            if (ctx.HasSupplyAir) summeZul += ctx.SupplyVdot_m3h ?? ctx.Volumenstrom_m3h;
            if (ctx.HasExhaustAir) summeAbl += ctx.ExtractVdot_m3h ?? ctx.Volumenstrom_m3h;
        }

        zeilen.Add(("Summe der aufgeführten Anlagen", $"Zuluft {summeZul:0} {einheit} · Abluft {summeAbl:0} {einheit}"));
        return zeilen;
    }

    internal static string FormatDuctTotal(string label, double networkPa, double devicePa, double totalPa)
        => devicePa >= 0.5
            ? $"{label}: {totalPa:0} Pa (Kanalnetz Δp ext. {networkPa:0} Pa + Apparate/WRG {devicePa:0} Pa)"
            : $"{label}: {totalPa:0} Pa";

    private static void AddDuctTable(Section section, IReadOnlyList<DuctRow> rows)
    {
        var table = section.AddTable();
        table.Borders.Width = 0.25;
        table.Format.Font.Size = 9;

        table.AddColumn("8mm");    // Nr
        table.AddColumn("55mm");   // Label
        table.AddColumn("18mm");   // Typ
        table.AddColumn("18mm");   // Vdot
        table.AddColumn("16mm");   // w
        table.AddColumn("18mm");   // p_dyn
        table.AddColumn("18mm");   // dp_tot
        table.AddColumn("18mm");   // Σdp

        var header = table.AddRow();
        header.Shading.Color = Colors.LightGray;
        header.Format.Font.Bold = true;

        header.Cells[0].AddParagraph("#");
        header.Cells[1].AddParagraph("Bezeichnung");
        header.Cells[2].AddParagraph("Typ");
        header.Cells[3].AddParagraph("V̇ [m³/h]");
        header.Cells[4].AddParagraph("w [m/s]");
        AddSymText(header.Cells[5].AddParagraph(), "p_dyn [Pa]");
        AddSymText(header.Cells[6].AddParagraph(), "Δp_tot [Pa]");
        header.Cells[7].AddParagraph("ΣΔp [Pa]");

        foreach (var r in rows)
        {
            var row = table.AddRow();
            row.Cells[0].AddParagraph(r.Nr.ToString());
            row.Cells[1].AddParagraph(r.Label);
            row.Cells[2].AddParagraph(r.ItemType.ToString());

            row.Cells[3].AddParagraph($"{r.Vdot_m3h:0}");
            row.Cells[4].AddParagraph(r.w_mps.HasValue ? $"{r.w_mps:0.00}" : "—");
            row.Cells[5].AddParagraph(r.pDyn_Pa.HasValue ? $"{r.pDyn_Pa:0.0}" : "—");
            row.Cells[6].AddParagraph(r.dpTot_Pa.HasValue ? $"{r.dpTot_Pa:0.0}" : "—");
            row.Cells[7].AddParagraph(r.sumDp_Pa.HasValue ? $"{r.sumDp_Pa:0.0}" : "—");
        }

        section.AddParagraph().Format.SpaceAfter = "4pt";
    }
    private static void AddSound(Section section, ReportContext ctx, string bookmark, ReportNumberingContext nums)
    {
        section.AddPageBreak();
        var h = AddChapterHeading(section, nums, "Schall", bookmark);

        // Guard clause: check if there are any sound media with data
        if (ctx.Sound.Media.Count == 0 || ctx.Sound.Media.All(m => m.Bands.Count == 0))
        {
            var p = section.AddParagraph("Keine Schalldaten vorhanden. Bitte Schallquellen und Dämpfer im Schema konfigurieren.");
            p.Format.Font.Italic = true;
            p.Format.SpaceAfter = "4pt";
            return;
        }

        for (int i = 0; i < ctx.Sound.Media.Count; i++)
        {
            var m = ctx.Sound.Media[i];

            section.AddParagraph($"Strang {m.MediumCode}", "H3");
            var pEndPegel = section.AddParagraph();
            pEndPegel.AddText("Endpegel ");
            AddSymText(pEndPegel, "L_A");
            pEndPegel.AddText($": {SoundFormatting.FormatDbA(m.LA_End_dBA)}");
            pEndPegel.Format.SpaceAfter = "4pt";

            var pLaVerlauf = section.AddParagraph();
            AddSymText(pLaVerlauf, "L_A Verlauf (je Schritt)");
            pLaVerlauf.Format.Font.Bold = true;
            AddSoundStepsTable(section, m.Steps);

            section.AddParagraph("Oktavbänder (Eingangswerte)").Format.Font.Bold = true;
            AddSoundBandsTable(section, m.Bands);

            if (i < ctx.Sound.Media.Count - 1)
                section.AddPageBreak();
        }

        AddSoundRoom(section, ctx.Sound.Room, nums);
    }

    private static void AddSoundRoom(Section section, SoundRoomSnapshot? room, ReportNumberingContext nums)
    {
        if (room is null) return;

        section.AddPageBreak();
        AddSubHeading(section, nums, "Referenzraum – Schalldruck L_p im Raum");

        var pInfo = section.AddParagraph();
        pInfo.AddText("Umrechnung der Schallleistung am Ende der Stränge, die im Raum münden, in den Schalldruck im Raum " +
                      "(Mündungsreflexion, Aufteilung auf die Auslässe, Direkt-/Diffusfeld nach Sabine). " +
                      "Die Eingaben sind planerische Richtwerte.");
        pInfo.Format.Font.Italic = true;
        pInfo.Format.SpaceAfter = "4pt";

        // Je Strang: mit gekennzeichnetem Auslass gerechnet oder ohne
        foreach (var zeile in room.AuslassHinweis.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var pAuslass = section.AddParagraph();
            AddSymText(pAuslass, zeile);
            pAuslass.Format.Font.Italic = true;
            pAuslass.Format.SpaceAfter = "2pt";
        }

        // Eingaben-Tabelle
        var t = section.AddTable();
        t.Borders.Width = 0.25;
        t.AddColumn("70mm");
        t.AddColumn("60mm");

        void R(string k, string v)
        {
            var r = t.AddRow();
            var p = r.Cells[0].AddParagraph();
            p.Format.Font.Bold = true;
            AddSymText(p, k);
            r.Cells[1].AddParagraph(v);
        }

        R("Stränge im Raum", room.StrangCode);
        R("Raumvolumen", $"{room.Volume_m3:0} m³");
        R("Anzahl Auslässe n", room.OutletCount.ToString());
        R("Auslassdurchmesser", $"{room.OutletDiameter_mm:0} mm");
        R("Abstand Auslass–Hörer", $"{room.Distance_m:0.0} m");
        R("Richtwirkung Q", $"{room.DirectivityQ:0}");
        R("Mittlerer Absorptionsgrad α", $"{room.MeanAlpha:0.00}");
        R("Äquivalente Absorptionsfläche A", $"{room.AbsorptionArea_m2:0} m²");

        section.AddParagraph().Format.SpaceAfter = "4pt";

        // Oktav-Lp-Tabelle
        section.AddParagraph("Schalldruck L_p je Oktavband [dB]").Format.Font.Bold = true;
        var tb = section.AddTable();
        tb.Borders.Width = 0.25;
        tb.Format.Font.Size = 9;
        foreach (var _ in SoundMath.OctaveHz)
            tb.AddColumn("16mm");

        var hdr = tb.AddRow();
        hdr.Shading.Color = Colors.LightGray;
        hdr.Format.Font.Bold = true;
        var hz = SoundMath.OctaveHz;
        for (int i = 0; i < hz.Length; i++)
            hdr.Cells[i].AddParagraph(hz[i].ToString());

        var rowLp = tb.AddRow();
        for (int i = 0; i < room.LpOctave.Length && i < hz.Length; i++)
            rowLp.Cells[i].AddParagraph(SoundFormatting.FormatBand(SoundRowKind.Source, room.LpOctave[i]));

        section.AddParagraph().Format.SpaceAfter = "4pt";

        // Ergebnis
        var pRes = section.AddParagraph();
        AddSymText(pRes, "Schalldruck L_p,A im Raum");
        pRes.Format.Font.Bold = true;
        pRes.AddText($": {SoundFormatting.FormatDbA(room.Lp_A_dBA)}");

        // Anteile der Stränge – nur wenn beide im Raum münden
        if (!double.IsNegativeInfinity(room.LpA_Zul_dBA) && !double.IsNegativeInfinity(room.LpA_Abl_dBA))
        {
            section.AddParagraph(
                $"davon Zuluft {SoundFormatting.FormatDbA(room.LpA_Zul_dBA)}, Abluft {SoundFormatting.FormatDbA(room.LpA_Abl_dBA)}");
        }

        if (room.Grenzwert > 0)
        {
            var pGw = section.AddParagraph();
            pGw.AddText($"Grenzwert: {room.Grenzwert:0} dB(A)");
            if (!string.IsNullOrEmpty(room.Status))
                pGw.AddText($"  →  Bewertung: {room.Status}");
        }

        section.AddParagraph().Format.SpaceAfter = "6pt";
    }

    private static void AddSoundStepsTable(Section section, IReadOnlyList<SoundStepSnapshot> steps)
    {
        var table = section.AddTable();
        table.Borders.Width = 0.25;
        table.Format.Font.Size = 9;

        table.AddColumn("8mm");    // Pos
        table.AddColumn("55mm");   // Apparat
        table.AddColumn("16mm");   // Typ
        table.AddColumn("16mm");   // Herkunft
        table.AddColumn("10mm");   // Aktiv
        table.AddColumn("8mm");    // Q
        table.AddColumn("8mm");    // D
        table.AddColumn("8mm");    // n
        table.AddColumn("18mm");   // LA in
        table.AddColumn("18mm");   // LA out
        table.AddColumn("16mm");   // ΔLA

        var header = table.AddRow();
        header.Shading.Color = Colors.LightGray;
        header.Format.Font.Bold = true;

        header.Cells[0].AddParagraph("#");
        header.Cells[1].AddParagraph("Apparat");
        header.Cells[2].AddParagraph("Typ");
        header.Cells[3].AddParagraph("Art");
        header.Cells[4].AddParagraph("Aktiv");
        header.Cells[5].AddParagraph("Q");
        header.Cells[6].AddParagraph("D");
        header.Cells[7].AddParagraph("n");
        AddSymText(header.Cells[8].AddParagraph(), "L_A,in");
        AddSymText(header.Cells[9].AddParagraph(), "L_A,out");
        AddSymText(header.Cells[10].AddParagraph(), "ΔL_A");

        foreach (var s in steps)
        {
            var r = table.AddRow();
            r.Cells[0].AddParagraph(s.Pos.ToString());
            r.Cells[1].AddParagraph(s.Name);
            r.Cells[2].AddParagraph(s.Typ);
            r.Cells[3].AddParagraph(FormatOrigin(s.Origin));
            r.Cells[4].AddParagraph(s.IncludeSound ? "ja" : "nein");
            r.Cells[5].AddParagraph(s.IsSource ? "ja" : "—");
            r.Cells[6].AddParagraph(s.IsDamper ? "ja" : "—");
            r.Cells[7].AddParagraph(s.Count.ToString());

            r.Cells[8].AddParagraph(SoundFormatting.FormatDbA(s.LA_In_dBA));
            r.Cells[9].AddParagraph(SoundFormatting.FormatDbA(s.LA_Out_dBA));
            r.Cells[10].AddParagraph(SoundFormatting.FormatDelta(s.LA_Out_dBA - s.LA_In_dBA));
        }

        section.AddParagraph().Format.SpaceAfter = "4pt";
    }

    private static void AddSoundBandsTable(Section section, IReadOnlyList<SoundBandSnapshot> bands)
    {
        var table = section.AddTable();
        table.Borders.Width = 0.25;
        table.Format.Font.Size = 9;

        table.AddColumn("8mm");    // Pos
        table.AddColumn("55mm");   // Apparat
        table.AddColumn("16mm");   // Typ
        table.AddColumn("16mm");   // Herkunft
        table.AddColumn("28mm");   // Zeile (Lw / IL / Eigengeräusch)
        table.AddColumn("8mm");    // n

        // 8 Oktavbänder: 63..8000
        foreach (var _ in SoundMath.OctaveHz)
            table.AddColumn("14mm");

        var header = table.AddRow();
        header.Shading.Color = Colors.LightGray;
        header.Format.Font.Bold = true;

        header.Cells[0].AddParagraph("#");
        header.Cells[1].AddParagraph("Apparat");
        header.Cells[2].AddParagraph("Typ");
        header.Cells[3].AddParagraph("Art");
        header.Cells[4].AddParagraph("Zeile");
        header.Cells[5].AddParagraph("n");

        var hz = SoundMath.OctaveHz;
        for (int i = 0; i < hz.Length; i++)
            header.Cells[6 + i].AddParagraph(hz[i].ToString());

        foreach (var b in bands)
        {
            var r = table.AddRow();
            r.Cells[0].AddParagraph(b.Pos.ToString());
            r.Cells[1].AddParagraph(b.Name);
            r.Cells[2].AddParagraph(b.Typ);
            r.Cells[3].AddParagraph(FormatOrigin(b.Origin));
            r.Cells[4].AddParagraph(b.Kind switch
            {
                SoundRowKind.Source => "Quelle (Lw)",
                SoundRowKind.Damper => "Dämpfer (IL)",
                SoundRowKind.Eigen => "Eigengeräusch (Lw)",
                _ => "—"
            });
            r.Cells[5].AddParagraph(b.Count.ToString());

            for (int i = 0; i < b.Values.Length; i++)
                r.Cells[6 + i].AddParagraph(SoundFormatting.FormatBand(b.Kind, b.Values[i]));
        }

        section.AddParagraph().Format.SpaceAfter = "6pt";
    }

    private static string FormatOrigin(SoundOrigin o)
        => o switch
        {
            SoundOrigin.Global => "Global",
            SoundOrigin.Manual => "Manuell",
            _ => "Schema"
        };

    private static void SetupStyles(Document doc)
    {
        // Akzentfarbe (Word-blau)
        var accent = new Color(0, 90, 158);   // #005A9E
        var accentLight = new Color(220, 235, 250);

        // ── Normal ──
        var normal = doc.Styles[StyleNames.Normal]!;
        normal.Font.Name = "Calibri";
        normal.Font.Size = 10.5;
        normal.Font.Color = new Color(30, 30, 30);
        normal.ParagraphFormat.LineSpacingRule = LineSpacingRule.Multiple;
        normal.ParagraphFormat.LineSpacing = 1.15;

        // ── Titel (Deckblatt) ──
        var title = doc.Styles.AddStyle("Title", StyleNames.Normal);
        title.Font.Size = 26;
        title.Font.Bold = false;
        title.Font.Color = accent;
        title.ParagraphFormat.SpaceBefore = "40pt";
        title.ParagraphFormat.SpaceAfter = "4pt";

        // ── Untertitel ──
        var subtitle = doc.Styles.AddStyle("Subtitle", StyleNames.Normal);
        subtitle.Font.Size = 14;
        subtitle.Font.Color = new Color(100, 100, 100);
        subtitle.ParagraphFormat.SpaceAfter = "8pt";

        // ── Meta (Datum etc.) ──
        var meta = doc.Styles.AddStyle("Meta", StyleNames.Normal);
        meta.Font.Size = 10;
        meta.Font.Color = new Color(120, 120, 120);
        meta.ParagraphFormat.SpaceAfter = "6pt";

        // ── Heading 1 (= H1, wie Word Überschrift 1) ──
        if (doc.Styles["H1"] is null)
        {
            var h1 = doc.Styles.AddStyle("H1", StyleNames.Normal);
            h1.Font.Size = 18;
            h1.Font.Bold = true;
            h1.Font.Color = accent;
            h1.ParagraphFormat.SpaceBefore = "18pt";
            h1.ParagraphFormat.SpaceAfter = "6pt";
            h1.ParagraphFormat.Borders.Bottom.Width = "0.5pt";
            h1.ParagraphFormat.Borders.Bottom.Color = accentLight;
            h1.ParagraphFormat.Borders.DistanceFromBottom = "3pt";
            h1.ParagraphFormat.KeepWithNext = true;
            h1.ParagraphFormat.OutlineLevel = OutlineLevel.Level1;
        }

        // ── Heading 2 (= H2, wie Word Überschrift 2) ──
        if (doc.Styles["H2"] is null)
        {
            var h2 = doc.Styles.AddStyle("H2", StyleNames.Normal);
            h2.Font.Size = 14;
            h2.Font.Bold = true;
            h2.Font.Color = accent;
            h2.ParagraphFormat.SpaceBefore = "12pt";
            h2.ParagraphFormat.SpaceAfter = "4pt";
            h2.ParagraphFormat.KeepWithNext = true;
            h2.ParagraphFormat.OutlineLevel = OutlineLevel.Level2;
        }

        // ── Heading 3 (für Unterabschnitte) ──
        if (doc.Styles["H3"] is null)
        {
            var h3 = doc.Styles.AddStyle("H3", StyleNames.Normal);
            h3.Font.Size = 11.5;
            h3.Font.Bold = true;
            h3.Font.Color = new Color(60, 60, 60);
            h3.ParagraphFormat.SpaceBefore = "8pt";
            h3.ParagraphFormat.SpaceAfter = "3pt";
            h3.ParagraphFormat.KeepWithNext = true;
            h3.ParagraphFormat.OutlineLevel = OutlineLevel.Level3;
        }

        // ── TOC Titel ──
        var tocHead = doc.Styles.AddStyle("TocHeading", StyleNames.Normal);
        tocHead.Font.Size = 18;
        tocHead.Font.Bold = true;
        tocHead.Font.Color = accent;
        tocHead.ParagraphFormat.SpaceBefore = "6pt";
        tocHead.ParagraphFormat.SpaceAfter = "12pt";
        tocHead.ParagraphFormat.Borders.Bottom.Width = "0.5pt";
        tocHead.ParagraphFormat.Borders.Bottom.Color = accentLight;
        tocHead.ParagraphFormat.Borders.DistanceFromBottom = "3pt";

        // ── TOC Eintrag ──
        var bodyWidth = Unit.FromMillimeter(210 - 15 - 15); // A4 abzgl. Margins
        var tocEntry = doc.Styles.AddStyle("TocEntry", StyleNames.Normal);
        tocEntry.Font.Size = 11;
        tocEntry.ParagraphFormat.SpaceBefore = "2pt";
        tocEntry.ParagraphFormat.SpaceAfter = "2pt";
        tocEntry.ParagraphFormat.TabStops.ClearAll();
        tocEntry.ParagraphFormat.TabStops.AddTabStop(bodyWidth, TabAlignment.Right, TabLeader.Dots);

        // ── TOC Unterzeile (kombinierter Bericht) ──
        var tocEntrySub = doc.Styles.AddStyle("TocEntrySub", StyleNames.Normal);
        tocEntrySub.Font.Size = 10;
        tocEntrySub.ParagraphFormat.SpaceBefore = "1pt";
        tocEntrySub.ParagraphFormat.SpaceAfter = "1pt";
        tocEntrySub.ParagraphFormat.LeftIndent = "8mm";
        tocEntrySub.ParagraphFormat.TabStops.ClearAll();
        tocEntrySub.ParagraphFormat.TabStops.AddTabStop(bodyWidth, TabAlignment.Right, TabLeader.Dots);

        // ── Tender-specific styles ──
        var tenderChapter = doc.Styles.AddStyle("TenderChapterHeading", StyleNames.Normal);
        tenderChapter.Font.Size = 11.5;
        tenderChapter.Font.Bold = true;
        tenderChapter.Font.Color = new Color(60, 60, 60);
        tenderChapter.ParagraphFormat.SpaceBefore = "10pt";
        tenderChapter.ParagraphFormat.SpaceAfter = "4pt";
        tenderChapter.ParagraphFormat.KeepWithNext = true;
        tenderChapter.ParagraphFormat.Borders.Bottom.Width = "0.25pt";
        tenderChapter.ParagraphFormat.Borders.Bottom.Color = new Color(200, 200, 200);
        tenderChapter.ParagraphFormat.Borders.DistanceFromBottom = "2pt";

        var tenderPosTitle = doc.Styles.AddStyle("TenderPositionTitle", StyleNames.Normal);
        tenderPosTitle.Font.Size = 10;
        tenderPosTitle.Font.Bold = true;
        tenderPosTitle.ParagraphFormat.SpaceBefore = "6pt";
        tenderPosTitle.ParagraphFormat.SpaceAfter = "2pt";
        tenderPosTitle.ParagraphFormat.KeepWithNext = true;
        tenderPosTitle.ParagraphFormat.LeftIndent = "5mm";

        var tenderPosBody = doc.Styles.AddStyle("TenderPositionBody", StyleNames.Normal);
        tenderPosBody.Font.Size = 10;
        tenderPosBody.ParagraphFormat.SpaceAfter = "2pt";
        tenderPosBody.ParagraphFormat.KeepWithNext = true;
        tenderPosBody.ParagraphFormat.LeftIndent = "5mm";

        // ── Footer ──
        var footerStyle = doc.Styles[StyleNames.Footer]!;
        footerStyle.Font.Name = "Calibri";
        footerStyle.Font.Size = 8;
        footerStyle.Font.Color = new Color(150, 150, 150);
    }

    private static void SetupSection(Section section, ReportContext? ctx = null, bool suppressFirstPage = false)
    {
        section.PageSetup.PageFormat = PageFormat.A4;
        section.PageSetup.TopMargin = "20mm";
        section.PageSetup.BottomMargin = "15mm";
        section.PageSetup.LeftMargin = "15mm";
        section.PageSetup.RightMargin = "15mm";
        section.PageSetup.SectionStart = BreakType.BreakNextPage;

        // Deckblatt (erste Seite der ersten Section) bekommt weder Lauf-Kopfzeile
        // noch Seitennummer — beides beginnt erst ab der ersten Inhaltsseite.
        // Wichtig: MigraDoc kopiert das PageSetup der vorherigen Section bei
        // AddSection(). Der Wert muss daher für Inhalts-Sections explizit auf
        // false gesetzt werden — sonst wird deren (einzige) Seite als "erste
        // Seite" behandelt und verliert Kopf- und Fusszeile.
        section.PageSetup.DifferentFirstPageHeaderFooter = suppressFirstPage;

        // Durchgehende Laufkopfzeile (Projekt · Anlage · Datum), damit jede
        // Inhaltsseite eindeutig dem Projekt/der Anlage zugeordnet werden kann.
        if (ctx is not null)
            AddRunningHeader(section, ctx);

        // Fusszeile auf jeder Inhaltsseite: links die Rückverfolgbarkeit
        // (Firma · v-calc-Version · Exportzeitpunkt), rechts „Seite x / y".
        var footer = section.Footers.Primary.AddParagraph();

        // Rechter Tab-Stopp an der nutzbaren Seitenbreite (Hoch-/Querformat).
        var usableMm = section.PageSetup.Orientation == Orientation.Landscape ? 267 : 180;
        footer.Format.TabStops.ClearAll();
        footer.Format.TabStops.AddTabStop(Unit.FromMillimeter(usableMm), TabAlignment.Right);

        // Dezente Trennlinie über der Fusszeile.
        footer.Format.Borders.Top.Width = "0.25pt";
        footer.Format.Borders.Top.Color = new Color(210, 210, 210);
        footer.Format.Borders.DistanceFromTop = "2pt";

        var firmaFooter = !string.IsNullOrWhiteSpace(ctx?.FirmaName)
            ? ctx!.FirmaName
            : App.CurrentSettings?.FirmaName;

        var traceParts = new List<string>();
        if (!string.IsNullOrWhiteSpace(firmaFooter))
            traceParts.Add(firmaFooter!);
        traceParts.Add($"v-calc {AppVersionString()}");
        if (ctx is not null)
            traceParts.Add($"Exportiert {ctx.CreatedAt:dd.MM.yyyy HH:mm}");

        footer.AddText(string.Join(" · ", traceParts));
        footer.AddTab();
        footer.AddText("Seite ");
        footer.AddPageField();
        footer.AddText(" / ");
        footer.AddNumPagesField();
    }

    /// <summary>Liefert die App-Version als „1.2.3" (ohne Revision); leer, wenn unbekannt.</summary>
    private static string AppVersionString()
    {
        var v = typeof(MigraDocReportComposer).Assembly.GetName().Version;
        return v is null ? "" : $"{v.Major}.{v.Minor}.{v.Build}";
    }

    /// <summary>
    /// Setzt die PDF-Dokumenteigenschaften (Titel/Autor/Betreff/Stichworte) aus
    /// dem Report-Kontext, damit die Datei in PDF-Viewern korrekt benannt ist.
    /// </summary>
    private static void SetDocumentInfo(Document doc, ReportContext ctx, bool combined)
    {
        var kind = combined ? "Kombinierter Berechnungsbericht" : "Berechnungsbericht";
        var projectPart = !string.IsNullOrWhiteSpace(ctx.ProjectTitle)
            ? ctx.ProjectTitle
            : (!string.IsNullOrWhiteSpace(ctx.AnlageName) ? ctx.AnlageName : "");
        doc.Info.Title = string.IsNullOrWhiteSpace(projectPart) ? kind : $"{kind} – {projectPart}";

        doc.Info.Author = !string.IsNullOrWhiteSpace(ctx.BearbeiterName)
            ? ctx.BearbeiterName
            : (!string.IsNullOrWhiteSpace(ctx.FirmaName) ? ctx.FirmaName : "v-calc");

        doc.Info.Subject = "Lüftungstechnischer Berechnungsbericht (v-calc / Lüftungstool)";

        var keywords = new List<string> { "v-calc", "Lüftung", "HVAC", "Berechnungsbericht" };
        if (!string.IsNullOrWhiteSpace(ctx.AnlageName))
            keywords.Add(ctx.AnlageName);
        if (!string.IsNullOrWhiteSpace(ctx.FirmaName))
            keywords.Add(ctx.FirmaName);
        doc.Info.Keywords = string.Join(", ", keywords);
    }

    /// <summary>
    /// Freigabe-/Unterschriftsblock (Erstellt / Geprüft / Datum) für das Deckblatt.
    /// „Erstellt" wird mit dem Bearbeiter und dem Exportdatum vorbelegt; „Geprüft"
    /// bleibt zum manuellen Gegenzeichnen frei.
    /// </summary>
    private static void AddSignatureBlock(Section section, ReportContext ctx)
        => AddSignatureBlockCore(section, ctx);

    /// <summary>
    /// Revisionsverzeichnis (Planungsstände A/B/C …) auf dem Deckblatt.
    /// Ohne erfasste Revisionen wird nichts gerendert (ältere Projekte unverändert).
    /// </summary>
    private static void AddRevisionsverzeichnis(Section section, ReportContext ctx)
    {
        var revs = ctx.Revisionen;
        if (revs is null || revs.Count == 0) return;

        var h = section.AddParagraph("Revisionsverzeichnis");
        h.Format.Font.Size = 10;
        h.Format.Font.Bold = true;
        h.Format.SpaceBefore = "10pt";
        h.Format.SpaceAfter = "3pt";

        var t = section.AddTable();
        t.Borders.Width = 0.25;
        t.Format.Font.Size = 9;
        t.AddColumn("15mm");  // Index
        t.AddColumn("25mm");  // Datum
        t.AddColumn("40mm");  // Bearbeiter
        t.AddColumn("90mm");  // Änderung

        var th = t.AddRow();
        th.Shading.Color = Colors.LightGray;
        th.Format.Font.Bold = true;
        th.Cells[0].AddParagraph("Rev.");
        th.Cells[1].AddParagraph("Datum");
        th.Cells[2].AddParagraph("Bearbeiter");
        th.Cells[3].AddParagraph("Änderung");

        foreach (var r in revs)
        {
            var tr = t.AddRow();
            tr.Cells[0].AddParagraph(r.Index);
            tr.Cells[1].AddParagraph(r.Datum);
            tr.Cells[2].AddParagraph(r.Bearbeiter);
            tr.Cells[3].AddParagraph(r.Aenderung);
        }

        // Aktueller Stand prominent unter dem Verzeichnis.
        var last = revs[revs.Count - 1];
        var cur = section.AddParagraph($"Aktueller Stand: Revision {last.Index}"
            + (string.IsNullOrWhiteSpace(last.Datum) ? "" : $" vom {last.Datum}"));
        cur.Format.Font.Size = 9;
        cur.Format.Font.Bold = true;
        cur.Format.SpaceBefore = "3pt";
    }

    private static void AddSignatureBlockCore(Section section, ReportContext ctx)
    {
        var lineColor = new Color(120, 120, 120);

        var heading = section.AddParagraph("Freigabe", "H3");
        heading.Format.SpaceBefore = "24pt";
        heading.Format.SpaceAfter = "8pt";
        heading.Format.KeepWithNext = true;
        // Nicht in den PDF-Navigationsbaum aufnehmen (rein visuelle Überschrift).
        heading.Format.OutlineLevel = OutlineLevel.BodyText;

        var t = section.AddTable();
        t.Borders.Width = 0;
        t.Format.Font.Size = 9;
        t.AddColumn("82mm");
        t.AddColumn("16mm");   // Abstandsspalte
        t.AddColumn("82mm");

        // Zeile mit Platz und Unterschriftslinie (unterer Rand der Zellen).
        var lineRow = t.AddRow();
        lineRow.Height = "16mm";
        lineRow.Cells[0].Borders.Bottom.Width = "0.5pt";
        lineRow.Cells[0].Borders.Bottom.Color = lineColor;
        lineRow.Cells[2].Borders.Bottom.Width = "0.5pt";
        lineRow.Cells[2].Borders.Bottom.Color = lineColor;

        var roleRow = t.AddRow();
        roleRow.Cells[0].AddParagraph("Erstellt").Format.Font.Bold = true;
        roleRow.Cells[2].AddParagraph("Geprüft").Format.Font.Bold = true;

        var nameRow = t.AddRow();
        nameRow.Cells[0].AddParagraph(string.IsNullOrWhiteSpace(ctx.BearbeiterName) ? " " : ctx.BearbeiterName);
        nameRow.Cells[2].AddParagraph(" ");

        var dateRow = t.AddRow();
        dateRow.Cells[0].AddParagraph($"Datum: {ctx.CreatedAt:dd.MM.yyyy}");
        dateRow.Cells[2].AddParagraph("Datum:");

        section.AddParagraph().Format.SpaceAfter = "6pt";
    }

    /// <summary>
    /// Dezente Laufkopfzeile: Projekt (links) · Anlage (mittig) · Datum (rechts),
    /// abgeschlossen mit einer feinen Trennlinie. Einheitlich für alle Sections.
    /// </summary>
    private static void AddRunningHeader(Section section, ReportContext ctx)
    {
        var header = section.Headers.Primary;
        var ht = header.AddTable();
        ht.Borders.Width = 0;
        ht.Format.Font.Size = 8;
        ht.Format.Font.Color = new Color(120, 120, 120);

        // Spaltenbreite an die nutzbare Seitenbreite anpassen, damit das Datum
        // in beiden Ausrichtungen am rechten Rand sitzt (Hochformat 180 mm,
        // Querformat 267 mm).
        var usableMm = section.PageSetup.Orientation == Orientation.Landscape ? 267 : 180;
        var colW = $"{usableMm / 3}mm";
        ht.AddColumn(colW);
        ht.AddColumn(colW);
        ht.AddColumn(colW);
        var hRow = ht.AddRow();
        hRow.Cells[0].AddParagraph(ctx.ProjectTitle ?? "");
        hRow.Cells[1].AddParagraph(ctx.AnlageName ?? "").Format.Alignment = ParagraphAlignment.Center;
        hRow.Cells[2].AddParagraph(ctx.CreatedAt.ToString("dd.MM.yyyy")).Format.Alignment = ParagraphAlignment.Right;

        var headerRule = header.AddParagraph();
        headerRule.Format.Borders.Bottom.Width = "0.25pt";
        headerRule.Format.Borders.Bottom.Color = new Color(200, 200, 200);
        // Abstand zwischen Kopfzeilentext und Trennlinie, damit sie nicht überlappen.
        headerRule.Format.SpaceBefore = "5pt";
        headerRule.Format.SpaceAfter = "6pt";
        headerRule.Format.Font.Size = 2;
    }

    /// <summary>
    /// Plan-getriebenes Inhaltsverzeichnis (Einzel- UND Kombi-Modus): Einträge,
    /// Nummern und Bookmarks kommen 1:1 aus dem <see cref="ReportDocumentPlan"/> —
    /// identisch zu den gerenderten Überschriften und der Dialog-Vorschau.
    /// </summary>
    private static void AddTableOfContents(Section section, ReportDocumentPlan plan)
    {
        section.AddParagraph("Inhaltsverzeichnis", "TocHeading");

        ReportOutlineEntry? previous = null;
        foreach (var entry in plan.Entries)
        {
            var p = section.AddParagraph();
            p.Style = entry.Level == 0 ? "TocEntry" : "TocEntrySub";
            if (entry.Level == 0)
                p.Format.SpaceBefore = previous is { Level: 1 } ? "6pt" : "2pt";

            var link = p.AddHyperlink(entry.Bookmark, HyperlinkType.Bookmark);
            var text = $"{entry.Number} {entry.Title}";
            if (entry.Level == 0)
                link.AddFormattedText(text).Font.Bold = true;
            else
                link.AddText(text);
            p.AddTab();
            p.AddPageRefField(entry.Bookmark);
            previous = entry;
        }

        section.AddParagraph().Format.SpaceAfter = "8pt";
    }

    private static void AddHxSnapshot(Section section, ReportContext ctx, string bookmark, ReportNumberingContext nums)
    {
        section.AddPageBreak();

        var h = AddChapterHeading(section, nums, "HX (T-x)", bookmark);
        // H2 mit folgendem (Sommer-)Caption + Bild auf derselben Seite halten,
        // damit nicht eine Seite nur die Überschrift trägt.
        h.Format.KeepWithNext = true;

        var hasSummer = ctx.HxSnapshotPngSummer is not null && ctx.HxSnapshotPngSummer.Length > 0;
        var hasWinter = ctx.HxSnapshotPngWinter is not null && ctx.HxSnapshotPngWinter.Length > 0;

        if (!hasSummer && !hasWinter)
        {
            var p = section.AddParagraph("Kein HX-Snapshot verfügbar.");
            p.Format.Font.Italic = true;
            p.Format.SpaceAfter = "4pt";
            return;
        }

        var dir = Path.Combine(Path.GetTempPath(), "v-calc-report");
        Directory.CreateDirectory(dir);

        // Hochformat: Bildhöhe so gewählt, dass H2-Überschrift „HX (T-x)" bzw.
        // „Sommer"/„Winter"-Caption gemeinsam mit dem Diagramm auf einer
        // A4-Portrait-Seite Platz finden (Druckfläche bei 20/15 mm Margins
        // ≈ 262 mm; abzüglich H2 + Caption + Spacing bleiben ~200 mm).
        var imageHeight = Unit.FromMillimeter(200);
        var imageMaxWidth = Unit.FromMillimeter(180);

        void AddOne(string label, byte[] png)
        {
            var cap = section.AddParagraph(label);
            cap.Format.Font.Bold = true;
            cap.Format.SpaceBefore = "4pt";
            cap.Format.SpaceAfter = "2pt";
            // Caption mit folgendem Bild-Absatz auf derselben Seite halten.
            cap.Format.KeepWithNext = true;

            var path = Path.Combine(dir, $"hx_{label}_{DateTime.Now:yyyyMMdd_HHmmss}_{Guid.NewGuid():N}.png");
            File.WriteAllBytes(path, png);

            var pImg = section.AddParagraph();
            pImg.Format.Alignment = ParagraphAlignment.Center;
            // Bild als zusammenhängende Einheit (kein Seitenumbruch davor).
            pImg.Format.KeepTogether = true;

            var img = pImg.AddImage(path);
            img.LockAspectRatio = true;
            img.Height = imageHeight;
            // Falls das tatsächliche Aspekt zu breit wird, MigraDoc respektiert
            // LockAspectRatio nur an einer Achse; wir fangen das via MaxWidth ab.
            // (Bei portrait-Captures ~900×1300 ist Width ≈ 149 mm < 180 mm.)
        }

        if (hasSummer)
            AddOne("Sommer", ctx.HxSnapshotPngSummer!);

        if (hasWinter)
        {
            section.AddPageBreak();
            AddOne("Winter", ctx.HxSnapshotPngWinter!);
        }

        // Eigene Seite mit Legende (Achsen + Medien). Im PNG selbst ist die
        // Datenpane (Legende) ausgeblendet, damit das Diagramm die volle
        // Bildbreite nutzen kann.
        section.AddPageBreak();
        AddHxLegendPage(section);

        section.AddParagraph().Format.SpaceAfter = "4pt";
        // Hinweis: imageMaxWidth ist aktuell informativ – MigraDoc bietet keine
        // direkte MaxWidth-Eigenschaft. Capture-PixelHöhe/-Breite werden in
        // HxExportOptions.ForPortraitReport so gewählt, dass die Skalierung
        // unter 180 mm Breite bleibt.
        _ = imageMaxWidth;
    }

    /// <summary>
    /// Druckt die HX-Legende (Achsenbeschriftung + Medienzuordnung) als eigene
    /// Seite. Die Farben entsprechen den Brushes in App.xaml (BrushAUL/ABL/
    /// ZUL/FOL) und der MEDIUM_COLOR-Map in hx-diagram.html.
    /// </summary>
    private static void AddHxLegendPage(Section section)
    {
        section.AddParagraph("HX – Legende", "H2");

        // Achsen
        var axesHeader = section.AddParagraph("Achsen");
        axesHeader.Format.Font.Bold = true;
        axesHeader.Format.SpaceBefore = "6pt";
        axesHeader.Format.SpaceAfter = "3pt";

        var axesTable = section.AddTable();
        axesTable.Borders.Width = 0;
        axesTable.AddColumn(Unit.FromMillimeter(45));
        axesTable.AddColumn(Unit.FromMillimeter(60));

        void AddAxisRow(string label, string value)
        {
            var row = axesTable.AddRow();
            row.Cells[0].AddParagraph(label);
            var valPar = row.Cells[1].AddParagraph(value);
            valPar.Format.Font.Bold = true;
        }

        AddAxisRow("Horizontal",          "x [g/kg] – absolute Feuchte");
        AddAxisRow("Vertikal",            "T [°C] – Temperatur");
        AddAxisRow("Diagonale (Isolinien)", "h [kJ/kg] – spezifische Enthalpie");
        AddAxisRow("Kurven",              "φ [%] – relative Feuchte");

        // Medien
        var mediaHeader = section.AddParagraph("Medien");
        mediaHeader.Format.Font.Bold = true;
        mediaHeader.Format.SpaceBefore = "12pt";
        mediaHeader.Format.SpaceAfter = "3pt";

        var mediaTable = section.AddTable();
        mediaTable.Borders.Width = 0;
        mediaTable.AddColumn(Unit.FromMillimeter(8));   // Farb-Bullet
        mediaTable.AddColumn(Unit.FromMillimeter(40));  // Kurzname
        mediaTable.AddColumn(Unit.FromMillimeter(60));  // Beschreibung

        void AddMediumRow(string code, string name, string desc, Color color)
        {
            var row = mediaTable.AddRow();

            var bullet = row.Cells[0].AddParagraph("●");
            bullet.Format.Font.Color = color;
            bullet.Format.Font.Size  = 14;
            bullet.Format.Font.Bold  = true;

            var codePar = row.Cells[1].AddParagraph($"{code} – {name}");
            codePar.Format.Font.Bold = true;

            row.Cells[2].AddParagraph(desc);
        }

        // Farben gemäss App.xaml / hx-diagram.html (MEDIUM_COLOR)
        var aulColor = Color.FromRgb(0x2E, 0x7D, 0x32); // BrushAUL
        var ablColor = Color.FromRgb(0xFF, 0xA7, 0x26); // BrushABL
        var zulColor = Color.FromRgb(0xE5, 0x39, 0x35); // BrushZUL
        var folColor = Color.FromRgb(0x6D, 0x4C, 0x41); // BrushFOL

        AddMediumRow("AUL", "Aussenluft", "Eintritt in die Anlage von aussen",                        aulColor);
        AddMediumRow("ZUL", "Zuluft",     "Aufbereitete Luft zum Raum (nach WRG / Heizung / Kühlung)", zulColor);
        AddMediumRow("ABL", "Abluft",     "Aus dem Raum abgesaugte Luft",                              ablColor);
        AddMediumRow("FOL", "Fortluft",   "Aus der Anlage nach aussen abgegebene Luft",               folColor);

        // WRG-Verbindungslinie als gestrichelte Linie hinweisen
        var wrgInfo = section.AddParagraph();
        wrgInfo.Format.SpaceBefore = "8pt";
        wrgInfo.AddFormattedText("Gestrichelte Verbindungslinien", TextFormat.Italic);
        wrgInfo.AddText(": Wärmerückgewinnung (WRG) zwischen ABL → FOL und AUL → ZUL.");
    }
    // ── Apparatedaten ─────────────────────────────────────────────────────

    private static void AddApparatedaten(Section section, ReportContext ctx, string bookmark, ReportNumberingContext nums)
    {
        section.AddPageBreak();
        var h = AddChapterHeading(section, nums, "Apparatedaten", bookmark);

        var snap = ctx.Apparatedaten;
        if (snap is null)
        {
            var p = section.AddParagraph("Keine Apparatedaten vorhanden.");
            p.Format.Font.Italic = true;
            p.Format.SpaceAfter = "4pt";
            return;
        }

        // Saison / Berechnungsstand-Kopfzeile
        var infoParts = new List<string>();
        if (!string.IsNullOrWhiteSpace(snap.Saisonlabel))
            infoParts.Add($"Saison: {snap.Saisonlabel}");
        if (!string.IsNullOrWhiteSpace(snap.Berechnungsstand))
            infoParts.Add($"Berechnungsstand: {snap.Berechnungsstand}");
        if (infoParts.Count > 0)
        {
            var pInfo = section.AddParagraph(string.Join("    ", infoParts));
            pInfo.Format.Font.Italic = true;
            pInfo.Format.Font.Size = 9;
            pInfo.Format.SpaceAfter = "6pt";
        }

        var hasAnyMedium = false;
        foreach (var medium in snap.Medien)
        {
            if (medium.Apparate.Count == 0)
                continue;

            hasAnyMedium = true;
            section.AddParagraph($"Strang: {medium.MediumCode}", "H3");

            foreach (var apparat in medium.Apparate)
                AddApparatBlock(section, apparat);
        }

        if (!hasAnyMedium)
        {
            var p = section.AddParagraph("Keine Apparate definiert.");
            p.Format.Font.Italic = true;
            p.Format.SpaceAfter = "4pt";
        }
    }

    private static void AddApparatBlock(Section section, ApparatReportSnapshot apparat)
    {
        // Titelzeile: RefKey – Name [TypLabel]
        var titleParts = new List<string>();
        if (!string.IsNullOrWhiteSpace(apparat.RefKey))
            titleParts.Add(apparat.RefKey);
        if (!string.IsNullOrWhiteSpace(apparat.Name))
            titleParts.Add(apparat.Name);
        if (!string.IsNullOrWhiteSpace(apparat.TypLabel))
            titleParts.Add($"[{apparat.TypLabel}]");

        var titleText = titleParts.Count > 0
            ? string.Join("  \u2013  ", titleParts)
            : "(Apparat ohne Bezeichnung)";

        var pTitle = section.AddParagraph(titleText);
        pTitle.Format.Font.Bold = true;
        pTitle.Format.Font.Size = 10;
        pTitle.Format.SpaceBefore = "8pt";
        pTitle.Format.SpaceAfter = "2pt";
        pTitle.Format.Borders.Bottom.Width = "0.25pt";
        pTitle.Format.Borders.Bottom.Color = new Color(180, 180, 180);
        pTitle.Format.Borders.DistanceFromBottom = "2pt";

        // Grunddaten / Metadaten
        var metaRows = new List<(string Key, string Value)>();

        var seasons = new List<string>();
        if (apparat.ActiveSummer) seasons.Add("Sommer");
        if (apparat.ActiveWinter) seasons.Add("Winter");
        if (seasons.Count > 0)
            metaRows.Add(("Aktiv in Saison", string.Join(", ", seasons)));

        if (apparat.IncludePressure || apparat.IncludeSound)
        {
            var flags = new List<string>();
            if (apparat.IncludePressure) flags.Add("Druckverlust");
            if (apparat.IncludeSound) flags.Add("Schall");
            metaRows.Add(("Berücksichtigt", string.Join(", ", flags)));
        }

        if (!string.IsNullOrWhiteSpace(apparat.LinkId))
            metaRows.Add(("Link-ID", apparat.LinkId));

        if (apparat.RequiredDpPa != 0)
            metaRows.Add(("Benötigter Druckgewinn", $"{apparat.RequiredDpPa:0.0} Pa"));

        // ParamsSummary als Fallback, wenn keine detaillierten InputValues vorliegen
        if (!string.IsNullOrWhiteSpace(apparat.ParamsSummary) && apparat.InputValues.Count == 0)
            metaRows.Add(("Parameter", apparat.ParamsSummary));

        if (metaRows.Count > 0)
            AddApparatKeyValueTable(section, metaRows, compact: true);

        // Status-Text
        if (!string.IsNullOrWhiteSpace(apparat.StatusText))
        {
            var pStatus = section.AddParagraph($"Status: {apparat.StatusText}");
            pStatus.Format.Font.Size = 9;
            pStatus.Format.SpaceAfter = "2pt";
        }

        // Kondensationswarnung
        if (!string.IsNullOrWhiteSpace(apparat.CondensationWarning))
        {
            var pWarn = section.AddParagraph($"Hinweis: {apparat.CondensationWarning}");
            pWarn.Format.Font.Size = 9;
            pWarn.Format.Font.Italic = true;
            pWarn.Format.SpaceAfter = "2pt";
        }

        // Eingabedaten
        if (apparat.InputValues.Count > 0)
        {
            var pHead = section.AddParagraph("Eingabedaten");
            pHead.Format.Font.Bold = true;
            pHead.Format.Font.Size = 9;
            pHead.Format.SpaceBefore = "4pt";
            pHead.Format.SpaceAfter = "2pt";

            var rows = apparat.InputValues
                .Select(v => (string.IsNullOrWhiteSpace(v.Unit) ? v.Label : $"{v.Label} [{v.Unit}]",
                              v.FormattedValue))
                .ToList();
            AddApparatKeyValueTable(section, rows, compact: false);
        }

        // Luftzustände (Eintritt / Austritt)
        if (apparat.AirStateEntry is not null || apparat.AirStateExit is not null)
        {
            var pHead = section.AddParagraph("Luftzustände");
            pHead.Format.Font.Bold = true;
            pHead.Format.Font.Size = 9;
            pHead.Format.SpaceBefore = "4pt";
            pHead.Format.SpaceAfter = "2pt";

            AddAirStateTable(section, apparat.AirStateEntry, apparat.AirStateExit);
        }

        // Berechnete Werte
        if (apparat.CalculatedValues.Count > 0)
        {
            var pHead = section.AddParagraph("Berechnete Werte");
            pHead.Format.Font.Bold = true;
            pHead.Format.Font.Size = 9;
            pHead.Format.SpaceBefore = "4pt";
            pHead.Format.SpaceAfter = "2pt";

            var rows = apparat.CalculatedValues
                .Select(v => (string.IsNullOrWhiteSpace(v.Unit) ? v.Label : $"{v.Label} [{v.Unit}]",
                              v.FormattedValue))
                .ToList();
            AddApparatKeyValueTable(section, rows, compact: false);
        }

        section.AddParagraph().Format.SpaceAfter = "4pt";
    }

    /// <summary>
    /// Adds a two-column key/value table for apparatus meta or parameter data.
    /// </summary>
    private static void AddApparatKeyValueTable(
        Section section,
        IReadOnlyList<(string Key, string Value)> rows,
        bool compact)
    {
        if (rows.Count == 0) return;

        var t = section.AddTable();
        t.Borders.Width = 0.25;
        t.Format.Font.Size = compact ? 8.5 : 9;

        t.AddColumn("65mm");
        t.AddColumn("110mm");

        foreach (var (key, value) in rows)
        {
            var r = t.AddRow();
            r.Cells[0].AddParagraph(key).Format.Font.Bold = true;
            r.Cells[1].AddParagraph(string.IsNullOrWhiteSpace(value) ? "\u2014" : value);
        }

        section.AddParagraph().Format.SpaceAfter = "2pt";
    }

    /// <summary>
    /// Adds a compact air-state table showing T, rF, x, h for Eintritt and/or Austritt.
    /// Skipped automatically if both entry and exit are null.
    /// </summary>
    private static void AddAirStateTable(
        Section section,
        AirStateSnapshot? entry,
        AirStateSnapshot? exit)
    {
        if (entry is null && exit is null) return;

        var t = section.AddTable();
        t.Borders.Width = 0.25;
        t.Format.Font.Size = 9;

        t.AddColumn("30mm");  // Eintritt / Austritt
        t.AddColumn("28mm");  // T [°C]
        t.AddColumn("28mm");  // rF [%]
        t.AddColumn("30mm");  // x [g/kg]
        t.AddColumn("30mm");  // h [kJ/kg]

        var hr = t.AddRow();
        hr.Shading.Color = Colors.LightGray;
        hr.Format.Font.Bold = true;
        hr.Cells[0].AddParagraph("");
        hr.Cells[1].AddParagraph("T [°C]");
        hr.Cells[1].Format.Alignment = ParagraphAlignment.Right;
        hr.Cells[2].AddParagraph("rF [%]");
        hr.Cells[2].Format.Alignment = ParagraphAlignment.Right;
        hr.Cells[3].AddParagraph("x [g/kg]");
        hr.Cells[3].Format.Alignment = ParagraphAlignment.Right;
        hr.Cells[4].AddParagraph("h [kJ/kg]");
        hr.Cells[4].Format.Alignment = ParagraphAlignment.Right;

        void AddStateRow(string label, AirStateSnapshot s)
        {
            var r = t.AddRow();
            r.Cells[0].AddParagraph(label).Format.Font.Bold = true;
            r.Cells[1].AddParagraph($"{s.Temperature_C:0.0}");
            r.Cells[1].Format.Alignment = ParagraphAlignment.Right;
            r.Cells[2].AddParagraph($"{s.RelativeHumidity:0.0}");
            r.Cells[2].Format.Alignment = ParagraphAlignment.Right;
            r.Cells[3].AddParagraph($"{s.AbsoluteHumidity_gPerKg:0.00}");
            r.Cells[3].Format.Alignment = ParagraphAlignment.Right;
            r.Cells[4].AddParagraph($"{s.Enthalpy_kJPerKg:0.0}");
            r.Cells[4].Format.Alignment = ParagraphAlignment.Right;
        }

        if (entry is not null) AddStateRow("Eintritt", entry);
        if (exit is not null) AddStateRow("Austritt", exit);

        section.AddParagraph().Format.SpaceAfter = "2pt";
    }

    private static string GetBookmarkName(ReportBlockId id)
        => "rb_" + id.ToString(); // nur Buchstaben/Unterstrich -> sicher

    // ── Vorblätter (Ausschreibung) ───────────────────────────────────────────

    private static void AddVorblaetter(Section section, ReportContext ctx, string bookmark, ReportNumberingContext nums)
    {
        var snap = ctx.Vorblaetter;
        if (snap is not { Kapitel.Count: > 0 } && snap?.Kosten is null)
        {
            section.AddPageBreak();
            var h0 = AddChapterHeading(section, nums, "Vorblätter zur Ausschreibung", bookmark);
            var p = section.AddParagraph(
                "Keine Vorblätter erfasst. Bitte im Vorblätter-Tab (Projekt) die Kapitel ausfüllen.");
            p.Format.Font.Italic = true;
            p.Format.SpaceAfter = "4pt";
            return;
        }

        bool bookmarkPlaced = false;
        string currentGroup = "";

        // Kapitelnummer beanspruchen (setzt Kontext + Sub-Zähler) — die sichtbare
        // Nummer erscheint auf den internen Kapiteln (N.1, N.2 …); die Titelseite
        // trägt nur das unsichtbare Bookmark.
        nums.Chapter(bookmark, "Vorblätter zur Ausschreibung");

        // ── Titelblatt (eigene Seite, zentriert, keine Tabellenrahmen) ──────
        var titelblatt = snap!.Kapitel.FirstOrDefault(k => k.Art == VorblattKapitelArtSnapshot.Titelblatt);
        if (titelblatt != null)
        {
            section.AddPageBreak();

            string Val(string key) => titelblatt.Felder
                .FirstOrDefault(f => f.Key == key)?.Text ?? "";

            var spacerTop = section.AddParagraph();
            spacerTop.Format.SpaceAfter = "40pt";
            if (!bookmarkPlaced) { spacerTop.AddBookmark(bookmark); bookmarkPlaced = true; }

            void Centered(string text, double size, bool bold, string spaceAfter)
            {
                foreach (var line in SplitLines(text))
                {
                    var p = section.AddParagraph(line);
                    p.Format.Alignment = ParagraphAlignment.Center;
                    p.Format.Font.Size = size;
                    p.Format.Font.Bold = bold;
                    p.Format.SpaceAfter = "2pt";
                }
                var gap = section.AddParagraph();
                gap.Format.SpaceAfter = spaceAfter;
            }

            var projekt = Val("TB.Projekt");
            if (projekt.Length > 0) Centered(projekt, 20, bold: true, "10pt");
            var angebot = Val("TB.Angebot");
            if (angebot.Length > 0) Centered(angebot, 16, bold: true, "4pt");
            var bkp = Val("TB.Bkp");
            if (bkp.Length > 0) Centered(bkp, 12, bold: false, "24pt");

            void AddressBlock(string label, string text)
            {
                if (string.IsNullOrWhiteSpace(text)) return;
                var lbl = section.AddParagraph(label.ToUpperInvariant());
                lbl.Format.Font.Size = 9;
                lbl.Format.Font.Bold = true;
                lbl.Format.Font.Color = new Color(100, 100, 100);
                lbl.Format.SpaceBefore = "10pt";
                lbl.Format.SpaceAfter = "1pt";
                foreach (var line in SplitLines(text))
                {
                    var p = section.AddParagraph(line);
                    p.Format.Font.Size = 11;
                    p.Format.SpaceAfter = "1pt";
                }
            }

            AddressBlock("Objekt", Val("TB.Objekt"));
            AddressBlock("Bauherrschaft", Val("TB.Bauherrschaft"));
            AddressBlock("Architekt", Val("TB.Architekt"));
            AddressBlock("Fachingenieur Lüftung", Val("TB.Fachingenieur"));

            var footerParts = new List<string>();
            var sachbearbeiter = Val("TB.Sachbearbeiter");
            var datum = Val("TB.Datum");
            if (sachbearbeiter.Length > 0) footerParts.Add($"Sachbearbeiter: {sachbearbeiter}");
            if (datum.Length > 0) footerParts.Add($"Stand: {datum}");
            if (footerParts.Count > 0)
            {
                var f = section.AddParagraph(string.Join("   ·   ", footerParts));
                f.Format.Font.Size = 10;
                f.Format.Font.Color = new Color(100, 100, 100);
                f.Format.SpaceBefore = "24pt";
            }

            // Vom Nutzer ergänzte Titelblatt-Felder unterhalb der Standardblöcke.
            var extraFelder = titelblatt.Felder
                .Where(f => !f.Key.StartsWith("TB.", StringComparison.Ordinal))
                .ToList();
            if (extraFelder.Count > 0)
                RenderVorblattFelder(section, extraFelder);
        }

        // ── Kapitel (gruppiert + eigenständig) ──────────────────────────────
        foreach (var kapitel in snap.Kapitel)
        {
            if (kapitel.Art == VorblattKapitelArtSnapshot.Titelblatt)
                continue;

            bool grouped = !string.IsNullOrWhiteSpace(kapitel.GroupTitle);
            if (grouped && kapitel.GroupTitle != currentGroup)
            {
                currentGroup = kapitel.GroupTitle;
                section.AddPageBreak();
                var gh = AddSubHeading(section, nums, kapitel.GroupTitle, style: "H2");
                if (!bookmarkPlaced) { gh.AddBookmark(bookmark); bookmarkPlaced = true; }
            }
            else if (!grouped)
            {
                currentGroup = "";
                section.AddPageBreak();
                var kh2 = AddSubHeading(section, nums, kapitel.Title, style: "H2");
                if (!bookmarkPlaced) { kh2.AddBookmark(bookmark); bookmarkPlaced = true; }
            }

            if (grouped)
            {
                var kh = section.AddParagraph(kapitel.Title, "H3");
                kh.Format.SpaceBefore = "8pt";
            }

            RenderVorblattFelder(section, kapitel.Felder);
        }

        // ── Kostenzusammenstellung (generierte BKP-Blöcke, Punktlinien) ─────
        if (snap.Kosten is { Bloecke.Count: > 0 } kosten)
        {
            section.AddPageBreak();
            var kh = AddSubHeading(section, nums, "Kostenzusammenstellung", style: "H2");
            if (!bookmarkPlaced) { kh.AddBookmark(bookmark); bookmarkPlaced = true; }

            if (!string.IsNullOrWhiteSpace(kosten.Vorbemerkung))
            {
                foreach (var line in SplitLines(kosten.Vorbemerkung))
                {
                    var v = section.AddParagraph(line);
                    v.Format.Font.Size = 10;
                    v.Format.SpaceAfter = "2pt";
                }
                section.AddParagraph().Format.SpaceAfter = "6pt";
            }

            foreach (var block in kosten.Bloecke)
            {
                var bh = section.AddParagraph(block.Title);
                bh.Format.Font.Bold = true;
                bh.Format.Font.Size = 11;
                bh.Format.SpaceBefore = "10pt";
                bh.Format.SpaceAfter = "3pt";

                foreach (var sub in block.Subpositionen)
                    AddKostenZeile(section, sub, bold: false, indent: "8mm");

                AddKostenZeile(section, block.TotalLabel, bold: true, indent: "0mm");
            }
        }
    }

    /// <summary>
    /// Eine Zeile der Kostenzusammenstellung mit Punktlinie zum Preisfeld:
    /// "244.2.0 Apparate ........................ Fr. ....................".
    /// </summary>
    private static void AddKostenZeile(Section section, string text, bool bold, string indent)
    {
        var p = section.AddParagraph();
        p.Format.Font.Size = 10;
        p.Format.Font.Bold = bold;
        p.Format.LeftIndent = indent;
        p.Format.SpaceBefore = bold ? "4pt" : "1pt";
        p.Format.SpaceAfter = "1pt";
        p.Format.TabStops.ClearAll();
        p.Format.TabStops.AddTabStop("140mm", TabAlignment.Right, TabLeader.Dots);
        p.AddText(text);
        p.AddTab();
        p.AddText("  Fr. ");
        p.AddText(new string('.', 20));
    }

    /// <summary>
    /// Rendert die Felder eines Vorblatt-Kapitels: einzeilige als kompakte
    /// Label/Wert-Tabelle, mehrzeilige als Label-Absatz + Text (zeilenweise —
    /// MigraDoc rendert rohe Zeilenumbrüche in einem Paragraph nicht zuverlässig).
    /// </summary>
    private static void RenderVorblattFelder(Section section, IReadOnlyList<VorblattFeldSnapshot> felder)
    {
        Table? table = null;

        foreach (var feld in felder)
        {
            if (!feld.IsMultiline)
            {
                if (table == null)
                {
                    table = section.AddTable();
                    table.Borders.Width = 0;
                    table.Format.Font.Size = 10;
                    table.AddColumn("55mm");
                    table.AddColumn("125mm");
                }

                var row = table.AddRow();
                row.Borders.Bottom.Width = "0.25pt";
                row.Borders.Bottom.Color = new Color(230, 230, 230);
                row.Cells[0].AddParagraph(feld.Label).Format.Font.Bold = true;
                row.Cells[1].AddParagraph(feld.Text);
                row.Format.SpaceBefore = "2pt";
                row.Format.SpaceAfter = "2pt";
            }
            else
            {
                table = null;
                var label = section.AddParagraph(feld.Label);
                label.Format.Font.Bold = true;
                label.Format.Font.Size = 10;
                label.Format.SpaceBefore = "6pt";
                label.Format.SpaceAfter = "1pt";

                foreach (var line in SplitLines(feld.Text))
                {
                    var body = section.AddParagraph(line);
                    body.Format.Font.Size = 10;
                    body.Format.SpaceAfter = "1pt";
                }
                section.AddParagraph().Format.SpaceAfter = "3pt";
            }
        }

        var spacer = section.AddParagraph();
        spacer.Format.SpaceAfter = "4pt";
    }

    /// <summary>Zerlegt mehrzeiligen Text in Einzelzeilen; leere Zeilen bleiben als Abstand erhalten.</summary>
    private static IEnumerable<string> SplitLines(string text)
    {
        if (string.IsNullOrEmpty(text))
            yield break;
        foreach (var line in text.Replace("\r\n", "\n").Split('\n'))
            yield return line.Length == 0 ? " " : line;
    }

    // ── Ausschreibung ────────────────────────────────────────────────────────

    private static void SetupTenderSection(Section section, ReportContext ctx)
    {
        // Laufkopf- und Fusszeile sind jetzt für alle Sections einheitlich.
        SetupSection(section, ctx);
    }

    private static void AddTenderTitleBlock(Section section, ReportContext ctx, string bookmark, ReportNumberingContext nums)
    {
        var h = AddChapterHeading(section, nums, "Ausschreibung / Leistungsverzeichnis", bookmark);

        var t = section.AddTable();
        t.Borders.Width = 0;
        t.Format.Font.Size = 10;
        t.AddColumn("45mm");
        t.AddColumn("135mm");

        void AddMetaRow(string label, string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return;
            var row = t.AddRow();
            row.Borders.Bottom.Width = "0.25pt";
            row.Borders.Bottom.Color = new Color(230, 230, 230);
            row.Cells[0].AddParagraph(label).Format.Font.Bold = true;
            row.Cells[1].AddParagraph(value);
            row.Format.SpaceBefore = "2pt";
            row.Format.SpaceAfter = "2pt";
        }

        AddMetaRow("Objekt", ctx.ProjectTitle);

        var anlageLine = ctx.AnlageName ?? "";
        if (!string.IsNullOrWhiteSpace(ctx.AnlagenNummer))
            anlageLine += $" ({ctx.AnlagenNummer})";
        AddMetaRow("Anlage", anlageLine.Trim());

        AddMetaRow("Bezeichnung", ctx.AnlagenBezeichnung);
        AddMetaRow("Gebäudebereich", ctx.GebaeudeBereich);
        AddMetaRow("Standort", ctx.AnlagenStandort);
        AddMetaRow("Datum", ctx.CreatedAt.ToString("dd.MM.yyyy"));
        AddMetaRow("Firma", ctx.FirmaName);
        AddMetaRow("Bearbeiter", ctx.BearbeiterName);

        var spacer = section.AddParagraph();
        spacer.Format.SpaceAfter = "8pt";
    }

    private static void AddTenderColumnHeaders(Section section, bool showPriceFields)
    {
        var t = section.AddTable();
        t.Borders.Width = 0;
        t.Format.Font.Size = 9;
        t.Format.Font.Bold = true;
        t.Format.Font.Color = new Color(100, 100, 100);
        t.Format.SpaceBefore = "4pt";
        t.Format.SpaceAfter = "2pt";

        t.AddColumn("5mm");   // indent spacer
        t.AddColumn("35mm");  // Bezeichnung
        t.AddColumn("20mm");  // Einheit
        t.AddColumn("25mm");  // Menge

        if (showPriceFields)
        {
            t.AddColumn("45mm");  // Einheitspreis
            t.AddColumn("50mm");  // Gesamtpreis
        }

        var row = t.AddRow();
        row.Borders.Bottom.Width = "0.25pt";
        row.Borders.Bottom.Color = new Color(180, 180, 180);
        row.Cells[1].AddParagraph("Bezeichnung");
        row.Cells[2].AddParagraph("Einheit");
        row.Cells[3].AddParagraph("Menge").Format.Alignment = ParagraphAlignment.Right;

        if (showPriceFields)
        {
            row.Cells[4].AddParagraph("Einheitspreis").Format.Alignment = ParagraphAlignment.Right;
            row.Cells[5].AddParagraph("Gesamtpreis").Format.Alignment = ParagraphAlignment.Right;
        }
    }

    private static void AddTenderSection(Section section, ReportContext ctx, string bookmark, ReportNumberingContext nums,
        bool includeCostSummary = true, bool needsPageBreak = true)
    {
        if (needsPageBreak)
            section.AddPageBreak();
        AddTenderTitleBlock(section, ctx, bookmark, nums);

        var tender = ctx.Tender;

        if (tender is null || tender.Chapters.Count == 0)
        {
            var empty = section.AddParagraph(
                "Für diese Anlage wurden keine Ausschreibungspositionen erfasst.");
            empty.Format.Font.Italic = true;
            empty.Format.SpaceAfter = "4pt";
            return;
        }

        foreach (var chapter in tender.Chapters)
        {
            var chapterTitle = string.IsNullOrWhiteSpace(chapter.BkpCode)
                ? "Ohne BKP-Zuordnung"
                : $"{chapter.BkpCode} {chapter.Title}";
            section.AddParagraph(chapterTitle, "TenderChapterHeading");

            var chapterShowsPrices = chapter.Positions.Any(p => p.ShowPriceFields);
            AddTenderColumnHeaders(section, chapterShowsPrices);

            foreach (var pos in chapter.Positions)
            {
                var titleText = string.IsNullOrWhiteSpace(pos.PositionNumber)
                    ? pos.Title
                    : $"{pos.PositionNumber} {pos.Title}";
                if (pos.IsOptional)
                    titleText += " (Eventualposition)";

                section.AddParagraph(titleText, "TenderPositionTitle");

                if (!string.IsNullOrWhiteSpace(pos.TenderText))
                    section.AddParagraph(pos.TenderText, "TenderPositionBody");

                if (!string.IsNullOrWhiteSpace(pos.PrintRemarks))
                {
                    var remarkPara = section.AddParagraph();
                    remarkPara.Style = "TenderPositionBody";
                    remarkPara.AddFormattedText("Bemerkung: ").Font.Bold = true;
                    remarkPara.AddText(pos.PrintRemarks);
                }

                AddTenderQuantityLine(section, pos);
            }

            var chapterTotalLabel = string.IsNullOrWhiteSpace(chapter.BkpCode)
                ? $"Total {chapter.Title}".Trim()
                : $"Total {chapter.BkpCode} {chapter.Title}".Trim();
            AddTenderTotalLine(section, chapterTotalLabel, bold: true, topBorderWidth: "0.5pt");
        }

        AddTenderTotalLine(section, $"Total {tender.AnlageName}".Trim(), bold: true, topBorderWidth: "1pt");

        // Kostenzusammenstellung section (per-Anlage summary)
        if (includeCostSummary)
            AddTenderCostSummary(section, new[] { tender });
    }

    /// <summary>
    /// Renders a single LV-style borderless total placeholder line with description and amount.
    /// Layout: [Description (wide)] [Fr. .................... (right-aligned)]
    /// Text width: 180 mm (A4 portrait with 15 mm margins each side).
    /// </summary>
    private static void AddTenderTotalLine(Section section, string label, bool bold = false,
        string topBorderWidth = "0", string bottomBorderWidth = "0")
    {
        var borderColor = new Color(60, 60, 60);

        var t = section.AddTable();
        t.Borders.Width = 0;
        t.Format.Font.Size = 10;
        t.Format.SpaceBefore = "4pt";
        t.Format.SpaceAfter = "4pt";

        t.AddColumn("130mm");
        t.AddColumn("50mm");

        var row = t.AddRow();
        if (bold) row.Format.Font.Bold = true;
        if (topBorderWidth != "0")
        {
            row.Borders.Top.Width = topBorderWidth;
            row.Borders.Top.Color = borderColor;
        }
        if (bottomBorderWidth != "0")
        {
            row.Borders.Bottom.Width = bottomBorderWidth;
            row.Borders.Bottom.Color = borderColor;
        }
        row.Cells[0].AddParagraph(label);
        row.Cells[1].AddParagraph(TenderPricePlaceholder.Amount).Format.Alignment = ParagraphAlignment.Right;
    }

    /// <summary>
    /// Renders the Kostenzusammenstellung (cost summary) section for one or more Anlagen.
    /// Lists only chapters that contain included tender positions.
    /// Appends overall total placeholder rows.
    /// No real prices are calculated.
    /// </summary>
    private static void AddTenderCostSummary(
        Section section, IReadOnlyList<TenderSnapshot> snapshots,
        string? bookmark = null, ReportNumberingContext? nums = null)
    {
        // Filter to snapshots with at least one chapter
        var active = new System.Collections.Generic.List<TenderSnapshot>();
        foreach (var s in snapshots)
        {
            if (s.Chapters.Count > 0)
                active.Add(s);
        }

        if (active.Count == 0)
        {
            var empty = section.AddParagraph(
                "Keine Ausschreibungspositionen für die Kostenzusammenstellung vorhanden.");
            empty.Format.Font.Italic = true;
            empty.Format.SpaceAfter = "4pt";
            return;
        }

        // Heading — keep-with-next to avoid orphan at page bottom.
        // Im Kombi-Modus mit Kapitelnummer + Bookmark (TOC-Eintrag).
        var heading = bookmark != null && nums != null
            ? AddChapterHeading(section, nums, "Kostenzusammenstellung", bookmark)
            : section.AddParagraph("Kostenzusammenstellung", "H2");
        heading.Format.KeepWithNext = true;

        foreach (var snapshot in active)
        {
            var anlageLabel = string.IsNullOrWhiteSpace(snapshot.AnlageName)
                ? "BKP"
                : $"BKP {snapshot.AnlageName}";
            AddTenderTotalLine(section, anlageLabel, bold: true, topBorderWidth: "0.5pt");

            foreach (var chapter in snapshot.Chapters)
            {
                var chapterLabel = string.IsNullOrWhiteSpace(chapter.BkpCode)
                    ? $"  {chapter.Title}".TrimEnd()
                    : $"  {chapter.BkpCode} {chapter.Title}".TrimEnd();
                AddTenderTotalLine(section, chapterLabel);
            }
        }

        if (active.Count == 1)
        {
            var totalLabel = string.IsNullOrWhiteSpace(active[0].AnlageName)
                ? "BKP TOTAL"
                : $"BKP {active[0].AnlageName} TOTAL";
            AddTenderTotalLine(section, totalLabel, bold: true, topBorderWidth: "0.5pt");
        }
        else
        {
            foreach (var snapshot in active)
            {
                var totalLabel = string.IsNullOrWhiteSpace(snapshot.AnlageName)
                    ? "BKP TOTAL"
                    : $"BKP {snapshot.AnlageName} TOTAL";
                AddTenderTotalLine(section, totalLabel, bold: true, topBorderWidth: "0.5pt");
            }
        }

        AddTenderTotalLine(section, "BKP TOTAL BRUTTO exkl. MwSt", bold: true,
            topBorderWidth: "1.5pt", bottomBorderWidth: "1.5pt");
    }

    /// <summary>
    /// Renders the LV-style quantity/price line for a tender position.
    /// Columns: QuantityLabel | Unit | Quantity [| UnitPricePlaceholder | TotalPricePlaceholder]
    /// Price columns are suppressed when <see cref="TenderPositionSnapshot.ShowPriceFields"/> is false.
    /// </summary>
    private static void AddTenderQuantityLine(Section section, TenderPositionSnapshot pos)
    {
        var qtyLabel = string.IsNullOrWhiteSpace(pos.QuantityLabel) ? pos.Unit : pos.QuantityLabel;
        var qtyStr   = FormatTenderQuantity(pos.Quantity);

        var t = section.AddTable();
        t.Borders.Width = 0;
        t.Format.Font.Size = 10;
        t.Format.SpaceBefore = "4pt";
        t.Format.SpaceAfter  = "10pt";

        t.AddColumn("5mm");   // indent spacer

        if (pos.ShowPriceFields)
        {
            t.AddColumn("35mm");  // QuantityLabel
            t.AddColumn("20mm");  // Unit
            t.AddColumn("25mm");  // Quantity
            t.AddColumn("45mm");  // UnitPricePlaceholder
            t.AddColumn("50mm");  // TotalPricePlaceholder

            var row = t.AddRow();
            row.Cells[1].AddParagraph(qtyLabel);
            row.Cells[2].AddParagraph(pos.Unit);
            row.Cells[3].AddParagraph(qtyStr).Format.Alignment = ParagraphAlignment.Right;
            row.Cells[4].AddParagraph(pos.UnitPricePlaceholder).Format.Alignment = ParagraphAlignment.Right;
            row.Cells[5].AddParagraph(pos.TotalPricePlaceholder).Format.Alignment = ParagraphAlignment.Right;
        }
        else
        {
            t.AddColumn("35mm");  // QuantityLabel
            t.AddColumn("20mm");  // Unit
            t.AddColumn("25mm");  // Quantity

            var row = t.AddRow();
            row.Cells[1].AddParagraph(qtyLabel);
            row.Cells[2].AddParagraph(pos.Unit);
            row.Cells[3].AddParagraph(qtyStr).Format.Alignment = ParagraphAlignment.Right;
        }
    }

    /// <summary>
    /// Formats a quantity value without unnecessary decimal places.
    /// Whole numbers are shown without decimals; fractions use up to three significant places.
    /// </summary>
    internal static string FormatTenderQuantity(double quantity)
        => quantity % 1 == 0 ? quantity.ToString("0") : quantity.ToString("0.###");

    /// <summary>
    /// Adds text to a paragraph, rendering any "x_sub" pattern with proper PDF subscripts.
    /// The subscript region begins after '_' and ends at the next space, '(', ')', '[', ']', '/', or ':'.
    /// E.g. "p_dyn [Pa]" → p followed by subscript "dyn" followed by " [Pa]".
    /// </summary>
    private static void AddSymText(Paragraph p, string text)
    {
        int i = 0;
        while (i < text.Length)
        {
            int underscore = text.IndexOf('_', i);
            if (underscore < 0)
            {
                p.AddText(text[i..]);
                break;
            }
            if (underscore > i)
                p.AddText(text[i..underscore]);
            int end = underscore + 1;
            while (end < text.Length && text[end] != ' ' && text[end] != '(' &&
                   text[end] != ')' && text[end] != '[' && text[end] != ']' &&
                   text[end] != '/' && text[end] != ':')
                end++;
            if (end > underscore + 1)
            {
                var ft = p.AddFormattedText(text[(underscore + 1)..end]);
                ft.Font.Subscript = true;
            }
            i = end;
        }
    }

    private static void AddMaterialauszug(Section section, ReportContext ctx, string bookmark, ReportNumberingContext nums)
    {
        section.AddPageBreak();
        var h = AddChapterHeading(section, nums, "Materialauszug", bookmark);

        if (ctx.Materialauszug.Count == 0 || ctx.Materialauszug.All(s => s.Items.Count == 0))
        {
            var p = section.AddParagraph("Keine autoritativen Materialpositionen vorhanden. Bitte manuelle Positionen erfassen oder Importpositionen akzeptieren.");
            p.Format.Font.Italic = true;
            p.Format.SpaceAfter = "4pt";
            return;
        }

        bool showAnlageHeading = ctx.Materialauszug.Count > 1;

        foreach (var snap in ctx.Materialauszug)
        {
            if (showAnlageHeading && !string.IsNullOrWhiteSpace(snap.AnlageName))
                section.AddParagraph(snap.AnlageName, "H3");

            var t = section.AddTable();
            t.Borders.Width = 0.25;

            t.AddColumn("12mm"); // Pos.
            t.AddColumn("24mm"); // Kategorie
            t.AddColumn("58mm"); // Bezeichnung
            t.AddColumn("16mm"); // Menge
            t.AddColumn("18mm"); // Einheit
            t.AddColumn("52mm"); // Bemerkung

            var hr = t.AddRow();
            hr.Shading.Color = Colors.LightGray;
            hr.Format.Font.Bold = true;
            hr.Cells[0].AddParagraph("Pos.");
            hr.Cells[1].AddParagraph("Kategorie");
            hr.Cells[2].AddParagraph("Bezeichnung");
            hr.Cells[3].AddParagraph("Menge");
            hr.Cells[3].Format.Alignment = ParagraphAlignment.Right;
            hr.Cells[4].AddParagraph("Einheit");
            hr.Cells[5].AddParagraph("Bemerkung");

            string? lastKategorie = null;
            foreach (var item in snap.Items)
            {
                // Light separator row when category changes
                if (item.Kategorie != lastKategorie && lastKategorie != null)
                {
                    var sep = t.AddRow();
                    sep.Height = "2pt";
                    sep.Shading.Color = Colors.WhiteSmoke;
                }
                lastKategorie = item.Kategorie;

                var row = t.AddRow();

                // Set vertical alignment to top for all cells (cleaner for multi-line content)
                row.VerticalAlignment = VerticalAlignment.Top;

                row.Cells[0].AddParagraph($"{item.Pos}");
                row.Cells[0].Format.Alignment = ParagraphAlignment.Right;
                row.Cells[1].AddParagraph(item.Kategorie);
                row.Cells[2].AddParagraph(item.Bezeichnung);
                row.Cells[3].AddParagraph($"{item.Menge:0.###}");
                row.Cells[3].Format.Alignment = ParagraphAlignment.Right;
                row.Cells[4].AddParagraph(item.Einheit);

                // Format remarks with line breaks instead of pipe separators for better readability
                var remarks = FormatRemarksForDisplay(item.Bemerkung);
                row.Cells[5].AddParagraph(remarks);
            }

            section.AddParagraph().Format.SpaceAfter = "6pt";
        }
    }

    // ── MSRL I/O-Liste ────────────────────────────────────────────────────

    private static void AddMsrlIoList(Section section, ReportContext ctx, string bookmark, ReportNumberingContext nums)
    {
        section.AddPageBreak();
        var h = AddChapterHeading(section, nums, "MSRL – I/O-Liste", bookmark);

        // Betriebsstufen / Ventilatorsequenz
        if (ctx.Msrl.FanSequence is not null)
        {
            AddFanSequenceSection(section, ctx.Msrl.FanSequence, nums);
        }
        else if (ctx.Msrl.OperatingStages.Count > 0)
        {
            // Legacy fallback for older projects without FanSequenceDefinition
            AddSubHeading(section, nums, "Betriebsstufen");

            var st = section.AddTable();
            st.Borders.Width = 0.25;
            st.Format.Font.Size = 8;

            st.AddColumn("14mm");  // Stufe
            st.AddColumn("40mm");  // Bezeichnung
            st.AddColumn("26mm");  // CO2 min
            st.AddColumn("26mm");  // CO2 max
            st.AddColumn("35mm");  // Zuluft
            st.AddColumn("35mm");  // Abluft

            var hr2 = st.AddRow();
            hr2.Shading.Color = Colors.LightGray;
            hr2.Format.Font.Bold = true;
            hr2.Cells[0].AddParagraph("Stufe");
            hr2.Cells[1].AddParagraph("Bezeichnung");
            hr2.Cells[2].AddParagraph("CO₂ min [ppm]");
            hr2.Cells[3].AddParagraph("CO₂ max [ppm]");
            hr2.Cells[4].AddParagraph("Zuluft V̇ [m³/h]");
            hr2.Cells[5].AddParagraph("Abluft V̇ [m³/h]");

            foreach (var s in ctx.Msrl.OperatingStages)
            {
                var row = st.AddRow();
                row.Cells[0].AddParagraph($"{s.StageNo}");
                row.Cells[0].Format.Alignment = ParagraphAlignment.Center;
                row.Cells[1].AddParagraph(string.IsNullOrWhiteSpace(s.Label) ? "-" : s.Label);
                row.Cells[2].AddParagraph($"{s.LowerBound:0}");
                row.Cells[2].Format.Alignment = ParagraphAlignment.Right;
                row.Cells[3].AddParagraph($"{s.UpperBound:0}");
                row.Cells[3].Format.Alignment = ParagraphAlignment.Right;
                row.Cells[4].AddParagraph($"{s.SupplyAirflow_m3h:0}");
                row.Cells[4].Format.Alignment = ParagraphAlignment.Right;
                row.Cells[5].AddParagraph($"{s.ExtractAirflow_m3h:0}");
                row.Cells[5].Format.Alignment = ParagraphAlignment.Right;
            }

            section.AddParagraph().Format.SpaceAfter = "6pt";
        }

        // I/O-Tabelle
        AddSubHeading(section, nums, "I/O-Liste");

        if (ctx.Msrl.IoEntries.Count == 0)
        {
            var p = section.AddParagraph("Keine I/O-Einträge vorhanden. Bitte Regelungsarten und Standardsequenzen im Regelungsarten-Tab konfigurieren.");
            p.Format.Font.Italic = true;
            p.Format.SpaceAfter = "4pt";
        }
        else
        {
            var t = section.AddTable();
            t.Borders.Width = 0.25;
            t.Format.Font.Size = 8;

            t.AddColumn("12mm");  // Nr
            t.AddColumn("32mm");  // Tag
            t.AddColumn("66mm");  // Bezeichnung
            t.AddColumn("14mm");  // I/O
            t.AddColumn("28mm");  // Kategorie
            t.AddColumn("42mm");  // Apparat
            t.AddColumn("66mm");  // Bemerkung

            var hr = t.AddRow();
            hr.Shading.Color = Colors.LightGray;
            hr.Format.Font.Bold = true;
            hr.Cells[0].AddParagraph("Nr");
            hr.Cells[1].AddParagraph("Tag");
            hr.Cells[2].AddParagraph("Bezeichnung");
            hr.Cells[3].AddParagraph("I/O");
            hr.Cells[4].AddParagraph("Kategorie");
            hr.Cells[5].AddParagraph("Apparat");
            hr.Cells[6].AddParagraph("Bemerkung");

            foreach (var e in ctx.Msrl.IoEntries)
            {
                var row = t.AddRow();
                row.Cells[0].AddParagraph($"{e.Nr}");
                row.Cells[0].Format.Alignment = ParagraphAlignment.Right;
                row.Cells[1].AddParagraph(e.Tag);
                row.Cells[2].AddParagraph(e.Bezeichnung);
                row.Cells[3].AddParagraph(e.IoTyp);
                row.Cells[3].Format.Alignment = ParagraphAlignment.Center;
                row.Cells[4].AddParagraph(e.Kategorie);
                row.Cells[5].AddParagraph(e.Apparat);
                row.Cells[6].AddParagraph(e.Bemerkung);
            }

            section.AddParagraph($"Total I/O-Punkte: {ctx.Msrl.IoEntries.Count}").Format.SpaceAfter = "6pt";
        }
    }

    /// <summary>
    /// Renders the generalized fan sequence section for CO₂+Stufen, CO₂+Stufenlos, and Druck+Stufenlos modes.
    /// </summary>
    private static void AddFanSequenceSection(Section section, FanSequenceSnapshot fanSeq, ReportNumberingContext nums)
    {
        AddSubHeading(section, nums, "Ventilatorsequenz");

        // Key-value header: Führungsgröße and Sequenztyp
        var meta = section.AddTable();
        meta.Borders.Width = 0;
        meta.Format.Font.Size = 9;
        meta.AddColumn("50mm");
        meta.AddColumn("120mm");

        void AddKv(string key, string val)
        {
            var r = meta.AddRow();
            r.Cells[0].AddParagraph(key);
            r.Cells[0].Format.Font.Bold = true;
            r.Cells[1].AddParagraph(val);
        }

        AddKv("Führungsgröße:", fanSeq.Fuehrungsgroesse);
        AddKv("Sequenztyp:", fanSeq.Sequenztyp);

        section.AddParagraph().Format.SpaceAfter = "4pt";

        if (fanSeq.Mode == FanSequenceMode.Stufen && fanSeq.Stages.Count > 0)
        {
            // Stage table
            var unit = fanSeq.InputUnit;
            var st = section.AddTable();
            st.Borders.Width = 0.25;
            st.Format.Font.Size = 8;

            st.AddColumn("14mm");  // Stufe
            st.AddColumn("40mm");  // Bezeichnung
            st.AddColumn("26mm");  // min
            st.AddColumn("26mm");  // max
            st.AddColumn("35mm");  // Zuluft
            st.AddColumn("35mm");  // Abluft

            var hr = st.AddRow();
            hr.Shading.Color = Colors.LightGray;
            hr.Format.Font.Bold = true;
            hr.Cells[0].AddParagraph("Stufe");
            hr.Cells[1].AddParagraph("Bezeichnung");
            hr.Cells[2].AddParagraph($"von [{unit}]");
            hr.Cells[3].AddParagraph($"bis [{unit}]");
            hr.Cells[4].AddParagraph("Zuluft V̇ [m³/h]");
            hr.Cells[5].AddParagraph("Abluft V̇ [m³/h]");

            foreach (var s in fanSeq.Stages)
            {
                var row = st.AddRow();
                row.Cells[0].AddParagraph($"{s.StageNo}");
                row.Cells[0].Format.Alignment = ParagraphAlignment.Center;
                row.Cells[1].AddParagraph(string.IsNullOrWhiteSpace(s.Label) ? "-" : s.Label);
                row.Cells[2].AddParagraph($"{s.LowerBound:0}");
                row.Cells[2].Format.Alignment = ParagraphAlignment.Right;
                row.Cells[3].AddParagraph($"{s.UpperBound:0}");
                row.Cells[3].Format.Alignment = ParagraphAlignment.Right;
                row.Cells[4].AddParagraph($"{s.SupplyAirflow_m3h:0}");
                row.Cells[4].Format.Alignment = ParagraphAlignment.Right;
                row.Cells[5].AddParagraph($"{s.ExtractAirflow_m3h:0}");
                row.Cells[5].Format.Alignment = ParagraphAlignment.Right;
            }
        }
        else if (fanSeq.Mode == FanSequenceMode.Stufenlos)
        {
            // Linear parameters table
            var unit = fanSeq.InputUnit;
            var lt = section.AddTable();
            lt.Borders.Width = 0.25;
            lt.Format.Font.Size = 8;
            lt.AddColumn("60mm");
            lt.AddColumn("60mm");

            var lhr = lt.AddRow();
            lhr.Shading.Color = Colors.LightGray;
            lhr.Format.Font.Bold = true;
            lhr.Cells[0].AddParagraph("Parameter");
            lhr.Cells[1].AddParagraph("Wert");

            void AddLv(string key, string val)
            {
                var r = lt.AddRow();
                r.Cells[0].AddParagraph(key);
                r.Cells[1].AddParagraph(val);
                r.Cells[1].Format.Alignment = ParagraphAlignment.Right;
            }

            AddLv($"Bereich Start [{unit}]", $"{fanSeq.LinearStart:0}");
            AddLv($"Bereich Ende [{unit}]", $"{fanSeq.LinearEnd:0}");
            AddLv("Zuluft min [m³/h]", $"{fanSeq.MinAirflowSupply_m3h:0}");
            AddLv("Zuluft max [m³/h]", $"{fanSeq.MaxAirflowSupply_m3h:0}");
            if (fanSeq.MinAirflowExtract_m3h > 0 || fanSeq.MaxAirflowExtract_m3h > 0)
            {
                AddLv("Abluft min [m³/h]", $"{fanSeq.MinAirflowExtract_m3h:0}");
                AddLv("Abluft max [m³/h]", $"{fanSeq.MaxAirflowExtract_m3h:0}");
            }
        }

        section.AddParagraph().Format.SpaceAfter = "6pt";
    }

    private static void AddTemperaturen(Section section, ReportContext ctx, string bookmark, ReportNumberingContext nums)
    {
        section.AddPageBreak();
        var h = AddChapterHeading(section, nums, "Temperaturen", bookmark);

        var snap = ctx.Temperaturen;
        if (snap is null)
        {
            var p = section.AddParagraph("Keine Temperaturdaten vorhanden.");
            p.Format.Font.Italic = true;
            p.Format.SpaceAfter = "4pt";
            return;
        }

        static string Fmt(double? v, string format = "0.0") =>
            v.HasValue ? v.Value.ToString(format) : "—";

        void AddSeasonTable(TemperatureSeasonSnapshot season)
        {
            if (season.AirStates.Count == 0) return;

            section.AddParagraph(season.SeasonLabel, "H3").Format.SpaceBefore = "6pt";

            var t = section.AddTable();
            t.Borders.Width = 0.25;
            t.Format.Font.Size = 9;

            // Column widths: Label 40mm + 4 value columns × 30mm = 160mm total
            t.AddColumn("40mm"); // Zustand
            t.AddColumn("30mm"); // T [°C]
            t.AddColumn("30mm"); // rF [%]
            t.AddColumn("30mm"); // x [g/kg]
            t.AddColumn("30mm"); // h [kJ/kg]

            var hr = t.AddRow();
            hr.Shading.Color = Colors.LightGray;
            hr.Format.Font.Bold = true;
            hr.Cells[0].AddParagraph("Zustand");
            hr.Cells[1].AddParagraph("T [°C]");
            hr.Cells[2].AddParagraph("rF [%]");
            hr.Cells[3].AddParagraph("x [g/kg]");
            hr.Cells[4].AddParagraph("h [kJ/kg]");

            foreach (var state in season.AirStates)
            {
                var row = t.AddRow();
                row.Cells[0].AddParagraph($"{state.Code} – {state.Label}");
                row.Cells[1].AddParagraph(Fmt(state.T_C));
                row.Cells[1].Format.Alignment = ParagraphAlignment.Right;
                row.Cells[2].AddParagraph(Fmt(state.Rh_Percent));
                row.Cells[2].Format.Alignment = ParagraphAlignment.Right;
                row.Cells[3].AddParagraph(Fmt(state.X_gPerKg));
                row.Cells[3].Format.Alignment = ParagraphAlignment.Right;
                row.Cells[4].AddParagraph(Fmt(state.H_kJPerKg));
                row.Cells[4].Format.Alignment = ParagraphAlignment.Right;
            }

            section.AddParagraph().Format.SpaceAfter = "4pt";
        }

        AddSeasonTable(snap.Sommer);
        AddSeasonTable(snap.Winter);

        section.AddParagraph().Format.SpaceAfter = "6pt";
    }


    /// <summary>
    /// Formats remarks text for better readability in PDF output.
    /// Replaces pipe separators with line breaks to avoid long single-line text.
    /// </summary>
    private static string FormatRemarksForDisplay(string? remarks)
    {
        if (string.IsNullOrWhiteSpace(remarks))
            return "";

        // Replace pipe separators (used in ManualMaterialEntryData.BuildRemarks)
        // with line breaks for cleaner multi-line display
        return remarks.Replace(" | ", "\n").Trim();
    }
}
