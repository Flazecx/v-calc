using System.IO;
using System.Text.RegularExpressions;
using Lueftungstool.Wpf.Config;
using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Tests;

/// <summary>
/// Ein Farbsatz für die vier Luftarten. Die Webansichten können <see cref="LuftartFarben"/> nicht
/// lesen und tragen die Werte selbst – hier fällt auf, wenn sie auseinanderlaufen.
/// </summary>
public class LuftartFarbenTests
{
    private static string Webseite(string name)
    {
        var ordner = AppContext.BaseDirectory;
        while (ordner is not null && !File.Exists(Path.Combine(ordner, "Lueftungstool.slnx")))
            ordner = Path.GetDirectoryName(ordner);
        Assert.NotNull(ordner);

        return File.ReadAllText(Path.Combine(
            ordner, "Lueftungstool", "Lueftungstool.Wpf", "Assets", "Web", name));
    }

    [Theory]
    [InlineData(Medium.Aussenluft)]
    [InlineData(Medium.Zuluft)]
    [InlineData(Medium.Abluft)]
    [InlineData(Medium.Fortluft)]
    public void HxDiagramm_VerwendetDieselbenFarben(Medium medium)
    {
        var treffer = Regex.Match(Webseite("hx-diagram.html"), $@"{medium}:\s*'(#[0-9A-Fa-f]{{6}})'");

        Assert.True(treffer.Success, $"Keine Farbe für {medium} gefunden.");
        Assert.Equal(LuftartFarben.Hex(medium), treffer.Groups[1].Value, ignoreCase: true);
        Assert.Equal(LuftartFarben.Hex(medium), HxLinkColors.ForMedium(medium));
    }

    [Theory]
    [InlineData("COLOR_ZUL", Medium.Zuluft)]
    [InlineData("COLOR_ABL", Medium.Abluft)]
    public void Leitungsnetz3D_VerwendetDieselbenFarben(string name, Medium medium)
    {
        var treffer = Regex.Match(Webseite("leitungsnetz-3d.html"), $@"{name}\s*=\s*0x([0-9A-Fa-f]{{6}})");

        Assert.True(treffer.Success, $"{name} nicht gefunden.");
        Assert.Equal(LuftartFarben.Hex(medium), "#" + treffer.Groups[1].Value, ignoreCase: true);
    }
}
