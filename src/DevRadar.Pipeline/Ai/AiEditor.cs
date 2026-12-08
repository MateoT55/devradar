using System.Text;
using DevRadar.Core.Abstractions;
using DevRadar.Core.Ai;
using DevRadar.Core.Config;
using DevRadar.Core.Models;
using DevRadar.Core.Text;
using Microsoft.Extensions.Logging;

namespace DevRadar.Pipeline.Ai;

/// <summary>The three AI steps of the daily edition: classify, summarize and write the day's conclusion.</summary>
public sealed class AiEditor(AiGateway gateway, PromptLibrary prompts, AiSettings settings, ILogger logger)
{
    public List<string> Problems { get; } = [];

    public async Task<IReadOnlyDictionary<string, Classification>> ClassifyAsync(IReadOnlyList<Candidate> candidates, int reservedCalls, CancellationToken ct)
    {
        var result = new Dictionary<string, Classification>(StringComparer.Ordinal);
        var size = settings.ClassifyBatchSize;
        // With the budget left, only the best-ranked candidates can be classified.
        var callsForThis = Math.Max(0, gateway.Budget.Remaining - reservedCalls);
        var take = Math.Min(candidates.Count, callsForThis * size);
        var pending = candidates.Take(take).ToList();
        if (take < candidates.Count) logger.LogInformation("IA: por cuota se clasifican {Take} de {Total} candidatas", take, candidates.Count);

        foreach (var batch in pending.Chunk(size))
        {
            ValidationOutcome<Classification> outcome;
            try { outcome = await ClassifyBatchAsync(batch, ct); }
            catch (AiUnavailableException ex) when (result.Count > 0 || ex.Transient)
            {
                // Keep what was already classified; a later batch may still work after a passing overload.
                Problems.Add("clasificación: " + ex.Message);
                if (gateway.Unavailable) break;
                continue;
            }
            foreach (var c in outcome.Valid) result[c.Id] = c;
            if (outcome.FailedIds.Count > 0 && gateway.Budget.Remaining > reservedCalls + RemainingBatches(pending, batch, size))
            {
                var retry = await ClassifyBatchAsync(batch.Where(c => outcome.FailedIds.Contains(c.Id)).ToArray(), ct);
                foreach (var c in retry.Valid) result[c.Id] = c;
                Note("clasificación", retry.Errors);
            }
            else Note("clasificación", outcome.Errors);
        }
        return result;
    }

    private static int RemainingBatches(List<Candidate> all, Candidate[] current, int size)
    {
        var index = all.IndexOf(current[^1]);
        return (int)Math.Ceiling((all.Count - index - 1) / (double)size);
    }

    private async Task<ValidationOutcome<Classification>> ClassifyBatchAsync(Candidate[] batch, CancellationToken ct)
    {
        var sb = new StringBuilder("Noticias a clasificar:\n\n");
        foreach (var c in batch)
        {
            sb.AppendLine($"id: {c.Id}");
            sb.AppendLine($"fuente: {c.SourceName} (sección sugerida: {c.DefaultSection})");
            sb.AppendLine($"idioma: {c.Language}");
            if (c.Points is not null) sb.AppendLine($"puntos: {c.Points}, comentarios: {c.CommentCount ?? 0}");
            sb.AppendLine(PromptLibrary.Delimit(c.Id, $"Título: {c.Title}\n{TextTools.Truncate(c.Content, 700)}"));
            sb.AppendLine();
        }
        var request = new AiRequest("clasificar", prompts.System, prompts.Task("classify") + "\n\n" + sb, ResponseSchemas.Classification(batch.Length), settings.Temperature);
        var dto = await gateway.AskAsync<ClassificationBatchDto>(request, ct, settings.ClassifyModels);
        return AiOutputValidator.ValidateClassifications(dto, batch.Select(c => c.Id).ToList());
    }

    public async Task<IReadOnlyDictionary<string, ItemSummary>> SummarizeAsync(
        IReadOnlyList<(Candidate Candidate, Classification Classification)> items, int reservedCalls, CancellationToken ct)
    {
        var result = new Dictionary<string, ItemSummary>(StringComparer.Ordinal);
        foreach (var batch in items.Chunk(settings.SummarizeBatchSize))
        {
            ValidationOutcome<ItemSummary> outcome;
            try { outcome = await SummarizeBatchAsync(batch, ct); }
            catch (AiUnavailableException ex) when (result.Count > 0 || ex.Transient)
            {
                Problems.Add("resumen: " + ex.Message);
                if (gateway.Unavailable) break;
                continue;
            }
            foreach (var s in outcome.Valid) result[s.Id] = s;
            if (outcome.FailedIds.Count > 0 && gateway.Budget.Remaining > reservedCalls)
            {
                Note("resumen (primer intento)", outcome.Errors);
                var retry = await SummarizeBatchAsync(batch.Where(x => outcome.FailedIds.Contains(x.Candidate.Id)).ToArray(), ct);
                foreach (var s in retry.Valid) result[s.Id] = s;
                Note("resumen", retry.Errors);
            }
            else Note("resumen", outcome.Errors);
        }
        return result;
    }

    public static string SourceText(Candidate c) =>
        c.Title + "\n" + c.Content + (c.TopComments.Count > 0 ? "\n" + string.Join("\n", c.TopComments) : "");

    private async Task<ValidationOutcome<ItemSummary>> SummarizeBatchAsync((Candidate Candidate, Classification Classification)[] batch, CancellationToken ct)
    {
        var sb = new StringBuilder("Noticias a resumir:\n\n");
        var sources = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (c, cl) in batch)
        {
            sources[c.Id] = SourceText(c);
            sb.AppendLine($"id: {c.Id}");
            sb.AppendLine($"sección: {cl.Section} | tipo: {cl.ContentType} | fuente: {c.SourceName} | basis: {c.Basis}");
            if (c.Author is not null) sb.AppendLine($"autor: {c.Author}");
            sb.AppendLine($"publicado: {c.PublishedAt:yyyy-MM-dd}");
            if (cl.RelevanceWhy is not null) sb.AppendLine($"por qué se eligió: {cl.RelevanceWhy}");
            var body = new StringBuilder($"Título original: {c.Title}\n\n{c.Content}");
            if (c.TopComments.Count > 0)
            {
                body.AppendLine("\n\nComentarios de la comunidad:");
                foreach (var comment in c.TopComments) body.AppendLine("- " + comment);
            }
            sb.AppendLine(PromptLibrary.Delimit(c.Id, body.ToString()));
            sb.AppendLine();
        }
        var request = new AiRequest("resumir", prompts.System, prompts.Task("summarize") + "\n\n" + sb, ResponseSchemas.Summary(batch.Length), settings.Temperature);
        var dto = await gateway.AskAsync<SummaryBatchDto>(request, ct);
        return AiOutputValidator.ValidateSummaries(dto, sources);
    }

    public async Task<DailyBrief?> BriefAsync(IReadOnlyList<EditionItem> items, CancellationToken ct)
    {
        if (items.Count == 0 || !gateway.Budget.CanCall) return null;
        var sb = new StringBuilder("Noticias publicadas hoy:\n\n");
        var source = new StringBuilder();
        foreach (var i in items)
        {
            var text = $"{i.Title}\n{i.WhatHappened}\nPor qué importa: {i.WhyItMatters}";
            source.AppendLine(text);
            sb.AppendLine($"id: {i.Id} | sección: {i.Section} | nivel: {i.Level} | puntaje: {i.Score}");
            sb.AppendLine(PromptLibrary.Delimit(i.Id, text));
            sb.AppendLine();
        }
        var request = new AiRequest("conclusión del día", prompts.System, prompts.Task("brief") + "\n\n" + sb, ResponseSchemas.Brief, settings.Temperature);
        var dto = await gateway.AskAsync<BriefDto>(request, ct);
        var (brief, error) = AiOutputValidator.ValidateBrief(dto, items.Select(i => i.Id).ToList(), source.ToString());
        if (error is not null) Note("conclusión", [error]);
        return brief;
    }

    private void Note(string step, IReadOnlyList<string> errors)
    {
        foreach (var e in errors)
        {
            logger.LogWarning("IA {Step}: rechazado {Error}", step, e);
            Problems.Add($"{step}: {e}");
        }
    }
}
