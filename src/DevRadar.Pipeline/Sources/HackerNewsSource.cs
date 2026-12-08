using System.Text.Json;
using DevRadar.Core.Abstractions;
using DevRadar.Core.Config;
using DevRadar.Core.Models;
using DevRadar.Core.Text;
using DevRadar.Pipeline.Http;

namespace DevRadar.Pipeline.Sources;

/// <summary>Hacker News through the public Algolia API.</summary>
public sealed class HackerNewsSource(IHttpClientFactory factory) : INewsSource
{
    public string Type => SourceTypes.HackerNews;

    public async Task<SourceResult> CollectAsync(SourceDefinition source, CollectionContext context, CancellationToken ct)
    {
        var client = factory.CreateClient(HttpNames.Sources);
        var baseUrl = source.Url.TrimEnd('/') + "/";
        var since = context.WindowStart.ToUnixTimeSeconds();
        var queries = source.Params.Queries.Count > 0 ? source.Params.Queries : [""];
        var tags = source.Params.HnTags ?? "story";
        var byId = new Dictionary<string, RawItem>(StringComparer.Ordinal);
        foreach (var q in queries)
        {
            var filters = $"created_at_i>{since}";
            if (source.Params.MinPoints > 0) filters += $",points>={source.Params.MinPoints}";
            var url = $"{baseUrl}search_by_date?tags={Uri.EscapeDataString(tags)}&numericFilters={Uri.EscapeDataString(filters)}&hitsPerPage={Math.Min(100, source.MaxItems * 2)}";
            if (q.Length > 0) url += "&query=" + Uri.EscapeDataString(q);
            var json = await Fetcher.GetStringAsync(client, url, ct, "application/json");
            foreach (var item in ParseHits(json, source.Id)) byId.TryAdd(item.ExternalId!, item);
        }
        var items = byId.Values.OrderByDescending(i => i.Points).Take(source.MaxItems).ToList();
        return new SourceResult { Items = items };
    }

    public static IEnumerable<RawItem> ParseHits(string json, string sourceId)
    {
        using var doc = JsonDocument.Parse(json);
        foreach (var hit in doc.RootElement.GetProperty("hits").EnumerateArray())
        {
            var id = hit.GetProperty("objectID").GetString();
            var title = Str(hit, "title");
            if (id is null || string.IsNullOrWhiteSpace(title)) continue;
            var discussion = "https://news.ycombinator.com/item?id=" + id;
            var url = Str(hit, "url");
            yield return new RawItem
            {
                SourceId = sourceId,
                ExternalId = id,
                Title = title,
                Url = string.IsNullOrWhiteSpace(url) ? discussion : url,
                DiscussionUrl = discussion,
                PublishedAt = hit.TryGetProperty("created_at_i", out var t) && t.ValueKind == JsonValueKind.Number ? DateTimeOffset.FromUnixTimeSeconds(t.GetInt64()) : null,
                Author = Str(hit, "author"),
                Content = Str(hit, "story_text") ?? "",
                Points = Int(hit, "points"),
                CommentCount = Int(hit, "num_comments"),
                ContentTypeHint = title.StartsWith("Ask HN", StringComparison.OrdinalIgnoreCase) || title.StartsWith("Tell HN", StringComparison.OrdinalIgnoreCase) ? "discussion" : null,
            };
        }
    }

    internal static string? Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    internal static int? Int(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt32() : null;
}

/// <summary>Reads the first top-level comments of a discussion; often that is where the value is.</summary>
public sealed class HnComments(IHttpClientFactory factory)
{
    public async Task<IReadOnlyList<string>> TopCommentsAsync(string itemId, int max, CancellationToken ct)
    {
        var json = await Fetcher.GetStringAsync(factory.CreateClient(HttpNames.Sources), $"https://hn.algolia.com/api/v1/items/{Uri.EscapeDataString(itemId)}", ct, "application/json");
        return Parse(json, max);
    }

    public static IReadOnlyList<string> Parse(string json, int max)
    {
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("children", out var children)) return [];
        return children.EnumerateArray()
            .Select(c => HackerNewsSource.Str(c, "text"))
            .Where(t => !string.IsNullOrWhiteSpace(t))
            .Select(t => TextTools.Truncate(TextTools.CollapseWhitespace(HtmlText.FromFragment(t)), 600))
            .Where(t => t.Length > 20)
            .Take(max)
            .ToList();
    }
}
