using DevRadar.Core;
using DevRadar.Core.Config;
using DevRadar.Core.Models;

namespace DevRadar.Tests;

internal static class TestData
{
    public static string Fixture(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));

    public static readonly DateTimeOffset Now = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);

    public static Candidate Candidate(string title, string url = "https://example.com/a", string source = "src", string section = Sections.DotNet,
        double reliability = 0.8, int? points = null, int? comments = null, string type = SourceTypes.Rss, string content = "Some content about the topic.",
        DateTimeOffset? published = null) => new()
    {
        Id = Core.Text.UrlCanonicalizer.StableId(Core.Text.UrlCanonicalizer.Canonicalize(url)!),
        SourceId = source,
        SourceName = source,
        SourceType = type,
        Title = title,
        Url = Core.Text.UrlCanonicalizer.Canonicalize(url)!,
        PublishedAt = published ?? Now.AddHours(-2),
        Content = content,
        DefaultSection = section,
        Reliability = reliability,
        Points = points,
        CommentCount = comments,
        CommunityReference = 100,
    };

    public static Classification Rated(Candidate c, int relevance, int impact, int actionability, string? section = null) => new()
    {
        Id = c.Id,
        Section = section ?? c.DefaultSection,
        ContentType = "news",
        Relevance = relevance,
        Impact = impact,
        Actionability = actionability,
    };

    public static Profile Profile() => new()
    {
        Role = "Backend .NET",
        Level = "junior",
        Region = "Argentina",
        Knows = ["C#", "ASP.NET Core"],
        Learning = ["testing"],
        Goals = ["primer trabajo"],
        PrioritySections = [Sections.DotNet, Sections.Ai],
        Boost = ["EF Core"],
        Ignore = ["precios de criptomonedas", "bitcoin price"],
    };
}
