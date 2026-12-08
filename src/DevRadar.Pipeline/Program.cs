using DevRadar.Core.Abstractions;
using DevRadar.Core.Config;
using DevRadar.Core.Time;
using DevRadar.Pipeline.Ai;
using DevRadar.Pipeline.Commands;
using DevRadar.Pipeline.Http;
using DevRadar.Pipeline.Infrastructure;
using DevRadar.Pipeline.Sources;
using DevRadar.Pipeline.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Logging;
using Polly;

namespace DevRadar.Pipeline;

public static class Program
{
    private const string Usage = """
        Uso:
          daily [--date AAAA-MM-DD] [--force] [--dry-run] [--no-ai]
          weekly [--week AAAA-Www] [--force] [--dry-run] [--no-ai]
          check-sources [--enabled] [--id ID]
          validate
        Opciones comunes: --root CARPETA (raíz del repositorio)
        """;

    public static async Task<int> Main(string[] args)
    {
        if (args.Length == 0 || args[0] is "-h" or "--help")
        {
            Console.WriteLine(Usage);
            return args.Length == 0 ? 2 : 0;
        }
        var command = args[0];
        var flags = args.Skip(1).ToList();
        string? Value(string name)
        {
            var i = flags.IndexOf(name);
            return i >= 0 && i + 1 < flags.Count ? flags[i + 1] : null;
        }
        bool Has(string name) => flags.Contains(name);

        using var cts = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) => { e.Cancel = true; cts.Cancel(); };

        RepoPaths paths;
        try { paths = RepoPaths.Discover(Value("--root")); }
        catch (InvalidOperationException ex) { Console.Error.WriteLine(ex.Message); return 2; }

        AppConfig config;
        try { config = ConfigLoader.Load(paths); }
        catch (ConfigException ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 2;
        }

        if (command == "validate") return ValidateCommand.Run(paths, config.Settings.Selection.MaxWords);

        var dryRun = Has("--dry-run");
        using var services = BuildServices(paths, config, dryRun);
        var ctx = services.GetRequiredService<RunContext>();
        try
        {
            switch (command)
            {
                case "daily":
                {
                    DateOnly? date = null;
                    if (Value("--date") is { } d)
                    {
                        if (!EditionClock.TryParseDate(d, out var parsed)) { Console.Error.WriteLine("Fecha inválida. Formato: AAAA-MM-DD."); return 2; }
                        date = parsed;
                    }
                    var daily = new DailyCommand(ctx);
                    var code = await daily.RunAsync(new DailyOptions(date, Has("--force"), dryRun, Has("--no-ai")), cts.Token);
                    WriteSummary(daily.Summary, dryRun, services);
                    return code;
                }
                case "weekly":
                {
                    var weekly = new WeeklyCommand(ctx);
                    var code = await weekly.RunAsync(new WeeklyOptions(Value("--week"), Has("--force"), dryRun, Has("--no-ai")), cts.Token);
                    WriteSummary(weekly.Summary, dryRun, services);
                    return code;
                }
                case "check-sources":
                {
                    var check = new CheckSourcesCommand(ctx);
                    return await check.RunAsync(Has("--enabled"), Value("--id"), cts.Token);
                }
                default:
                    Console.Error.WriteLine($"Comando desconocido: {command}\n{Usage}");
                    return 2;
            }
        }
        catch (OperationCanceledException)
        {
            Console.Error.WriteLine("Cancelado.");
            return 130;
        }
    }

    private static void WriteSummary(RunSummary summary, bool dryRun, ServiceProvider services)
    {
        var markdown = summary.ToMarkdown();
        if (dryRun)
        {
            var store = services.GetRequiredService<IEditionStore>() as FileEditionStore;
            markdown += "\n_Simulación (--dry-run): no se escribió ningún archivo._ Habría escrito: " + string.Join(", ", store?.Written ?? []) + "\n";
        }
        Console.WriteLine();
        Console.WriteLine(markdown);
        var stepSummary = Environment.GetEnvironmentVariable("GITHUB_STEP_SUMMARY");
        if (!string.IsNullOrEmpty(stepSummary)) File.AppendAllText(stepSummary, markdown + "\n");
    }

    public static string UserAgent(Settings settings)
    {
        var server = Environment.GetEnvironmentVariable("GITHUB_SERVER_URL");
        var repo = Environment.GetEnvironmentVariable("GITHUB_REPOSITORY");
        var url = server is not null && repo is not null ? $"{server}/{repo}" : settings.RepositoryUrl;
        return $"DevRadar/1.0 (+{url}; personal news digest; respects robots.txt)";
    }

    private static ServiceProvider BuildServices(RepoPaths paths, AppConfig config, bool dryRun)
    {
        var services = new ServiceCollection();
        services.AddLogging(b => b
            .AddSimpleConsole(o => { o.SingleLine = true; o.TimestampFormat = "HH:mm:ss "; })
            .SetMinimumLevel(LogLevel.Information)
            .AddFilter("System.Net.Http", LogLevel.Warning)
            .AddFilter("Polly", LogLevel.None)
            .AddFilter("Microsoft.Extensions.Http", LogLevel.Warning));

        var configuration = new ConfigurationBuilder()
            .AddUserSecrets(typeof(Program).Assembly, optional: true)
            .AddEnvironmentVariables()
            .Build();
        var apiKey = configuration["GEMINI_API_KEY"];
        var githubToken = configuration["GITHUB_TOKEN"];

        var settings = config.Settings;
        var userAgent = UserAgent(settings);
        services.AddSingleton(TimeProvider.System);

        void Resilient(IHttpClientBuilder builder) => builder
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AutomaticDecompression = System.Net.DecompressionMethods.All })
            .AddHttpMessageHandler(() => new HostLimiterHandler(settings.Collection.MaxConcurrentPerHost))
            .AddResilienceHandler("sources", pipeline =>
            {
                pipeline.AddRetry(new HttpRetryStrategyOptions
                {
                    MaxRetryAttempts = settings.Collection.Retries,
                    BackoffType = DelayBackoffType.Exponential,
                    Delay = TimeSpan.FromSeconds(2),
                    UseJitter = true,
                    ShouldRetryAfterHeader = true,
                    MaxDelay = TimeSpan.FromSeconds(30),
                });
                pipeline.AddTimeout(TimeSpan.FromSeconds(settings.Collection.TimeoutSeconds));
            });

        Resilient(services.AddHttpClient(HttpNames.Sources, c =>
        {
            c.DefaultRequestHeaders.UserAgent.ParseAdd(userAgent);
            c.Timeout = TimeSpan.FromSeconds(90);
        }));
        Resilient(services.AddHttpClient(HttpNames.GitHub, c =>
        {
            c.DefaultRequestHeaders.UserAgent.ParseAdd(userAgent);
            c.DefaultRequestHeaders.Add("X-GitHub-Api-Version", "2022-11-28");
            if (!string.IsNullOrWhiteSpace(githubToken)) c.DefaultRequestHeaders.Authorization = new("Bearer", githubToken);
            c.Timeout = TimeSpan.FromSeconds(90);
        }));
        // No automatic retries for Gemini: every attempt costs quota, so AiGateway decides.
        services.AddHttpClient(HttpNames.Gemini, c =>
        {
            c.DefaultRequestHeaders.UserAgent.ParseAdd(userAgent);
            c.Timeout = TimeSpan.FromSeconds(settings.Ai.RequestTimeoutSeconds);
        });

        services.AddSingleton<INewsSource, RssSource>();
        services.AddSingleton<INewsSource, HackerNewsSource>();
        services.AddSingleton<INewsSource, DevToSource>();
        services.AddSingleton<INewsSource, GitHubReleasesSource>();
        services.AddSingleton<INewsSource, GitHubAdvisoriesSource>();
        services.AddSingleton<INewsSource, JobsSource>();
        services.AddSingleton<Collector>();
        services.AddSingleton(sp => new RobotsCache(sp.GetRequiredService<IHttpClientFactory>(), "DevRadar"));
        services.AddSingleton<ArticleFetcher>();
        services.AddSingleton<HnComments>();
        services.AddSingleton<IEditionStore>(new FileEditionStore(paths.Data, dryRun));
        services.AddSingleton(sp => new GeminiClient(sp.GetRequiredService<IHttpClientFactory>(), settings.Ai, apiKey));
        services.AddSingleton(sp => new RunContext(
            paths, config,
            sp.GetRequiredService<IEditionStore>(),
            sp.GetRequiredService<Collector>(),
            sp.GetRequiredService<GeminiClient>(),
            sp.GetRequiredService<GeminiClient>().HasKey,
            sp.GetRequiredService<ArticleFetcher>(),
            sp.GetRequiredService<HnComments>(),
            sp.GetRequiredService<TimeProvider>(),
            sp.GetRequiredService<ILoggerFactory>()));
        return services.BuildServiceProvider();
    }
}
