namespace DevRadar.Core.Models;

public sealed record RelatedLink(string SourceId, string SourceName, string Url);

/// <summary>A normalized, deduplicated item that may end up in an edition.</summary>
public sealed record Candidate
{
    public required string Id { get; init; }
    public required string SourceId { get; init; }
    public required string SourceName { get; init; }
    public required string SourceType { get; init; }
    public required string Title { get; init; }
    public required string Url { get; init; }
    public required DateTimeOffset PublishedAt { get; init; }
    public string? Author { get; init; }
    public string Content { get; init; } = "";
    public string Language { get; init; } = "en";
    public int? Points { get; init; }
    public int? CommentCount { get; init; }
    public string? DiscussionUrl { get; init; }
    public string? ExternalId { get; init; }
    public IReadOnlyList<string> SourceTags { get; init; } = [];
    public string DefaultSection { get; init; } = Sections.General;
    public double Reliability { get; init; }
    public double CommunityReference { get; init; } = 100;
    public int? ReadingMinutes { get; init; }
    public string? ContentTypeHint { get; init; }
    public IReadOnlyList<RelatedLink> Related { get; init; } = [];
    public bool IsUpdate { get; init; }
    public string? UpdateOf { get; init; }
    public IReadOnlyList<string> TopComments { get; init; } = [];
    public string Basis { get; init; } = "excerpt";
}

public sealed record Ratings(int Relevance, int Impact, int Actionability);

public sealed record Classification
{
    public required string Id { get; init; }
    public required string Section { get; init; }
    public IReadOnlyList<string> Tags { get; init; } = [];
    public required string ContentType { get; init; }
    public int? Relevance { get; init; }
    public int? Impact { get; init; }
    public int? Actionability { get; init; }
    public string? RelevanceWhy { get; init; }
    public string? ImpactWhy { get; init; }
    public string? ActionabilityWhy { get; init; }
}

public sealed record ScoredCandidate(Candidate Candidate, Classification Classification, double Score, string Level);

public sealed record GlossaryEntry(string Term, string Meaning);

public sealed record ItemAction(string Type, string Text);

public sealed record ItemSummary
{
    public required string Id { get; init; }
    public required string Title { get; init; }
    public required string WhatHappened { get; init; }
    public string? PlainAnalogy { get; init; }
    public IReadOnlyList<GlossaryEntry> Glossary { get; init; } = [];
    public required string WhyItMatters { get; init; }
    public required ItemAction Action { get; init; }
}
