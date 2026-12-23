using Lueftungstool.Wpf.Factories;
using Lueftungstool.Wpf.ViewModels;
using Lueftungstool.Wpf.ViewModels.Reporting;
using System;
using System.IO;
using System.Linq;

namespace Lueftungstool.Tests;

/// <summary>
/// Tests for the multi-Anlage batch output logic introduced to support
/// combined and separate PDF generation across multiple ventilation systems.
/// <para>
/// Covers: Anlage selection wrapper VM, output mode enum, batch result record,
/// filename sanitization, and the independence of per-Anlage report contexts
/// produced during a batch run.
/// </para>
/// </summary>
public class ReportBuilderMultiAnlageTests
{
    // ── Helpers ───────────────────────────────────────────────────────────────

    private static AnlageContentVm MakeAnlage(string name = "Anlage 1")
    {
        var anlage = new AnlageViewModel { Name = name };
        var rooms = new RoomsViewModel();
        var factory = new AnlageModuleFactory(new AnlagenInfoViewModel());
        var (fd, maint, ibn) = factory.CreateModules();
        return new AnlageContentVm(
            anlage,
            new SystemSizingViewModel(rooms),
            new TemperaturenViewModel(),
            fd, maint, ibn);
    }

    // ── ReportAnlageSelectionVm ───────────────────────────────────────────────

    [Fact]
    public void ReportAnlageSelectionVm_AnlageName_MirrorsAnlageTitle()
    {
        var anlage = MakeAnlage("Meine Anlage");

        var selVm = new ReportAnlageSelectionVm(anlage);

        Assert.Equal("Meine Anlage", selVm.AnlageName);
    }

    [Fact]
    public void ReportAnlageSelectionVm_AnlageVm_IsTheWrappedInstance()
    {
        var anlage = MakeAnlage("Anlage A");

        var selVm = new ReportAnlageSelectionVm(anlage);

        Assert.Same(anlage, selVm.AnlageVm);
    }

    [Fact]
    public void ReportAnlageSelectionVm_DefaultIsSelected_IsFalseWhenNotSpecified()
    {
        var anlage = MakeAnlage();

        var selVm = new ReportAnlageSelectionVm(anlage);

        Assert.False(selVm.IsSelected);
    }

    [Fact]
    public void ReportAnlageSelectionVm_DefaultIsSelected_IsTrueWhenPassedTrue()
    {
        var anlage = MakeAnlage();

        var selVm = new ReportAnlageSelectionVm(anlage, selected: true);

        Assert.True(selVm.IsSelected);
    }

    [Fact]
    public void ReportAnlageSelectionVm_IsSelected_CanBeToggledAfterConstruction()
    {
        var anlage = MakeAnlage();
        var selVm = new ReportAnlageSelectionVm(anlage, selected: false);

        selVm.IsSelected = true;
        Assert.True(selVm.IsSelected);

        selVm.IsSelected = false;
        Assert.False(selVm.IsSelected);
    }

    [Fact]
    public void ReportAnlageSelectionVm_TwoWrappersForSameAnlage_AreIndependent()
    {
        var anlage = MakeAnlage("Anlage EG");
        var selVm1 = new ReportAnlageSelectionVm(anlage, selected: false);
        var selVm2 = new ReportAnlageSelectionVm(anlage, selected: true);

        Assert.False(selVm1.IsSelected);
        Assert.True(selVm2.IsSelected);
    }

    // ── ReportOutputMode ──────────────────────────────────────────────────────

    [Fact]
    public void ReportOutputMode_HasThreeExpectedValues()
    {
        var values = Enum.GetValues<ReportOutputMode>();

        Assert.Equal(3, values.Length);
    }

    [Fact]
    public void ReportOutputMode_CurrentAnlageOnly_IsTheDefaultValue()
    {
        // The default(enum) should be the zero-valued member.
        var mode = default(ReportOutputMode);

        Assert.Equal(ReportOutputMode.CurrentAnlageOnly, mode);
    }

    [Fact]
    public void ReportOutputMode_ContainsSelectedAnlagenCombinedPdf()
    {
        var values = Enum.GetValues<ReportOutputMode>();

        Assert.Contains(ReportOutputMode.SelectedAnlagenCombinedPdf, values);
    }

    [Fact]
    public void ReportOutputMode_ContainsSelectedAnlagenSeparatePdfs()
    {
        var values = Enum.GetValues<ReportOutputMode>();

        Assert.Contains(ReportOutputMode.SelectedAnlagenSeparatePdfs, values);
    }

    // ── ReportBatchResult ─────────────────────────────────────────────────────

    [Fact]
    public void ReportBatchResult_SuccessfulResult_HasCorrectProperties()
    {
        var result = new ReportBatchResult(
            AnlageName: "Anlage 1",
            Success: true,
            OutputPath: "/out/anlage1.pdf",
            ErrorMessage: null);

        Assert.Equal("Anlage 1", result.AnlageName);
        Assert.True(result.Success);
        Assert.Equal("/out/anlage1.pdf", result.OutputPath);
        Assert.Null(result.ErrorMessage);
    }

    [Fact]
    public void ReportBatchResult_FailedResult_HasErrorMessageAndNullOutputPath()
    {
        var result = new ReportBatchResult(
            AnlageName: "Anlage 2",
            Success: false,
            OutputPath: null,
            ErrorMessage: "Datei gesperrt");

        Assert.Equal("Anlage 2", result.AnlageName);
        Assert.False(result.Success);
        Assert.Null(result.OutputPath);
        Assert.Equal("Datei gesperrt", result.ErrorMessage);
    }

    [Fact]
    public void ReportBatchResult_EqualityByValue()
    {
        var r1 = new ReportBatchResult("A1", true, "/a1.pdf", null);
        var r2 = new ReportBatchResult("A1", true, "/a1.pdf", null);

        Assert.Equal(r1, r2);
    }

    // ── Multiple Anlage report contexts are independent ───────────────────────

    [Fact]
    public void MultipleAnlagen_EachContext_HasDistinctAnlageName()
    {
        var anlagen = new[]
        {
            MakeAnlage("Anlage EG"),
            MakeAnlage("Anlage OG"),
            MakeAnlage("Anlage DG"),
        };
        var projectInfo = new AnlagenInfoViewModel { ProjektName = "Verwaltungsgebäude" };

        var contexts = anlagen
            .Select(a => ReportContextFactory.CreateForAnlage(a, projectInfo, new RoomsViewModel()))
            .ToList();

        Assert.Equal(new[] { "Anlage EG", "Anlage OG", "Anlage DG" },
                     contexts.Select(c => c.AnlageName));
    }

    [Fact]
    public void MultipleAnlagen_AllContexts_ShareTheSameProjectTitle()
    {
        var anlagen = new[] { MakeAnlage("Anlage 1"), MakeAnlage("Anlage 2") };
        var projectInfo = new AnlagenInfoViewModel { ProjektName = "Mehranlagen-Projekt" };

        var contexts = anlagen
            .Select(a => ReportContextFactory.CreateForAnlage(a, projectInfo, new RoomsViewModel()))
            .ToList();

        Assert.All(contexts, c => Assert.Equal("Mehranlagen-Projekt", c.ProjectTitle));
    }

    // ── Filename sanitization (mirrors logic in ReportBuilderViewModel) ────────

    [Theory]
    [InlineData("Anlage EG",    "Anlage EG")]      // no invalid chars → unchanged
    [InlineData("Anlage/OG",    "Anlage_OG")]      // forward slash → underscore
    [InlineData("Anlage: Nord", "Anlage_ Nord")]   // colon → underscore
    [InlineData("Anlage? 1",    "Anlage_ 1")]      // question mark → underscore
    [InlineData("Anlage\"EG",   "Anlage_EG")]      // double-quote → underscore
    public void SanitizeFileName_ReplacesInvalidFileNameChars(string input, string expected)
    {
        var sanitized = input;
        foreach (var c in Path.GetInvalidFileNameChars())
            sanitized = sanitized.Replace(c, '_');

        Assert.Equal(expected, sanitized);
    }

    // ── Separate-PDF filename pattern (mirrors logic in ReportBuilderViewModel) ─

    [Fact]
    public void SeparatePdfFileName_SingleAnlage_UsesBaseNameWithoutAnlageSuffix()
    {
        const string fileNameBase = "v-calc_Bericht";
        const int anlageCount = 1;

        var anlageName = "Anlage EG";
        var safeName = SanitizeName(anlageName);

        var fileName = anlageCount == 1
            ? $"{fileNameBase}.pdf"
            : $"{fileNameBase}_{safeName}.pdf";

        Assert.Equal("v-calc_Bericht.pdf", fileName);
    }

    [Fact]
    public void SeparatePdfFileName_MultipleAnlagen_AppendsSafeAnlageName()
    {
        const string fileNameBase = "v-calc_Bericht";
        const int anlageCount = 3;

        var anlageName = "Anlage: OG";
        var safeName = SanitizeName(anlageName);

        var fileName = anlageCount == 1
            ? $"{fileNameBase}.pdf"
            : $"{fileNameBase}_{safeName}.pdf";

        Assert.Equal("v-calc_Bericht_Anlage_ OG.pdf", fileName);
    }

    [Fact]
    public void SeparatePdfFileName_AnlageNameWithNoInvalidChars_AppendedVerbatim()
    {
        const string fileNameBase = "Bericht";
        const int anlageCount = 2;

        var anlageName = "Anlage OG";
        var safeName = SanitizeName(anlageName);

        var fileName = anlageCount == 1
            ? $"{fileNameBase}.pdf"
            : $"{fileNameBase}_{safeName}.pdf";

        Assert.Equal("Bericht_Anlage OG.pdf", fileName);
    }

    // ── Anlage selection: select-all / clear-all behaviour ────────────────────

    [Fact]
    public void AnlageSelections_SelectAll_AllItemsBecomeSelected()
    {
        var selVms = new[]
        {
            new ReportAnlageSelectionVm(MakeAnlage("A1"), selected: false),
            new ReportAnlageSelectionVm(MakeAnlage("A2"), selected: false),
            new ReportAnlageSelectionVm(MakeAnlage("A3"), selected: true),
        };

        foreach (var s in selVms)
            s.IsSelected = true;

        Assert.All(selVms, s => Assert.True(s.IsSelected));
    }

    [Fact]
    public void AnlageSelections_ClearAll_AllItemsBecomeDeselected()
    {
        var selVms = new[]
        {
            new ReportAnlageSelectionVm(MakeAnlage("A1"), selected: true),
            new ReportAnlageSelectionVm(MakeAnlage("A2"), selected: true),
        };

        foreach (var s in selVms)
            s.IsSelected = false;

        Assert.All(selVms, s => Assert.False(s.IsSelected));
    }

    [Fact]
    public void AnlageSelections_FilterSelected_ReturnsOnlySelectedItems()
    {
        var selVms = new[]
        {
            new ReportAnlageSelectionVm(MakeAnlage("A1"), selected: true),
            new ReportAnlageSelectionVm(MakeAnlage("A2"), selected: false),
            new ReportAnlageSelectionVm(MakeAnlage("A3"), selected: true),
        };

        var selected = selVms.Where(s => s.IsSelected).ToList();

        Assert.Equal(2, selected.Count);
        Assert.Equal("A1", selected[0].AnlageName);
        Assert.Equal("A3", selected[1].AnlageName);
    }

    // ── Private helper: mirrors SanitizeFileName in ReportBuilderViewModel ────

    private static string SanitizeName(string name)
    {
        foreach (var c in Path.GetInvalidFileNameChars())
            name = name.Replace(c, '_');
        return name;
    }
}
