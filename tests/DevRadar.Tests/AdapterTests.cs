using DevRadar.Pipeline.Http;
using DevRadar.Pipeline.Sources;
using static DevRadar.Tests.TestData;

namespace DevRadar.Tests;

public class AdapterTests
{
    [Fact]
    public void Rss_parses_items_content_author_and_tags()
    {
        var items = RssSource.Parse(Fixture("rss-valid.xml"), "blog");
        Assert.Equal(2, items.Count);
        var first = items[0];
        Assert.Equal("EF Core 10 makes bulk updates faster", first.Title);
        Assert.Equal("Jane Dev", first.Author);
        Assert.Contains("40 percent", first.Content);
        Assert.Contains("EF Core", first.SourceTags);
        Assert.Equal(new DateTimeOffset(2026, 12, 7, 15, 0, 0, TimeSpan.Zero), first.PublishedAt);
    }

    [Fact]
    public void Atom_is_supported()
    {
        var item = Assert.Single(RssSource.Parse(Fixture("atom-valid.xml"), "atom"));
        Assert.Equal("https://atom.example.com/resilient", item.Url);
        Assert.Equal("Martin", item.Author);
    }

    [Fact]
    public void Odd_dates_fall_back_to_the_tolerant_reader()
    {
        var items = RssSource.Parse(Fixture("rss-odd-dates.xml"), "odd");
        Assert.Equal(new DateTimeOffset(2026, 12, 7, 15, 0, 0, TimeSpan.Zero), items[0].PublishedAt);
        Assert.Null(items[1].PublishedAt);
    }

    [Fact]
    public void Broken_feed_throws_a_source_error() =>
        Assert.Throws<SourceHttpException>(() => RssSource.Parse(Fixture("rss-broken.xml"), "broken"));

    [Fact]
    public void Hacker_news_hits_have_discussion_links_and_points()
    {
        var items = HackerNewsSource.ParseHits(Fixture("hn-search.json"), "hn").ToList();
        Assert.Equal(2, items.Count);
        Assert.Equal("https://blog.example.com/efcore-bulk", items[0].Url);
        Assert.Equal(320, items[0].Points);
        Assert.Equal("https://news.ycombinator.com/item?id=222", items[1].Url);
        Assert.Equal("discussion", items[1].ContentTypeHint);
    }

    [Fact]
    public void Hacker_news_top_comments_are_plain_text_and_capped()
    {
        var comments = HnComments.Parse(Fixture("hn-item.json"), 10);
        Assert.Equal(2, comments.Count);
        Assert.DoesNotContain("<p>", comments[0]);
        Assert.Single(HnComments.Parse(Fixture("hn-item.json"), 1));
    }

    [Fact]
    public void Devto_articles()
    {
        var item = Assert.Single(DevToSource.Parse(Fixture("devto.json"), "devto"));
        Assert.Equal(42, item.Points);
        Assert.Equal(6, item.ReadingMinutes);
        Assert.Equal("Ana", item.Author);
    }

    [Fact]
    public void Github_releases_skip_drafts()
    {
        var item = Assert.Single(GitHubReleasesSource.Parse(Fixture("github-releases.json"), "gh", "dotnet/efcore", true));
        Assert.StartsWith("dotnet/efcore: EF Core 10.0.1", item.Title);
        Assert.Equal("release", item.ContentTypeHint);
    }

    [Fact]
    public void Github_advisories_filter_by_severity()
    {
        var item = Assert.Single(GitHubAdvisoriesSource.Parse(Fixture("github-advisories.json"), "adv", ["high", "critical"]));
        Assert.Contains("Example.Package", item.Title);
        Assert.Equal("security", item.ContentTypeHint);
    }

    [Fact]
    public void Getonboard_and_remotive_postings()
    {
        var gob = Assert.Single(JobsSource.ParseGetOnBoard(Fixture("getonbrd.json"), "gob"));
        Assert.Equal("junior", gob.Seniority);
        Assert.Equal("remote", gob.Modality);
        Assert.Equal("USD", gob.Salary!.Currency);
        Assert.Contains("Azure", gob.Technologies);
        Assert.True(gob.EnglishRequired);

        var rem = Assert.Single(JobsSource.ParseRemotive(Fixture("remotive.json"), "rem"));
        Assert.Equal("senior", rem.Seniority);
        Assert.Equal("year", rem.Salary!.Period);
        Assert.True(rem.EnglishRequired);
    }

    [Fact]
    public void Robots_txt_longest_match_wins()
    {
        var robots = RobotsTxt.Parse("User-agent: *\nDisallow: /private\nAllow: /private/ok\n\nUser-agent: OtherBot\nDisallow: /", "DevRadar");
        Assert.True(robots.IsAllowed("/blog/post"));
        Assert.False(robots.IsAllowed("/private/x"));
        Assert.True(robots.IsAllowed("/private/ok/page"));
        Assert.False(RobotsTxt.Parse("User-agent: devradar\nDisallow: /", "DevRadar").IsAllowed("/x"));
    }

    [Fact]
    public void Html_page_text_skips_navigation_and_scripts()
    {
        var text = HtmlText.FromPage("<html><body><nav>Menu Home</nav><article><h1>Title</h1><p>First paragraph.</p><script>evil()</script><p>Second.</p></article><footer>Copyright</footer></body></html>");
        Assert.Equal("Title First paragraph. Second.", text);
    }
}
