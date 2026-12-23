using Lueftungstool.Wpf.Services;
using System.IO;

namespace Lueftungstool.Tests;

public class AutosaveServiceTests
{
    [Fact]
    public void AtomicWrite_CreatesTargetFile()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"autosave_test_{Guid.NewGuid():N}");
        var target = Path.Combine(dir, "autosave.json");
        const string json = """{"test":true}""";

        try
        {
            AutosaveService.AtomicWrite(dir, target, json);

            Assert.True(File.Exists(target));
            Assert.Equal(json, File.ReadAllText(target, System.Text.Encoding.UTF8));
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { }
        }
    }

    [Fact]
    public void AtomicWrite_NoTmpFileLeft_WhenSuccessful()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"autosave_test_{Guid.NewGuid():N}");
        var target = Path.Combine(dir, "autosave.json");
        const string json = """{"test":true}""";

        try
        {
            AutosaveService.AtomicWrite(dir, target, json);

            Assert.False(File.Exists(target + ".tmp"), "Temporary file must not remain after a successful atomic write.");
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { }
        }
    }

    [Fact]
    public void AtomicWrite_OverwritesExistingFile()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"autosave_test_{Guid.NewGuid():N}");
        var target = Path.Combine(dir, "autosave.json");

        try
        {
            AutosaveService.AtomicWrite(dir, target, """{"v":1}""");
            AutosaveService.AtomicWrite(dir, target, """{"v":2}""");

            Assert.Equal("""{"v":2}""", File.ReadAllText(target, System.Text.Encoding.UTF8));
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { }
        }
    }

    // ── Ende der Windows-Sitzung ──────────────────────────────────────────────

    [Fact]
    public void SichereJetzt_SchreibtSofort_AuchWennDieAutomatikAusgeschaltetIst()
    {
        var dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        try
        {
            using var dienst = new AutosaveService(
                System.Windows.Threading.Dispatcher.CurrentDispatcher, intervalMinutes: 0, dir);
            Assert.False(dienst.HasRecovery());

            Assert.True(dienst.SichereJetzt("""{"v":3}"""));

            Assert.True(dienst.HasRecovery());
            Assert.Equal("""{"v":3}""", File.ReadAllText(dienst.GetRecoveryPath()!));
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }

    /// <summary>Ohne Inhalt entsteht keine leere Sicherung – sie überschriebe eine brauchbare.</summary>
    [Fact]
    public void SichereJetzt_OhneInhalt_SchreibtNichts()
    {
        var dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        using var dienst = new AutosaveService(
            System.Windows.Threading.Dispatcher.CurrentDispatcher, intervalMinutes: 0, dir);

        Assert.False(dienst.SichereJetzt("  "));
        Assert.False(Directory.Exists(dir));
    }
}
