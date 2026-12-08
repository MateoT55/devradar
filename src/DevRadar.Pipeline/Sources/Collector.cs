using System.Collections.Concurrent;
using System.Diagnostics;
using DevRadar.Core.Abstractions;
using DevRadar.Core.Config;
using DevRadar.Core.Models;
using Microsoft.Extensions.Logging;

namespace DevRadar.Pipeline.Sources;

public sealed record SourceRunReport(string SourceId, bool Ok, int Items, int Jobs, bool NotModified, string? Error, long ElapsedMs);

public sealed record CollectionResult(
    IReadOnlyList<(RawItem Item, SourceDefinition Source)> Items,
    IReadOnlyList<JobPosting> Jobs,
    IReadOnlyList<SourceRunReport> Reports,
    SourceHealthState Health);

public sealed class Collector(IEnumerable<INewsSource> adapters, TimeProvider time, ILogger<Collector> logger)
{
    private readonly Dictionary<string, INewsSource> _adapters = adapters.ToDictionary(a => a.Type, StringComparer.Ordinal);

    public async Task<CollectionResult> CollectAsync(
        IReadOnlyList<SourceDefinition> sources,
        CollectionSettings settings,
        DateTimeOffset windowStart,
        DateTimeOffset windowEnd,
        string editionDate,
        SourceHealthState health,
        CancellationToken ct)
    {
        var items = new ConcurrentBag<(RawItem, SourceDefinition)>();
        var jobs = new ConcurrentBag<JobPosting>();
        var reports = new ConcurrentBag<SourceRunReport>();
        var newHealth = new ConcurrentDictionary<string, SourceHealthEntry>(health.Sources, StringComparer.Ordinal);

        await Parallel.ForEachAsync(sources, new ParallelOptions { MaxDegreeOfParallelism = settings.MaxParallelSources, CancellationToken = ct }, async (source, token) =>
        {
            var previous = health.Sources.GetValueOrDefault(source.Id);
            var useConditional = previous?.ValidatorsDate is { } d && string.CompareOrdinal(d, editionDate) < 0;
            var context = new CollectionContext(windowStart, windowEnd, previous, useConditional);
            var sw = Stopwatch.StartNew();
            // A hard ceiling per source: retries included, one slow site cannot hold the whole run.
            using var perSource = CancellationTokenSource.CreateLinkedTokenSource(token);
            perSource.CancelAfter(TimeSpan.FromSeconds(settings.TimeoutSeconds * (settings.Retries + 1) * 3));
            try
            {
                if (!_adapters.TryGetValue(source.Type, out var adapter)) throw new InvalidOperationException($"No hay adaptador para el tipo {source.Type}");
                var result = await adapter.CollectAsync(source, context, perSource.Token);
                foreach (var i in result.Items) items.Add((i, source));
                foreach (var j in result.Jobs) jobs.Add(j);
                newHealth[source.Id] = new SourceHealthEntry
                {
                    Status = "ok",
                    ConsecutiveFailures = 0,
                    LastSuccess = time.GetUtcNow(),
                    LastFailure = previous?.LastFailure,
                    LastError = null,
                    LastItemCount = result.Items.Count + result.Jobs.Count,
                    ETag = result.ETag ?? previous?.ETag,
                    LastModified = result.LastModified ?? previous?.LastModified,
                    ValidatorsDate = result.ETag is not null || result.LastModified is not null ? editionDate : previous?.ValidatorsDate,
                };
                reports.Add(new SourceRunReport(source.Id, true, result.Items.Count, result.Jobs.Count, result.NotModified, null, sw.ElapsedMilliseconds));
                logger.LogInformation("Fuente {Source}: {Items} noticias, {Jobs} avisos{NotModified} en {Ms} ms",
                    source.Id, result.Items.Count, result.Jobs.Count, result.NotModified ? " (sin cambios)" : "", sw.ElapsedMilliseconds);
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
            {
                var failures = (previous?.ConsecutiveFailures ?? 0) + 1;
                var message = Describe(ex);
                newHealth[source.Id] = (previous ?? new SourceHealthEntry()) with
                {
                    Status = failures >= settings.FailuresBeforeProblem ? "problem" : "ok",
                    ConsecutiveFailures = failures,
                    LastFailure = time.GetUtcNow(),
                    LastError = message,
                    LastItemCount = 0,
                };
                reports.Add(new SourceRunReport(source.Id, false, 0, 0, false, message, sw.ElapsedMilliseconds));
                logger.LogWarning("Fuente {Source} falló ({Failures} seguidas): {Error}", source.Id, failures, message);
            }
        });

        return new CollectionResult(
            items.ToList(),
            jobs.ToList(),
            reports.OrderBy(r => r.SourceId, StringComparer.Ordinal).ToList(),
            new SourceHealthState { UpdatedAt = time.GetUtcNow(), Sources = new SortedDictionary<string, SourceHealthEntry>(newHealth, StringComparer.Ordinal) });
    }

    /// <summary>Short, secret-free description of a failure.</summary>
    internal static string Describe(Exception ex) => ex switch
    {
        Http.SourceHttpException s => s.Message,
        HttpRequestException h when h.StatusCode is not null => $"HTTP {(int)h.StatusCode}",
        HttpRequestException h => "Error de red: " + (h.HttpRequestError.ToString()),
        TaskCanceledException or TimeoutException => "Tiempo de espera agotado",
        Polly.Timeout.TimeoutRejectedException => "Tiempo de espera agotado",
        System.Text.Json.JsonException => "JSON inválido",
        System.Xml.XmlException => "XML inválido",
        _ => ex.GetType().Name + ": " + Core.Text.TextTools.Truncate(ex.Message, 160),
    };
}
