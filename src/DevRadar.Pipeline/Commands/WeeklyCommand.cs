using System.Text;
using DevRadar.Core;
using DevRadar.Core.Abstractions;
using DevRadar.Core.Ai;
using DevRadar.Core.Jobs;
using DevRadar.Core.Models;
using DevRadar.Core.Time;
using DevRadar.Pipeline.Ai;
using DevRadar.Pipeline.Infrastructure;
using Microsoft.Extensions.Logging;

namespace DevRadar.Pipeline.Commands;

public sealed record WeeklyOptions(string? Week, bool Force, bool DryRun, bool NoAi);

/// <summary>Builds the weekly report from the stored daily editions; nothing is collected again.</summary>
public sealed class WeeklyCommand(RunContext ctx)
{
    private readonly ILogger _log = ctx.Logs.CreateLogger("weekly");

    public RunSummary Summary { get; } = new() { Title = "DevRadar: informe semanal" };

    public async Task<int> RunAsync(WeeklyOptions options, CancellationToken ct)
    {
        var s = ctx.Config.Settings;
        var week = options.Week ?? IsoWeeks.WeekId(ctx.Clock.Today);
        if (!IsoWeeks.TryParse(week, out _, out _))
        {
            _log.LogError("Semana inválida {Week}. Formato: AAAA-Www (por ejemplo 2026-W50).", week);
            return 2;
        }
        Summary.Title = $"DevRadar: informe semanal {week}";
        var (monday, sunday) = IsoWeeks.Range(week);
        var existing = await ctx.Store.LoadWeeklyAsync(week, ct);
        if (existing is { Mode: EditionModes.Ai } && !options.Force)
        {
            _log.LogInformation("El informe {Week} ya existe. Usá --force para regenerarlo.", week);
            Summary.Add("Resultado", "El informe ya existía; no se gastaron llamadas.");
            return 0;
        }

        var editions = new List<DailyEdition>();
        for (var d = monday; d <= sunday; d = d.AddDays(1))
            if (await ctx.Store.LoadDailyAsync(EditionClock.FormatDate(d), ct) is { } e) editions.Add(e);
        var items = editions.SelectMany(e => e.Items.Select(i => new WeeklyItem(i, e.Date))).ToList();
        var partial = editions.Count < s.Weekly.MinEditionsForFull;

        var jobs = new List<JobPosting>();
        for (var d = monday; d <= sunday; d = d.AddDays(1))
            if (await ctx.Store.LoadJobsAsync(EditionClock.FormatDate(d), ct) is { } j) jobs.AddRange(j.Jobs);
        var metrics = JobMetricsCalculator.Calculate(
            jobs.Where(j => ctx.Clock.EditionDateOf(j.PublishedAt) >= monday.AddDays(-7)),
            EditionClock.FormatDate(monday), EditionClock.FormatDate(sunday), s.Weekly.JobsMinForPercent);

        var skeleton = new WeeklyReport
        {
            Week = week,
            From = EditionClock.FormatDate(monday),
            To = EditionClock.FormatDate(sunday),
            GeneratedAt = ctx.Time.GetUtcNow(),
            Mode = EditionModes.Fallback,
            Partial = partial,
            Notice = partial ? $"Semana parcial: solo hubo {editions.Count} ediciones diarias." : null,
            Editions = editions.Select(e => e.Date).ToList(),
            JobMetrics = metrics,
        };

        var usage = await ctx.Store.LoadAiUsageAsync(ct);
        var budget = new AiBudget(s.Ai.MaxCallsWeekly, s.Ai.MaxCallsPerQuotaDay, ctx.Clock.QuotaDay, usage);
        WeeklyReport? report = null;
        string? problem = options.NoAi ? "Ejecutado con --no-ai." : !ctx.HasAiKey ? "No hay GEMINI_API_KEY configurada." : items.Count == 0 ? "No hay ediciones esta semana." : null;
        if (problem is null)
        {
            var previous = await PreviousTagCountsAsync(week, s.Weekly.TrendHistoryWeeks, ct);
            var gateway = new AiGateway(ctx.AiClient, s.Ai, budget, ctx.Time, _log);
            var prompts = new PromptLibrary(ctx.Paths.Prompts, ctx.Config.Profile);
            var (content, sourceText) = BuildInput(items, metrics);
            var request = new AiRequest("informe semanal", prompts.System, prompts.Task("weekly") + "\n\n" + content, ResponseSchemas.Weekly, s.Ai.Temperature);
            for (var attempt = 0; attempt < 2 && report is null; attempt++)
            {
                try
                {
                    var dto = await gateway.AskAsync<WeeklyDto>(request, ct);
                    var result = WeeklyComposer.Compose(dto, skeleton with { Mode = EditionModes.Ai, Model = gateway.LastModel }, items, previous, sourceText, s.Weekly.MaxWords);
                    foreach (var e in result.Errors) Summary.Errors.Add("IA: " + e);
                    report = result.Report;
                }
                catch (AiUnavailableException ex)
                {
                    problem = ex.Message;
                    break;
                }
            }
            problem ??= report is null ? "La IA no devolvió un informe válido." : null;
        }

        if (report is null)
        {
            if (existing is { Mode: EditionModes.Ai })
            {
                _log.LogWarning("La IA falló ({Problem}); conservo el informe existente.", problem);
                return 0;
            }
            _log.LogWarning("Informe semanal básico: {Problem}", problem);
            Summary.Errors.Add("IA: " + problem);
            var top = items.OrderByDescending(i => i.Item.Score).Take(s.Weekly.FallbackTopItems).ToList();
            report = skeleton with
            {
                Notice = string.Join(" ", new[] { skeleton.Notice, "Informe básico: la IA no estuvo disponible, así que ves las noticias mejor puntuadas de la semana, sin conclusiones." }.OfType<string>()),
                Items = top.Select(WeeklyComposer.ToRef).ToList(),
            };
            report = report with { Words = WeeklyComposer.CountWords(report) };
        }

        await ctx.Store.SaveWeeklyAsync(report, ct);
        await IndexUpdater.UpdateForWeeklyAsync(ctx.Store, report, ctx.Time, ct);
        if (budget.CallsThisRun > 0) await ctx.Store.SaveAiUsageAsync(budget.ToState(), ct);

        Summary.Add("Semana", $"{week} ({report.From} a {report.To})");
        Summary.Add("Modo", report.Mode + (report.Partial ? " (parcial)" : ""));
        Summary.Add("Ediciones usadas", editions.Count);
        Summary.Add("Noticias de la semana", items.Count);
        Summary.Add("Avisos laborales analizados", metrics.Analyzed);
        Summary.Add("Palabras", report.Words);
        Summary.Add("Llamadas a IA", budget.CallsThisRun);
        _log.LogInformation("Informe {Week} guardado: {Mode}, {Words} palabras", week, report.Mode, report.Words);
        return 0;
    }

    private static (string Content, string SourceText) BuildInput(IReadOnlyList<WeeklyItem> items, JobMetrics metrics)
    {
        var sb = new StringBuilder("Noticias de la semana:\n\n");
        var source = new StringBuilder();
        foreach (var w in items.OrderByDescending(i => i.Item.Score))
        {
            var i = w.Item;
            var text = $"{i.Title}\n{i.WhatHappened ?? i.OriginalTitle}\nPor qué importa: {i.WhyItMatters ?? "-"}\nEtiquetas: {string.Join(", ", i.Tags)}";
            source.AppendLine(text).AppendLine(i.OriginalTitle);
            sb.AppendLine($"id: {i.Id} | fecha: {w.Date} | sección: {i.Section} | tipo: {i.ContentType} | nivel: {i.Level} | puntaje: {i.Score} | fuente: {i.Source.Name}");
            sb.AppendLine(PromptLibrary.Delimit(i.Id, text));
            sb.AppendLine();
        }
        var m = JsonFiles.Serialize(metrics, indented: false);
        source.AppendLine(m);
        sb.AppendLine("Métricas del mercado laboral (calculadas por el sistema; usá solo estos números):");
        sb.AppendLine(m);
        return (sb.ToString(), source.ToString());
    }

    private async Task<IReadOnlyDictionary<string, int>> PreviousTagCountsAsync(string week, int weeks, CancellationToken ct)
    {
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        var found = 0;
        for (var w = 1; w <= weeks; w++)
        {
            var (mon, sun) = IsoWeeks.Range(IsoWeeks.Previous(week, w));
            var any = false;
            for (var d = mon; d <= sun; d = d.AddDays(1))
            {
                if (await ctx.Store.LoadDailyAsync(EditionClock.FormatDate(d), ct) is not { } e) continue;
                any = true;
                foreach (var tag in e.Items.SelectMany(i => i.Tags)) counts[tag] = counts.GetValueOrDefault(tag) + 1;
            }
            if (any) found++;
        }
        if (found > 0) counts["__weeks"] = found;
        return counts;
    }
}
