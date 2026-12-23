using Lueftungstool.Wpf.Services;
using System.IO;

namespace Lueftungstool.Tests;

/// <summary>Tests for <see cref="ProjectLockService"/> (sidecar .lock files).</summary>
public sealed class ProjectLockServiceTests : IDisposable
{
    private readonly string _dir;
    private readonly string _projectPath;

    public ProjectLockServiceTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), $"vcalc_lock_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_dir);
        _projectPath = Path.Combine(_dir, "projekt.json");
        File.WriteAllText(_projectPath, "{}");
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { }
    }

    [Fact]
    public void TryAcquire_FreshFile_AcquiresAndCreatesLockFile()
    {
        using var svc = new ProjectLockService();

        Assert.True(svc.TryAcquire(_projectPath, out _));
        Assert.Equal(_projectPath, svc.LockedPath);
        Assert.True(File.Exists(ProjectLockService.GetLockPath(_projectPath)));
    }

    [Fact]
    public void TryAcquire_HeldByOther_FailsWithHolderInfo()
    {
        using var first = new ProjectLockService();
        Assert.True(first.TryAcquire(_projectPath, out _));

        using var second = new ProjectLockService();
        var ok = second.TryAcquire(_projectPath, out var holder);

        Assert.False(ok);
        Assert.Null(second.LockedPath);
        Assert.Contains(Environment.UserName, holder);
        Assert.Contains(Environment.MachineName, holder);
    }

    [Fact]
    public void Release_RemovesLockFile_AllowsReacquire()
    {
        var first = new ProjectLockService();
        Assert.True(first.TryAcquire(_projectPath, out _));

        first.Release();

        Assert.False(File.Exists(ProjectLockService.GetLockPath(_projectPath)),
            "DeleteOnClose muss die Lock-Datei beim Freigeben entfernen.");

        using var second = new ProjectLockService();
        Assert.True(second.TryAcquire(_projectPath, out _));
    }

    [Fact]
    public void TryAcquire_StaleLockFile_IsTakenOver()
    {
        // Verwaiste Lock-Datei ohne offenen Handle (z. B. nach Stromausfall).
        File.WriteAllText(ProjectLockService.GetLockPath(_projectPath), "alt@maschine seit 01.01.2026");

        using var svc = new ProjectLockService();

        Assert.True(svc.TryAcquire(_projectPath, out _));
    }

    [Fact]
    public void TryAcquire_SecondPath_ReleasesFirstLock()
    {
        var otherProject = Path.Combine(_dir, "anderes.json");
        File.WriteAllText(otherProject, "{}");

        using var svc = new ProjectLockService();
        Assert.True(svc.TryAcquire(_projectPath, out _));
        Assert.True(svc.TryAcquire(otherProject, out _));

        Assert.Equal(otherProject, svc.LockedPath);
        Assert.False(File.Exists(ProjectLockService.GetLockPath(_projectPath)),
            "Das alte Lock muss beim Wechsel freigegeben werden.");
    }

    [Fact]
    public void Release_WithoutLock_DoesNotThrow()
    {
        using var svc = new ProjectLockService();
        svc.Release();
    }
}
