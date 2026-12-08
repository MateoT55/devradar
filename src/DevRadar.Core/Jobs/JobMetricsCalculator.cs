using DevRadar.Core.Models;
using DevRadar.Core.Text;

namespace DevRadar.Core.Jobs;

public static class JobMetricsCalculator
{
    public static IReadOnlyList<JobPosting> Deduplicate(IEnumerable<JobPosting> jobs) =>
        jobs.GroupBy(j => Key(j))
            .Select(g => g.OrderByDescending(j => j.Text.Length).First())
            .ToList();

    private static string Key(JobPosting j) =>
        TextTools.TitleKey((j.Company ?? "") + " " + j.Title);

    public static JobMetrics Calculate(IEnumerable<JobPosting> postings, string from, string to, int minForPercent)
    {
        var jobs = Deduplicate(postings);
        var n = jobs.Count;
        var usePercent = n >= minForPercent;
        CountShare Share(string label, int count, int total) =>
            new(label, count, usePercent && total > 0 ? Math.Round(100.0 * count / total, 1) : null);

        var dotnet = jobs.Where(j => JobAnalyzer.IsDotNet(j.Technologies)).ToList();
        var techs = dotnet
            .SelectMany(j => j.Technologies.Where(t => t is not "C#" and not ".NET"))
            .GroupBy(t => t)
            .OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal)
            .Take(10)
            .Select(g => new CountShare(g.Key, g.Count(), dotnet.Count >= minForPercent ? Math.Round(100.0 * g.Count() / dotnet.Count, 1) : null))
            .ToList();

        var modality = jobs.GroupBy(j => j.Modality)
            .OrderByDescending(g => g.Count())
            .Select(g => Share(g.Key, g.Count(), n))
            .ToList();

        // Never mix currencies or periods: one row per currency + period.
        var salaries = jobs.Where(j => j.Salary is { Min: not null })
            .GroupBy(j => (j.Salary!.Currency, j.Salary.Period))
            .Select(g =>
            {
                var mids = g.Select(j => (j.Salary!.Min!.Value + (j.Salary.Max ?? j.Salary.Min!.Value)) / 2).Order().ToList();
                var median = mids.Count % 2 == 1 ? mids[mids.Count / 2] : (mids[mids.Count / 2 - 1] + mids[mids.Count / 2]) / 2;
                return new SalaryStat(g.Key.Currency, g.Key.Period, mids.Count, mids[0], median, mids[^1]);
            })
            .OrderByDescending(s => s.Count)
            .ToList();

        return new JobMetrics
        {
            Analyzed = n,
            DotNetPostings = dotnet.Count,
            Sources = jobs.Select(j => j.SourceId).Distinct().Order(StringComparer.Ordinal).ToList(),
            From = from,
            To = to,
            UsesPercentages = usePercent,
            TopTechnologiesWithDotNet = techs,
            Junior = Share("junior", jobs.Count(j => j.Seniority == "junior"), n),
            Modality = modality,
            EnglishRequired = Share("inglés requerido", jobs.Count(j => j.EnglishRequired == true), n),
            Salaries = salaries,
        };
    }
}
