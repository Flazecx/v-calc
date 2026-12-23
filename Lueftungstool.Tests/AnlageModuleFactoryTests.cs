using Lueftungstool.Wpf.Factories;
using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Tests;

/// <summary>
/// Unit tests for <see cref="AnlageModuleFactory"/>.
/// Verifies that the factory creates fresh, independent document module ViewModels
/// for each call and correctly injects the shared project-level info into every module.
/// </summary>
public class AnlageModuleFactoryTests
{
    // ── CreateModules: returns valid, non-null modules ─────────────────────────

    [Fact]
    public void CreateModules_ReturnsNonNullFunctionalDescription()
    {
        var factory = new AnlageModuleFactory(new AnlagenInfoViewModel());

        var (fd, _, _) = factory.CreateModules();

        Assert.NotNull(fd);
    }

    [Fact]
    public void CreateModules_ReturnsNonNullMaintenanceDocument()
    {
        var factory = new AnlageModuleFactory(new AnlagenInfoViewModel());

        var (_, maint, _) = factory.CreateModules();

        Assert.NotNull(maint);
    }

    [Fact]
    public void CreateModules_ReturnsNonNullInbetriebnahme()
    {
        var factory = new AnlageModuleFactory(new AnlagenInfoViewModel());

        var (_, _, ibn) = factory.CreateModules();

        Assert.NotNull(ibn);
    }

    // ── ProjectInfo injection ──────────────────────────────────────────────────

    [Fact]
    public void CreateModules_FunctionalDescription_HasProjectInfoSet()
    {
        var info = new AnlagenInfoViewModel { ProjektName = "Testprojekt" };
        var factory = new AnlageModuleFactory(info);

        var (fd, _, _) = factory.CreateModules();

        Assert.Same(info, fd.ProjectInfo);
    }

    [Fact]
    public void CreateModules_MaintenanceDocument_HasProjectInfoSet()
    {
        var info = new AnlagenInfoViewModel { ProjektName = "Testprojekt" };
        var factory = new AnlageModuleFactory(info);

        var (_, maint, _) = factory.CreateModules();

        Assert.Same(info, maint.ProjectInfo);
    }

    [Fact]
    public void CreateModules_Inbetriebnahme_HasProjectInfoSet()
    {
        var info = new AnlagenInfoViewModel { ProjektName = "Testprojekt" };
        var factory = new AnlageModuleFactory(info);

        var (_, _, ibn) = factory.CreateModules();

        Assert.Same(info, ibn.ProjectInfo);
    }

    // ── Instance uniqueness: each call returns a fresh, distinct set ──────────

    [Fact]
    public void CreateModules_SecondCall_ReturnsFreshFunctionalDescriptionInstance()
    {
        var factory = new AnlageModuleFactory(new AnlagenInfoViewModel());

        var (fd1, _, _) = factory.CreateModules();
        var (fd2, _, _) = factory.CreateModules();

        Assert.NotSame(fd1, fd2);
    }

    [Fact]
    public void CreateModules_SecondCall_ReturnsFreshMaintenanceDocumentInstance()
    {
        var factory = new AnlageModuleFactory(new AnlagenInfoViewModel());

        var (_, maint1, _) = factory.CreateModules();
        var (_, maint2, _) = factory.CreateModules();

        Assert.NotSame(maint1, maint2);
    }

    [Fact]
    public void CreateModules_SecondCall_ReturnsFreshInbetriebnahmeInstance()
    {
        var factory = new AnlageModuleFactory(new AnlagenInfoViewModel());

        var (_, _, ibn1) = factory.CreateModules();
        var (_, _, ibn2) = factory.CreateModules();

        Assert.NotSame(ibn1, ibn2);
    }

    // ── No shared mutable state between module sets ────────────────────────────

    [Fact]
    public void CreateModules_MutatingInbetriebnahmeInFirstSet_DoesNotAffectSecondSet()
    {
        var factory = new AnlageModuleFactory(new AnlagenInfoViewModel());
        var (_, _, ibn1) = factory.CreateModules();
        var (_, _, ibn2) = factory.CreateModules();

        ibn1.Pruefer = "Max Muster";

        Assert.NotEqual("Max Muster", ibn2.Pruefer);
    }

    [Fact]
    public void CreateModules_AddingMesspunktToFirstSet_DoesNotAffectSecondSet()
    {
        var factory = new AnlageModuleFactory(new AnlagenInfoViewModel());
        var (_, _, ibn1) = factory.CreateModules();
        var (_, _, ibn2) = factory.CreateModules();

        ibn1.AddMesspunktCommand.Execute(null);

        Assert.Single(ibn1.Messpunkte);
        Assert.Empty(ibn2.Messpunkte);
    }

    [Fact]
    public void CreateModules_MutatingMaintenanceDocumentInFirstSet_DoesNotAffectSecondSet()
    {
        var factory = new AnlageModuleFactory(new AnlagenInfoViewModel());
        var (_, maint1, _) = factory.CreateModules();
        var (_, maint2, _) = factory.CreateModules();

        maint1.WartungsIntervall = "Monatlich";

        Assert.NotEqual("Monatlich", maint2.WartungsIntervall);
    }

    // ── Factory is stateless: ProjectInfo is always the injected instance ─────

    [Fact]
    public void TwoFactories_WithDifferentProjectInfos_EachModuleHasItsOwnProjectInfo()
    {
        var info1 = new AnlagenInfoViewModel { ProjektName = "Projekt A" };
        var info2 = new AnlagenInfoViewModel { ProjektName = "Projekt B" };
        var factory1 = new AnlageModuleFactory(info1);
        var factory2 = new AnlageModuleFactory(info2);

        var (fd1, _, _) = factory1.CreateModules();
        var (fd2, _, _) = factory2.CreateModules();

        Assert.Same(info1, fd1.ProjectInfo);
        Assert.Same(info2, fd2.ProjectInfo);
        Assert.NotSame(fd1.ProjectInfo, fd2.ProjectInfo);
    }

    [Fact]
    public void CreateModules_AllModulesInSet_ShareTheSameProjectInfoReference()
    {
        var info = new AnlagenInfoViewModel { ProjektName = "Gemeinsames Projekt" };
        var factory = new AnlageModuleFactory(info);

        var (fd, maint, ibn) = factory.CreateModules();

        Assert.Same(info, fd.ProjectInfo);
        Assert.Same(info, maint.ProjectInfo);
        Assert.Same(info, ibn.ProjectInfo);
    }
}
