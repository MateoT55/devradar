using System.Text.RegularExpressions;
using DevRadar.Core.Models;
using DevRadar.Core.Text;

namespace DevRadar.Core.Ai;

public sealed record ValidationOutcome<T>(IReadOnlyList<T> Valid, IReadOnlyList<string> FailedIds, IReadOnlyList<string> Errors);

/// <summary>
/// Everything the model returns goes through here. Unknown ids, missing fields, out-of-range values,
/// long texts, links and numbers that are not in the source are rejected.
/// </summary>
public static partial class AiOutputValidator
{
    public static class Limits
    {
        public const int Justification = 240;
        public const int Title = 120;
        public const int WhatHappenedMin = 60;
        public const int WhatHappened = 620;
        public const int Analogy = 240;
        public const int GlossaryTerm = 40;
        public const int GlossaryMeaning = 170;
        public const int WhyItMattersMin = 25;
        public const int WhyItMatters = 360;
        public const int ActionText = 220;
        public const int Headline = 160;
        public const int Conclusion = 700;
        public const int Tag = 30;
    }

    public static ValidationOutcome<Classification> ValidateClassifications(ClassificationBatchDto? batch, IReadOnlyCollection<string> expectedIds)
    {
        var errors = new List<string>();
        var valid = new Dictionary<string, Classification>(StringComparer.Ordinal);
        foreach (var dto in batch?.Items ?? [])
        {
            if (dto.Id is null || !expectedIds.Contains(dto.Id)) { errors.Add($"id inexistente: {Shorten(dto.Id)}"); continue; }
            if (valid.ContainsKey(dto.Id)) { errors.Add($"id repetido: {dto.Id}"); continue; }
            var problem = CheckClassification(dto);
            if (problem is not null) { errors.Add($"{dto.Id}: {problem}"); continue; }
            valid[dto.Id] = new Classification
            {
                Id = dto.Id,
                Section = dto.Section!,
                Tags = dto.Tags!.Select(t => t.Trim().ToLowerInvariant()).Distinct().ToList(),
                ContentType = dto.ContentType!,
                Relevance = dto.Relevance,
                Impact = dto.Impact,
                Actionability = dto.Actionability,
                RelevanceWhy = dto.RelevanceWhy,
                ImpactWhy = dto.ImpactWhy,
                ActionabilityWhy = dto.ActionabilityWhy,
            };
        }
        var failed = expectedIds.Where(id => !valid.ContainsKey(id)).ToList();
        return new ValidationOutcome<Classification>(valid.Values.ToList(), failed, errors);
    }

    private static string? CheckClassification(ClassificationDto d)
    {
        if (!Sections.IsValid(d.Section)) return $"sección inválida '{Shorten(d.Section)}'";
        if (!ContentTypes.IsValid(d.ContentType)) return $"tipo inválido '{Shorten(d.ContentType)}'";
        if (d.Tags is null || d.Tags.Count > 5) return "etiquetas faltantes o más de 5";
        if (d.Tags.Any(t => t.Length > Limits.Tag || !TagRegex().IsMatch(t.Trim().ToLowerInvariant()))) return "etiqueta con formato inválido";
        foreach (var (value, why, name) in new[] { (d.Relevance, d.RelevanceWhy, "relevance"), (d.Impact, d.ImpactWhy, "impact"), (d.Actionability, d.ActionabilityWhy, "actionability") })
        {
            if (value is null or < 0 or > 5) return $"{name} fuera de rango";
            if (string.IsNullOrWhiteSpace(why) || why.Length > Limits.Justification) return $"justificación de {name} vacía o larga";
            if (TextTools.ContainsUrl(why)) return "contiene un enlace";
        }
        return null;
    }

    /// <param name="sourceTexts">Id → all the source text the model received for that item.</param>
    public static ValidationOutcome<ItemSummary> ValidateSummaries(SummaryBatchDto? batch, IReadOnlyDictionary<string, string> sourceTexts)
    {
        var errors = new List<string>();
        var valid = new Dictionary<string, ItemSummary>(StringComparer.Ordinal);
        foreach (var dto in batch?.Items ?? [])
        {
            if (dto.Id is null || !sourceTexts.TryGetValue(dto.Id, out var source)) { errors.Add($"id inexistente: {Shorten(dto.Id)}"); continue; }
            if (valid.ContainsKey(dto.Id)) { errors.Add($"id repetido: {dto.Id}"); continue; }
            var problem = CheckSummary(dto, source);
            if (problem is not null) { errors.Add($"{dto.Id}: {problem}"); continue; }
            valid[dto.Id] = new ItemSummary
            {
                Id = dto.Id,
                Title = dto.Title!.Trim(),
                WhatHappened = dto.WhatHappened!.Trim(),
                PlainAnalogy = string.IsNullOrWhiteSpace(dto.PlainAnalogy) ? null : dto.PlainAnalogy.Trim(),
                Glossary = (dto.Glossary ?? []).Select(g => new GlossaryEntry(g.Term!.Trim(), g.Meaning!.Trim())).ToList(),
                WhyItMatters = dto.WhyItMatters!.Trim(),
                Action = new ItemAction(dto.Action!.Type!, dto.Action.Text!.Trim()),
            };
        }
        var failed = sourceTexts.Keys.Where(id => !valid.ContainsKey(id)).ToList();
        return new ValidationOutcome<ItemSummary>(valid.Values.ToList(), failed, errors);
    }

    private static string? CheckSummary(SummaryDto d, string source)
    {
        string? Text(string? value, string field, int min, int max, bool required = true)
        {
            if (string.IsNullOrWhiteSpace(value)) return required ? $"falta {field}" : null;
            if (value.Trim().Length < min) return $"{field} demasiado corto";
            if (value.Length > max) return $"{field} demasiado largo ({value.Length} > {max})";
            if (TextTools.ContainsUrl(value)) return $"{field} contiene un enlace";
            if (EmojiRegex().IsMatch(value)) return $"{field} contiene emojis";
            if (value.Contains("!!", StringComparison.Ordinal)) return $"{field} con signos de exclamación en serie";
            return null;
        }

        var problem = Text(d.Title, "title", 8, Limits.Title)
            ?? Text(d.WhatHappened, "whatHappened", Limits.WhatHappenedMin, Limits.WhatHappened)
            ?? Text(d.PlainAnalogy, "plainAnalogy", 10, Limits.Analogy, required: false)
            ?? Text(d.WhyItMatters, "whyItMatters", Limits.WhyItMattersMin, Limits.WhyItMatters);
        if (problem is not null) return problem;

        if (d.Glossary is { Count: > 2 }) return "más de 2 términos en el glosario";
        foreach (var g in d.Glossary ?? [])
        {
            problem = Text(g.Term, "glossary.term", 1, Limits.GlossaryTerm) ?? Text(g.Meaning, "glossary.meaning", 5, Limits.GlossaryMeaning);
            if (problem is not null) return problem;
        }
        if (d.Action is null || !ActionTypes.IsValid(d.Action.Type)) return "acción inválida";
        problem = Text(d.Action.Text, "action.text", 5, Limits.ActionText);
        if (problem is not null) return problem;

        // Glossary definitions are general knowledge, so only facts about the news are checked.
        var facts = string.Join(" ", d.Title, d.WhatHappened, d.PlainAnalogy, d.WhyItMatters, d.Action.Text);
        var missing = NumberChecker.FindMissing(facts, source);
        return missing.Count > 0 ? $"números que no están en la fuente: {string.Join(", ", missing.Take(5))}" : null;
    }

    public static (DailyBrief? Brief, string? Error) ValidateBrief(BriefDto? dto, IReadOnlyCollection<string> publishedIds, string sourceText)
    {
        if (dto is null) return (null, "respuesta vacía");
        if (string.IsNullOrWhiteSpace(dto.Headline) || dto.Headline.Length > Limits.Headline) return (null, "headline vacío o largo");
        if (string.IsNullOrWhiteSpace(dto.Conclusion) || dto.Conclusion.Length > Limits.Conclusion) return (null, "conclusión vacía o larga");
        if (TextTools.ContainsUrl(dto.Headline) || TextTools.ContainsUrl(dto.Conclusion)) return (null, "contiene un enlace");
        var ids = dto.ItemIds ?? [];
        if (ids.Count == 0 || ids.Any(id => !publishedIds.Contains(id))) return (null, "itemIds inexistentes o vacíos");
        var missing = NumberChecker.FindMissing(dto.Headline + " " + dto.Conclusion, sourceText);
        if (missing.Count > 0) return (null, $"números que no están en las noticias: {string.Join(", ", missing.Take(5))}");
        return (new DailyBrief { Headline = dto.Headline.Trim(), Conclusion = dto.Conclusion.Trim(), ItemIds = ids.Distinct().ToList() }, null);
    }

    private static string Shorten(string? value) => value is null ? "(null)" : TextTools.Truncate(value, 40);

    [GeneratedRegex(@"^[a-z0-9][a-z0-9.+#-]*$")]
    private static partial Regex TagRegex();

    [GeneratedRegex(@"[\u2600-\u27BF]|[\uD83C-\uD83E][\uDC00-\uDFFF]")]
    private static partial Regex EmojiRegex();
}
