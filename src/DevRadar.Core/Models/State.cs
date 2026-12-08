namespace DevRadar.Core.Models;

public sealed record SeenEntry(string Id, string Url, string TitleKey, string Date, string SourceId, DateTimeOffset PublishedAt);

public sealed record SeenState
{
    public IReadOnlyList<SeenEntry> Items { get; init; } = [];
}

public sealed record SourceHealthEntry
{
    public string Status { get; init; } = "ok";
    public int ConsecutiveFailures { get; init; }
    public DateTimeOffset? LastSuccess { get; init; }
    public DateTimeOffset? LastFailure { get; init; }
    public string? LastError { get; init; }
    public int LastItemCount { get; init; }
    public string? ETag { get; init; }
    public string? LastModified { get; init; }
    /// <summary>Edition date of the run that stored the validators; they are only reused on later dates.</summary>
    public string? ValidatorsDate { get; init; }
}

public sealed record SourceHealthState
{
    public DateTimeOffset UpdatedAt { get; init; }
    public IReadOnlyDictionary<string, SourceHealthEntry> Sources { get; init; } = new Dictionary<string, SourceHealthEntry>();
}

public sealed record AiUsageDay(string QuotaDay, int Calls, IReadOnlyDictionary<string, int> ByModel, int RateLimited);

public sealed record AiUsageState
{
    public IReadOnlyList<AiUsageDay> Days { get; init; } = [];
}

public sealed record JobsDay
{
    public required string Date { get; init; }
    public IReadOnlyList<JobPosting> Jobs { get; init; } = [];
}
