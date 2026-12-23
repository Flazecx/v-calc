using System;
using System.Net.Http;

namespace Lueftungstool.Wpf.Services.Http;

/// <summary>
/// Zentrale Factory für ausgehende HttpClients: setzt einheitlich
/// User-Agent ("V-Calc/x.y.z") und einen expliziten Timeout.
/// </summary>
public static class VcalcHttp
{
    public static string UserAgent { get; } = BuildUserAgent();

    public static HttpClient Create(TimeSpan timeout)
    {
        var client = new HttpClient { Timeout = timeout };
        client.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
        return client;
    }

    private static string BuildUserAgent()
    {
        var v = typeof(VcalcHttp).Assembly.GetName().Version;
        return v is null ? "V-Calc" : $"V-Calc/{v.Major}.{v.Minor}.{v.Build}";
    }
}
