using System;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using Lueftungstool.Wpf.Services.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Lueftungstool.Wpf.Services;

/// <summary>
/// Prüft auf App-Updates gegen eine konfigurierbare Manifest-Adresse.
/// Ohne Konfiguration (<c>Update:CheckUrl</c> in appsettings.json oder Umgebungsvariable
/// <c>VCALC_UPDATE_CHECK_URL</c>) findet keine Netzwerkanfrage statt.
/// </summary>
public class UpdateCheckService
{
    private static readonly HttpClient Client = VcalcHttp.Create(TimeSpan.FromSeconds(15));

    // ── Test seams (Lueftungstool.Tests) ─────────────────────────────────────
    /// <summary>HttpClient-Override für Tests (FakeHandler). Null produktiv.</summary>
    internal static HttpClient? HttpOverride;

    /// <summary>Versions-Override für Tests. Null produktiv (Assembly-Version).</summary>
    internal static string? CurrentVersionOverride;

    private readonly string? _checkUrl;
    private readonly ILogger<UpdateCheckService> _logger;
    private readonly string _currentVersion;

    public UpdateCheckService(IConfiguration config, ILogger<UpdateCheckService> logger)
    {
        // Prio: Umgebungsvariable → appsettings. Ohne Angabe ist die Update-Prüfung aus.
        var envUrl = Environment.GetEnvironmentVariable("VCALC_UPDATE_CHECK_URL");
        _checkUrl = !string.IsNullOrWhiteSpace(envUrl)
            ? envUrl
            : config["Update:CheckUrl"];

        _logger = logger;
        _currentVersion = CurrentVersionOverride ?? GetAssemblyVersion();
    }

    /// <summary>
    /// Prüft auf neue Version
    /// </summary>
    public async Task<UpdateInfo?> CheckForUpdatesAsync()
    {
        if (string.IsNullOrWhiteSpace(_checkUrl))
            return null;

        try
        {
            var url = $"{_checkUrl}?currentVersion={Uri.EscapeDataString(_currentVersion)}";
            var client = HttpOverride ?? Client;

            // Idempotenter GET: Retry inkl. transienter Serverfehler erlaubt.
            using var response = await HttpRetry.SendWithRetryAsync(
                ct => client.GetAsync(url, ct),
                maxAttempts: 3,
                retryOnServerErrors: true);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Update check failed: {Status}", response.StatusCode);
                return null;
            }

            var json = await response.Content.ReadAsStringAsync();
            var result = JsonSerializer.Deserialize<JsonElement>(json);

            if (!result.TryGetProperty("updateAvailable", out var available) || !available.GetBoolean())
                return null;

            // Optionale Felder tolerant lesen — eine unvollständige Server-Antwort
            // darf den Start nicht stören.
            return new UpdateInfo
            {
                Version = GetStringOrNull(result, "version"),
                DownloadUrl = GetStringOrNull(result, "downloadUrl"),
                ReleaseNotes = GetStringOrNull(result, "releaseNotes"),
                IsRequired = result.TryGetProperty("isRequired", out var req) && req.ValueKind == JsonValueKind.True,
                SHA256Hash = GetStringOrNull(result, "sha256")
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error checking for updates");
            return null;
        }
    }

    private static string? GetStringOrNull(JsonElement element, string property)
        => element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static string GetAssemblyVersion()
    {
        var version = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;
        return $"{version?.Major}.{version?.Minor}.{version?.Build}";
    }
}

/// <summary>
/// Update-Informationen vom Server
/// </summary>
public record UpdateInfo
{
    public string? Version { get; set; }
    public string? DownloadUrl { get; set; }
    public string? ReleaseNotes { get; set; }
    public bool IsRequired { get; set; }
    public string? SHA256Hash { get; set; }
}
