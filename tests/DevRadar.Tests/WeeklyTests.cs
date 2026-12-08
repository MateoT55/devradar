using System.Text.Json;
using DevRadar.Core;
using DevRadar.Core.Ai;
using DevRadar.Core.Config;
using DevRadar.Core.Models;
using DevRadar.Pipeline.Commands;
using DevRadar.Pipeline.Infrastructure;
using DevRadar.Pipeline.Sources;
using DevRadar.Pipeline.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace DevRadar.Tests;

public class WeeklyComposerTests
{
    private static WeeklyItem Item(string id, string source, string[] tags, string text = "EF Core 10 reduce viajes un 40%") => new(new EditionItem
    {
        Id = id,
        Section = Sections.DotNet,
        ContentType = "news",
        Level = Levels.Important,
        Score = 70,
        Title = "Título " + id,
        OriginalTitle = "Original " + id,
        WhatHappened = text,
        Tags = tags,
        Source = new EditionSource(source, source),
        Url = $"https://example.com/{id}",
        PublishedAt = TestData.Now,
        Basis = "full",
    }, "2026-12-08");

    private static readonly WeeklyReport Skeleton = new()
    {
        Week = "2026-W50", From = "2026-12-07", To = "2026-12-13", GeneratedAt = TestData.Now, Mode = EditionModes.Ai,
    };

    private static readonly IReadOnlyList<WeeklyItem> Items =
    [
        Item("aaaaaaaaaaaa", "blog", ["efcore"]),
        Item("bbbbbbbbbbbb", "blog", ["efcore"]),
        Item("cccccccccccc", "hn", ["efcore", "agents"]),
    ];

    private static WeeklyDto Dto() => new()
    {
        Summary = [new ClaimDto { Text = "EF Core mejoró un 40%.", ItemIds = ["aaaaaaaaaaaa"] }],
        TopTopics = [new TopicDto { Title = "EF Core", Text = "Menos viajes.", ItemIds = ["aaaaaaaaaaaa"] }],
        Trends =
        [
            new TrendDto { Topic = "EF Core en todos lados", Text = "Varias fuentes.", Tags = ["efcore"], ItemIds = ["aaaaaaaaaaaa", "cccccccccccc"] },
            new TrendDto { Topic = "Una sola fuente", Text = "No alcanza.", Tags = ["efcore"], ItemIds = ["aaaaaaaaaaaa", "bbbbbbbbbbbb"] },
        ],
        MyArea = [new ClaimDto { Text = "Inventado", ItemIds = ["zzzzzzzzzzzz"] }, new ClaimDto { Text = "Actualizá EF Core.", ItemIds = ["bbbbbbbbbbbb"] }],
        AiWorld = [new ClaimDto { Text = "El modelo X cuesta 20 dólares.", ItemIds = ["cccccccccccc"] }],
        Conclusion = new ConclusionDto
        {
            Learn = [new AdviceDto { What = "EF Core", Why = "Lo usás.", ItemIds = ["aaaaaaaaaaaa"] }],
            Try = new AdviceDto { What = "Medí una consulta", Why = "Una hora.", ItemIds = ["aaaaaaaaaaaa"] },
            Ignore = [],
        },
    };

    [Fact]
    public void Unbacked_claims_are_dropped_and_trends_need_two_sources()
    {
        var result = WeeklyComposer.Compose(Dto(), Skeleton, Items, new Dictionary<string, int>(), "EF Core 10 reduce viajes un 40%", 2500);
        var report = result.Report!;
        Assert.Single(report.Trends);
        Assert.Equal("EF Core en todos lados", report.Trends[0].Topic);
        Assert.Equal("unknown", report.Trends[0].Direction);
        Assert.Equal(["Actualizá EF Core."], report.MyArea!.Claims.Select(c => c.Text));
        Assert.Null(report.AiWorld); // "20 dólares" is not in any source
        Assert.Contains(result.Errors, e => e.Contains("una sola fuente"));
        Assert.All(report.Items, i => Assert.StartsWith("https://", i.Url));
    }

    [Fact]
    public void Trend_direction_compares_with_previous_weeks()
    {
        var previous = new Dictionary<string, int> { ["__weeks"] = 3, ["efcore"] = 0 };
        Assert.Equal("up", WeeklyComposer.Direction(["efcore"], Items, previous));
        previous["efcore"] = 9;
        Assert.Equal("same", WeeklyComposer.Direction(["efcore"], Items, previous));
        previous["efcore"] = 30;
        Assert.Equal("down", WeeklyComposer.Direction(["efcore"], Items, previous));
    }

    [Fact]
    public void Report_over_the_word_limit_is_rejected()
    {
        var result = WeeklyComposer.Compose(Dto(), Skeleton, Items, new Dictionary<string, int>(), "EF Core 10 reduce viajes un 40%", 10);
        Assert.Null(result.Report);
    }
}

public sealed class WeeklyCommandTests : IDisposable
{
    private readonly string _data = Path.Combine(Path.GetTempPath(), "devradar-weekly-" + Guid.NewGuid().ToString("N"));
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 13, 21, 30, 0, TimeSpan.Zero));

    public void Dispose()
    {
        if (Directory.Exists(_data)) Directory.Delete(_data, recursive: true);
    }

    private async Task SeedAsync(FileEditionStore store, params string[] dates)
    {
        var n = 0;
        foreach (var date in dates)
        {
            var items = Enumerable.Range(0, 4).Select(i =>
            {
                n++;
                var id = $"{n:x12}";
                return new EditionItem
                {
                    Id = id, Section = i % 2 == 0 ? Sections.DotNet : Sections.AiWorld, ContentType = "news", Level = Levels.Important, Score = 50 + n,
                    Title = $"Noticia {n}", OriginalTitle = $"News {n}", WhatHappened = "Algo pasó.", WhyItMatters = "Te importa.", Action = new ItemAction("read", "Leé."),
                    Tags = ["efcore"], Source = new EditionSource("src" + (n % 3), "Fuente " + (n % 3)), Url = $"https://example.com/{n}", PublishedAt = TestData.Now, Basis = "full",
                };
            }).ToList();
            await store.SaveDailyAsync(new DailyEdition
            {
                Date = date, GeneratedAt = TestData.Now, Mode = EditionModes.Ai, Stats = new EditionStats(), Brief = new DailyBrief(), Items = items,
            }, default);
        }
        await store.SaveJobsAsync(new JobsDay
        {
            Date = dates[0],
            Jobs = [new JobPosting { Id = "j1", SourceId = "getonbrd-jobs", Title = "Junior .NET", Url = "https://jobs.example.com/1", PublishedAt = _time.GetUtcNow().AddDays(-2), Technologies = ["C#", ".NET", "Azure"], Seniority = "junior", Modality = "remote" }],
        }, default);
    }

    private (RunContext Ctx, FakeAiClient Ai, FileEditionStore Store) Build()
    {
        var store = new FileEditionStore(_data);
        var ai = new FakeAiClient();
        var config = new AppConfig(DailyPipelineTests.TestSettings(), TestData.Profile(), new SourcesFile());
        var ctx = new RunContext(RepoPaths.Discover(null), config, store, new Collector([], _time, NullLogger<Collector>.Instance),
            ai, true, null, null, _time, NullLoggerFactory.Instance);
        return (ctx, ai, store);
    }

    [Fact]
    public async Task Builds_the_report_from_stored_editions_with_job_metrics()
    {
        var (ctx, ai, store) = Build();
        await SeedAsync(store, "2026-12-07", "2026-12-08", "2026-12-09");
        ai.Override = (purpose, content) => purpose != "informe semanal" ? null : JsonSerializer.Serialize(new
        {
            summary = new[] { new { text = "Semana tranquila.", itemIds = new[] { "000000000001" } } },
            topTopics = Array.Empty<object>(), trends = Array.Empty<object>(), myArea = Array.Empty<object>(), aiWorld = Array.Empty<object>(),
            jobMarket = new[] { new { text = "Hubo 1 aviso junior.", itemIds = new[] { "000000000001" } } },
            others = Array.Empty<object>(),
            conclusion = new { learn = Array.Empty<object>(), @try = new { what = "Probá EF Core", why = "Es corto.", itemIds = new[] { "000000000001" } }, ignore = Array.Empty<object>() },
        });

        Assert.Equal(0, await new WeeklyCommand(ctx).RunAsync(new WeeklyOptions("2026-W50", false, false, false), default));
        var report = await store.LoadWeeklyAsync("2026-W50", default);
        Assert.NotNull(report);
        Assert.Equal(EditionModes.Ai, report.Mode);
        Assert.False(report.Partial);
        Assert.Equal(1, report.JobMetrics!.Analyzed);
        Assert.False(report.JobMetrics.UsesPercentages);
        Assert.Equal("Hubo 1 aviso junior.", report.JobMarket!.Claims.Single().Text);
        Assert.Equal(1, ai.Calls);
        Assert.Single((await store.LoadIndexAsync(default)).Weekly);

        // Idempotent: a second run spends nothing.
        await new WeeklyCommand(ctx).RunAsync(new WeeklyOptions("2026-W50", false, false, false), default);
        Assert.Equal(1, ai.Calls);
    }

    [Fact]
    public async Task Without_ai_publishes_the_top_items_and_marks_partial_weeks()
    {
        var (ctx, ai, store) = Build();
        ai.AlwaysFail = true;
        await SeedAsync(store, "2026-12-08", "2026-12-09");
        await new WeeklyCommand(ctx).RunAsync(new WeeklyOptions("2026-W50", false, false, false), default);
        var report = await store.LoadWeeklyAsync("2026-W50", default);
        Assert.Equal(EditionModes.Fallback, report!.Mode);
        Assert.True(report.Partial);
        Assert.Equal(8, report.Items.Count);
        Assert.Empty(report.Summary);
        Assert.Null(report.Conclusion);
        Assert.Equal(report.Items.OrderByDescending(i => i.Score).Select(i => i.Id), report.Items.Select(i => i.Id));
    }

    [Fact]
    public async Task Invalid_week_is_rejected() =>
        Assert.Equal(2, await new WeeklyCommand(Build().Ctx).RunAsync(new WeeklyOptions("2026-W99", false, false, false), default));
}
