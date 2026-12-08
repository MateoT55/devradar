using DevRadar.Core.Models;
using Microsoft.Extensions.Logging;

namespace DevRadar.Pipeline.Commands;

/// <summary>Hits every configured source (enabled or not) and reports whether it answers, parses and has recent content.</summary>
public sealed class CheckSourcesCommand(RunContext ctx)
{
    public RunSummary Summary { get; } = new() { Title = "DevRadar: verificación de fuentes" };

    public async Task<int> RunAsync(bool onlyEnabled, string? onlyId, CancellationToken ct)
    {
        var log = ctx.Logs.CreateLogger("check-sources");
        var sources = ctx.Config.Sources.Sources
            .Where(s => (!onlyEnabled || s.Enabled) && (onlyId is null || s.Id == onlyId))
            .ToList();
        var now = ctx.Time.GetUtcNow();
        var result = await ctx.Collector.CollectAsync(sources, ctx.Config.Settings.Collection, now.AddDays(-30), now, "check", new SourceHealthState(), ct);

        Console.WriteLine();
        Console.WriteLine($"{"Fuente",-28} {"Tipo",-17} {"Sección",-13} {"Estado",-8} {"Ítems",5} {"Últimos 7 días",14}  Más reciente");
        var problems = 0;
        foreach (var source in sources)
        {
            var report = result.Reports.First(r => r.SourceId == source.Id);
            var items = result.Items.Where(x => x.Source.Id == source.Id).Select(x => x.Item).ToList();
            var jobs = result.Jobs.Where(j => j.SourceId == source.Id).ToList();
            var dates = items.Select(i => i.PublishedAt).OfType<DateTimeOffset>().Concat(jobs.Select(j => j.PublishedAt)).ToList();
            var newest = dates.Count > 0 ? dates.Max() : (DateTimeOffset?)null;
            var recent = dates.Count(d => d >= now.AddDays(-7));
            var status = !report.Ok ? "ERROR" : items.Count + jobs.Count == 0 ? "VACÍA" : recent == 0 ? "VIEJA" : "OK";
            if (status != "OK") problems++;
            Console.WriteLine($"{Cut(source.Id, 28),-28} {source.Type,-17} {source.DefaultSection,-13} {status,-8} {items.Count + jobs.Count,5} {recent,14}  {newest?.ToString("yyyy-MM-dd") ?? "-"}{(source.Enabled ? "" : "  (deshabilitada)")}{(report.Error is null ? "" : "  " + report.Error)}");
            Summary.Add(source.Id, $"{status}; {items.Count + jobs.Count} ítems; {recent} en 7 días; más reciente {newest:yyyy-MM-dd}; {report.Error}");
        }
        var enabled = ctx.Config.Sources.Sources.Where(s => s.Enabled).ToList();
        Console.WriteLine();
        Console.WriteLine($"Habilitadas: {enabled.Count}. Por sección: {string.Join(", ", enabled.GroupBy(s => s.DefaultSection).Select(g => $"{g.Key} {g.Count()}"))}");
        log.LogInformation("Verificación terminada: {Problems} fuentes con problemas de {Total}", problems, sources.Count);
        return 0;
    }

    private static string Cut(string s, int n) => s.Length <= n ? s : s[..(n - 1)] + "…";
}
