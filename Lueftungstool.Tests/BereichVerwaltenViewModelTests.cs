using Lueftungstool.Wpf.ViewModels;
using System.Linq;
using Xunit;

namespace Lueftungstool.Tests;

/// <summary>Tests für das ViewModel des Dialogs „Bereiche verwalten…".</summary>
public class BereichVerwaltenViewModelTests
{
    [Fact]
    public void Konstruktor_UebernimmtVorhandeneSortiertUndDedupliziert()
    {
        var vm = new BereichVerwaltenViewModel(new[] { "B", "a", "B" });

        Assert.Equal(new[] { "a", "B" }, vm.Items.Select(i => i.Name).ToArray());
        Assert.All(vm.Items, i => Assert.NotNull(i.Original));
    }

    [Fact]
    public void Add_FuegtNeuenBereichHinzu_OhneRenameOderRemoved()
    {
        var vm = new BereichVerwaltenViewModel(new[] { "A" });
        vm.NewName = "C";
        vm.AddCommand.Execute(null);

        Assert.Contains("C", vm.FinalList);
        Assert.Empty(vm.Renames);
        Assert.Empty(vm.Removed);
        Assert.Equal("", vm.NewName);
    }

    [Fact]
    public void Add_DoppelterName_WirdNurAusgewaehlt()
    {
        var vm = new BereichVerwaltenViewModel(new[] { "A" });
        vm.NewName = "a";   // case-insensitive bereits vorhanden
        vm.AddCommand.Execute(null);

        Assert.Single(vm.Items);
        Assert.Equal("A", vm.SelectedItem!.Name);
    }

    [Fact]
    public void Rename_LiefertRenameMap()
    {
        var vm = new BereichVerwaltenViewModel(new[] { "Alt", "Bleibt" });
        vm.Items.Single(i => i.Original == "Alt").Name = "Neu";

        Assert.True(vm.Validate(out _));
        Assert.Equal("Neu", vm.Renames["Alt"]);
        Assert.Empty(vm.Removed);
        Assert.Contains("Neu", vm.FinalList);
        Assert.Contains("Bleibt", vm.FinalList);
    }

    [Fact]
    public void Remove_LiefertRemovedListe()
    {
        var vm = new BereichVerwaltenViewModel(new[] { "A", "B" });
        vm.SelectedItem = vm.Items.Single(i => i.Original == "A");
        vm.RemoveCommand.Execute(null);

        Assert.True(vm.Validate(out _));
        Assert.Contains("A", vm.Removed);
        Assert.DoesNotContain("A", vm.FinalList);
    }

    [Fact]
    public void Validate_ErkenntLeerenNamen()
    {
        var vm = new BereichVerwaltenViewModel(new[] { "A" });
        vm.Items[0].Name = "   ";

        Assert.False(vm.Validate(out var err));
        Assert.NotNull(err);
    }

    [Fact]
    public void Validate_ErkenntDuplikat()
    {
        var vm = new BereichVerwaltenViewModel(new[] { "A", "B" });
        vm.Items.Single(i => i.Original == "B").Name = "a";   // kollidiert mit A

        Assert.False(vm.Validate(out var err));
        Assert.NotNull(err);
    }
}
