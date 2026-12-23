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
}
