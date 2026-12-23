using Lueftungstool.Wpf.ViewModels;
using Xunit;

namespace Lueftungstool.Tests;

/// <summary>Etappen-Gerüst des Schema-Tabs (Erzeugen · Bearbeiten · Darstellung · Export).</summary>
public class SchemaWorkspaceTests
{
    [Fact]
    public void SelectedSchemaStage_Default_IstErzeugen()
    {
        var schema = new AnlageViewModel().Schema;
        Assert.Equal(0, schema.SelectedSchemaStage); // 0 = Erzeugen
    }

    [Fact]
    public void SelectedSchemaStage_LaesstSichSetzen()
    {
        var schema = new AnlageViewModel().Schema;
        schema.SelectedSchemaStage = 2; // Darstellung
        Assert.Equal(2, schema.SelectedSchemaStage);
    }

    [Fact]
    public void ResetForNewProject_SetztEtappeAufErzeugenZurueck()
    {
        var schema = new AnlageViewModel().Schema;
        schema.SelectedSchemaStage = 3; // Export

        schema.ResetForNewProject();

        Assert.Equal(0, schema.SelectedSchemaStage);
    }
}
