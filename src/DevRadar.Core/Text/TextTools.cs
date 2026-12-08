using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace DevRadar.Core.Text;

public static partial class TextTools
{
    private static readonly HashSet<string> StopWords = new(StringComparer.Ordinal)
    {
        "the", "a", "an", "of", "to", "in", "and", "or", "for", "on", "with", "is", "are", "at", "by", "from",
        "how", "why", "what", "your", "you", "this", "that", "it", "its", "be", "as", "new", "now",
        "el", "la", "los", "las", "un", "una", "de", "del", "y", "o", "en", "con", "por", "para", "que", "es",
        "se", "su", "sus", "al", "lo", "como", "mas", "nuevo", "nueva",
    };

    private static readonly HashSet<string> EnglishMarkers = new(StringComparer.Ordinal)
    {
        "the", "and", "of", "to", "is", "in", "that", "for", "with", "you", "this", "are", "it", "on", "was", "be", "have", "from", "we", "can",
    };

    private static readonly HashSet<string> SpanishMarkers = new(StringComparer.Ordinal)
    {
        "el", "la", "de", "que", "y", "en", "los", "las", "del", "por", "para", "con", "una", "es", "se", "su", "al", "como", "pero", "más",
    };

    private static readonly HashSet<string> OtherMarkers = new(StringComparer.Ordinal)
    {
        // Portuguese, French, German, Italian: enough to reject clearly foreign texts.
        "não", "você", "uma", "também", "les", "des", "est", "une", "pour", "dans", "und", "der", "die", "das", "ist", "nicht", "mit", "il", "della", "sono",
    };

    public static string CollapseWhitespace(string? text) =>
        string.IsNullOrEmpty(text) ? "" : WhitespaceRegex().Replace(WebUtility.HtmlDecode(text), " ").Trim();

    public static string Truncate(string text, int maxChars)
    {
        if (text.Length <= maxChars) return text;
        var cut = text.LastIndexOf(' ', Math.Max(0, maxChars - 1), Math.Min(maxChars, 80));
        return (cut > 0 ? text[..cut] : text[..maxChars]).TrimEnd() + "…";
    }

    public static string RemoveDiacritics(string text)
    {
        var normalized = text.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(normalized.Length);
        foreach (var c in normalized)
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(c);
        return sb.ToString().Normalize(NormalizationForm.FormC);
    }

    public static IReadOnlyList<string> Tokens(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return [];
        var clean = RemoveDiacritics(text.ToLowerInvariant());
        return TokenRegex().Matches(clean).Select(m => m.Value).ToList();
    }

    /// <summary>Order-independent key of the meaningful words of a title.</summary>
    public static string TitleKey(string title) =>
        string.Join(' ', Tokens(title).Where(t => !StopWords.Contains(t)).Distinct().Order(StringComparer.Ordinal));

    /// <summary>Jaccard similarity between two title keys.</summary>
    public static double TitleSimilarity(string keyA, string keyB)
    {
        var a = keyA.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.Ordinal);
        var b = keyB.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.Ordinal);
        if (a.Count == 0 || b.Count == 0) return 0;
        // Very short titles share words by accident; demand a minimum of overlap.
        var intersection = a.Intersect(b).Count();
        if (intersection < 3) return a.SetEquals(b) && a.Count >= 2 ? 1 : 0;
        return (double)intersection / a.Union(b).Count();
    }

    /// <summary>Returns "es", "en" or "other" using stop-word frequency. Falls back to the hint when the text is too short.</summary>
    public static string DetectLanguage(string text, string? hint)
    {
        var tokens = Tokens(text).Take(400).ToList();
        if (tokens.Count < 8) return hint ?? "en";
        var en = tokens.Count(EnglishMarkers.Contains);
        var es = tokens.Count(t => SpanishMarkers.Contains(t) || t == "mas");
        var other = tokens.Count(OtherMarkers.Contains);
        if (other > en && other > es) return "other";
        if (en == 0 && es == 0) return hint ?? "other";
        return es > en ? "es" : "en";
    }

    public static int CountWords(string? text) =>
        string.IsNullOrWhiteSpace(text) ? 0 : WordRegex().Count(text);

    public static bool ContainsAnyPhrase(string text, IEnumerable<string> phrases)
    {
        var haystack = " " + string.Join(' ', Tokens(text)) + " ";
        foreach (var phrase in phrases)
        {
            var needle = string.Join(' ', Tokens(phrase));
            if (needle.Length > 0 && haystack.Contains(" " + needle + " ", StringComparison.Ordinal)) return true;
        }
        return false;
    }

    public static bool ContainsUrl(string? text) =>
        !string.IsNullOrEmpty(text) && UrlLikeRegex().IsMatch(text);

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();

    [GeneratedRegex(@"[a-z0-9#+]+(?:[.\-][a-z0-9#+]+)*")]
    private static partial Regex TokenRegex();

    [GeneratedRegex(@"\S+")]
    private static partial Regex WordRegex();

    // Scheme and www. in any case; bare domains only with a lowercase TLD, so names like "ASP.NET" are not links.
    [GeneratedRegex(@"((?i:https?://|www\.)|\b[A-Za-z0-9-]+\.(com|net|org|io|dev|ai|app|co|tech|ar)(/|\b))")]
    private static partial Regex UrlLikeRegex();
}
