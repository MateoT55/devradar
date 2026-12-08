namespace DevRadar.Core.Config;

public sealed class Settings
{
    public int SchemaVersion { get; init; } = 1;
    public string RepositoryUrl { get; init; } = "";
    public string TimeZone { get; init; } = "America/Argentina/Buenos_Aires";
    public CollectionSettings Collection { get; init; } = new();
    public DedupSettings Dedup { get; init; } = new();
    public PrefilterSettings Prefilter { get; init; } = new();
    public SelectionSettings Selection { get; init; } = new();
    public ScoringSettings Scoring { get; init; } = new();
    public AiSettings Ai { get; init; } = new();
    public WeeklySettings Weekly { get; init; } = new();
}

public sealed class CollectionSettings
{
    public int MaxParallelSources { get; init; } = 5;
    public int MaxConcurrentPerHost { get; init; } = 1;
    public int TimeoutSeconds { get; init; } = 20;
    public int Retries { get; init; } = 2;
    public int WindowHours { get; init; } = 36;
    public int FirstRunWindowHours { get; init; } = 72;
    public int FailuresBeforeProblem { get; init; } = 5;
    public int HnTopComments { get; init; } = 10;
    public int MinContentChars { get; init; } = 500;
    public int MaxArticleChars { get; init; } = 8000;
    public int MaxStoredExcerptChars { get; init; } = 1500;
}

public sealed class DedupSettings
{
    public int HistoryDays { get; init; } = 45;
    public double TitleSimilarity { get; init; } = 0.6;
    public int UpdateMinHours { get; init; } = 24;
}

public sealed class PrefilterSettings
{
    public int MaxCandidates { get; init; } = 120;
    public int MinTitleLength { get; init; } = 12;
    public int MinTextLength { get; init; } = 40;
    public IReadOnlyList<string> Languages { get; init; } = ["es", "en"];
    public IReadOnlyList<string> IgnoreKeywords { get; init; } = [];
}

public sealed class SelectionSettings
{
    public int MaxItems { get; init; } = 10;
    public int MaxPerSource { get; init; } = 3;
    public int MaxPerSection { get; init; } = 4;
    public int MaxMust { get; init; } = 3;
    public int MaxWords { get; init; } = 1000;
}

public sealed class ScoringSettings
{
    public ScoringWeights Weights { get; init; } = new();
    public LevelThresholds Levels { get; init; } = new();
}

public sealed class ScoringWeights
{
    public double Relevance { get; init; } = 35;
    public double Impact { get; init; } = 25;
    public double Actionability { get; init; } = 20;
    public double Reliability { get; init; } = 10;
    public double Community { get; init; } = 10;
}

public sealed class LevelThresholds
{
    public double Must { get; init; } = 80;
    public double Important { get; init; } = 60;
    public double Optional { get; init; } = 40;
}

public sealed class AiSettings
{
    /// <summary>Models in order of preference for summaries, the daily conclusion and the weekly report.</summary>
    public IReadOnlyList<AiModel> Models { get; init; } = [];
    /// <summary>Models for classification (many short calls). Empty means the same list as <see cref="Models"/>.</summary>
    public IReadOnlyList<AiModel> ClassifyModels { get; init; } = [];
    public double Temperature { get; init; } = 0.2;
    public int MaxCallsDaily { get; init; } = 15;
    public int MaxCallsWeekly { get; init; } = 5;
    public int MaxCallsPerQuotaDay { get; init; } = 20;
    public int MinSecondsBetweenCalls { get; init; } = 10;
    public int ClassifyBatchSize { get; init; } = 20;
    public int SummarizeBatchSize { get; init; } = 5;
    public int MaxRetryWaitSeconds { get; init; } = 60;
    public int RequestTimeoutSeconds { get; init; } = 120;
    public string QuotaTimeZone { get; init; } = "America/Los_Angeles";
    public string Endpoint { get; init; } = "https://generativelanguage.googleapis.com/v1beta/";
}

public sealed class WeeklySettings
{
    public int MaxWords { get; init; } = 2500;
    public int MinEditionsForFull { get; init; } = 3;
    public int FallbackTopItems { get; init; } = 10;
    public int JobsMinForPercent { get; init; } = 20;
    public int TrendHistoryWeeks { get; init; } = 3;
}

public sealed class AiModel
{
    public string Id { get; init; } = "";
    /// <summary>Optional thinkingConfig.thinkingLevel; each model accepts different minimums.</summary>
    public string? ThinkingLevel { get; init; }
    /// <summary>Optional per-model cap for the provider's quota day (free tier limits differ by model).</summary>
    public int? MaxCallsPerQuotaDay { get; init; }
}
