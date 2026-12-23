using Lueftungstool.Tests.Http;
using Lueftungstool.Wpf.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using System.Net;
using System.Net.Http;
using System.Text.Json;

namespace Lueftungstool.Tests;

/// <summary>
/// Tests for <see cref="UpdateCheckService"/> against the new
/// update-check.php contract (camelCase manifest response).
/// </summary>
public sealed class UpdateCheckServiceTests : IDisposable
{
    private readonly FakeHttpHandler _http = new();

    public UpdateCheckServiceTests()
    {
        UpdateCheckService.HttpOverride = _http.CreateClient();
        UpdateCheckService.CurrentVersionOverride = "1.0.0";
    }

    public void Dispose()
    {
        UpdateCheckService.HttpOverride?.Dispose();
        UpdateCheckService.HttpOverride = null;
        UpdateCheckService.CurrentVersionOverride = null;
    }

    private const string CheckUrl = "https://updates.example.invalid/manifest";

    private static UpdateCheckService Create(string? checkUrl = CheckUrl)
    {
        var settings = new Dictionary<string, string?>();
        if (checkUrl is not null)
            settings["Update:CheckUrl"] = checkUrl;
        var config = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        return new UpdateCheckService(config, NullLogger<UpdateCheckService>.Instance);
    }

    [Fact]
    public async Task Check_UpdateAvailable_ReturnsInfoAndSendsVersion()
    {
        _http.EnqueueJson(HttpStatusCode.OK, JsonSerializer.Serialize(new
        {
            updateAvailable = true,
            version = "1.1.0",
            downloadUrl = "https://downloads.example.invalid/downloads/setup.exe",
            releaseNotes = "Neu: Prüfbericht",
            isRequired = false,
            sha256 = "abc123",
        }));

        var info = await Create().CheckForUpdatesAsync();

        Assert.NotNull(info);
        Assert.Equal("1.1.0", info!.Version);
        Assert.Equal("https://downloads.example.invalid/downloads/setup.exe", info.DownloadUrl);
        Assert.Equal("Neu: Prüfbericht", info.ReleaseNotes);
        Assert.False(info.IsRequired);
        Assert.Equal("abc123", info.SHA256Hash);

        Assert.Contains("currentVersion=1.0.0", _http.Requests.Single().Uri!.Query);
    }

    [Fact]
    public async Task Check_NoUpdate_ReturnsNull()
    {
        _http.EnqueueJson(HttpStatusCode.OK, """{ "updateAvailable": false }""");

        Assert.Null(await Create().CheckForUpdatesAsync());
    }

    [Fact]
    public async Task Check_MinimalResponse_ToleratesMissingOptionalFields()
    {
        _http.EnqueueJson(HttpStatusCode.OK, """{ "updateAvailable": true, "version": "2.0.0" }""");

        var info = await Create().CheckForUpdatesAsync();

        Assert.NotNull(info);
        Assert.Equal("2.0.0", info!.Version);
        Assert.Null(info.DownloadUrl);
        Assert.False(info.IsRequired);
    }

    [Fact]
    public async Task Check_ServerError_ReturnsNullSilently()
    {
        _http.EnqueueJson(HttpStatusCode.InternalServerError, "{}");

        Assert.Null(await Create().CheckForUpdatesAsync());
    }

    [Fact]
    public async Task Check_NetworkError_ReturnsNullSilently()
    {
        _http.EnqueueException(new HttpRequestException("offline"));

        Assert.Null(await Create().CheckForUpdatesAsync());
    }

    [Fact]
    public async Task Check_MalformedJson_ReturnsNullSilently()
    {
        _http.EnqueueJson(HttpStatusCode.OK, "kein json {");

        Assert.Null(await Create().CheckForUpdatesAsync());
    }

    [Fact]
    public async Task Check_ConfiguredUrl_IsUsed()
    {
        _http.EnqueueJson(HttpStatusCode.OK, """{ "updateAvailable": false }""");

        await Create().CheckForUpdatesAsync();

        Assert.StartsWith(CheckUrl, _http.Requests.Single().Uri!.ToString());
    }

    [Fact]
    public async Task Check_NoUrlConfigured_SendsNoRequest()
    {
        Assert.Null(await Create(checkUrl: null).CheckForUpdatesAsync());
        Assert.Empty(_http.Requests);
    }
}
