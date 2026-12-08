using System.Collections.Concurrent;
using System.Net;

namespace DevRadar.Pipeline.Http;

/// <summary>Minimal robots.txt reader: user-agent groups, Allow/Disallow prefixes, longest match wins.</summary>
public sealed class RobotsTxt
{
    private readonly List<(bool Allow, string Path)> _rules;

    private RobotsTxt(List<(bool, string)> rules) => _rules = rules;

    public static RobotsTxt AllowAll { get; } = new([]);
    public static RobotsTxt DenyAll { get; } = new([(false, "/")]);

    public static RobotsTxt Parse(string content, string userAgentToken)
    {
        var groups = new List<(List<string> Agents, List<(bool, string)> Rules)>();
        (List<string> Agents, List<(bool, string)> Rules)? current = null;
        var lastWasAgent = false;
        foreach (var rawLine in content.Split('\n'))
        {
            var line = rawLine.Split('#')[0].Trim();
            var colon = line.IndexOf(':');
            if (colon <= 0) continue;
            var key = line[..colon].Trim().ToLowerInvariant();
            var value = line[(colon + 1)..].Trim();
            if (key == "user-agent")
            {
                if (current is null || !lastWasAgent) { current = ([], []); groups.Add(current.Value); }
                current.Value.Agents.Add(value.ToLowerInvariant());
                lastWasAgent = true;
            }
            else
            {
                lastWasAgent = false;
                if (current is null) continue;
                if (key == "disallow" && value.Length > 0) current.Value.Rules.Add((false, value));
                else if (key == "allow" && value.Length > 0) current.Value.Rules.Add((true, value));
            }
        }
        var token = userAgentToken.ToLowerInvariant();
        var specific = groups.Where(g => g.Agents.Any(a => a != "*" && token.Contains(a))).SelectMany(g => g.Rules).ToList();
        if (specific.Count > 0 || groups.Any(g => g.Agents.Any(a => a != "*" && token.Contains(a)))) return new RobotsTxt(specific);
        return new RobotsTxt(groups.Where(g => g.Agents.Contains("*")).SelectMany(g => g.Rules).ToList());
    }

    public bool IsAllowed(string pathAndQuery)
    {
        var best = (Allow: true, Length: -1);
        foreach (var (allow, path) in _rules)
        {
            if (!Matches(pathAndQuery, path)) continue;
            var len = path.Length;
            if (len > best.Length || (len == best.Length && allow)) best = (allow, len);
        }
        return best.Allow;
    }

    private static bool Matches(string target, string pattern)
    {
        var anchored = pattern.EndsWith('$');
        if (anchored) pattern = pattern[..^1];
        var parts = pattern.Split('*');
        var pos = 0;
        for (var i = 0; i < parts.Length; i++)
        {
            var part = parts[i];
            if (i == 0)
            {
                if (!target.StartsWith(part, StringComparison.Ordinal)) return false;
                pos = part.Length;
                continue;
            }
            var idx = target.IndexOf(part, pos, StringComparison.Ordinal);
            if (idx < 0) return false;
            pos = idx + part.Length;
        }
        return !anchored || pos == target.Length || parts[^1].Length == 0;
    }
}

public sealed class RobotsCache(IHttpClientFactory factory, string userAgentToken)
{
    private readonly ConcurrentDictionary<string, Task<RobotsTxt>> _cache = new(StringComparer.OrdinalIgnoreCase);

    public async Task<bool> IsAllowedAsync(Uri uri, CancellationToken ct)
    {
        var robots = await _cache.GetOrAdd(uri.GetLeftPart(UriPartial.Authority), origin => LoadAsync(origin, ct));
        return robots.IsAllowed(uri.PathAndQuery);
    }

    private async Task<RobotsTxt> LoadAsync(string origin, CancellationToken ct)
    {
        try
        {
            using var response = await factory.CreateClient(HttpNames.Sources).GetAsync(origin + "/robots.txt", ct);
            if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone) return RobotsTxt.AllowAll;
            // 401/403/5xx: be conservative and do not fetch the page.
            if (!response.IsSuccessStatusCode) return RobotsTxt.DenyAll;
            return RobotsTxt.Parse(await response.Content.ReadAsStringAsync(ct), userAgentToken);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            return RobotsTxt.DenyAll;
        }
    }
}
