using Lueftungstool.Tests.Http;
using Lueftungstool.Wpf.Services;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;

namespace Lueftungstool.Tests;

/// <summary>
/// Tests for <see cref="UpdateDownloadService"/>: SHA256 verification of the
/// downloaded setup (correct hash, mismatch, missing manifest fields).
/// </summary>
public sealed class UpdateDownloadServiceTests : IDisposable
{
    private readonly FakeHttpHandler _http = new();

    public UpdateDownloadServiceTests()
    {
        UpdateDownloadService.HttpOverride = _http.CreateClient();
    }

    public void Dispose()
    {
        UpdateDownloadService.HttpOverride?.Dispose();
        UpdateDownloadService.HttpOverride = null;
    }

    private static UpdateInfo Info(byte[] payload, string? hashOverride = null) => new()
    {
        Version = "9.9.9-test",
        DownloadUrl = "https://downloads.example.invalid/downloads/v-calc-setup-9.9.9.exe",
        SHA256Hash = hashOverride ?? Convert.ToHexString(SHA256.HashData(payload)),
    };

    [Fact]
    public async Task Download_HashOk_ReturnsVerifiedFile()
    {
        var payload = new byte[] { 1, 2, 3, 4, 5 };
        _http.EnqueueBytes(HttpStatusCode.OK, payload);

        var path = await new UpdateDownloadService().DownloadAndVerifyAsync(Info(payload));

        Assert.True(File.Exists(path));
        Assert.Equal(payload, await File.ReadAllBytesAsync(path));
        File.Delete(path);
    }

    [Fact]
    public async Task Download_HashOk_IsCaseInsensitive()
    {
        var payload = new byte[] { 10, 20, 30 };
        var lowerHash = Convert.ToHexString(SHA256.HashData(payload)).ToLowerInvariant();
        _http.EnqueueBytes(HttpStatusCode.OK, payload);

        var path = await new UpdateDownloadService().DownloadAndVerifyAsync(Info(payload, lowerHash));

        Assert.True(File.Exists(path));
        File.Delete(path);
    }

    [Fact]
    public async Task Download_HashMismatch_ThrowsAndDeletesFile()
    {
        var payload = new byte[] { 1, 2, 3 };
        _http.EnqueueBytes(HttpStatusCode.OK, payload);
        var info = Info(payload, Convert.ToHexString(SHA256.HashData(new byte[] { 9, 9, 9 })));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => new UpdateDownloadService().DownloadAndVerifyAsync(info));

        var expectedPath = Path.Combine(Path.GetTempPath(), "v-calc-update", "v-calc-setup-9.9.9-test.exe");
        Assert.False(File.Exists(expectedPath));
    }

    [Fact]
    public async Task Download_MissingHash_Throws()
    {
        var info = new UpdateInfo { DownloadUrl = "https://downloads.example.invalid/x.exe", SHA256Hash = null };

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => new UpdateDownloadService().DownloadAndVerifyAsync(info));

        Assert.Empty(_http.Requests);
    }

    [Fact]
    public async Task Download_MissingUrl_Throws()
    {
        var info = new UpdateInfo { DownloadUrl = null, SHA256Hash = "abc" };

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => new UpdateDownloadService().DownloadAndVerifyAsync(info));

        Assert.Empty(_http.Requests);
    }

    [Fact]
    public async Task Download_ServerError_Throws()
    {
        _http.EnqueueBytes(HttpStatusCode.InternalServerError, Array.Empty<byte>());

        await Assert.ThrowsAsync<HttpRequestException>(
            () => new UpdateDownloadService().DownloadAndVerifyAsync(
                Info(new byte[] { 1 })));
    }
}
