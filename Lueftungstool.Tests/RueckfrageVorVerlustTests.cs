using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Services;
using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Tests;

/// <summary>
/// Was sich nicht rückgängig machen lässt, geschieht erst nach einer Rückfrage: eine Anlage
/// entfernen und die Apparate des Schemas durch eine Vorlage ersetzen.
/// </summary>
public class RueckfrageVorVerlustTests
{
    [Fact]
    public void AnlageEntfernen_NurNachJa()
    {
        var vm = new SystemSizingViewModel(new RoomsViewModel());
        var anlage = new AnlageViewModel { Name = "Turnhalle" };
        vm.Anlagen.Add(anlage);
        vm.SelectedAnlage = anlage;
        var frage = "";
        var antwort = false;
        vm.Rueckfrage = (text, _) => { frage = text; return antwort; };

        vm.RemoveSelectedAnlageCommand.Execute(null);
        Assert.Contains(anlage, vm.Anlagen);
        Assert.Same(anlage, vm.SelectedAnlage);
        Assert.Contains("«Turnhalle»", frage);

        antwort = true;
        vm.RemoveSelectedAnlageCommand.Execute(null);
        Assert.DoesNotContain(anlage, vm.Anlagen);
    }

    [Fact]
    public void Vorlage_FragtNurWennApparateVerlorenGehen()
    {
        var schema = new SchemaViewModel();
        Assert.Null(schema.RueckfrageVorVorlage("Basic"));

        schema.AddZulCommand.Execute(null);
        var frage = schema.RueckfrageVorVorlage("Basic");
        Assert.Contains("«Basic»", frage);
        Assert.Contains("1 Apparat wird", frage);

        schema.AddZulCommand.Execute(null);
        Assert.Contains("2 Apparate werden", schema.RueckfrageVorVorlage("Basic"));
    }
}
