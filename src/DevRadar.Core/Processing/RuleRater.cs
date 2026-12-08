using DevRadar.Core.Config;
using DevRadar.Core.Models;
using DevRadar.Core.Text;

namespace DevRadar.Core.Processing;

/// <summary>Rough ratings without AI, used to rank candidates before classification and for fallback editions.</summary>
public sealed class RuleRater(Profile profile)
{
    public Classification Rate(Candidate c)
    {
        var text = c.Title + " " + TextTools.Truncate(c.Content, 600);
        int relevance;
        if (TextTools.ContainsAnyPhrase(text, profile.Ignore)) relevance = 0;
        else
        {
            relevance = 2;
            if (profile.PrioritySections.Contains(c.DefaultSection)) relevance++;
            if (TextTools.ContainsAnyPhrase(text, profile.Boost)) relevance++;
            if (TextTools.ContainsAnyPhrase(text, profile.Knows) || TextTools.ContainsAnyPhrase(text, profile.Learning)) relevance++;
            relevance = Math.Min(5, relevance);
        }
        return new Classification
        {
            Id = c.Id,
            Section = c.DefaultSection,
            Tags = c.SourceTags.Take(5).ToList(),
            ContentType = ContentTypes.IsValid(c.ContentTypeHint) ? c.ContentTypeHint! : "news",
            Relevance = relevance,
        };
    }
}
