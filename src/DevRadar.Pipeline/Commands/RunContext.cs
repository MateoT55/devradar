using DevRadar.Core.Abstractions;
using DevRadar.Core.Time;
using DevRadar.Pipeline.Ai;
using DevRadar.Pipeline.Http;
using DevRadar.Pipeline.Infrastructure;
using DevRadar.Pipeline.Sources;
using Microsoft.Extensions.Logging;

namespace DevRadar.Pipeline.Commands;

/// <summary>Everything a command needs, built once by Program (or by a test with fakes).</summary>
public sealed record RunContext(
    RepoPaths Paths,
    AppConfig Config,
    IEditionStore Store,
    Collector Collector,
    IAiClient AiClient,
    bool HasAiKey,
    ArticleFetcher? Articles,
    HnComments? Comments,
    TimeProvider Time,
    ILoggerFactory Logs)
{
    public EditionClock Clock { get; } = new(Time, Config.Settings.TimeZone, Config.Settings.Ai.QuotaTimeZone);
}

public sealed class RunSummary
{
    public string Title { get; set; } = "";
    public List<(string Key, string Value)> Lines { get; } = [];
    public List<string> Errors { get; } = [];

    public void Add(string key, object? value) => Lines.Add((key, value?.ToString() ?? "-"));

    public string ToMarkdown()
    {
        var sb = new System.Text.StringBuilder($"## {Title}\n\n| Dato | Valor |\n|---|---|\n");
        foreach (var (k, v) in Lines) sb.AppendLine($"| {k} | {v.Replace("|", "/")} |");
        if (Errors.Count > 0)
        {
            sb.AppendLine("\n### Errores y avisos\n");
            foreach (var e in Errors.Take(40)) sb.AppendLine("- " + e.Replace("\n", " "));
        }
        return sb.ToString();
    }
}
