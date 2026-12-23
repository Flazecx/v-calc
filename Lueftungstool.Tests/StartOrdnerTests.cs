using Lueftungstool.Wpf.Services;

namespace Lueftungstool.Tests;

/// <summary>
/// Die Standardverzeichnisse aus den Einstellungen sind der Startordner der Dateidialoge –
/// aber nur, solange das Projekt noch keinen eigenen Ort hat.
/// </summary>
public class StartOrdnerTests
{
    private static bool Vorhanden(string ordner) => true;
    private static bool Fehlt(string ordner) => false;

    [Fact]
    public void ProjektOhneOrt_StandardordnerIstStartordner()
    {
        Assert.Equal(@"D:\Projekte", StartOrdner.Waehle(null, @"D:\Projekte", Vorhanden));
        Assert.Equal(@"D:\Projekte", StartOrdner.Waehle("  ", @"  D:\Projekte ", Vorhanden));
    }

    /// <summary>Ein gespeichertes Projekt lenkt seine Dateien nicht in einen fremden Ordner.</summary>
    [Fact]
    public void ProjektMitOrt_WindowsEntscheidet()
    {
        Assert.Null(StartOrdner.Waehle(@"C:\Arbeit\Halle.vcalc", @"D:\Projekte", Vorhanden));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void KeinStandardordnerHinterlegt_WindowsEntscheidet(string? standardOrdner)
    {
        Assert.Null(StartOrdner.Waehle(null, standardOrdner, Vorhanden));
    }

    /// <summary>Ein Ordner, den es nicht mehr gibt (Netzlaufwerk getrennt), darf den Dialog nicht stören.</summary>
    [Fact]
    public void StandardordnerFehlt_WindowsEntscheidet()
    {
        Assert.Null(StartOrdner.Waehle(null, @"Z:\weg", Fehlt));
    }
}
