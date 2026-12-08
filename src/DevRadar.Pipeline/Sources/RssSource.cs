using System.Globalization;
using System.ServiceModel.Syndication;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using DevRadar.Core.Abstractions;
using DevRadar.Core.Config;
using DevRadar.Core.Models;
using DevRadar.Pipeline.Http;

namespace DevRadar.Pipeline.Sources;

public sealed partial class RssSource(IHttpClientFactory factory) : INewsSource
{
    public string Type => SourceTypes.Rss;

    public async Task<SourceResult> CollectAsync(SourceDefinition source, CollectionContext context, CancellationToken ct)
    {
        var fetch = await Fetcher.GetAsync(factory.CreateClient(HttpNames.Sources), source.Url, context, ct,
            "application/rss+xml, application/atom+xml, application/xml;q=0.9, text/xml;q=0.8, */*;q=0.5");
        if (fetch.NotModified) return new SourceResult { NotModified = true, ETag = fetch.ETag, LastModified = fetch.LastModified };
        var items = Parse(fetch.Body ?? "", source.Id)
            .Where(i => i.PublishedAt is null || (i.PublishedAt >= context.WindowStart && i.PublishedAt <= context.WindowEnd.AddHours(1)))
            .OrderByDescending(i => i.PublishedAt)
            .Take(source.MaxItems)
            .ToList();
        return new SourceResult { Items = items, ETag = fetch.ETag, LastModified = fetch.LastModified };
    }

    /// <summary>Uses System.ServiceModel.Syndication; if the feed breaks its strict parser (odd dates, extra markup), falls back to a tolerant reader.</summary>
    public static IReadOnlyList<RawItem> Parse(string xml, string sourceId)
    {
        if (string.IsNullOrWhiteSpace(xml)) throw new SourceHttpException("El feed vino vacío.");
        try
        {
            using var reader = XmlReader.Create(new StringReader(xml), new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null });
            var feed = SyndicationFeed.Load(reader);
            return feed.Items.Select(i => FromSyndication(i, sourceId)).OfType<RawItem>().ToList();
        }
        catch (Exception ex) when (ex is XmlException or FormatException or InvalidOperationException or ArgumentException or NotSupportedException)
        {
            return ParseTolerant(xml, sourceId);
        }
    }

    private static RawItem? FromSyndication(SyndicationItem item, string sourceId)
    {
        var link = item.Links.FirstOrDefault(l => l.RelationshipType is null or "alternate")?.Uri?.ToString()
                   ?? (Uri.TryCreate(item.Id, UriKind.Absolute, out var idUri) ? idUri.ToString() : null);
        if (link is null || item.Title is null) return null;

        var summary = item.Summary?.Text ?? "";
        var content = item.Content is TextSyndicationContent tc ? tc.Text : "";
        var encoded = "";
        try
        {
            encoded = item.ElementExtensions.ReadElementExtensions<string>("encoded", "http://purl.org/rss/1.0/modules/content/").FirstOrDefault() ?? "";
        }
        catch (Exception ex) when (ex is XmlException or InvalidOperationException or System.Runtime.Serialization.SerializationException) { }
        var body = new[] { encoded, content, summary }.OrderByDescending(s => s.Length).First();

        DateTimeOffset? date = item.PublishDate != default ? item.PublishDate : item.LastUpdatedTime != default ? item.LastUpdatedTime : null;
        var author = item.Authors.FirstOrDefault() is { } a ? (a.Name ?? CleanAuthor(a.Email)) : null;
        if (author is null)
        {
            try { author = item.ElementExtensions.ReadElementExtensions<string>("creator", "http://purl.org/dc/elements/1.1/").FirstOrDefault(); }
            catch (Exception ex) when (ex is XmlException or InvalidOperationException or System.Runtime.Serialization.SerializationException) { }
        }
        if (date is null)
        {
            try
            {
                var dc = item.ElementExtensions.ReadElementExtensions<string>("date", "http://purl.org/dc/elements/1.1/").FirstOrDefault();
                date = ParseDate(dc);
            }
            catch (Exception ex) when (ex is XmlException or InvalidOperationException or System.Runtime.Serialization.SerializationException) { }
        }

        return new RawItem
        {
            SourceId = sourceId,
            Title = item.Title.Text,
            Url = link,
            PublishedAt = date,
            Author = author,
            Content = body,
            SourceTags = item.Categories.Select(c => c.Name ?? c.Label).OfType<string>().ToList(),
        };
    }

    internal static IReadOnlyList<RawItem> ParseTolerant(string xml, string sourceId)
    {
        XDocument doc;
        try { doc = XDocument.Parse(xml, LoadOptions.None); }
        catch (XmlException ex) { throw new SourceHttpException($"El feed no es XML válido: {ex.Message}"); }

        var entries = doc.Descendants().Where(e => e.Name.LocalName is "item" or "entry").ToList();
        if (entries.Count == 0 && doc.Root?.Name.LocalName is not ("rss" or "feed" or "RDF"))
            throw new SourceHttpException("El documento no parece un feed RSS ni Atom.");

        var result = new List<RawItem>();
        foreach (var e in entries)
        {
            string? Child(params string[] names) => e.Elements().FirstOrDefault(c => names.Contains(c.Name.LocalName))?.Value;
            var linkEl = e.Elements().FirstOrDefault(c => c.Name.LocalName == "link" && (c.Attribute("rel") is null || c.Attribute("rel")!.Value == "alternate"));
            var link = linkEl?.Attribute("href")?.Value ?? linkEl?.Value;
            var title = Child("title");
            if (string.IsNullOrWhiteSpace(link) || string.IsNullOrWhiteSpace(title)) continue;
            var bodies = e.Elements().Where(c => c.Name.LocalName is "description" or "summary" or "content" or "encoded").Select(c => c.Value);
            var authorEl = e.Elements().FirstOrDefault(c => c.Name.LocalName is "author" or "creator");
            var author = authorEl?.Elements().FirstOrDefault(c => c.Name.LocalName == "name")?.Value ?? authorEl?.Value;
            result.Add(new RawItem
            {
                SourceId = sourceId,
                Title = title,
                Url = link.Trim(),
                PublishedAt = ParseDate(Child("pubDate", "published", "updated", "date", "issued")),
                Author = CleanAuthor(author),
                Content = bodies.OrderByDescending(b => b.Length).FirstOrDefault() ?? "",
                SourceTags = e.Elements().Where(c => c.Name.LocalName == "category").Select(c => c.Attribute("term")?.Value ?? c.Value).Where(v => !string.IsNullOrWhiteSpace(v)).ToList(),
            });
        }
        return result;
    }

    private static readonly Dictionary<string, string> TimeZones = new(StringComparer.OrdinalIgnoreCase)
    {
        ["UT"] = "+0000", ["UTC"] = "+0000", ["GMT"] = "+0000", ["Z"] = "+0000",
        ["EST"] = "-0500", ["EDT"] = "-0400", ["CST"] = "-0600", ["CDT"] = "-0500",
        ["MST"] = "-0700", ["MDT"] = "-0600", ["PST"] = "-0800", ["PDT"] = "-0700",
    };

    internal static DateTimeOffset? ParseDate(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var value = raw.Trim();
        if (DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var iso)) return iso.ToUniversalTime();
        // RFC 822 with named zones or a missing weekday comma: "Mon, 08 Dec 2026 10:00:00 EST"
        var m = TrailingZoneRegex().Match(value);
        if (m.Success && TimeZones.TryGetValue(m.Groups[1].Value, out var offset)) value = value[..m.Index] + " " + offset;
        value = WeekdayRegex().Replace(value, "");
        string[] formats = ["d MMM yyyy HH:mm:ss zzz", "d MMM yyyy HH:mm zzz", "d MMM yyyy HH:mm:ss zzzz", "dd MMM yyyy HH:mm:ss zzz"];
        value = ZoneColonRegex().Replace(value, "$1$2:$3");
        if (DateTimeOffset.TryParseExact(value.Trim(), formats, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out var rfc)) return rfc.ToUniversalTime();
        return null;
    }

    private static string? CleanAuthor(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        // "noreply@blogger.com (Name)" -> "Name"; plain emails are dropped.
        var paren = ParenRegex().Match(value);
        if (paren.Success) return paren.Groups[1].Value.Trim();
        return value.Contains('@') ? null : value.Trim();
    }

    [GeneratedRegex(@"\s([A-Za-z]{1,4})$")]
    private static partial Regex TrailingZoneRegex();

    [GeneratedRegex(@"^[A-Za-z]{3},?\s*")]
    private static partial Regex WeekdayRegex();

    [GeneratedRegex(@"([+-])(\d{2})(\d{2})$")]
    private static partial Regex ZoneColonRegex();

    [GeneratedRegex(@"\(([^)]+)\)")]
    private static partial Regex ParenRegex();
}
