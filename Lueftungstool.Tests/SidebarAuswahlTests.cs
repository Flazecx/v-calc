using System.Linq;
using Lueftungstool.Wpf.Factories;
using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Tests;

/// <summary>
/// Die Markierung in der Seitenleiste folgt dem gewählten Bereich, egal ob der Wechsel
/// per Klick in der Seitenleiste oder über <see cref="AnlageContentVm.SelectedSubTab"/> kommt.
/// </summary>
public class SidebarAuswahlTests
{
    private static AnlageContentVm MakeVm()
    {
        var factory = new AnlageModuleFactory(new AnlagenInfoViewModel());
        var (fd, maint, ibn) = factory.CreateModules();
        return new AnlageContentVm(
            new AnlageViewModel(),
            new SystemSizingViewModel(new RoomsViewModel()),
            new TemperaturenViewModel(),
            fd,
            maint,
            ibn);
    }

    private static int[] Markiert(AnlageContentVm vm)
        => vm.SidebarGroups.SelectMany(g => g.Items).Where(i => i.IsSelected).Select(i => i.SubTabIndex).ToArray();

    [Fact]
    public void WechselUeberSelectedSubTab_FuehrtMarkierungNach()
    {
        var vm = MakeVm();
        Assert.Equal(new[] { 0 }, Markiert(vm));

        vm.SelectedSubTab = 2;

        Assert.Equal(new[] { 2 }, Markiert(vm));
        Assert.Equal(2, vm.SelectedSidebarItem?.SubTabIndex);
    }

    [Fact]
    public void KlickInDerSeitenleiste_SetztBereichUndMarkierung()
    {
        var vm = MakeVm();
        var ziel = vm.SidebarGroups.SelectMany(g => g.Items).First(i => i.SubTabIndex == 6);

        vm.SelectedSidebarItem = ziel;

        Assert.Equal(6, vm.SelectedSubTab);
        Assert.Equal(new[] { 6 }, Markiert(vm));
    }
}
