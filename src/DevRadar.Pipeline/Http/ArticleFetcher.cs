using DevRadar.Core.Text;
using Microsoft.Extensions.Logging;

namespace DevRadar.Pipeline.Http;

/// <summary>Downloads an article to complete a short excerpt. The text lives only in memory and is never stored.</summary>
public sealed class ArticleFetcher(IHttpClientFactory factory, RobotsCache robots, ILogger<ArticleFetcher> logger)
{
    public async Task<string?> FetchTextAsync(string url, int maxChars, CancellationToken ct)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return null;
        try
        {
            if (!await robots.IsAllowedAsync(uri, ct))
            {
                logger.LogInformation("robots.txt no permite bajar {Host}{Path}", uri.Host, uri.AbsolutePath);
                return null;
            }
            using var response = await factory.CreateClient(HttpNames.Sources).GetAsync(uri, HttpCompletionOption.ResponseContentRead, ct);
            if (!response.IsSuccessStatusCode) return null;
            var media = response.Content.Headers.ContentType?.MediaType ?? "";
            if (!media.Contains("html", StringComparison.OrdinalIgnoreCase)) return null;
            var html = await response.Content.ReadAsStringAsync(ct);
            var text = HtmlText.FromPage(html);
            return text.Length < 200 ? null : TextTools.Truncate(text, maxChars);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException)
        {
            logger.LogInformation("No pude bajar el artículo de {Host}: {Error}", uri.Host, ex.GetType().Name);
            return null;
        }
    }
}
