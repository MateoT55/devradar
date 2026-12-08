using DevRadar.Core.Models;
using DevRadar.Core.Text;

namespace DevRadar.Core.Ai;

public sealed record WeeklyItem(EditionItem Item, string Date);

/// <summary>Turns the model's weekly answer into a report, dropping every claim that cannot be backed by items.</summary>
public static class WeeklyComposer
{
    public const int MaxClaimChars = 700;

    public sealed record Result(WeeklyReport? Report, IReadOnlyList<string> Errors);

    public static Result Compose(
        WeeklyDto? dto,
        WeeklyReport skeleton,
        IReadOnlyList<WeeklyItem> items,
        IReadOnlyDictionary<string, int> previousTagCounts,
        string sourceText,
        int maxWords)
    {
        var errors = new List<string>();
        if (dto is null) return new Result(null, ["respuesta vacía"]);
        var byId = items.ToDictionary(i => i.Item.Id, StringComparer.Ordinal);

        IReadOnlyList<string>? Ids(List<string>? ids, string where, int min = 1)
        {
            var list = (ids ?? []).Distinct().ToList();
            if (list.Count < min || list.Any(id => !byId.ContainsKey(id)))
            {
                errors.Add($"{where}: ids inexistentes o insuficientes");
                return null;
            }
            return list;
        }

        bool TextOk(string? text, string where, int max = MaxClaimChars)
        {
            if (string.IsNullOrWhiteSpace(text) || text.Length > max) { errors.Add($"{where}: texto vacío o largo"); return false; }
            if (TextTools.ContainsUrl(text)) { errors.Add($"{where}: contiene un enlace"); return false; }
            var missing = NumberChecker.FindMissing(text, sourceText);
            if (missing.Count > 0) { errors.Add($"{where}: números sin respaldo ({string.Join(", ", missing.Take(3))})"); return false; }
            return true;
        }

        List<WeeklyClaim> Claims(List<ClaimDto>? claims, string where, int maxCount) =>
            (claims ?? []).Take(maxCount)
                .Select((c, i) => (c, ids: TextOk(c.Text, $"{where}[{i}]") ? Ids(c.ItemIds, $"{where}[{i}]") : null))
                .Where(x => x.ids is not null)
                .Select(x => new WeeklyClaim(x.c.Text!.Trim(), x.ids!))
                .ToList();

        var summary = Claims(dto.Summary, "summary", 5);
        if (summary.Count == 0) return new Result(null, [.. errors, "la semana en 5 líneas quedó vacía"]);

        var topics = (dto.TopTopics ?? []).Take(5)
            .Select((t, i) => (t, ok: TextOk(t.Title, $"topTopics[{i}].title", 120) && TextOk(t.Text, $"topTopics[{i}]"), ids: Ids(t.ItemIds, $"topTopics[{i}]")))
            .Where(x => x.ok && x.ids is not null)
            .Select(x => new WeeklyTopic(x.t.Title!.Trim(), x.t.Text!.Trim(), x.ids!))
            .ToList();

        var trends = new List<WeeklyTrend>();
        foreach (var (t, i) in (dto.Trends ?? []).Take(5).Select((t, i) => (t, i)))
        {
            var ids = Ids(t.ItemIds, $"trends[{i}]", min: 2);
            if (ids is null || !TextOk(t.Topic, $"trends[{i}].topic", 120) || !TextOk(t.Text, $"trends[{i}]")) continue;
            // A trend needs at least two items from different sources.
            if (ids.Select(id => byId[id].Item.Source.Id).Distinct().Count() < 2) { errors.Add($"trends[{i}]: una sola fuente"); continue; }
            var tags = (t.Tags ?? []).Select(x => x.Trim().ToLowerInvariant()).Where(x => x.Length > 0).Distinct().Take(5).ToList();
            trends.Add(new WeeklyTrend(t.Topic!.Trim(), t.Text!.Trim(), tags, Direction(tags, items, previousTagCounts), ids));
        }

        var others = (dto.Others ?? [])
            .Where(o => o.Section is Sections.Architecture or Sections.Freelance or Sections.Experiences)
            .GroupBy(o => o.Section!)
            .Select(g => new WeeklySection(g.Key, SectionTitle(g.Key), Claims(g.Select(o => new ClaimDto { Text = o.Text, ItemIds = o.ItemIds }).ToList(), $"others.{g.Key}", 2)))
            .Where(s => s.Claims.Count > 0)
            .ToList();

        WeeklyConclusion? conclusion = null;
        if (dto.Conclusion is { } c)
        {
            List<WeeklyAdvice> Advice(IEnumerable<AdviceDto>? list, string where, int max) =>
                (list ?? []).Take(max)
                    .Select((a, i) => (a, ok: TextOk(a.What, $"{where}[{i}].what", 200) && TextOk(a.Why, $"{where}[{i}].why", 400), ids: Ids(a.ItemIds, $"{where}[{i}]")))
                    .Where(x => x.ok && x.ids is not null)
                    .Select(x => new WeeklyAdvice(x.a.What!.Trim(), x.a.Why!.Trim(), x.ids!))
                    .ToList();
            conclusion = new WeeklyConclusion(
                Advice(c.Learn, "conclusion.learn", 2),
                c.Try is null ? null : Advice([c.Try], "conclusion.try", 1).FirstOrDefault(),
                Advice(c.Ignore, "conclusion.ignore", 3));
        }

        WeeklySection? Section(List<ClaimDto>? claims, string key, string title, int max)
        {
            var list = Claims(claims, key, max);
            return list.Count == 0 ? null : new WeeklySection(key, title, list);
        }

        var cited = summary.SelectMany(x => x.ItemIds)
            .Concat(topics.SelectMany(x => x.ItemIds))
            .Concat(trends.SelectMany(x => x.ItemIds))
            .Concat(others.SelectMany(o => o.Claims.SelectMany(x => x.ItemIds)))
            .ToList();

        var report = skeleton with
        {
            Summary = summary,
            TopTopics = topics,
            Trends = trends,
            MyArea = Section(dto.MyArea, "myArea", "Mi área", 4),
            AiWorld = Section(dto.AiWorld, "aiWorld", "La IA en el mundo", 4),
            JobMarket = Section(dto.JobMarket, "jobMarket", "Mercado laboral junior", 3),
            Others = others,
            Conclusion = conclusion,
        };
        var allCited = cited
            .Concat(report.MyArea?.Claims.SelectMany(x => x.ItemIds) ?? [])
            .Concat(report.AiWorld?.Claims.SelectMany(x => x.ItemIds) ?? [])
            .Concat(report.JobMarket?.Claims.SelectMany(x => x.ItemIds) ?? [])
            .Concat(conclusion is null ? [] : conclusion.Learn.Concat(conclusion.Ignore).Concat(conclusion.Try is null ? [] : [conclusion.Try]).SelectMany(a => a.ItemIds))
            .ToHashSet(StringComparer.Ordinal);

        report = report with
        {
            Items = items.Where(i => allCited.Contains(i.Item.Id)).Select(ToRef).ToList(),
        };
        var words = CountWords(report);
        if (words > maxWords) return new Result(null, [.. errors, $"el informe tiene {words} palabras (máximo {maxWords})"]);
        return new Result(report with { Words = words }, errors);
    }

    public static WeeklyItemRef ToRef(WeeklyItem i) =>
        new(i.Item.Id, i.Date, i.Item.Title, i.Item.Url, i.Item.Section, i.Item.Level, i.Item.Score, i.Item.Source.Name);

    /// <summary>Compares how many items carry the trend's tags this week against the average of previous weeks.</summary>
    public static string Direction(IReadOnlyList<string> tags, IReadOnlyList<WeeklyItem> items, IReadOnlyDictionary<string, int> previousTagCounts)
    {
        if (tags.Count == 0 || previousTagCounts.Count == 0 || !previousTagCounts.ContainsKey("__weeks")) return "unknown";
        var weeks = Math.Max(1, previousTagCounts["__weeks"]);
        var now = items.Count(i => i.Item.Tags.Intersect(tags).Any());
        var before = tags.Sum(t => previousTagCounts.GetValueOrDefault(t)) / (double)weeks;
        if (now > before * 1.5 && now - before >= 1) return "up";
        if (now < before * 0.67 && before - now >= 1) return "down";
        return "same";
    }

    public static int CountWords(WeeklyReport r) =>
        r.Summary.Sum(c => TextTools.CountWords(c.Text))
        + r.TopTopics.Sum(t => TextTools.CountWords(t.Title) + TextTools.CountWords(t.Text))
        + r.Trends.Sum(t => TextTools.CountWords(t.Topic) + TextTools.CountWords(t.Text))
        + new[] { r.MyArea, r.AiWorld, r.JobMarket }.Where(s => s is not null).Concat(r.Others).Sum(s => s!.Claims.Sum(c => TextTools.CountWords(c.Text)))
        + (r.Conclusion is null ? 0 : r.Conclusion.Learn.Concat(r.Conclusion.Ignore).Concat(r.Conclusion.Try is null ? [] : [r.Conclusion.Try]).Sum(a => TextTools.CountWords(a.What) + TextTools.CountWords(a.Why)))
        + r.Items.Sum(i => TextTools.CountWords(i.Title));

    public static string SectionTitle(string section) => section switch
    {
        Sections.Architecture => "Arquitectura y buenas prácticas",
        Sections.Freelance => "Freelance y agencias",
        Sections.Experiences => "Experiencias de programadores",
        _ => section,
    };
}
