namespace DevRadar.Core.Models;

public sealed record DailyEdition
{
    public int SchemaVersion { get; init; } = 1;
    public string Type { get; init; } = "daily";
    public required string Date { get; init; }
    public required DateTimeOffset GeneratedAt { get; init; }
    public required string Mode { get; init; }
    public string? Model { get; init; }
    public string? Notice { get; init; }
    public required EditionStats Stats { get; init; }
    public required DailyBrief Brief { get; init; }
    public IReadOnlyList<EditionItem> Items { get; init; } = [];
}

public sealed record EditionStats
{
    public int SourcesOk { get; init; }
    public int SourcesFailed { get; init; }
    public int Collected { get; init; }
    public int Candidates { get; init; }
    public int Published { get; init; }
    public int AiCalls { get; init; }
    public int Words { get; init; }
}

public sealed record DailyBrief
{
    public string? Headline { get; init; }
    public string? Conclusion { get; init; }
    public IReadOnlyList<string> ItemIds { get; init; } = [];
}

public sealed record EditionSource(string Id, string Name);

public sealed record EditionItem
{
    public required string Id { get; init; }
    public required string Section { get; init; }
    public required string ContentType { get; init; }
    public required string Level { get; init; }
    public required int Score { get; init; }
    public Ratings? Ratings { get; init; }
    public required string Title { get; init; }
    public required string OriginalTitle { get; init; }
    public string? WhatHappened { get; init; }
    public string? PlainAnalogy { get; init; }
    public IReadOnlyList<GlossaryEntry> Glossary { get; init; } = [];
    public string? WhyItMatters { get; init; }
    public ItemAction? Action { get; init; }
    public IReadOnlyList<string> Tags { get; init; } = [];
    public required EditionSource Source { get; init; }
    public string? Author { get; init; }
    public required string Url { get; init; }
    public IReadOnlyList<RelatedLink> Related { get; init; } = [];
    public required DateTimeOffset PublishedAt { get; init; }
    public int? ReadingMinutes { get; init; }
    public required string Basis { get; init; }
    public bool IsUpdate { get; init; }
}
