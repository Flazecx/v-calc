using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Serilog;

namespace Lueftungstool.Wpf.Services.Http;

/// <summary>
/// Einfacher Retry-Helfer mit exponentiellem Backoff (1s, 2s, 4s, ...).
/// Wiederholt standardmässig nur Verbindungsfehler; 5xx/408/429 nur
/// wenn <c>retryOnServerErrors</c> gesetzt ist (für idempotente Requests).
/// </summary>
public static class HttpRetry
{
    public static async Task<HttpResponseMessage> SendWithRetryAsync(
        Func<CancellationToken, Task<HttpResponseMessage>> send,
        int maxAttempts = 3,
        bool retryOnServerErrors = false,
        bool retryOnTimeout = true,
        CancellationToken ct = default)
    {
        var delay = TimeSpan.FromSeconds(1);
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                var response = await send(ct).ConfigureAwait(false);
                if (attempt >= maxAttempts || !retryOnServerErrors || !IsTransient(response.StatusCode))
                    return response;

                Log.Debug("HTTP {Status}: Versuch {Attempt}/{Max} fehlgeschlagen, erneuter Versuch in {Delay}s",
                    (int)response.StatusCode, attempt, maxAttempts, delay.TotalSeconds);
                response.Dispose();
            }
            catch (HttpRequestException ex) when (attempt < maxAttempts)
            {
                Log.Debug(ex, "HTTP-Verbindungsfehler, Versuch {Attempt}/{Max}, erneuter Versuch in {Delay}s",
                    attempt, maxAttempts, delay.TotalSeconds);
            }
            catch (TaskCanceledException) when (retryOnTimeout && attempt < maxAttempts && !ct.IsCancellationRequested)
            {
                // Client-Timeout (kein Benutzerabbruch) — erneut versuchen.
                Log.Debug("HTTP-Timeout, Versuch {Attempt}/{Max}", attempt, maxAttempts);
            }

            await Task.Delay(delay, ct).ConfigureAwait(false);
            delay += delay;
        }
    }

    private static bool IsTransient(HttpStatusCode status)
        => (int)status >= 500
           || status == HttpStatusCode.RequestTimeout
           || (int)status == 429;
}
