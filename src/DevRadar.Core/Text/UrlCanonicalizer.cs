using System.Security.Cryptography;
using System.Text;

namespace DevRadar.Core.Text;

public static class UrlCanonicalizer
{
    private static readonly HashSet<string> TrackingParams = new(StringComparer.OrdinalIgnoreCase)
    {
        "fbclid", "gclid", "dclid", "msclkid", "mc_cid", "mc_eid", "igshid", "ref", "ref_src", "ref_url",
        "source", "via", "_hsenc", "_hsmi", "mkt_tok", "yclid", "spm", "share", "si", "cmpid", "ncid",
        "trk", "trkCampaign", "sr_share", "s_kwcid", "oly_anon_id", "oly_enc_id", "vero_id", "__s",
        "rss", "feed", "campaign", "cid", "ICID", "taid", "guccounter", "guce_referrer", "guce_referrer_sig",
    };

    /// <summary>
    /// Key for ids and deduplication: lowercase scheme and host, no "www.", no fragment, no tracking parameters,
    /// sorted query, no trailing slash. Not meant to be opened: some sites only answer on "www.".
    /// </summary>
    public static string? Canonicalize(string? url)
    {
        var uri = Parse(url);
        if (uri is null) return null;

        var host = uri.IdnHost.ToLowerInvariant();
        if (host.StartsWith("www.", StringComparison.Ordinal)) host = host[4..];
        if (host.StartsWith("m.", StringComparison.Ordinal) && host.Count(c => c == '.') >= 2) host = host[2..];

        var path = uri.AbsolutePath;
        if (path.Length > 1 && path.EndsWith('/')) path = path.TrimEnd('/');
        if (path.EndsWith("/index.html", StringComparison.OrdinalIgnoreCase)) path = path[..^"/index.html".Length];
        if (path.Length == 0) path = "/";

        var query = CleanQuery(uri).OrderBy(p => p, StringComparer.Ordinal).ToList();
        var port = uri.IsDefaultPort ? "" : ":" + uri.Port;
        var sb = new StringBuilder("https://").Append(host).Append(port).Append(path);
        if (query.Count > 0) sb.Append('?').Append(string.Join('&', query));
        return sb.ToString();
    }

    /// <summary>The link to publish: the original address without tracking parameters or fragment.</summary>
    public static string? Clean(string? url)
    {
        var uri = Parse(url);
        if (uri is null) return null;
        var query = CleanQuery(uri).ToList();
        var port = uri.IsDefaultPort ? "" : ":" + uri.Port;
        var sb = new StringBuilder(uri.Scheme).Append("://").Append(uri.IdnHost.ToLowerInvariant()).Append(port).Append(uri.AbsolutePath);
        if (query.Count > 0) sb.Append('?').Append(string.Join('&', query));
        return sb.ToString();
    }

    private static Uri? Parse(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return null;
        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)) return null;
        return uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps ? uri : null;
    }

    private static IEnumerable<string> CleanQuery(Uri uri) => uri.Query.TrimStart('?')
        .Split('&', StringSplitOptions.RemoveEmptyEntries)
        .Select(p => (Raw: p, Key: Uri.UnescapeDataString(p.Split('=')[0])))
        .Where(p => !p.Key.StartsWith("utm_", StringComparison.OrdinalIgnoreCase) && !TrackingParams.Contains(p.Key))
        .Select(p => p.Raw);

    public static bool IsSafeHttpUrl(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp);

    /// <summary>Stable 12-character id derived from the canonical URL.</summary>
    public static string StableId(string canonicalUrl)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(canonicalUrl));
        return Convert.ToHexStringLower(hash)[..12];
    }

    public static string Host(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) ? uri.Host.ToLowerInvariant() : "";
}
