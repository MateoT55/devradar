using System.Text.Json;
using DevRadar.Core.Abstractions;
using DevRadar.Core.Config;
using DevRadar.Core.Jobs;
using DevRadar.Core.Models;
using DevRadar.Core.Text;
using DevRadar.Pipeline.Http;

namespace DevRadar.Pipeline.Sources;

/// <summary>
/// Job postings for the weekly labor metrics. They are never published one by one:
/// only a short text is kept to compute aggregates.
/// </summary>
public sealed class JobsSource(IHttpClientFactory factory) : INewsSource
{
    public string Type => SourceTypes.Jobs;

    private const int StoredTextChars = 1200;

    public async Task<SourceResult> CollectAsync(SourceDefinition source, CollectionContext context, CancellationToken ct)
    {
        var client = factory.CreateClient(HttpNames.Sources);
        var jobs = new Dictionary<string, JobPosting>(StringComparer.Ordinal);
        switch (source.Params.Provider)
        {
            case "getonbrd":
                foreach (var q in source.Params.Queries)
                {
                    var json = await Fetcher.GetStringAsync(client, $"{source.Url.TrimEnd('/')}/search/jobs?query={Uri.EscapeDataString(q)}&per_page={Math.Min(100, source.MaxItems)}", ct, "application/json");
                    foreach (var j in ParseGetOnBoard(json, source.Id)) jobs.TryAdd(j.Id, j);
                }
                break;
            case "remotive":
                foreach (var q in source.Params.Queries)
                {
                    var json = await Fetcher.GetStringAsync(client, $"{source.Url}?search={Uri.EscapeDataString(q)}&limit={Math.Min(100, source.MaxItems)}", ct, "application/json");
                    foreach (var j in ParseRemotive(json, source.Id)) jobs.TryAdd(j.Id, j);
                }
                break;
            case "hn-whoishiring":
                var storyJson = await Fetcher.GetStringAsync(client, $"{source.Url.TrimEnd('/')}/search_by_date?tags=story,author_whoishiring&hitsPerPage=5", ct, "application/json");
                var storyId = LatestHiringThread(storyJson);
                if (storyId is null) break;
                foreach (var q in source.Params.Queries)
                {
                    var json = await Fetcher.GetStringAsync(client, $"{source.Url.TrimEnd('/')}/search?tags=comment,story_{storyId}&query={Uri.EscapeDataString(q)}&hitsPerPage={Math.Min(200, source.MaxItems)}", ct, "application/json");
                    foreach (var j in ParseHnHiring(json, source.Id, storyId)) jobs.TryAdd(j.Id, j);
                }
                break;
            default:
                throw new InvalidOperationException($"Proveedor de empleos desconocido: {source.Params.Provider}");
        }
        // Postings are evaluated by week, so keep the recent ones even if older than the daily window.
        var cutoff = context.WindowEnd.AddDays(-7);
        return new SourceResult { Jobs = jobs.Values.Where(j => j.PublishedAt >= cutoff).ToList() };
    }

    private static JobPosting Build(string id, string sourceId, string title, string? company, string url, DateTimeOffset published, string text, bool? remote, Salary? salary, string? seniority, string? location)
    {
        var plain = TextTools.CollapseWhitespace(HtmlText.FromFragment(text));
        var full = title + " " + plain;
        return new JobPosting
        {
            Id = id,
            SourceId = sourceId,
            Title = TextTools.Truncate(TextTools.CollapseWhitespace(title), 160),
            Company = company,
            Url = url,
            PublishedAt = published,
            Text = TextTools.Truncate(plain, StoredTextChars),
            Technologies = JobAnalyzer.Technologies(full),
            Seniority = seniority ?? JobAnalyzer.Seniority(title) ?? JobAnalyzer.Seniority(plain),
            Modality = JobAnalyzer.Modality(full, remote),
            EnglishRequired = JobAnalyzer.EnglishRequired(full),
            Salary = salary ?? JobAnalyzer.ParseSalary(full),
            Location = location,
        };
    }

    public static IEnumerable<JobPosting> ParseGetOnBoard(string json, string sourceId)
    {
        using var doc = JsonDocument.Parse(json);
        foreach (var d in doc.RootElement.GetProperty("data").EnumerateArray())
        {
            var id = d.GetProperty("id").GetString()!;
            var a = d.GetProperty("attributes");
            var title = HackerNewsSource.Str(a, "title") ?? "";
            var url = d.TryGetProperty("links", out var l) ? HackerNewsSource.Str(l, "public_url") : null;
            if (url is null) continue;
            var text = string.Join(" ", new[] { "description", "functions", "desirable" }.Select(f => HackerNewsSource.Str(a, f) ?? ""));
            var published = a.TryGetProperty("published_at", out var p) && p.ValueKind == JsonValueKind.Number ? DateTimeOffset.FromUnixTimeSeconds(p.GetInt64()) : DateTimeOffset.MinValue;
            bool? remote = a.TryGetProperty("remote_modality", out var rm) && rm.ValueKind == JsonValueKind.String
                ? rm.GetString() switch { "fully_remote" or "remote_local" => true, "no_remote" => false, _ => null }
                : null;
            var hybrid = HackerNewsSource.Str(a, "remote_modality") == "hybrid";
            // Get on Board publishes salaries in USD per month.
            Salary? salary = HackerNewsSource.Int(a, "min_salary") is { } min && min > 0
                ? new Salary(min, HackerNewsSource.Int(a, "max_salary") ?? min, "USD", "month")
                : null;
            var seniorityId = a.TryGetProperty("seniority", out var s) && s.TryGetProperty("data", out var sd) && sd.ValueKind == JsonValueKind.Object ? sd.GetProperty("id").GetInt32() : 0;
            var seniority = seniorityId switch { 1 or 2 => "junior", 3 => "semi-senior", 4 or 5 => "senior", _ => null };
            var countries = a.TryGetProperty("countries", out var c) && c.ValueKind == JsonValueKind.Array ? string.Join(", ", c.EnumerateArray().Select(x => x.GetString())) : null;
            var job = Build("gob-" + id, sourceId, title, null, url, published, text, remote, salary, seniority, countries);
            yield return hybrid ? job with { Modality = "hybrid" } : job;
        }
    }

    public static IEnumerable<JobPosting> ParseRemotive(string json, string sourceId)
    {
        using var doc = JsonDocument.Parse(json);
        foreach (var j in doc.RootElement.GetProperty("jobs").EnumerateArray())
        {
            var url = HackerNewsSource.Str(j, "url");
            var title = HackerNewsSource.Str(j, "title");
            if (url is null || title is null) continue;
            var published = DateTimeOffset.TryParse(HackerNewsSource.Str(j, "publication_date") + "Z", out var p) ? p : DateTimeOffset.MinValue;
            var salaryText = HackerNewsSource.Str(j, "salary") ?? "";
            yield return Build("rem-" + j.GetProperty("id"), sourceId, title, HackerNewsSource.Str(j, "company_name"), url, published,
                HackerNewsSource.Str(j, "description") ?? "", true, JobAnalyzer.ParseSalary(salaryText), null, HackerNewsSource.Str(j, "candidate_required_location"));
        }
    }

    public static string? LatestHiringThread(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.GetProperty("hits").EnumerateArray()
            .Where(h => (HackerNewsSource.Str(h, "title") ?? "").StartsWith("Ask HN: Who is hiring?", StringComparison.OrdinalIgnoreCase))
            .Select(h => HackerNewsSource.Str(h, "objectID"))
            .FirstOrDefault();
    }

    public static IEnumerable<JobPosting> ParseHnHiring(string json, string sourceId, string storyId)
    {
        using var doc = JsonDocument.Parse(json);
        foreach (var h in doc.RootElement.GetProperty("hits").EnumerateArray())
        {
            // Only top-level comments are postings.
            if (!h.TryGetProperty("parent_id", out var parent) || parent.ToString() != storyId) continue;
            var id = HackerNewsSource.Str(h, "objectID");
            var html = HackerNewsSource.Str(h, "comment_text");
            if (id is null || html is null) continue;
            var text = TextTools.CollapseWhitespace(HtmlText.FromFragment(html));
            var firstLine = text.Split(['|', '.'], 2)[0];
            var header = TextTools.Truncate(text, 160);
            var published = h.TryGetProperty("created_at_i", out var t) ? DateTimeOffset.FromUnixTimeSeconds(t.GetInt64()) : DateTimeOffset.MinValue;
            yield return Build("hn-" + id, sourceId, header, TextTools.Truncate(firstLine.Trim(), 60), "https://news.ycombinator.com/item?id=" + id, published, html, null, null, null, null);
        }
    }
}
