using Lueftungstool.Wpf.Factories;
using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Tests;

/// <summary>
/// Verifies the per-Anlage isolation guarantee introduced by
/// <see cref="AnlageModuleFactory"/> and enforced by <see cref="AnlageContentVm"/>.
/// <para>
/// Each Anlage must own independent instances of its document ViewModels
/// (FunctionalDescription, MaintenanceDocument, Inbetriebnahme, FunctionAndControl)
/// so that switching between Anlagen never causes unintended state transfer.
/// </para>
/// </summary>
public class AnlageIsolationTests
{
    // ── Helpers ───────────────────────────────────────────────────────────────

    private static AnlageContentVm MakeVm(
        AnlageModuleFactory factory,
        AnlageViewModel? anlage = null)
    {
        anlage ??= new AnlageViewModel();
        var rooms = new RoomsViewModel();
        var (fd, maint, ibn) = factory.CreateModules();
        return new AnlageContentVm(
            anlage,
            new SystemSizingViewModel(rooms),
            new TemperaturenViewModel(),
            fd,
            maint,
            ibn);
    }

    // ── AnlageModuleFactory: fresh instances per call ─────────────────────────

    [Fact]
    public void AnlageModuleFactory_CreateModules_ReturnsDifferentFunctionalDescriptionInstances()
    {
        var factory = new AnlageModuleFactory(new AnlagenInfoViewModel());

        var (fd1, _, _) = factory.CreateModules();
        var (fd2, _, _) = factory.CreateModules();

        Assert.NotSame(fd1, fd2);
    }

    [Fact]
    public void AnlageModuleFactory_CreateModules_ReturnsDifferentMaintenanceDocumentInstances()
    {
        var factory = new AnlageModuleFactory(new AnlagenInfoViewModel());

        var (_, maint1, _) = factory.CreateModules();
        var (_, maint2, _) = factory.CreateModules();

        Assert.NotSame(maint1, maint2);
    }

    [Fact]
    public void AnlageModuleFactory_CreateModules_ReturnsDifferentInbetriebnahmeInstances()
    {
        var factory = new AnlageModuleFactory(new AnlagenInfoViewModel());

        var (_, _, ibn1) = factory.CreateModules();
        var (_, _, ibn2) = factory.CreateModules();

        Assert.NotSame(ibn1, ibn2);
    }

    [Fact]
    public void AnlageModuleFactory_CreateModules_SharesProjectInfoReference()
    {
        // ProjectInfo is shared (project-level, read-only) — this is intentional.
        var projectInfo = new AnlagenInfoViewModel();
        var factory = new AnlageModuleFactory(projectInfo);

        var (fd1, _, _) = factory.CreateModules();
        var (fd2, _, _) = factory.CreateModules();

        Assert.Same(fd1.ProjectInfo, fd2.ProjectInfo);
        Assert.Same(projectInfo, fd1.ProjectInfo);
    }

    // ── AnlageContentVm: per-Anlage ownership of document VMs ─────────────────

    [Fact]
    public void TwoAnlageContentVms_HaveDifferentFunctionalDescriptionInstances()
    {
        var factory = new AnlageModuleFactory(new AnlagenInfoViewModel());
        var vm1 = MakeVm(factory);
        var vm2 = MakeVm(factory);

        Assert.NotSame(vm1.FunctionalDescription, vm2.FunctionalDescription);
    }

    [Fact]
    public void TwoAnlageContentVms_HaveDifferentMaintenanceDocumentInstances()
    {
        var factory = new AnlageModuleFactory(new AnlagenInfoViewModel());
        var vm1 = MakeVm(factory);
        var vm2 = MakeVm(factory);

        Assert.NotSame(vm1.MaintenanceDocument, vm2.MaintenanceDocument);
    }

    [Fact]
    public void TwoAnlageContentVms_HaveDifferentInbetriebnahmeInstances()
    {
        var factory = new AnlageModuleFactory(new AnlagenInfoViewModel());
        var vm1 = MakeVm(factory);
        var vm2 = MakeVm(factory);

        Assert.NotSame(vm1.Inbetriebnahme, vm2.Inbetriebnahme);
    }

    [Fact]
    public void TwoAnlageContentVms_HaveDifferentFunctionAndControlInstances()
    {
        var factory = new AnlageModuleFactory(new AnlagenInfoViewModel());
        var vm1 = MakeVm(factory);
        var vm2 = MakeVm(factory);

        Assert.NotSame(vm1.FunctionAndControl, vm2.FunctionAndControl);
    }

    [Fact]
    public void TwoAnlageContentVms_HaveDifferentPlantComponentRegistryInstances()
    {
        var factory = new AnlageModuleFactory(new AnlagenInfoViewModel());
        var vm1 = MakeVm(factory);
        var vm2 = MakeVm(factory);

        Assert.NotSame(vm1.PlantComponentRegistry, vm2.PlantComponentRegistry);
    }

    // ── State isolation: changes in one Anlage do not bleed into another ───────

    [Fact]
    public void ModifyingInbetriebnahmeInOneAnlage_DoesNotAffectAnother()
    {
        var factory = new AnlageModuleFactory(new AnlagenInfoViewModel());
        var vm1 = MakeVm(factory);
        var vm2 = MakeVm(factory);

        vm1.Inbetriebnahme.Pruefer = "Max Muster";

        Assert.NotEqual("Max Muster", vm2.Inbetriebnahme.Pruefer);
    }

    [Fact]
    public void AddingMesspunktInOneAnlage_DoesNotAffectAnotherAnlage()
    {
        var factory = new AnlageModuleFactory(new AnlagenInfoViewModel());
        var vm1 = MakeVm(factory);
        var vm2 = MakeVm(factory);

        vm1.Inbetriebnahme.AddMesspunktCommand.Execute(null);

        Assert.Single(vm1.Inbetriebnahme.Messpunkte);
        Assert.Empty(vm2.Inbetriebnahme.Messpunkte);
    }

    [Fact]
    public void FunctionAndControl_EachAnlage_PointsToItsOwnSchema()
    {
        var factory = new AnlageModuleFactory(new AnlagenInfoViewModel());
        var anlage1 = new AnlageViewModel();
        var anlage2 = new AnlageViewModel();

        var rooms = new RoomsViewModel();
        var sizing = new SystemSizingViewModel(rooms);
        var temps  = new TemperaturenViewModel();

        var (fd1, maint1, ibn1) = factory.CreateModules();
        var vm1 = new AnlageContentVm(anlage1, sizing, temps, fd1, maint1, ibn1);

        var (fd2, maint2, ibn2) = factory.CreateModules();
        var vm2 = new AnlageContentVm(anlage2, sizing, temps, fd2, maint2, ibn2);

        Assert.Same(anlage1.Schema, vm1.FunctionAndControl.Schema);
        Assert.Same(anlage2.Schema, vm2.FunctionAndControl.Schema);
        Assert.NotSame(vm1.FunctionAndControl.Schema, vm2.FunctionAndControl.Schema);
    }

    [Fact]
    public void FunctionAndControl_EachAnlage_PointsToItsOwnFunctionalDescription()
    {
        var factory = new AnlageModuleFactory(new AnlagenInfoViewModel());
        var vm1 = MakeVm(factory);
        var vm2 = MakeVm(factory);

        Assert.Same(vm1.FunctionalDescription, vm1.FunctionAndControl.FunctionalDescription);
        Assert.Same(vm2.FunctionalDescription, vm2.FunctionAndControl.FunctionalDescription);
        Assert.NotSame(vm1.FunctionAndControl.FunctionalDescription,
                       vm2.FunctionAndControl.FunctionalDescription);
    }

    // ── Shared project-level data remains shared ──────────────────────────────

    [Fact]
    public void TwoAnlageContentVms_ShareTheSameTemperaturenInstance()
    {
        var factory = new AnlageModuleFactory(new AnlagenInfoViewModel());
        var rooms   = new RoomsViewModel();
        var sizing  = new SystemSizingViewModel(rooms);
        var temps   = new TemperaturenViewModel();

        var (fd1, maint1, ibn1) = factory.CreateModules();
        var vm1 = new AnlageContentVm(new AnlageViewModel(), sizing, temps, fd1, maint1, ibn1);

        var (fd2, maint2, ibn2) = factory.CreateModules();
        var vm2 = new AnlageContentVm(new AnlageViewModel(), sizing, temps, fd2, maint2, ibn2);

        Assert.Same(vm1.Temperaturen, vm2.Temperaturen);
    }

    [Fact]
    public void TwoAnlageContentVms_ShareTheSameAnlagenauslegungInstance()
    {
        var factory = new AnlageModuleFactory(new AnlagenInfoViewModel());
        var rooms   = new RoomsViewModel();
        var sizing  = new SystemSizingViewModel(rooms);
        var temps   = new TemperaturenViewModel();

        var (fd1, maint1, ibn1) = factory.CreateModules();
        var vm1 = new AnlageContentVm(new AnlageViewModel(), sizing, temps, fd1, maint1, ibn1);

        var (fd2, maint2, ibn2) = factory.CreateModules();
        var vm2 = new AnlageContentVm(new AnlageViewModel(), sizing, temps, fd2, maint2, ibn2);

        Assert.Same(vm1.Anlagenauslegung, vm2.Anlagenauslegung);
    }
}
