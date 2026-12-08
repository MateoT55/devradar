using DevRadar.Core;
using DevRadar.Core.Config;
using DevRadar.Core.Models;
using DevRadar.Core.Processing;
using DevRadar.Core.Text;
using static DevRadar.Tests.TestData;

namespace DevRadar.Tests;

public class DeduplicatorTests
{
    private readonly Deduplicator _dedup = new(new DedupSettings());

    [Fact]
    public void Same_url_from_blog_and_hn_keeps_the_original_source_and_community_signal()
    {
        var blog = Candidate("EF Core 10 makes bulk updates faster", "https://blog.example.com/efcore?utm_source=rss", source: "blog");
        var hn = Candidate("EF Core 10 makes bulk updates faster", "https://blog.example.com/efcore", source: "hn", type: SourceTypes.HackerNews, points: 300, comments: 50, reliability: 0.6)
            with { DiscussionUrl = "https://news.ycombinator.com/item?id=1" };

        var result = _dedup.Deduplicate([hn, blog], []);

        var item = Assert.Single(result.Items);
        Assert.Equal("blog", item.SourceId);
        Assert.Equal(300, item.Points);
        Assert.Contains(item.Related, r => r.Url == "https://news.ycombinator.com/item?id=1");
        Assert.Equal(1, result.DuplicatesInBatch);
    }

    [Fact]
    public void Similar_titles_from_different_urls_are_merged()
    {
        var a = Candidate("Microsoft releases .NET 10 with new JIT improvements", "https://a.example.com/x", source: "a", reliability: 0.9);
        var b = Candidate(".NET 10 released by Microsoft: new JIT improvements", "https://b.example.com/y", source: "b", reliability: 0.5);
        var result = _dedup.Deduplicate([a, b], []);
        var item = Assert.Single(result.Items);
        Assert.Equal("a", item.SourceId);
        Assert.Single(item.Related);
    }

    [Fact]
    public void Items_seen_in_previous_editions_are_dropped()
    {
        var c = Candidate("Something already published", "https://example.com/seen");
        var history = new[] { new SeenEntry(c.Id, c.Url, TextTools.TitleKey(c.Title), "2026-12-01", "src", Now.AddDays(-7)) };
        var result = _dedup.Deduplicate([c], history);
        Assert.Empty(result.Items);
        Assert.Equal(1, result.SeenBefore);
    }

    [Fact]
    public void Real_novelty_on_a_published_topic_enters_as_update()
    {
        var oldKey = TextTools.TitleKey("Critical vulnerability found in Example.Package library");
        var history = new[] { new SeenEntry("aaaaaaaaaaaa", "https://example.com/old", oldKey, "2026-12-05", "src", Now.AddDays(-3)) };
        var update = Candidate("Critical vulnerability found in Example.Package library now patched in 2.1", "https://example.com/new");
        var rehash = Candidate("Critical vulnerability found in Example.Package library", "https://other.example.com/copy");

        var item = Assert.Single(_dedup.Deduplicate([update], history).Items);
        Assert.True(item.IsUpdate);
        Assert.Equal("aaaaaaaaaaaa", item.UpdateOf);

        // The same story retold by another site without anything new is a duplicate.
        Assert.Empty(_dedup.Deduplicate([rehash], history).Items);
    }
}

public class ScoringTests
{
    private static readonly ScoringSettings Scoring = new();

    [Fact]
    public void Score_uses_all_factors()
    {
        var c = Candidate("t", points: 100, comments: 0, reliability: 1);
        var score = Scorer.Score(c, Rated(c, 5, 5, 5), Scoring.Weights);
        Assert.Equal(100, score);
    }

    [Fact]
    public void Missing_community_factor_is_excluded_from_the_denominator()
    {
        var c = Candidate("t", reliability: 1);
        // relevance 5 (35), impact 0 (25), actionability 0 (20), reliability 1 (10); community absent
        var score = Scorer.Score(c, Rated(c, 5, 0, 0), Scoring.Weights);
        Assert.Equal(Math.Round(45.0 / 90 * 100, 1), score);
    }

    [Fact]
    public void Zero_relevance_is_never_published()
    {
        var c = Candidate("t", reliability: 1, points: 1000);
        Assert.Equal(0, Scorer.Score(c, Rated(c, 0, 5, 5), Scoring.Weights));
    }

    [Theory]
    [InlineData(80, Levels.Must)]
    [InlineData(79.9, Levels.Important)]
    [InlineData(60, Levels.Important)]
    [InlineData(40, Levels.Optional)]
    [InlineData(39.9, null)]
    public void Level_thresholds(double score, string? level) => Assert.Equal(level, Scorer.LevelFor(score, Scoring.Levels));

    [Fact]
    public void Selection_respects_caps_and_demotes_extra_musts()
    {
        var rated = new List<(Candidate, Classification)>();
        for (var i = 0; i < 6; i++)
        {
            var c = Candidate($"Same source item {i}", $"https://a.example.com/{i}", source: "a", section: Sections.DotNet, reliability: 1);
            rated.Add((c, Rated(c, 5, 5, 5)));
        }
        for (var i = 0; i < 6; i++)
        {
            var c = Candidate($"Other item {i}", $"https://b{i}.example.com/x", source: "b" + i, section: Sections.Ai, reliability: 1);
            rated.Add((c, Rated(c, 4, 4, 4)));
        }
        var low = Candidate("Low", "https://low.example.com", source: "low", section: Sections.General, reliability: 0);
        rated.Add((low, Rated(low, 1, 0, 0)));

        var selected = Selector.Select(rated, Scoring, new SelectionSettings());

        Assert.Equal(3, selected.Count(s => s.Candidate.SourceId == "a"));
        Assert.Equal(4, selected.Count(s => s.Classification.Section == Sections.Ai));
        Assert.True(selected.Count(s => s.Level == Levels.Must) <= 3);
        Assert.DoesNotContain(selected, s => s.Candidate.SourceId == "low");
        Assert.True(selected.Count <= 10);
    }

    [Fact]
    public void Selection_can_be_empty() =>
        Assert.Empty(Selector.Select([], Scoring, new SelectionSettings()));
}

public class PrefilterTests
{
    private static Prefilter Make(PrefilterSettings? settings = null) =>
        new(settings ?? new PrefilterSettings { Languages = ["es", "en"] }, Profile(), new ScoringSettings(), new Dictionary<string, SourceDefinition>());

    [Fact]
    public void Drops_old_foreign_ignored_and_short_items()
    {
        var ok = Candidate("A good title about EF Core performance", "https://e.com/1");
        var old = Candidate("A good but very old title here", "https://e.com/2", published: Now.AddDays(-5));
        var foreign = Candidate("Ein Titel auf Deutsch über etwas", "https://e.com/3") with { Language = "other" };
        var ignored = Candidate("Today's bitcoin price explained simply", "https://e.com/4");
        var shortOne = Candidate("Short", "https://e.com/5");

        var result = Make().Apply([ok, old, foreign, ignored, shortOne], Now.AddHours(-36), Now);

        Assert.Equal([ok.Id], result.Candidates.Select(c => c.Id));
        Assert.Equal(1, result.Rejections["fecha"]);
        Assert.Equal(1, result.Rejections["idioma"]);
        Assert.Equal(1, result.Rejections["tema ignorado"]);
        Assert.Equal(1, result.Rejections["título corto"]);
    }

    [Fact]
    public void Section_quota_keeps_small_sections_when_a_big_source_floods()
    {
        var items = Enumerable.Range(0, 50).Select(i => Candidate($"Hacker News item number {i}", $"https://hn.example.com/{i}", source: "hn", section: Sections.General, points: 500))
            .Append(Candidate("A small freelance blog post about pricing", "https://small.example.com/x", source: "small", section: Sections.Freelance, reliability: 0.3))
            .ToList();
        var result = Make(new PrefilterSettings { MaxCandidates = 16, Languages = ["en", "es"] }).Apply(items, Now.AddHours(-36), Now);
        Assert.Equal(16, result.Candidates.Count);
        Assert.Contains(result.Candidates, c => c.SourceId == "small");
    }
}
