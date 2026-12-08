using System.Text.Json;
using DevRadar.Core.Abstractions;
using DevRadar.Core.Config;
using DevRadar.Core.Models;
using DevRadar.Pipeline.Http;

namespace DevRadar.Pipeline.Sources;

/// <summary>DEV articles by tag through the public API.</summary>
public sealed class DevToSource(IHttpClientFactory factory) : INewsSource
{
    public string Type => SourceTypes.DevTo;

    public async Task<SourceResult> CollectAsync(SourceDefinition source, CollectionContext context, CancellationToken ct)
    {
        var client = factory.CreateClient(HttpNames.Sources);
        var byId = new Dictionary<string, RawItem>(StringComparer.Ordinal);
        var top = source.Params.Top ?? 2;
        foreach (var tag in source.Params.Tags)
        {
            var url = $"{source.Url.TrimEnd('/')}?tag={Uri.EscapeDataString(tag)}&top={top}&per_page={Math.Min(100, source.MaxItems * 2)}";
            var json = await Fetcher.GetStringAsync(client, url, ct, "application/json");
            foreach (var item in Parse(json, source.Id))
            {
                if (item.PublishedAt < context.WindowStart || item.PublishedAt > context.WindowEnd.AddHours(1)) continue;
                if (source.Params.MinPoints > 0 && (item.Points ?? 0) < source.Params.MinPoints) continue;
                byId.TryAdd(item.ExternalId!, item);
            }
        }
        return new SourceResult { Items = byId.Values.OrderByDescending(i => i.Points).Take(source.MaxItems).ToList() };
    }

    public static IEnumerable<RawItem> Parse(string json, string sourceId)
    {
        using var doc = JsonDocument.Parse(json);
        foreach (var a in doc.RootElement.EnumerateArray())
        {
            var id = a.TryGetProperty("id", out var idEl) ? idEl.ToString() : null;
            var title = HackerNewsSource.Str(a, "title");
            var url = HackerNewsSource.Str(a, "url");
            if (id is null || title is null || url is null) continue;
            var tags = a.TryGetProperty("tag_list", out var tl) && tl.ValueKind == JsonValueKind.Array
                ? tl.EnumerateArray().Select(t => t.GetString()).OfType<string>().ToList()
                : [];
            var published = HackerNewsSource.Str(a, "published_at");
            yield return new RawItem
            {
                SourceId = sourceId,
                ExternalId = id,
                Title = title,
                Url = url,
                PublishedAt = DateTimeOffset.TryParse(published, out var p) ? p.ToUniversalTime() : null,
                Author = a.TryGetProperty("user", out var u) ? HackerNewsSource.Str(u, "name") : null,
                Content = HackerNewsSource.Str(a, "description") ?? "",
                Points = HackerNewsSource.Int(a, "positive_reactions_count"),
                CommentCount = HackerNewsSource.Int(a, "comments_count"),
                ReadingMinutes = HackerNewsSource.Int(a, "reading_time_minutes"),
                SourceTags = tags,
            };
        }
    }
}
