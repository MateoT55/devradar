using System.Text.Json;
using DevRadar.Core.Abstractions;
using DevRadar.Core.Config;
using DevRadar.Core.Models;
using DevRadar.Pipeline.Http;

namespace DevRadar.Pipeline.Sources;

/// <summary>Releases of selected repositories. Uses the workflow's GITHUB_TOKEN when present (configured on the named client).</summary>
public sealed class GitHubReleasesSource(IHttpClientFactory factory) : INewsSource
{
    public string Type => SourceTypes.GitHubReleases;

    public async Task<SourceResult> CollectAsync(SourceDefinition source, CollectionContext context, CancellationToken ct)
    {
        var client = factory.CreateClient(HttpNames.GitHub);
        var items = new List<RawItem>();
        foreach (var repo in source.Params.Repos)
        {
            var json = await Fetcher.GetStringAsync(client, $"{source.Url.TrimEnd('/')}/repos/{repo}/releases?per_page=10", ct, "application/vnd.github+json");
            items.AddRange(Parse(json, source.Id, repo, source.Params.IncludePrereleases)
                .Where(i => i.PublishedAt >= context.WindowStart && i.PublishedAt <= context.WindowEnd.AddHours(1)));
        }
        return new SourceResult { Items = items.OrderByDescending(i => i.PublishedAt).Take(source.MaxItems).ToList() };
    }

    public static IEnumerable<RawItem> Parse(string json, string sourceId, string repo, bool includePrereleases)
    {
        using var doc = JsonDocument.Parse(json);
        foreach (var r in doc.RootElement.EnumerateArray())
        {
            if (r.TryGetProperty("draft", out var d) && d.GetBoolean()) continue;
            var pre = r.TryGetProperty("prerelease", out var p) && p.GetBoolean();
            if (pre && !includePrereleases) continue;
            var url = HackerNewsSource.Str(r, "html_url");
            var name = HackerNewsSource.Str(r, "name");
            var tag = HackerNewsSource.Str(r, "tag_name");
            if (url is null) continue;
            var label = string.IsNullOrWhiteSpace(name) ? tag : name;
            yield return new RawItem
            {
                SourceId = sourceId,
                ExternalId = HackerNewsSource.Str(r, "node_id"),
                Title = $"{repo}: {label}{(pre ? " (preview)" : "")}",
                Url = url,
                PublishedAt = DateTimeOffset.TryParse(HackerNewsSource.Str(r, "published_at"), out var at) ? at.ToUniversalTime() : null,
                Content = HackerNewsSource.Str(r, "body") ?? "",
                SourceTags = ["release", repo.Split('/')[^1]],
                ContentTypeHint = "release",
            };
        }
    }
}

/// <summary>Reviewed security advisories of one ecosystem, filtered by severity.</summary>
public sealed class GitHubAdvisoriesSource(IHttpClientFactory factory) : INewsSource
{
    public string Type => SourceTypes.GitHubAdvisories;

    public async Task<SourceResult> CollectAsync(SourceDefinition source, CollectionContext context, CancellationToken ct)
    {
        var client = factory.CreateClient(HttpNames.GitHub);
        var ecosystem = source.Params.Ecosystem ?? "nuget";
        var json = await Fetcher.GetStringAsync(client, $"{source.Url.TrimEnd('/')}/advisories?type=reviewed&ecosystem={Uri.EscapeDataString(ecosystem)}&sort=published&direction=desc&per_page=50", ct, "application/vnd.github+json");
        var items = Parse(json, source.Id, source.Params.Severities)
            .Where(i => i.PublishedAt >= context.WindowStart && i.PublishedAt <= context.WindowEnd.AddHours(1))
            .Take(source.MaxItems)
            .ToList();
        return new SourceResult { Items = items };
    }

    public static IEnumerable<RawItem> Parse(string json, string sourceId, IReadOnlyList<string> severities)
    {
        using var doc = JsonDocument.Parse(json);
        foreach (var a in doc.RootElement.EnumerateArray())
        {
            var severity = HackerNewsSource.Str(a, "severity") ?? "unknown";
            if (severities.Count > 0 && !severities.Contains(severity)) continue;
            var url = HackerNewsSource.Str(a, "html_url");
            var summary = HackerNewsSource.Str(a, "summary");
            if (url is null || summary is null) continue;
            var packages = a.TryGetProperty("vulnerabilities", out var v) && v.ValueKind == JsonValueKind.Array
                ? v.EnumerateArray()
                    .Select(x => x.TryGetProperty("package", out var pk) ? HackerNewsSource.Str(pk, "name") : null)
                    .OfType<string>().Distinct().Take(3).ToList()
                : [];
            var cve = HackerNewsSource.Str(a, "cve_id");
            yield return new RawItem
            {
                SourceId = sourceId,
                ExternalId = HackerNewsSource.Str(a, "ghsa_id"),
                Title = $"[{severity}] {summary}" + (packages.Count > 0 ? $" ({string.Join(", ", packages)})" : ""),
                Url = url,
                PublishedAt = DateTimeOffset.TryParse(HackerNewsSource.Str(a, "published_at"), out var at) ? at.ToUniversalTime() : null,
                Content = $"Severity: {severity}. {(cve is null ? "" : cve + ". ")}Packages: {string.Join(", ", packages)}. " + (HackerNewsSource.Str(a, "description") ?? ""),
                SourceTags = ["security", "nuget"],
                ContentTypeHint = "security",
            };
        }
    }
}
