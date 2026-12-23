using System.Collections.Generic;
using System.Linq;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services;
using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Tests.Funktionsbeschrieb;

/// <summary>Zusatz-Kapitel des einheitlichen Dokuments (FunktionsbeschriebChapterBuilder).</summary>
public class FunktionsbeschriebChapterBuilderTests
{
    [Fact]
    public void BuildZweck_OhneAngaben_LiefertNull()
    {
        Assert.Null(FunktionsbeschriebChapterBuilder.BuildZweck(new FunctionalDescriptionOptions()));
    }

    [Fact]
    public void BuildZweck_MitZweckUndIdentifikation_EnthaeltAlles()
    {
        var o = new FunctionalDescriptionOptions
        {
            Anlagenbezeichnung = "Monoblock Büro",
            Anlagennummer = "L01",
            Standort = "Dach",
            Anlagenzweck = "der Belüftung der Büroräume",
        };

        var block = FunktionsbeschriebChapterBuilder.BuildZweck(o);

        Assert.NotNull(block);
        Assert.Equal(10, block!.SortOrder);
        Assert.Contains("Monoblock Büro", block.Content);
        Assert.Contains("L01", block.Content);
        Assert.Contains("der Belüftung der Büroräume", block.Content);
    }

    [Fact]
    public void BuildZweck_NurIdentifikation_NutztNeutralenZweck()
    {
        var o = new FunctionalDescriptionOptions { Anlagennummer = "L02" };
        var block = FunktionsbeschriebChapterBuilder.BuildZweck(o);
        Assert.NotNull(block);
        Assert.Contains("kontrollierten Be- und Entlüftung", block!.Content);
    }

    [Fact]
    public void BuildAufbau_NimmtNurRelevanteAktiveEintraege()
    {
        var registry = new List<PlantComponentEntry>
        {
            new() { Name = "Zuluftventilator", Typ = PlantComponentType.Ventilator,
                    RelevantForFunktionsbeschrieb = true, IsActive = true },
            new() { Name = "Unterdrücktes Gerät", Typ = PlantComponentType.Filter,
                    RelevantForFunktionsbeschrieb = true, IsActive = true, IsSuppressed = true },
            new() { Name = "Nicht relevant", Typ = PlantComponentType.Filter,
                    RelevantForFunktionsbeschrieb = false, IsActive = true },
        };

        var block = FunktionsbeschriebChapterBuilder.BuildAufbau(registry, new FunctionalDescriptionOptions());

        Assert.NotNull(block);
        Assert.Contains("Zuluftventilator", block!.Content);
        Assert.DoesNotContain("Unterdrücktes Gerät", block.Content);
        Assert.DoesNotContain("Nicht relevant", block.Content);
    }

    [Fact]
    public void BuildAufbau_ReichertHeizmediumAn()
    {
        var registry = new List<PlantComponentEntry>
        {
            new() { Name = "Lufterhitzer", Typ = PlantComponentType.Lufterhitzer,
                    RelevantForFunktionsbeschrieb = true, IsActive = true },
        };
        var o = new FunctionalDescriptionOptions { Heizmedium = "PWW 60/40" };

        var block = FunktionsbeschriebChapterBuilder.BuildAufbau(registry, o);

        Assert.Contains("PWW 60/40", block!.Content);
    }

    [Fact]
    public void BuildAufbau_LeereRegistry_LiefertNull()
    {
        Assert.Null(FunktionsbeschriebChapterBuilder.BuildAufbau(
            new List<PlantComponentEntry>(), new FunctionalDescriptionOptions()));
        Assert.Null(FunktionsbeschriebChapterBuilder.BuildAufbau(null, null));
    }

    [Fact]
    public void BuildAuslegung_MitEchtenWerten_EnthaeltVolumenstromUndWrg()
    {
        var block = FunktionsbeschriebChapterBuilder.BuildAuslegung(
            supplyVdot_m3h: 3400, extractVdot_m3h: 3200, totalVdot_m3h: 0,
            wrgEnabled: true, wrgEpsT: "75",
            supplyPressure_Pa: 250, extractPressure_Pa: 180,
            new FunctionalDescriptionOptions { SollZulufttemperaturHeizfall = "21" });

        Assert.NotNull(block);
        Assert.Contains("m³/h", block!.Content);
        Assert.Contains("75 %", block.Content);
        Assert.Contains("21 °C", block.Content);
    }

    [Fact]
    public void BuildAuslegung_OhneDaten_LiefertNull()
    {
        Assert.Null(FunktionsbeschriebChapterBuilder.BuildAuslegung(
            0, 0, 0, wrgEnabled: false, wrgEpsT: null, 0, 0, null));
    }

    [Fact]
    public void BuildSequenzen_UebernimmtTextAlsKapitel()
    {
        var block = FunktionsbeschriebChapterBuilder.BuildSequenzen("=== Einschalt-Sequenz ===\n  1. …");
        Assert.NotNull(block);
        Assert.Equal("Funktionssequenzen", block!.Heading);
        Assert.Equal(920, block.SortOrder);

        Assert.Null(FunktionsbeschriebChapterBuilder.BuildSequenzen(""));
        Assert.Null(FunktionsbeschriebChapterBuilder.BuildSequenzen(null));
    }

    [Fact]
    public void BuildIoSummary_ZaehltNurAktivePunkte()
    {
        var io = new List<IoEntry>
        {
            new() { Tag = "TF01", Bezeichnung = "Zulufttemperatur",
                    Richtung = IoRichtung.Eingang, Signal = IoSignalTyp.Analog },
            new() { Tag = "BM01", Bezeichnung = "Betriebsmeldung",
                    Richtung = IoRichtung.Eingang, Signal = IoSignalTyp.Digital },
            new() { Tag = "XX", Bezeichnung = "Deaktiviert",
                    Richtung = IoRichtung.Eingang, Signal = IoSignalTyp.Digital, IsDeactivated = true },
        };

        var block = FunktionsbeschriebChapterBuilder.BuildIoSummary(io);

        Assert.NotNull(block);
        Assert.Contains("2 Datenpunkte", block!.Content);
        Assert.Contains("TF01", block.Content);
        Assert.DoesNotContain("Deaktiviert", block.Content);
    }

    [Fact]
    public void BuildIoSummary_LeereListe_LiefertNull()
    {
        Assert.Null(FunktionsbeschriebChapterBuilder.BuildIoSummary(new List<IoEntry>()));
        Assert.Null(FunktionsbeschriebChapterBuilder.BuildIoSummary(null));
    }
}

/// <summary>Einheitliche Dokument-Pipeline auf dem SchemaViewModel.</summary>
public class FunktionsbeschriebDokumentPipelineTests
{
    [Fact]
    public void ManuellesKapitel_ErscheintImDokumentUndImReport()
    {
        var schema = new SchemaViewModel();
        var block = schema.AddManualTextBlock("Objektspezifisches", "Besonderheit XY.");

        Assert.Contains(schema.FunctionBlocks, b => b.SectionKey == block.SectionKey);
        Assert.Contains(schema.BuildReportFunctionBlocks(), b => b.SectionKey == block.SectionKey);

        schema.RemoveManualTextBlock(block.SectionKey);
        Assert.DoesNotContain(schema.FunctionBlocks, b => b.SectionKey == block.SectionKey);
    }

    [Fact]
    public void ManuelleKapitel_SortOrderBleibtEindeutigNachEntfernen()
    {
        var schema = new SchemaViewModel();
        var a = schema.AddManualTextBlock("A", "");
        var b = schema.AddManualTextBlock("B", "");
        schema.RemoveManualTextBlock(a.SectionKey);
        var c = schema.AddManualTextBlock("C", "");

        Assert.True(c.SortOrder > b.SortOrder);
    }

    [Fact]
    public void DeaktiviertesKapitel_BleibtInUiListe_FehltAberImReport()
    {
        var schema = new SchemaViewModel();
        var first = schema.FunctionBlocks.FirstOrDefault(b => !b.IsManual);
        Assert.NotNull(first); // Default-Schema erzeugt generierte Kapitel

        schema.SetTextBlockDeactivated(first!.SectionKey, deactivated: true);

        var uiBlock = schema.FunctionBlocks.Single(b => b.SectionKey == first.SectionKey);
        Assert.True(uiBlock.IsDeactivated);
        Assert.Equal(0, uiBlock.ChapterNumber);
        Assert.DoesNotContain(schema.BuildReportFunctionBlocks(), b => b.SectionKey == first.SectionKey);

        schema.SetTextBlockDeactivated(first.SectionKey, deactivated: false);
        Assert.Contains(schema.BuildReportFunctionBlocks(), b => b.SectionKey == first.SectionKey);
        // Reaktivierung ohne Text-Override räumt den Override komplett weg.
        Assert.DoesNotContain(schema.TextBlockOverrides, o => o.SectionKey == first.SectionKey);
    }

    [Fact]
    public void AktiveKapitel_ErhaltenFortlaufendeNummern()
    {
        var schema = new SchemaViewModel();
        var active = schema.FunctionBlocks.Where(b => !b.IsDeactivated).ToList();

        Assert.Equal(
            Enumerable.Range(1, active.Count),
            active.Select(b => b.ChapterNumber));
    }

    [Fact]
    public void Sequenzen_ErscheinenAlsKapitelImReport()
    {
        var schema = new SchemaViewModel();
        // Default-Schema hat Ventilatoren → Sequenztext vorhanden.
        if (string.IsNullOrWhiteSpace(schema.FunktionsSequenzen))
            return; // kein Sequenztext in dieser Konfiguration — nichts zu prüfen

        Assert.Contains(schema.BuildReportFunctionBlocks(),
            b => b.SectionKey == FunktionsbeschriebChapterBuilder.SectionSequenzen);
    }

    [Fact]
    public void BuildFunktionsbeschriebText_NummeriertKapitel()
    {
        var schema = new SchemaViewModel();
        schema.AddManualTextBlock("Eigenes", "Inhalt");

        var text = schema.BuildFunktionsbeschriebText();

        Assert.StartsWith("1. ", text);
        Assert.Contains("Eigenes", text);
    }
}

/// <summary>Fragen zum Projekt: Prompt-Aufbau und Kapitel-Übernahme der Antwort.</summary>
public class ProjektFragenTests
{
    [Fact]
    public void BuildProjectQuestionPrompt_EnthaeltFrageProjektdatenUndDokument()
    {
        var schema = new SchemaViewModel();
        var options = new FunctionalDescriptionOptions
        {
            Anlagenbezeichnung = "Monoblock Büro",
            Anlagennummer = "L01",
        };
        var chapters = new List<FunctionTextBlock>
        {
            new() { SectionKey = "Fan", Heading = "Ventilatoren", Content = "Drehzahlgeregelt." },
        };

        var prompt = AiDescriptionService.BuildProjectQuestionPrompt(
            schema, options, chapters, "Weshalb braucht diese Anlage einen Frostschutz?");

        Assert.Contains("Weshalb braucht diese Anlage einen Frostschutz?", prompt);
        Assert.Contains("## Anlagedaten", prompt);
        Assert.Contains("L01", prompt);
        Assert.Contains("## Funktionsbeschrieb (aktueller Stand)", prompt);
        Assert.Contains("### Ventilatoren", prompt);
        Assert.Contains("Drehzahlgeregelt.", prompt);
    }

    [Fact]
    public void BuildProjectQuestionPrompt_OhneKapitel_LaesstDokumentAbschnittWeg()
    {
        var prompt = AiDescriptionService.BuildProjectQuestionPrompt(
            new SchemaViewModel(), new FunctionalDescriptionOptions(),
            new List<FunctionTextBlock>(), "Frage?");

        Assert.DoesNotContain("## Funktionsbeschrieb (aktueller Stand)", prompt);
    }

    [Fact]
    public void AdoptProjectAnswerAsChapter_LegtManuellesKapitelMitFrageAlsTitelAn()
    {
        var schema = new SchemaViewModel();
        var vm = new FunctionalDescriptionViewModel { Schema = schema };
        vm.ProjectQuestion = "Weshalb braucht diese Anlage einen Frostschutz?";
        vm.ProjectAnswer = "Weil das WRG-Register bei Aussenluft unter 0 °C einfrieren kann.";

        vm.AdoptProjectAnswerAsChapterCommand.Execute(null);

        var block = Assert.Single(schema.ManualTextBlocks);
        Assert.Equal("Weshalb braucht diese Anlage einen Frostschutz", block.Heading);
        Assert.Contains("einfrieren", block.Content);
    }

    [Fact]
    public void AdoptProjectAnswerAsChapter_OhneAntwort_LegtKeinKapitelAn()
    {
        var schema = new SchemaViewModel();
        var vm = new FunctionalDescriptionViewModel { Schema = schema };
        vm.ProjectQuestion = "Frage?";

        vm.AdoptProjectAnswerAsChapterCommand.Execute(null);

        Assert.Empty(schema.ManualTextBlocks);
    }
}

/// <summary>Parsing der kapitelweisen KI-Antwort.</summary>
public class AiChapterResponseParsingTests
{
    [Fact]
    public void ParseChapterResponse_ZerlegtMarkierteKapitel()
    {
        var response = """
            @@KAPITEL:Fan@@
            Die Ventilatoren werden drehzahlgeregelt betrieben.

            @@KAPITEL:Safety.Frost@@
            Der Frostschutz überwacht die Register-Austrittstemperatur.
            """;

        var chapters = AiDescriptionService.ParseChapterResponse(response);

        Assert.Equal(2, chapters.Count);
        Assert.Contains("drehzahlgeregelt", chapters["Fan"]);
        Assert.Contains("Frostschutz", chapters["Safety.Frost"]);
    }

    [Fact]
    public void ParseChapterResponse_OhneMarker_LiefertLeereMap()
    {
        var chapters = AiDescriptionService.ParseChapterResponse("Nur Fliesstext ohne Struktur.");
        Assert.Empty(chapters);
    }

    [Fact]
    public void ParseChapterResponse_IgnoriertLeereKapitel()
    {
        var response = "@@KAPITEL:Fan@@\n\n@@KAPITEL:Heating@@\nText.";
        var chapters = AiDescriptionService.ParseChapterResponse(response);

        Assert.Single(chapters);
        Assert.True(chapters.ContainsKey("Heating"));
    }
}
