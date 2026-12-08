using DevRadar.Core.Config;
using DevRadar.Core.Models;
using DevRadar.Core.Text;

namespace DevRadar.Core.Processing;

public sealed class Normalizer(Func<string, string> htmlToText, int maxContentChars)
{
    /// <summary>Returns null when the item cannot be used (bad URL, empty title or no date).</summary>
    public Candidate? Normalize(RawItem raw, SourceDefinition source)
    {
        var canonical = UrlCanonicalizer.Canonicalize(raw.Url);
        var url = UrlCanonicalizer.Clean(raw.Url);
        if (canonical is null || url is null) return null;
        var title = TextTools.CollapseWhitespace(htmlToText(raw.Title));
        if (title.Length == 0 || raw.PublishedAt is null) return null;

        var content = TextTools.CollapseWhitespace(LooksLikeHtml(raw.Content) ? htmlToText(raw.Content) : raw.Content);
        content = TextTools.Truncate(content, maxContentChars);

        return new Candidate
        {
            Id = UrlCanonicalizer.StableId(canonical),
            SourceId = source.Id,
            SourceName = source.Name,
            SourceType = source.Type,
            Title = title,
            Url = url,
            PublishedAt = raw.PublishedAt.Value.ToUniversalTime(),
            Author = string.IsNullOrWhiteSpace(raw.Author) ? null : TextTools.Truncate(TextTools.CollapseWhitespace(raw.Author), 80),
            Content = content,
            Language = raw.Language ?? TextTools.DetectLanguage(title + ". " + content, source.Language),
            Points = raw.Points,
            CommentCount = raw.CommentCount,
            DiscussionUrl = UrlCanonicalizer.Clean(raw.DiscussionUrl),
            ExternalId = raw.ExternalId,
            SourceTags = raw.SourceTags.Select(NormalizeTag).Where(t => t.Length > 0).Distinct().Take(5).ToList(),
            DefaultSection = source.DefaultSection,
            Reliability = source.Reliability,
            CommunityReference = source.Params.CommunityReference,
            ReadingMinutes = raw.ReadingMinutes,
            ContentTypeHint = raw.ContentTypeHint,
            Basis = content.Length >= 500 ? "full" : "excerpt",
        };
    }

    public static string NormalizeTag(string tag)
    {
        var t = TextTools.RemoveDiacritics(tag.Trim().ToLowerInvariant()).Replace(' ', '-');
        return new string(t.Where(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '.' or '#' or '+').ToArray()).Trim('-');
    }

    private static bool LooksLikeHtml(string text) => text.Contains('<') && text.Contains('>');
}
