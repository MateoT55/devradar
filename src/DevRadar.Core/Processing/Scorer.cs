using DevRadar.Core.Config;
using DevRadar.Core.Models;

namespace DevRadar.Core.Processing;

public static class Scorer
{
    /// <summary>
    /// Weighted average of the available factors, each normalized to 0..1, scaled to 0..100.
    /// Missing factors (no AI rating, no community data) are excluded from the denominator.
    /// </summary>
    public static double Score(Candidate c, Classification cl, ScoringWeights w)
    {
        double sum = 0, weights = 0;
        void Add(double? value, double weight)
        {
            if (value is null || weight <= 0) return;
            sum += Math.Clamp(value.Value, 0, 1) * weight;
            weights += weight;
        }
        Add(cl.Relevance / 5.0, w.Relevance);
        Add(cl.Impact / 5.0, w.Impact);
        Add(cl.Actionability / 5.0, w.Actionability);
        Add(c.Reliability, w.Reliability);
        Add(Community(c), w.Community);
        // Nothing relevant for the profile means it should not be published, whatever the rest says.
        if (cl.Relevance == 0) return 0;
        return weights == 0 ? 0 : Math.Round(sum / weights * 100, 1);
    }

    public static double? Community(Candidate c)
    {
        if (c.Points is null && c.CommentCount is null) return null;
        var signal = Math.Max(0, (c.Points ?? 0) + (c.CommentCount ?? 0));
        var reference = Math.Max(1, c.CommunityReference);
        return Math.Min(1, Math.Log(1 + signal) / Math.Log(1 + reference));
    }

    public static string? LevelFor(double score, LevelThresholds t) =>
        score >= t.Must ? Levels.Must
        : score >= t.Important ? Levels.Important
        : score >= t.Optional ? Levels.Optional
        : null;
}

public static class Selector
{
    public static IReadOnlyList<ScoredCandidate> Select(
        IEnumerable<(Candidate Candidate, Classification Classification)> rated,
        ScoringSettings scoring,
        SelectionSettings selection)
    {
        var ordered = rated
            .Select(x => (x.Candidate, x.Classification, Score: Scorer.Score(x.Candidate, x.Classification, scoring.Weights)))
            .Where(x => Scorer.LevelFor(x.Score, scoring.Levels) is not null)
            .OrderByDescending(x => x.Score)
            .ThenByDescending(x => x.Candidate.PublishedAt)
            .ToList();

        var perSource = new Dictionary<string, int>(StringComparer.Ordinal);
        var perSection = new Dictionary<string, int>(StringComparer.Ordinal);
        var chosen = new List<ScoredCandidate>();
        var musts = 0;
        foreach (var x in ordered)
        {
            if (chosen.Count >= selection.MaxItems) break;
            if (perSource.GetValueOrDefault(x.Candidate.SourceId) >= selection.MaxPerSource) continue;
            if (perSection.GetValueOrDefault(x.Classification.Section) >= selection.MaxPerSection) continue;
            perSource[x.Candidate.SourceId] = perSource.GetValueOrDefault(x.Candidate.SourceId) + 1;
            perSection[x.Classification.Section] = perSection.GetValueOrDefault(x.Classification.Section) + 1;

            var level = Scorer.LevelFor(x.Score, scoring.Levels)!;
            if (level == Levels.Must && ++musts > selection.MaxMust) level = Levels.Important;
            chosen.Add(new ScoredCandidate(x.Candidate, x.Classification, x.Score, level));
        }
        return chosen;
    }
}
