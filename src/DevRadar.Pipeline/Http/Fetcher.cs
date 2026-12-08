using System.Net;
using System.Net.Http.Headers;
using DevRadar.Core.Abstractions;

namespace DevRadar.Pipeline.Http;

public sealed record FetchResult(string? Body, bool NotModified, string? ETag, string? LastModified);

public sealed class SourceHttpException(string message, HttpStatusCode? status = null) : Exception(message)
{
    public HttpStatusCode? Status { get; } = status;
}

public static class Fetcher
{
    /// <summary>GET with ETag/Last-Modified when the context allows it.</summary>
    public static async Task<FetchResult> GetAsync(HttpClient client, string url, CollectionContext context, CancellationToken ct, string? accept = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        if (accept is not null) request.Headers.Accept.ParseAdd(accept);
        if (context.UseConditionalRequests && context.PreviousHealth is { } h)
        {
            if (!string.IsNullOrEmpty(h.ETag) && EntityTagHeaderValue.TryParse(h.ETag, out var etag)) request.Headers.IfNoneMatch.Add(etag);
            if (!string.IsNullOrEmpty(h.LastModified) && DateTimeOffset.TryParse(h.LastModified, out var lm)) request.Headers.IfModifiedSince = lm;
        }
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseContentRead, ct);
        var etagOut = response.Headers.ETag?.ToString();
        var lastModified = response.Content.Headers.LastModified?.ToString("R");
        if (response.StatusCode == HttpStatusCode.NotModified) return new FetchResult(null, true, etagOut ?? context.PreviousHealth?.ETag, lastModified ?? context.PreviousHealth?.LastModified);
        if (!response.IsSuccessStatusCode) throw new SourceHttpException($"HTTP {(int)response.StatusCode} {response.ReasonPhrase}", response.StatusCode);
        return new FetchResult(await response.Content.ReadAsStringAsync(ct), false, etagOut, lastModified);
    }

    public static async Task<string> GetStringAsync(HttpClient client, string url, CancellationToken ct, string? accept = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        if (accept is not null) request.Headers.Accept.ParseAdd(accept);
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseContentRead, ct);
        if (!response.IsSuccessStatusCode) throw new SourceHttpException($"HTTP {(int)response.StatusCode} {response.ReasonPhrase}", response.StatusCode);
        return await response.Content.ReadAsStringAsync(ct);
    }
}
