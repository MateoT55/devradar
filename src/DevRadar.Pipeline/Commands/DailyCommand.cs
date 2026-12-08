using DevRadar.Core;
using DevRadar.Core.Abstractions;
using DevRadar.Core.Ai;
using DevRadar.Core.Config;
using DevRadar.Core.Models;
using DevRadar.Core.Processing;
using DevRadar.Core.Text;
using DevRadar.Core.Time;
using DevRadar.Pipeline.Ai;
using DevRadar.Pipeline.Http;
using Microsoft.Extensions.Logging;

namespace DevRadar.Pipeline.Commands;

public sealed record DailyOptions(DateOnly? Date, bool Force, bool DryRun, bool NoAi);

public sealed class DailyCommand(RunContext ctx)
{
    private readonly ILogger _log = ctx.Logs.CreateLogger("daily");
    private Settings S => ctx.Config.Settings;

    public RunSummary Summary { get; } = new() { Title = "DevRadar: edición diaria" };

    /// <returns>0 when an edition exists at the end (new or kept), 1 when nothing could be published.</returns>
    public async Task<int> RunAsync(DailyOptions options, CancellationToken ct)
    {
        var date = options.Date ?? ctx.Clock.Today;
        var dateText = EditionClock.FormatDate(date);
        Summary.Title = $"DevRadar: edición diaria {dateText}";
        var existing = await ctx.Store.LoadDailyAsync(dateText, ct);

        if (existing is not null && !options.Force)
        {
            if (existing.Mode == EditionModes.Ai)
            {
                _log.LogInformation("La edición {Date} ya está completa. No hago nada (usá --force para regenerarla).", dateText);
                Summary.Add("Resultado", "La edición ya estaba completa; no se gastaron llamadas.");
                return 0;
            }
            if (options.NoAi || !ctx.HasAiKey)
            {
                _log.LogInformation("Ya hay una edición básica de {Date} y no hay IA para mejorarla.", dateText);
                Summary.Add("Resultado", "Ya había una edición básica y no hay IA disponible para completarla.");
                return 0;
            }
            _log.LogInformation("Hay una edición básica de {Date}: intento reemplazarla por la completa.", dateText);
        }

        var seen = await ctx.Store.LoadSeenAsync(ct);
        var health = await ctx.Store.LoadSourceHealthAsync(ct);
        var firstRun = seen.Items.Count == 0;
        var windowEnd = ctx.Clock.WindowEndFor(date);
        var windowStart = windowEnd.AddHours(-(firstRun ? S.Collection.FirstRunWindowHours : S.Collection.WindowHours));
        var sources = ctx.Config.Sources.Sources.Where(s => s.Enabled).ToList();
        var sourceById = ctx.Config.Sources.Sources.ToDictionary(s => s.Id, StringComparer.Ordinal);

        // 1. Collect
        var collection = await ctx.Collector.CollectAsync(sources, S.Collection, windowStart, windowEnd, dateText, health, ct);
        var ok = collection.Reports.Count(r => r.Ok);
        var failed = collection.Reports.Count(r => !r.Ok);
        foreach (var r in collection.Reports.Where(r => !r.Ok)) Summary.Errors.Add($"Fuente {r.SourceId}: {r.Error}");

        // 2. Normalize
        var normalizer = new Normalizer(HtmlText.FromFragment, S.Collection.MaxArticleChars);
        var normalized = collection.Items.Select(x => normalizer.Normalize(x.Item, x.Source)).OfType<Candidate>().ToList();

        // 3. Deduplicate against this batch and the last N days (never against the edition being rebuilt)
        var historyFrom = EditionClock.FormatDate(date.AddDays(-S.Dedup.HistoryDays));
        var history = seen.Items.Where(h => h.Date != dateText && string.CompareOrdinal(h.Date, historyFrom) >= 0).ToList();
        var dedup = new Deduplicator(S.Dedup).Deduplicate(normalized, history);

        // 4. Prefilter
        var prefilter = new Prefilter(S.Prefilter, ctx.Config.Profile, S.Scoring, sourceById).Apply(dedup.Items, windowStart, windowEnd);
        var candidates = prefilter.Candidates;
        _log.LogInformation("Recolectadas {Collected}, normalizadas {Normalized}, únicas {Unique}, candidatas {Candidates}",
            collection.Items.Count, normalized.Count, dedup.Items.Count, candidates.Count);

        // 5-10. AI path, or rule-based fallback
        DailyEdition? edition = null;
        var usage = await ctx.Store.LoadAiUsageAsync(ct);
        var budget = new AiBudget(S.Ai.MaxCallsDaily, S.Ai.MaxCallsPerQuotaDay, ctx.Clock.QuotaDay, usage);
        string? aiProblem = null;
        if (options.NoAi) aiProblem = "Ejecutado con --no-ai.";
        else if (!ctx.HasAiKey) aiProblem = "No hay GEMINI_API_KEY configurada.";
        else if (!budget.CanCall) aiProblem = "No queda cuota de IA para hoy.";
        else if (candidates.Count > 0)
        {
            try { edition = await BuildWithAiAsync(dateText, candidates, budget, ct); }
            catch (AiUnavailableException ex) { aiProblem = ex.Message; }
            if (edition is null) aiProblem ??= "La IA no devolvió resultados válidos.";
        }

        if (edition is null)
        {
            if (existing is { Mode: EditionModes.Ai })
            {
                // --force with the AI down: never downgrade a complete edition.
                _log.LogWarning("La IA falló ({Problem}); conservo la edición completa existente.", aiProblem);
                Summary.Errors.Add("IA: " + aiProblem);
                await SaveStateAsync(collection, budget, dateText, ct);
                return 0;
            }
            if (aiProblem is not null)
            {
                _log.LogWarning("Edición básica: {Problem}", aiProblem);
                Summary.Errors.Add("IA: " + aiProblem);
            }
            edition = BuildFallback(dateText, candidates, notice: candidates.Count == 0 ? null : EditionComposer.FallbackNotice);
            if (candidates.Count == 0) edition = edition with { Mode = options.NoAi || !ctx.HasAiKey ? EditionModes.Fallback : EditionModes.Ai };
        }

        edition = edition with
        {
            Stats = edition.Stats with
            {
                SourcesOk = ok,
                SourcesFailed = failed,
                Collected = collection.Items.Count,
                Candidates = candidates.Count,
                Published = edition.Items.Count,
                AiCalls = budget.CallsThisRun,
                Words = EditionComposer.CountWords(edition.Brief) + edition.Items.Sum(EditionComposer.CountWords),
            },
        };

        var problems = EditionValidator.Validate(edition, S.Selection.MaxWords);
        if (problems.Count > 0)
        {
            foreach (var p in problems) _log.LogError("Edición inválida: {Problem}", p);
            Summary.Errors.AddRange(problems);
            if (existing is not null) return 0;
            return 1;
        }

        // 11. Save atomically, update indexes and state
        await ctx.Store.SaveDailyAsync(edition, ct);
        var newSeen = seen.Items.Where(h => h.Date != dateText && string.CompareOrdinal(h.Date, historyFrom) >= 0)
            .Concat(edition.Items.Select(i => new SeenEntry(i.Id, i.Url, TextTools.TitleKey(i.OriginalTitle), dateText, i.Source.Id, i.PublishedAt)))
            .ToList();
        await ctx.Store.SaveSeenAsync(new SeenState { Items = newSeen }, ct);
        await SaveStateAsync(collection, budget, dateText, ct);
        await IndexUpdater.UpdateForDailyAsync(ctx.Store, edition, ctx.Time, ct);

        Summary.Add("Modo", edition.Mode);
        Summary.Add("Modelo", edition.Model);
        Summary.Add("Fuentes ok / con error", $"{ok} / {failed}");
        Summary.Add("Recolectadas", collection.Items.Count);
        Summary.Add("Duplicadas en el lote / ya vistas / actualizaciones", $"{dedup.DuplicatesInBatch} / {dedup.SeenBefore} / {dedup.Updates}");
        Summary.Add("Descartadas en el prefiltro", string.Join(", ", prefilter.Rejections.Select(kv => $"{kv.Key}: {kv.Value}")));
        Summary.Add("Candidatas", candidates.Count);
        Summary.Add("Publicadas", edition.Items.Count);
        Summary.Add("Palabras", edition.Stats.Words);
        Summary.Add("Llamadas a IA (ejecución / día de cuota)", $"{budget.CallsThisRun} / {budget.CallsToday}");
        Summary.Add("Avisos laborales recolectados", collection.Jobs.Count);
        _log.LogInformation("Edición {Date} guardada: {Mode}, {Count} noticias, {Words} palabras, {Calls} llamadas a IA",
            dateText, edition.Mode, edition.Items.Count, edition.Stats.Words, budget.CallsThisRun);
        return 0;
    }

    private async Task SaveStateAsync(Sources.CollectionResult collection, AiBudget budget, string dateText, CancellationToken ct)
    {
        await ctx.Store.SaveSourceHealthAsync(collection.Health, ct);
        if (budget.CallsThisRun > 0) await ctx.Store.SaveAiUsageAsync(budget.ToState(), ct);
        if (collection.Jobs.Count > 0)
        {
            var previous = await ctx.Store.LoadJobsAsync(dateText, ct);
            var jobs = (previous?.Jobs ?? []).Concat(collection.Jobs).GroupBy(j => j.Id).Select(g => g.Last()).ToList();
            await ctx.Store.SaveJobsAsync(new JobsDay { Date = dateText, Jobs = jobs }, ct);
        }
    }

    private async Task<DailyEdition?> BuildWithAiAsync(string date, IReadOnlyList<Candidate> candidates, AiBudget budget, CancellationToken ct)
    {
        var gateway = new AiGateway(ctx.AiClient, S.Ai, budget, ctx.Time, _log);
        var prompts = new PromptLibrary(ctx.Paths.Prompts, ctx.Config.Profile);
        var editor = new AiEditor(gateway, prompts, S.Ai, _log);

        // Keep calls for summaries (+1 retry) and the conclusion.
        var summaryCalls = (int)Math.Ceiling(S.Selection.MaxItems / (double)S.Ai.SummarizeBatchSize);
        // Always leave at least one call for classification, even with a tiny budget.
        var reserved = Math.Min(summaryCalls + 2, Math.Max(0, budget.Remaining - 1));
        var classifications = await editor.ClassifyAsync(candidates, reserved, ct);
        Summary.Errors.AddRange(editor.Problems.Select(p => "IA " + p));
        editor.Problems.Clear();
        if (classifications.Count == 0) return null;

        var rated = candidates.Where(c => classifications.ContainsKey(c.Id)).Select(c => (c, classifications[c.Id]));
        var selected = Selector.Select(rated, S.Scoring, S.Selection);
        if (selected.Count == 0)
            return NewEdition(date, EditionModes.Ai, gateway.LastModel, null, new DailyBrief(), []);

        var completed = new List<(Candidate, Classification)>();
        foreach (var s in selected) completed.Add((await CompleteAsync(s.Candidate, ct), s.Classification));

        var summaries = await editor.SummarizeAsync(completed, reservedCalls: 1, ct);
        Summary.Errors.AddRange(editor.Problems.Select(p => "IA " + p));
        editor.Problems.Clear();
        if (summaries.Count == 0) return null;

        var byId = completed.ToDictionary(x => x.Item1.Id, x => x.Item1);
        var items = selected
            .Where(s => summaries.ContainsKey(s.Candidate.Id))
            .Select(s => EditionComposer.ToItem(s with { Candidate = byId[s.Candidate.Id] }, summaries[s.Candidate.Id]))
            .ToList();
        items = EditionComposer.FitWordBudget(EditionComposer.Order(items), 0, S.Selection.MaxWords - 140).ToList();

        DailyBrief? brief = null;
        try { brief = await editor.BriefAsync(items, ct); }
        catch (AiUnavailableException ex) { Summary.Errors.Add("IA conclusión: " + ex.Message); }
        Summary.Errors.AddRange(editor.Problems.Select(p => "IA " + p));
        brief ??= new DailyBrief();
        items = EditionComposer.FitWordBudget(items, EditionComposer.CountWords(brief), S.Selection.MaxWords).ToList();
        if (brief.ItemIds.Count > 0) brief = brief with { ItemIds = brief.ItemIds.Where(id => items.Any(i => i.Id == id)).ToList() };

        return NewEdition(date, EditionModes.Ai, gateway.LastModel, null, brief, EditionComposer.Order(items));
    }

    /// <summary>Completes short finalists with the article text (if robots.txt allows) and top Hacker News comments. Text stays in memory.</summary>
    private async Task<Candidate> CompleteAsync(Candidate c, CancellationToken ct)
    {
        var result = c;
        if (c.Content.Length < S.Collection.MinContentChars && ctx.Articles is not null && !c.Url.StartsWith("https://news.ycombinator.com", StringComparison.Ordinal))
        {
            var text = await ctx.Articles.FetchTextAsync(c.Url, S.Collection.MaxArticleChars, ct);
            result = text is not null && text.Length > c.Content.Length
                ? result with { Content = text, Basis = "full", ReadingMinutes = result.ReadingMinutes ?? Math.Max(1, TextTools.CountWords(text) / 220) }
                : result with { Basis = "excerpt" };
        }
        var hnId = c.SourceType == SourceTypes.HackerNews ? c.ExternalId : null;
        hnId ??= c.Related.Select(r => r.Url).Concat([c.DiscussionUrl ?? ""])
            .Where(u => u.StartsWith("https://news.ycombinator.com/item?id=", StringComparison.Ordinal))
            .Select(u => u["https://news.ycombinator.com/item?id=".Length..])
            .FirstOrDefault();
        if (hnId is not null && ctx.Comments is not null)
        {
            try
            {
                var comments = await ctx.Comments.TopCommentsAsync(hnId, S.Collection.HnTopComments, ct);
                result = result with { TopComments = comments };
            }
            catch (Exception ex) when (ex is HttpRequestException or SourceHttpException or TaskCanceledException or System.Text.Json.JsonException)
            {
                _log.LogInformation("No pude leer comentarios de HN {Id}", hnId);
            }
        }
        return result;
    }

    private DailyEdition BuildFallback(string date, IReadOnlyList<Candidate> candidates, string? notice)
    {
        var rater = new RuleRater(ctx.Config.Profile);
        var selected = Selector.Select(candidates.Select(c => (c, rater.Rate(c))), S.Scoring, S.Selection);
        var items = EditionComposer.Order(selected.Select(s => EditionComposer.ToItem(s, null)));
        return NewEdition(date, EditionModes.Fallback, null, notice, new DailyBrief(), items);
    }

    private DailyEdition NewEdition(string date, string mode, string? model, string? notice, DailyBrief brief, IReadOnlyList<EditionItem> items) => new()
    {
        Date = date,
        GeneratedAt = ctx.Time.GetUtcNow(),
        Mode = mode,
        Model = model,
        Notice = notice,
        Stats = new EditionStats(),
        Brief = brief,
        Items = items,
    };
}

public static class EditionValidator
{
    /// <summary>Semantic checks the JSON schema cannot express.</summary>
    public static IReadOnlyList<string> Validate(DailyEdition e, int maxWords)
    {
        var errors = new List<string>();
        if (!EditionClock.TryParseDate(e.Date, out _)) errors.Add($"fecha inválida: {e.Date}");
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var i in e.Items)
        {
            if (!ids.Add(i.Id)) errors.Add($"{i.Id}: id repetido");
            if (!UrlCanonicalizer.IsSafeHttpUrl(i.Url)) errors.Add($"{i.Id}: URL no http(s)");
            if (i.Related.Any(r => !UrlCanonicalizer.IsSafeHttpUrl(r.Url))) errors.Add($"{i.Id}: enlace relacionado no http(s)");
            if (!Sections.IsValid(i.Section)) errors.Add($"{i.Id}: sección inválida");
            if (i.Level is not (Levels.Must or Levels.Important or Levels.Optional)) errors.Add($"{i.Id}: nivel inválido");
            if (e.Mode == EditionModes.Ai && (i.WhatHappened is null || i.WhyItMatters is null || i.Action is null))
                errors.Add($"{i.Id}: falta resumen, motivo o acción en una edición con IA");
        }
        if (e.Brief.ItemIds.Any(id => !ids.Contains(id))) errors.Add("brief.itemIds apunta a noticias que no están");
        if (e.Items.Count(i => i.Level == Levels.Must) > 3) errors.Add("más de 3 imprescindibles");
        var words = EditionComposer.CountWords(e.Brief) + e.Items.Sum(EditionComposer.CountWords);
        if (words > maxWords) errors.Add($"la edición tiene {words} palabras (máximo {maxWords})");
        return errors;
    }
}
