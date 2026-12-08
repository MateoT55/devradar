using DevRadar.Core.Abstractions;
using DevRadar.Core.Models;
using DevRadar.Pipeline.Infrastructure;

namespace DevRadar.Pipeline.Storage;

/// <summary>JSON files under data/. Writes go to a temp file first and are moved into place, so a crash never leaves half a file.</summary>
public sealed class FileEditionStore(string dataRoot, bool dryRun = false) : IEditionStore
{
    private string DailyPath(string date) => Path.Combine(dataRoot, "daily", date + ".json");
    private string WeeklyPath(string week) => Path.Combine(dataRoot, "weekly", week + ".json");
    private string StatePath(string name) => Path.Combine(dataRoot, "state", name);
    private string JobsPath(string date) => Path.Combine(dataRoot, "jobs", date + ".json");

    public List<string> Written { get; } = [];

    public Task<DailyEdition?> LoadDailyAsync(string date, CancellationToken ct) => ReadAsync<DailyEdition>(DailyPath(date), ct);
    public Task SaveDailyAsync(DailyEdition edition, CancellationToken ct) => WriteAsync(DailyPath(edition.Date), edition, ct);

    public Task<IReadOnlyList<string>> ListDailyDatesAsync(CancellationToken ct)
    {
        var dir = Path.Combine(dataRoot, "daily");
        IReadOnlyList<string> dates = Directory.Exists(dir)
            ? Directory.GetFiles(dir, "*.json").Select(Path.GetFileNameWithoutExtension).OfType<string>().Order(StringComparer.Ordinal).ToList()
            : [];
        return Task.FromResult(dates);
    }

    public Task<WeeklyReport?> LoadWeeklyAsync(string week, CancellationToken ct) => ReadAsync<WeeklyReport>(WeeklyPath(week), ct);
    public Task SaveWeeklyAsync(WeeklyReport report, CancellationToken ct) => WriteAsync(WeeklyPath(report.Week), report, ct);

    public async Task<EditionIndex> LoadIndexAsync(CancellationToken ct) => await ReadAsync<EditionIndex>(Path.Combine(dataRoot, "index.json"), ct) ?? new EditionIndex();
    public Task SaveIndexAsync(EditionIndex index, CancellationToken ct) => WriteAsync(Path.Combine(dataRoot, "index.json"), index, ct);

    public async Task<SearchIndex> LoadSearchIndexAsync(CancellationToken ct) => await ReadAsync<SearchIndex>(Path.Combine(dataRoot, "search-index.json"), ct) ?? new SearchIndex();
    public Task SaveSearchIndexAsync(SearchIndex index, CancellationToken ct) => WriteAsync(Path.Combine(dataRoot, "search-index.json"), index, ct, indented: false);

    public async Task<SeenState> LoadSeenAsync(CancellationToken ct) => await ReadAsync<SeenState>(StatePath("seen.json"), ct) ?? new SeenState();
    public Task SaveSeenAsync(SeenState state, CancellationToken ct) => WriteAsync(StatePath("seen.json"), state, ct, indented: false);

    public async Task<SourceHealthState> LoadSourceHealthAsync(CancellationToken ct) => await ReadAsync<SourceHealthState>(StatePath("source-health.json"), ct) ?? new SourceHealthState();
    public Task SaveSourceHealthAsync(SourceHealthState state, CancellationToken ct) => WriteAsync(StatePath("source-health.json"), state, ct);

    public async Task<AiUsageState> LoadAiUsageAsync(CancellationToken ct) => await ReadAsync<AiUsageState>(StatePath("ai-usage.json"), ct) ?? new AiUsageState();
    public Task SaveAiUsageAsync(AiUsageState state, CancellationToken ct) => WriteAsync(StatePath("ai-usage.json"), state, ct);

    public Task<JobsDay?> LoadJobsAsync(string date, CancellationToken ct) => ReadAsync<JobsDay>(JobsPath(date), ct);
    public Task SaveJobsAsync(JobsDay day, CancellationToken ct) => WriteAsync(JobsPath(day.Date), day, ct, indented: false);

    private static async Task<T?> ReadAsync<T>(string path, CancellationToken ct) where T : class
    {
        if (!File.Exists(path)) return null;
        var text = await File.ReadAllTextAsync(path, ct);
        return string.IsNullOrWhiteSpace(text) ? null : JsonFiles.Deserialize<T>(text);
    }

    private async Task WriteAsync<T>(string path, T value, CancellationToken ct, bool indented = true)
    {
        Written.Add(Path.GetRelativePath(dataRoot, path).Replace('\\', '/'));
        if (dryRun) return;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + ".tmp";
        await File.WriteAllTextAsync(temp, JsonFiles.Serialize(value, indented) + "\n", ct);
        File.Move(temp, path, overwrite: true);
    }
}
