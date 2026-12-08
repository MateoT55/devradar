namespace DevRadar.Core.Config;

public sealed class SourcesFile
{
    public int SchemaVersion { get; init; } = 1;
    public IReadOnlyList<SourceDefinition> Sources { get; init; } = [];
}

public sealed class SourceDefinition
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string Type { get; init; } = "";
    public string Url { get; init; } = "";
    public string DefaultSection { get; init; } = "";
    public double Reliability { get; init; }
    public string Language { get; init; } = "en";
    public int MaxItems { get; init; } = 20;
    public bool Enabled { get; init; } = true;
    public string? Notes { get; init; }
    public SourceParams Params { get; init; } = new();
}

/// <summary>Parameters for every adapter type; each adapter reads the ones it understands.</summary>
public sealed class SourceParams
{
    public IReadOnlyList<string> Queries { get; init; } = [];
    public IReadOnlyList<string> Tags { get; init; } = [];
    public string? HnTags { get; init; }
    public int MinPoints { get; init; }
    public int MinComments { get; init; }
    public int? Top { get; init; }
    public IReadOnlyList<string> Repos { get; init; } = [];
    public string? Ecosystem { get; init; }
    public IReadOnlyList<string> Severities { get; init; } = [];
    public string? Provider { get; init; }
    public double CommunityReference { get; init; } = 100;
    public IReadOnlyList<string> IncludeKeywords { get; init; } = [];
    public bool IncludePrereleases { get; init; } = true;
}

public static class SourceTypes
{
    public const string Rss = "rss";
    public const string HackerNews = "hackernews";
    public const string DevTo = "devto";
    public const string GitHubReleases = "github-releases";
    public const string GitHubAdvisories = "github-advisories";
    public const string Jobs = "jobs";

    public static readonly IReadOnlyList<string> All = [Rss, HackerNews, DevTo, GitHubReleases, GitHubAdvisories, Jobs];
}
