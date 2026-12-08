namespace DevRadar.Core.Models;

public sealed record EditionIndex
{
    public int SchemaVersion { get; init; } = 1;
    public DateTimeOffset UpdatedAt { get; init; }
    public IReadOnlyList<DailyIndexEntry> Daily { get; init; } = [];
    public IReadOnlyList<WeeklyIndexEntry> Weekly { get; init; } = [];
}

public sealed record DailyIndexEntry(string Date, string Mode, int Published, string? Headline, DateTimeOffset GeneratedAt);

public sealed record WeeklyIndexEntry(string Week, string From, string To, string Mode, bool Partial, DateTimeOffset GeneratedAt);

public sealed record SearchIndex
{
    public int SchemaVersion { get; init; } = 1;
    public DateTimeOffset UpdatedAt { get; init; }
    public IReadOnlyList<SearchEntry> Items { get; init; } = [];
}

public sealed record SearchEntry(
    string Id, string Date, string Section, string Level, int Score, string Title,
    IReadOnlyList<string> Tags, string SourceId, string SourceName, string Url, string ContentType);
