using System.Text;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using DevRadar.Core.Text;

namespace DevRadar.Pipeline.Http;

public static class HtmlText
{
    private static readonly HtmlParser Parser = new();
    private const string Noise = "script, style, noscript, nav, header, footer, aside, form, iframe, svg, button, figure figcaption, .comments, #comments";
    private const string Blocks = "p, li, h1, h2, h3, h4, h5, pre, blockquote, td, dd";

    /// <summary>Plain text of an HTML fragment (feed descriptions, titles).</summary>
    public static string FromFragment(string? html)
    {
        if (string.IsNullOrWhiteSpace(html)) return "";
        if (!html.Contains('<') && !html.Contains('&')) return html;
        var doc = Parser.ParseDocument("<body>" + html + "</body>");
        return Extract(doc.Body!);
    }

    /// <summary>Main text of a full page: article or main element when present.</summary>
    public static string FromPage(string html)
    {
        var doc = Parser.ParseDocument(html);
        foreach (var e in doc.QuerySelectorAll(Noise).ToList()) e.Remove();
        var root = doc.QuerySelector("article") ?? doc.QuerySelector("main") ?? doc.QuerySelector("[role=main]") ?? doc.Body;
        return root is null ? "" : Extract(root);
    }

    private static string Extract(IElement root)
    {
        foreach (var e in root.QuerySelectorAll("script, style, noscript").ToList()) e.Remove();
        var blocks = root.QuerySelectorAll(Blocks)
            .Where(b => b.QuerySelector(Blocks) is null)
            .Select(b => TextTools.CollapseWhitespace(b.TextContent))
            .Where(t => t.Length > 0)
            .ToList();
        var joined = new StringBuilder();
        foreach (var b in blocks) joined.Append(b).Append(' ');
        var text = TextTools.CollapseWhitespace(joined.ToString());
        var all = TextTools.CollapseWhitespace(root.TextContent);
        return text.Length >= all.Length * 0.5 ? text : all;
    }
}
