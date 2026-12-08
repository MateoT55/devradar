using DevRadar.Core.Config;
using DevRadar.Core.Models;
using DevRadar.Core.Text;

namespace DevRadar.Core.Processing;

public sealed record DedupResult(IReadOnlyList<Candidate> Items, int DuplicatesInBatch, int SeenBefore, int Updates);

public sealed class Deduplicator(DedupSettings settings)
{
    private static readonly string[] UpdateWords =
        ["update", "updated", "now", "released", "release", "ga", "generally", "available", "fix", "fixed", "patch", "patched",
         "actualizacion", "actualiza", "ahora", "disponible", "parche", "lanzamiento", "final", "stable", "estable"];

    private static readonly HashSet<string> Aggregators = new(StringComparer.Ordinal) { SourceTypes.HackerNews };

    /// <param name="history">Items published in previous editions (never the edition being generated).</param>
    public DedupResult Deduplicate(IEnumerable<Candidate> candidates, IReadOnlyList<SeenEntry> history)
    {
        var merged = MergeBatch(candidates.ToList(), out var batchDuplicates);

        var seenUrls = history.Select(h => h.Id).ToHashSet(StringComparer.Ordinal);
        var result = new List<Candidate>();
        int seenBefore = 0, updates = 0;
        foreach (var item in merged)
        {
            if (seenUrls.Contains(item.Id) || (item.DiscussionUrl is not null && history.Any(h => h.Url == item.DiscussionUrl)))
            {
                seenBefore++;
                continue;
            }
            var key = TextTools.TitleKey(item.Title);
            var similar = history
                .Select(h => (Entry: h, Similarity: TextTools.TitleSimilarity(key, h.TitleKey)))
                .Where(x => x.Similarity >= settings.TitleSimilarity)
                .OrderByDescending(x => x.Similarity)
                .FirstOrDefault();
            if (similar.Entry is null)
            {
                result.Add(item);
                continue;
            }
            if (IsRealUpdate(item, key, similar.Entry))
            {
                updates++;
                result.Add(item with { IsUpdate = true, UpdateOf = similar.Entry.Id });
            }
            else
            {
                seenBefore++;
            }
        }
        return new DedupResult(result, batchDuplicates, seenBefore, updates);
    }

    /// <summary>
    /// A later article about an already published topic only counts as an update when it is at least
    /// <c>UpdateMinHours</c> newer and its title brings a new number/version or an update word.
    /// </summary>
    internal bool IsRealUpdate(Candidate item, string titleKey, SeenEntry previous)
    {
        if (item.PublishedAt - previous.PublishedAt < TimeSpan.FromHours(settings.UpdateMinHours)) return false;
        var newTokens = titleKey.Split(' ').Except(previous.TitleKey.Split(' ')).ToList();
        return newTokens.Any(t => t.Any(char.IsDigit)) || newTokens.Any(t => UpdateWords.Contains(t));
    }

    private List<Candidate> MergeBatch(List<Candidate> items, out int duplicates)
    {
        duplicates = 0;
        var clusters = new List<List<Candidate>>();
        var keys = new List<string>();
        foreach (var group in items.GroupBy(i => i.Id))
        {
            var groupItems = group.ToList();
            var key = TextTools.TitleKey(groupItems[0].Title);
            var index = -1;
            for (var i = 0; i < clusters.Count; i++)
            {
                if (TextTools.TitleSimilarity(key, keys[i]) >= settings.TitleSimilarity) { index = i; break; }
            }
            if (index < 0) { clusters.Add(groupItems); keys.Add(key); }
            else clusters[index].AddRange(groupItems);
        }

        var merged = new List<Candidate>(clusters.Count);
        foreach (var cluster in clusters)
        {
            duplicates += cluster.Count - 1;
            merged.Add(Merge(cluster));
        }
        return merged;
    }

    /// <summary>The original source wins; the rest become related links and lend their community signal.</summary>
    private static Candidate Merge(List<Candidate> cluster)
    {
        if (cluster.Count == 1) return cluster[0];
        var primary = cluster
            .OrderBy(c => Aggregators.Contains(c.SourceType) ? 1 : 0)
            .ThenByDescending(c => c.Reliability)
            .ThenBy(c => c.PublishedAt)
            .First();
        var related = new List<RelatedLink>(primary.Related);
        foreach (var other in cluster.Where(c => !ReferenceEquals(c, primary)))
        {
            var link = other.DiscussionUrl ?? other.Url;
            if (link != primary.Url && related.All(r => r.Url != link))
                related.Add(new RelatedLink(other.SourceId, other.SourceName, link));
        }
        if (primary.DiscussionUrl is not null && related.All(r => r.Url != primary.DiscussionUrl))
            related.Insert(0, new RelatedLink(primary.SourceId, primary.SourceName + " (discusión)", primary.DiscussionUrl));

        var community = cluster.Where(c => c.Points is not null || c.CommentCount is not null)
            .OrderByDescending(c => (c.Points ?? 0) + (c.CommentCount ?? 0))
            .FirstOrDefault();
        var longest = cluster.OrderByDescending(c => c.Content.Length).First();
        var hnSource = cluster.FirstOrDefault(c => c.SourceType == SourceTypes.HackerNews);

        return primary with
        {
            Related = related,
            Points = community?.Points ?? primary.Points,
            CommentCount = community?.CommentCount ?? primary.CommentCount,
            CommunityReference = community?.CommunityReference ?? primary.CommunityReference,
            Content = longest.Content.Length > primary.Content.Length ? longest.Content : primary.Content,
            ExternalId = primary.ExternalId ?? hnSource?.ExternalId,
            SourceTags = primary.SourceTags.Concat(cluster.SelectMany(c => c.SourceTags)).Distinct().Take(5).ToList(),
        };
    }
}
