namespace DevRadar.Core.Models;

public sealed record Salary(decimal? Min, decimal? Max, string Currency, string Period);

public sealed record JobPosting
{
    public required string Id { get; init; }
    public required string SourceId { get; init; }
    public required string Title { get; init; }
    public string? Company { get; init; }
    public required string Url { get; init; }
    public DateTimeOffset PublishedAt { get; init; }
    /// <summary>Short searchable text used only to compute metrics (never the full posting).</summary>
    public string Text { get; init; } = "";
    public IReadOnlyList<string> Technologies { get; init; } = [];
    public string? Seniority { get; init; }
    public string Modality { get; init; } = "unknown";
    public bool? EnglishRequired { get; init; }
    public Salary? Salary { get; init; }
    public string? Location { get; init; }
}
