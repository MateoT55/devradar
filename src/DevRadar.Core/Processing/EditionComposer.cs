using DevRadar.Core.Models;
using DevRadar.Core.Text;

namespace DevRadar.Core.Processing;

public static class EditionComposer
{
    public const string FallbackNotice =
        "Edición básica: la IA no estuvo disponible, así que ves los títulos originales ordenados por reglas. La próxima ejecución de hoy intenta completarla.";

    public static EditionItem ToItem(ScoredCandidate s, ItemSummary? summary) => new()
    {
        Id = s.Candidate.Id,
        Section = s.Classification.Section,
        ContentType = s.Classification.ContentType,
        Level = s.Level,
        Score = (int)Math.Round(s.Score),
        Ratings = s.Classification is { Relevance: { } r, Impact: { } i, Actionability: { } a } ? new Ratings(r, i, a) : null,
        Title = summary?.Title ?? s.Candidate.Title,
        OriginalTitle = s.Candidate.Title,
        WhatHappened = summary?.WhatHappened,
        PlainAnalogy = summary?.PlainAnalogy,
        Glossary = summary?.Glossary ?? [],
        WhyItMatters = summary?.WhyItMatters,
        Action = summary?.Action,
        Tags = s.Classification.Tags.Take(5).ToList(),
        Source = new EditionSource(s.Candidate.SourceId, s.Candidate.SourceName),
        Author = s.Candidate.Author,
        Url = s.Candidate.Url,
        Related = s.Candidate.Related,
        PublishedAt = s.Candidate.PublishedAt,
        ReadingMinutes = s.Candidate.ReadingMinutes ?? EstimateReadingMinutes(s.Candidate),
        Basis = s.Candidate.Basis,
        IsUpdate = s.Candidate.IsUpdate,
    };

    public static int EstimateReadingMinutes(Candidate c)
    {
        var words = TextTools.CountWords(c.Content);
        return words < 50 ? 0 : Math.Max(1, (int)Math.Round(words / 220.0));
    }

    public static int CountWords(EditionItem item) =>
        TextTools.CountWords(item.Title)
        + TextTools.CountWords(item.WhatHappened)
        + TextTools.CountWords(item.PlainAnalogy)
        + item.Glossary.Sum(g => TextTools.CountWords(g.Term) + TextTools.CountWords(g.Meaning))
        + TextTools.CountWords(item.WhyItMatters)
        + TextTools.CountWords(item.Action?.Text);

    public static int CountWords(DailyBrief brief) =>
        TextTools.CountWords(brief.Headline) + TextTools.CountWords(brief.Conclusion);

    /// <summary>Drops the lowest scored items, optional first, until the edition fits in the word budget.</summary>
    public static IReadOnlyList<EditionItem> FitWordBudget(IReadOnlyList<EditionItem> items, int briefWords, int maxWords)
    {
        var kept = items.ToList();
        while (kept.Count > 0 && briefWords + kept.Sum(CountWords) > maxWords)
        {
            var victim = kept
                .OrderBy(i => i.Level switch { Levels.Optional => 0, Levels.Important => 1, _ => 2 })
                .ThenBy(i => i.Score)
                .First();
            kept.Remove(victim);
        }
        return kept;
    }

    public static IReadOnlyList<EditionItem> Order(IEnumerable<EditionItem> items) =>
        items.OrderBy(i => i.Level switch { Levels.Must => 0, Levels.Important => 1, _ => 2 })
             .ThenByDescending(i => i.Score)
             .ToList();
}
