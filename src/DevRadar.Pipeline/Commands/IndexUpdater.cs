using DevRadar.Core.Abstractions;
using DevRadar.Core.Models;

namespace DevRadar.Pipeline.Commands;

public static class IndexUpdater
{
    public static async Task UpdateForDailyAsync(IEditionStore store, DailyEdition edition, TimeProvider time, CancellationToken ct)
    {
        var index = await store.LoadIndexAsync(ct);
        var daily = index.Daily.Where(d => d.Date != edition.Date)
            .Append(new DailyIndexEntry(edition.Date, edition.Mode, edition.Items.Count, edition.Brief.Headline, edition.GeneratedAt))
            .OrderByDescending(d => d.Date, StringComparer.Ordinal)
            .ToList();
        await store.SaveIndexAsync(index with { Daily = daily, UpdatedAt = time.GetUtcNow() }, ct);

        var search = await store.LoadSearchIndexAsync(ct);
        var entries = search.Items.Where(i => i.Date != edition.Date)
            .Concat(edition.Items.Select(i => new SearchEntry(i.Id, edition.Date, i.Section, i.Level, i.Score, i.Title, i.Tags, i.Source.Id, i.Source.Name, i.Url, i.ContentType)))
            .OrderByDescending(i => i.Date, StringComparer.Ordinal).ThenByDescending(i => i.Score)
            .ToList();
        await store.SaveSearchIndexAsync(new SearchIndex { UpdatedAt = time.GetUtcNow(), Items = entries }, ct);
    }

    public static async Task UpdateForWeeklyAsync(IEditionStore store, WeeklyReport report, TimeProvider time, CancellationToken ct)
    {
        var index = await store.LoadIndexAsync(ct);
        var weekly = index.Weekly.Where(w => w.Week != report.Week)
            .Append(new WeeklyIndexEntry(report.Week, report.From, report.To, report.Mode, report.Partial, report.GeneratedAt))
            .OrderByDescending(w => w.Week, StringComparer.Ordinal)
            .ToList();
        await store.SaveIndexAsync(index with { Weekly = weekly, UpdatedAt = time.GetUtcNow() }, ct);
    }
}
