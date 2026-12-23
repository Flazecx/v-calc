using System;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Lueftungstool.Wpf.Services.Http;

namespace Lueftungstool.Wpf.Services;

/// <summary>
/// Lädt ein Update-Setup herunter und verifiziert es gegen den SHA256-Hash
/// aus dem Update-Manifest. Ohne gültigen Hash wird kein In-App-Download
/// durchgeführt (Aufrufer fällt dann auf den Browser-Download zurück).
/// </summary>
public class UpdateDownloadService
{
    private static readonly HttpClient Client = VcalcHttp.Create(TimeSpan.FromMinutes(15));

    /// <summary>HttpClient-Override für Tests (FakeHandler). Null produktiv.</summary>
    internal static HttpClient? HttpOverride;

    /// <summary>
    /// Lädt das Setup in den Temp-Ordner und prüft den SHA256-Hash.
    /// Liefert den Pfad zur verifizierten Datei; bei Hash-Mismatch wird die
    /// Datei gelöscht und eine Exception geworfen.
    /// </summary>
    public async Task<string> DownloadAndVerifyAsync(
        UpdateInfo info,
        IProgress<double>? progress = null,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(info.DownloadUrl))
            throw new InvalidOperationException("Update-Manifest enthält keine Download-URL.");
        if (string.IsNullOrWhiteSpace(info.SHA256Hash))
            throw new InvalidOperationException("Update-Manifest enthält keinen SHA256-Hash — In-App-Download verweigert.");

        var dir = Path.Combine(Path.GetTempPath(), "v-calc-update");
        Directory.CreateDirectory(dir);
        var target = Path.Combine(dir, $"v-calc-setup-{info.Version ?? "update"}.exe");

        var client = HttpOverride ?? Client;
        using var response = await client.GetAsync(
            info.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, ct);
        response.EnsureSuccessStatusCode();

        var total = response.Content.Headers.ContentLength;
        await using (var source = await response.Content.ReadAsStreamAsync(ct))
        await using (var destination = File.Create(target))
        {
            var buffer = new byte[81920];
            long readTotal = 0;
            int read;
            while ((read = await source.ReadAsync(buffer, ct)) > 0)
            {
                await destination.WriteAsync(buffer.AsMemory(0, read), ct);
                readTotal += read;
                if (total is > 0)
                    progress?.Report((double)readTotal / total.Value);
            }
        }

        string actualHash;
        await using (var stream = File.OpenRead(target))
            actualHash = Convert.ToHexString(await SHA256.HashDataAsync(stream, ct));

        if (!string.Equals(actualHash, info.SHA256Hash.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            TryDelete(target);
            throw new InvalidOperationException(
                "SHA256-Prüfung des Downloads fehlgeschlagen — Datei wurde verworfen. " +
                "Bitte erneut versuchen oder das Update manuell von der Projektseite laden.");
        }

        return target;
    }

    private static void TryDelete(string path)
    {
        try { File.Delete(path); }
        catch (Exception ex) { Serilog.Log.Warning(ex, "Update-Datei konnte nicht gelöscht werden: {Path}", path); }
    }
}
