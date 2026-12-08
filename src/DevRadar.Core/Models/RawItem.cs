namespace DevRadar.Core.Models;

/// <summary>An item exactly as an adapter returns it, before normalization.</summary>
public sealed record RawItem
{
    public required string SourceId { get; init; }
    public required string Title { get; init; }
    public required string Url { get; init; }
    public DateTimeOffset? PublishedAt { get; init; }
    public string? Author { get; init; }
    /// <summary>Plain text or HTML; normalization turns it into plain text.</summary>
    public string Content { get; init; } = "";
    public string? Language { get; init; }
    public int? Points { get; init; }
    public int? CommentCount { get; init; }
    public string? DiscussionUrl { get; init; }
    public string? ExternalId { get; init; }
    public IReadOnlyList<string> SourceTags { get; init; } = [];
    public int? ReadingMinutes { get; init; }
    public string? ContentTypeHint { get; init; }
}

public sealed record SourceResult
{
    public IReadOnlyList<RawItem> Items { get; init; } = [];
    public IReadOnlyList<JobPosting> Jobs { get; init; } = [];
    public bool NotModified { get; init; }
    public string? ETag { get; init; }
    public string? LastModified { get; init; }

    public static SourceResult Empty { get; } = new();
}
