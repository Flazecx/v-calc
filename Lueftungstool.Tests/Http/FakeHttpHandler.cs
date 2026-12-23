using System.Net;
using System.Net.Http;
using System.Text;

namespace Lueftungstool.Tests.Http;

/// <summary>
/// Test double for HttpClient: returns queued canned responses (or throws
/// queued exceptions) and records every request including its body.
/// When the queue is empty the last enqueued behavior is repeated, so retry
/// loops see a consistent backend.
/// </summary>
public sealed class FakeHttpHandler : HttpMessageHandler
{
    private readonly Queue<Func<HttpResponseMessage>> _responses = new();
    private Func<HttpResponseMessage>? _last;

    public List<(Uri? Uri, string Body)> Requests { get; } = new();

    public void EnqueueJson(HttpStatusCode status, string json)
        => Enqueue(() => new HttpResponseMessage(status)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        });

    public void EnqueueException(Exception ex)
        => Enqueue(() => throw ex);

    public void EnqueueBytes(HttpStatusCode status, byte[] bytes)
        => Enqueue(() => new HttpResponseMessage(status)
        {
            Content = new ByteArrayContent(bytes)
        });

    private void Enqueue(Func<HttpResponseMessage> factory)
    {
        _responses.Enqueue(factory);
        _last = factory;
    }

    public HttpClient CreateClient() => new(this) { Timeout = TimeSpan.FromSeconds(5) };

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null
            ? string.Empty
            : await request.Content.ReadAsStringAsync(cancellationToken);
        Requests.Add((request.RequestUri, body));

        var factory = _responses.Count > 0
            ? _responses.Dequeue()
            : _last ?? throw new InvalidOperationException("FakeHttpHandler: keine Antwort eingereiht.");

        return factory();
    }
}
