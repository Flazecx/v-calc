using System;
using System.IO;
using System.Linq;
using Lueftungstool.Wpf.Services;

namespace Lueftungstool.Tests.Services;

/// <summary>
/// Tests für <see cref="CrashDumpWriter"/> — Report-Inhalt und Retention.
/// Das eigentliche MiniDumpWriteDump (dbghelp.dll) ist bewusst ungetestet:
/// es würde einen Dump des Testhosts schreiben (umgebungsabhängig, gross).
/// </summary>
public sealed class CrashDumpWriterTests : IDisposable
{
    private readonly string _tempDir;

    public CrashDumpWriterTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "vcalc-crashdump-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
        CrashDumpWriter.DumpDirectoryOverride = _tempDir;
    }

    public void Dispose()
    {
        CrashDumpWriter.DumpDirectoryOverride = null;
        try { Directory.Delete(_tempDir, recursive: true); } catch { }
    }

    [Fact]
    public void TryWriteExceptionReport_ContainsExceptionAndVersion()
    {
        var path = Path.Combine(_tempDir, "report.txt");
        Exception caught;
        try { throw new InvalidOperationException("Testfehler 42"); }
        catch (Exception ex) { caught = ex; }

        CrashDumpWriter.TryWriteExceptionReport(path, caught);

        var text = File.ReadAllText(path);
        Assert.Contains("Testfehler 42", text);
        Assert.Contains(nameof(InvalidOperationException), text);
        Assert.Contains("Version:", text);
        Assert.Contains("OS:", text);
    }

    [Fact]
    public void TryWriteExceptionReport_NullException_StillWritesHeader()
    {
        var path = Path.Combine(_tempDir, "report.txt");

        CrashDumpWriter.TryWriteExceptionReport(path, null);

        var text = File.ReadAllText(path);
        Assert.Contains("Crash-Report", text);
        Assert.Contains("keine Exception", text);
    }

    [Fact]
    public void PruneOldDumps_KeepsNewestFiveCrashes_DmpAndTxtAsPair()
    {
        // 7 Crashes anlegen (je .dmp + .txt), Zeitstempel im Namen
        for (var i = 1; i <= 7; i++)
        {
            File.WriteAllText(Path.Combine(_tempDir, $"v-calc-crash-20260601-00000{i}.dmp"), "x");
            File.WriteAllText(Path.Combine(_tempDir, $"v-calc-crash-20260601-00000{i}.txt"), "x");
        }

        CrashDumpWriter.PruneOldDumps();

        var remaining = Directory.GetFiles(_tempDir, "v-calc-crash-*")
            .Select(Path.GetFileName)
            .OrderBy(n => n)
            .ToList();

        Assert.Equal(10, remaining.Count); // 5 Crashes × (.dmp + .txt)
        Assert.DoesNotContain("v-calc-crash-20260601-000001.dmp", remaining);
        Assert.DoesNotContain("v-calc-crash-20260601-000002.txt", remaining);
        Assert.Contains("v-calc-crash-20260601-000003.dmp", remaining);
        Assert.Contains("v-calc-crash-20260601-000007.txt", remaining);
    }

    [Fact]
    public void PruneOldDumps_FewFiles_DeletesNothing()
    {
        File.WriteAllText(Path.Combine(_tempDir, "v-calc-crash-20260601-000001.dmp"), "x");
        File.WriteAllText(Path.Combine(_tempDir, "v-calc-crash-20260601-000001.txt"), "x");

        CrashDumpWriter.PruneOldDumps();

        Assert.Equal(2, Directory.GetFiles(_tempDir, "v-calc-crash-*").Length);
    }

    [Fact]
    public void PruneOldDumps_MissingDirectory_DoesNotThrow()
    {
        CrashDumpWriter.DumpDirectoryOverride = Path.Combine(_tempDir, "gibt-es-nicht");

        CrashDumpWriter.PruneOldDumps();
    }
}
