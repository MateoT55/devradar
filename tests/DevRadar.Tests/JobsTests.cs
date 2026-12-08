using DevRadar.Core.Jobs;
using DevRadar.Core.Models;

namespace DevRadar.Tests;

public class JobsTests
{
    private static JobPosting Job(string id, string title, string text, Salary? salary = null, string source = "s", string? company = null) => new()
    {
        Id = id,
        SourceId = source,
        Title = title,
        Company = company,
        Url = "https://jobs.example.com/" + id,
        PublishedAt = TestData.Now,
        Text = text,
        Technologies = JobAnalyzer.Technologies(title + " " + text),
        Seniority = JobAnalyzer.Seniority(title + " " + text),
        Modality = JobAnalyzer.Modality(text),
        EnglishRequired = JobAnalyzer.EnglishRequired(text),
        Salary = salary,
    };

    [Fact]
    public void Small_samples_show_counts_not_percentages()
    {
        var jobs = Enumerable.Range(0, 5).Select(i => Job("j" + i, $"Junior C# developer {i}", "Remote. C#, .NET, Azure, SQL Server")).ToList();
        var m = JobMetricsCalculator.Calculate(jobs, "2026-12-07", "2026-12-13", 20);
        Assert.False(m.UsesPercentages);
        Assert.Equal(5, m.Analyzed);
        Assert.Equal(5, m.Junior!.Count);
        Assert.Null(m.Junior.Percent);
        Assert.All(m.TopTechnologiesWithDotNet, t => Assert.Null(t.Percent));
        Assert.Contains(m.TopTechnologiesWithDotNet, t => t.Label == "Azure" && t.Count == 5);
    }

    [Fact]
    public void Large_samples_use_percentages()
    {
        var jobs = Enumerable.Range(0, 25).Select(i => Job("j" + i, i < 5 ? $"Junior .NET dev {i}" : $"Senior .NET dev {i}", "Hybrid. C#")).ToList();
        var m = JobMetricsCalculator.Calculate(jobs, "a", "b", 20);
        Assert.True(m.UsesPercentages);
        Assert.Equal(20.0, m.Junior!.Percent);
    }

    [Fact]
    public void Currencies_and_periods_are_never_mixed()
    {
        var jobs = new[]
        {
            Job("a", "Dev A", "C#", new Salary(1000, 2000, "USD", "month")),
            Job("b", "Dev B", "C#", new Salary(3000, 3000, "USD", "month")),
            Job("c", "Dev C", "C#", new Salary(90000, 120000, "USD", "year")),
            Job("d", "Dev D", "C#", new Salary(2000000, null, "ARS", "month")),
        };
        var m = JobMetricsCalculator.Calculate(jobs, "a", "b", 20);
        Assert.Equal(3, m.Salaries.Count);
        var usdMonth = m.Salaries.Single(s => s.Currency == "USD" && s.Period == "month");
        Assert.Equal(2, usdMonth.Count);
        Assert.Equal(1500, usdMonth.Min);
        Assert.Equal(3000, usdMonth.Max);
    }

    [Fact]
    public void Duplicate_postings_across_sources_count_once()
    {
        var jobs = new[]
        {
            Job("a", "Backend .NET Developer", "C#", source: "x", company: "Acme"),
            Job("b", "Backend .NET Developer", "C# and more text", source: "y", company: "Acme"),
        };
        Assert.Equal(1, JobMetricsCalculator.Calculate(jobs, "a", "b", 20).Analyzed);
    }

    [Theory]
    [InlineData("$90k - $120k per year", "USD", "year", 90000, 120000)]
    [InlineData("USD 1.500 - 2.000 por mes", "USD", "month", 1500, 2000)]
    [InlineData("€50/hour", "EUR", "hour", 50, 50)]
    public void Salary_parsing(string text, string currency, string period, int min, int max)
    {
        var s = JobAnalyzer.ParseSalary(text);
        Assert.NotNull(s);
        Assert.Equal(currency, s.Currency);
        Assert.Equal(period, s.Period);
        Assert.Equal(min, s.Min);
        Assert.Equal(max, s.Max);
    }

    [Fact]
    public void Salary_without_period_is_ignored() => Assert.Null(JobAnalyzer.ParseSalary("We pay $5000 bonus"));

    [Fact]
    public void Technology_matching_does_not_confuse_csharp_and_c()
    {
        var t = JobAnalyzer.Technologies("We use C# and Go with React");
        Assert.Contains("C#", t);
        Assert.Contains("React", t);
        Assert.DoesNotContain("Java", t);
    }
}
