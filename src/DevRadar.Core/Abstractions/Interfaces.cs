using DevRadar.Core.Config;
using DevRadar.Core.Models;

namespace DevRadar.Core.Abstractions;

public sealed record CollectionContext(
    DateTimeOffset WindowStart,
    DateTimeOffset WindowEnd,
    SourceHealthEntry? PreviousHealth,
    bool UseConditionalRequests);

public interface INewsSource
{
    string Type { get; }
    Task<SourceResult> CollectAsync(SourceDefinition source, CollectionContext context, CancellationToken cancellationToken);
}

public sealed record AiRequest(string Purpose, string SystemPrompt, string UserContent, string JsonSchema, double Temperature);

public sealed record AiResponse(string Json, string Model);

public interface IAiClient
{
    /// <summary>Sends one generation request to one model. Throws <see cref="AiRateLimitedException"/> on 429.</summary>
    Task<AiResponse> GenerateAsync(AiModel model, AiRequest request, CancellationToken cancellationToken);
}

public sealed class AiRateLimitedException(string message, TimeSpan? retryAfter) : Exception(message)
{
    public TimeSpan? RetryAfter { get; } = retryAfter;
}

public sealed class AiUnavailableException(string message, Exception? inner = null, bool transient = false) : Exception(message, inner)
{
    /// <summary>True for overload or network errors that usually go away within seconds (HTTP 5xx).</summary>
    public bool Transient { get; } = transient;
}

public interface IEditionStore
{
    Task<DailyEdition?> LoadDailyAsync(string date, CancellationToken ct);
    Task SaveDailyAsync(DailyEdition edition, CancellationToken ct);
    Task<IReadOnlyList<string>> ListDailyDatesAsync(CancellationToken ct);
    Task<WeeklyReport?> LoadWeeklyAsync(string week, CancellationToken ct);
    Task SaveWeeklyAsync(WeeklyReport report, CancellationToken ct);
    Task<EditionIndex> LoadIndexAsync(CancellationToken ct);
    Task SaveIndexAsync(EditionIndex index, CancellationToken ct);
    Task<SearchIndex> LoadSearchIndexAsync(CancellationToken ct);
    Task SaveSearchIndexAsync(SearchIndex index, CancellationToken ct);
    Task<SeenState> LoadSeenAsync(CancellationToken ct);
    Task SaveSeenAsync(SeenState state, CancellationToken ct);
    Task<SourceHealthState> LoadSourceHealthAsync(CancellationToken ct);
    Task SaveSourceHealthAsync(SourceHealthState state, CancellationToken ct);
    Task<AiUsageState> LoadAiUsageAsync(CancellationToken ct);
    Task SaveAiUsageAsync(AiUsageState state, CancellationToken ct);
    Task<JobsDay?> LoadJobsAsync(string date, CancellationToken ct);
    Task SaveJobsAsync(JobsDay day, CancellationToken ct);
}
