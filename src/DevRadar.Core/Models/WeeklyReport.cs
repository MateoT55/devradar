namespace DevRadar.Core.Models;

public sealed record WeeklyReport
{
    public int SchemaVersion { get; init; } = 1;
    public string Type { get; init; } = "weekly";
    public required string Week { get; init; }
    public required string From { get; init; }
    public required string To { get; init; }
    public required DateTimeOffset GeneratedAt { get; init; }
    public required string Mode { get; init; }
    public string? Model { get; init; }
    public bool Partial { get; init; }
    public string? Notice { get; init; }
    public IReadOnlyList<string> Editions { get; init; } = [];
    public int Words { get; init; }
    public IReadOnlyList<WeeklyClaim> Summary { get; init; } = [];
    public IReadOnlyList<WeeklyTopic> TopTopics { get; init; } = [];
    public IReadOnlyList<WeeklyTrend> Trends { get; init; } = [];
    public WeeklySection? MyArea { get; init; }
    public WeeklySection? AiWorld { get; init; }
    public WeeklySection? JobMarket { get; init; }
    public IReadOnlyList<WeeklySection> Others { get; init; } = [];
    public WeeklyConclusion? Conclusion { get; init; }
    public JobMetrics? JobMetrics { get; init; }
    /// <summary>Every item cited by the report, so the site can link ids without loading each day.</summary>
    public IReadOnlyList<WeeklyItemRef> Items { get; init; } = [];
}

public sealed record WeeklyClaim(string Text, IReadOnlyList<string> ItemIds);

public sealed record WeeklyTopic(string Title, string Text, IReadOnlyList<string> ItemIds);

public sealed record WeeklyTrend(string Topic, string Text, IReadOnlyList<string> Tags, string Direction, IReadOnlyList<string> ItemIds);

public sealed record WeeklySection(string Key, string Title, IReadOnlyList<WeeklyClaim> Claims);

public sealed record WeeklyAdvice(string What, string Why, IReadOnlyList<string> ItemIds);

public sealed record WeeklyConclusion(
    IReadOnlyList<WeeklyAdvice> Learn,
    WeeklyAdvice? Try,
    IReadOnlyList<WeeklyAdvice> Ignore);

public sealed record WeeklyItemRef(string Id, string Date, string Title, string Url, string Section, string Level, int Score, string SourceName);
