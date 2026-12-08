using System.Collections.Concurrent;

namespace DevRadar.Pipeline.Http;

/// <summary>Allows only N simultaneous requests per host, so no site gets hammered.</summary>
public sealed class HostLimiterHandler(int maxPerHost) : DelegatingHandler
{
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> Gates = new(StringComparer.OrdinalIgnoreCase);

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var host = request.RequestUri?.Host ?? "";
        var gate = Gates.GetOrAdd(host, _ => new SemaphoreSlim(Math.Max(1, maxPerHost)));
        await gate.WaitAsync(cancellationToken);
        try { return await base.SendAsync(request, cancellationToken); }
        finally { gate.Release(); }
    }
}
