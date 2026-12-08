namespace DevRadar.Core.Models;

public sealed record CountShare(string Label, int Count, double? Percent);

public sealed record SalaryStat(string Currency, string Period, int Count, decimal Min, decimal Median, decimal Max);

public sealed record JobMetrics
{
    public int Analyzed { get; init; }
    public int DotNetPostings { get; init; }
    public IReadOnlyList<string> Sources { get; init; } = [];
    public required string From { get; init; }
    public required string To { get; init; }
    public bool UsesPercentages { get; init; }
    public IReadOnlyList<CountShare> TopTechnologiesWithDotNet { get; init; } = [];
    public CountShare? Junior { get; init; }
    public IReadOnlyList<CountShare> Modality { get; init; } = [];
    public CountShare? EnglishRequired { get; init; }
    public IReadOnlyList<SalaryStat> Salaries { get; init; } = [];
    public string Disclaimer { get; init; } = "Es una muestra de los avisos de estas fuentes, no todo el mercado.";
}
