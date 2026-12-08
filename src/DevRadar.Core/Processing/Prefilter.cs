using DevRadar.Core.Config;
using DevRadar.Core.Models;
using DevRadar.Core.Text;

namespace DevRadar.Core.Processing;

public sealed record PrefilterResult(IReadOnlyList<Candidate> Candidates, IReadOnlyDictionary<string, int> Rejections);

public sealed class Prefilter(PrefilterSettings settings, Profile profile, ScoringSettings scoring, IReadOnlyDictionary<string, SourceDefinition> sources)
{
    public PrefilterResult Apply(IEnumerable<Candidate> items, DateTimeOffset windowStart, DateTimeOffset windowEnd)
    {
        var rejections = new Dictionary<string, int>(StringComparer.Ordinal);
        void Reject(string reason) => rejections[reason] = rejections.GetValueOrDefault(reason) + 1;

        var ignore = profile.Ignore.Concat(settings.IgnoreKeywords).ToList();
        var passed = new List<Candidate>();
        foreach (var c in items)
        {
            // A small tolerance for clocks: items "from the future" by a few minutes are fine.
            if (c.PublishedAt < windowStart || c.PublishedAt > windowEnd.AddHours(1)) { Reject("fecha"); continue; }
            if (!settings.Languages.Contains(c.Language)) { Reject("idioma"); continue; }
            if (c.Title.Length < settings.MinTitleLength) { Reject("título corto"); continue; }
            if (c.Title.Length + c.Content.Length < settings.MinTextLength) { Reject("texto corto"); continue; }
            var head = c.Title + " " + TextTools.Truncate(c.Content, 500);
            if (TextTools.ContainsAnyPhrase(head, ignore)) { Reject("tema ignorado"); continue; }
            if (sources.TryGetValue(c.SourceId, out var src))
            {
                if (src.Params.MinPoints > 0 && c.Points is not null && c.Points < src.Params.MinPoints) { Reject("pocos puntos"); continue; }
                if (src.Params.MinComments > 0 && c.CommentCount is not null && c.CommentCount < src.Params.MinComments) { Reject("pocos comentarios"); continue; }
                if (src.Params.IncludeKeywords.Count > 0 && !TextTools.ContainsAnyPhrase(head, src.Params.IncludeKeywords)) { Reject("fuera de tema"); continue; }
            }
            passed.Add(c);
        }

        return new PrefilterResult(ApplyQuota(passed), rejections);
    }

    /// <summary>Each section gets an equal share first, so one big source cannot fill every slot.</summary>
    private List<Candidate> ApplyQuota(List<Candidate> passed)
    {
        var rater = new RuleRater(profile);
        var ranked = passed
            .Select(c => (Candidate: c, Score: Scorer.Score(c, rater.Rate(c), scoring.Weights)))
            .OrderByDescending(x => x.Score)
            .ThenByDescending(x => x.Candidate.PublishedAt)
            .ToList();
        var max = settings.MaxCandidates;
        var quota = Math.Max(1, max / Sections.All.Count);

        var chosen = new List<Candidate>();
        var chosenIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var section in ranked.GroupBy(x => x.Candidate.DefaultSection))
        {
            foreach (var x in section.Take(quota))
            {
                chosen.Add(x.Candidate);
                chosenIds.Add(x.Candidate.Id);
            }
        }
        foreach (var x in ranked)
        {
            if (chosen.Count >= max) break;
            if (chosenIds.Add(x.Candidate.Id)) chosen.Add(x.Candidate);
        }
        return chosen.Take(max).ToList();
    }
}
