using System.Globalization;
using System.Text.RegularExpressions;
using DevRadar.Core.Text;

namespace DevRadar.Core.Jobs;

/// <summary>Heuristics that turn free text from a job posting into comparable fields.</summary>
public static partial class JobAnalyzer
{
    public static readonly IReadOnlyDictionary<string, string[]> TechKeywords = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        ["C#"] = ["c#", "csharp"],
        [".NET"] = [".net", "dotnet", "net core", "asp.net", "asp.net core"],
        ["Azure"] = ["azure"],
        ["AWS"] = ["aws", "amazon web services"],
        ["GCP"] = ["gcp", "google cloud"],
        ["SQL Server"] = ["sql server", "mssql", "t-sql"],
        ["PostgreSQL"] = ["postgres", "postgresql"],
        ["MySQL"] = ["mysql"],
        ["MongoDB"] = ["mongodb", "mongo"],
        ["Redis"] = ["redis"],
        ["Entity Framework"] = ["entity framework", "ef core"],
        ["Docker"] = ["docker"],
        ["Kubernetes"] = ["kubernetes", "k8s"],
        ["React"] = ["react", "react.js", "reactjs"],
        ["Angular"] = ["angular"],
        ["Vue"] = ["vue", "vue.js"],
        ["TypeScript"] = ["typescript"],
        ["JavaScript"] = ["javascript", "node.js", "nodejs"],
        ["Python"] = ["python"],
        ["Java"] = ["java", "spring boot"],
        ["Go"] = ["golang"],
        ["Blazor"] = ["blazor"],
        ["Microservicios"] = ["microservices", "microservicios"],
        ["RabbitMQ"] = ["rabbitmq"],
        ["Kafka"] = ["kafka"],
        ["CI/CD"] = ["ci/cd", "ci cd", "github actions", "azure devops"],
        ["Git"] = ["git"],
        ["REST"] = ["rest", "restful", "rest api"],
        ["GraphQL"] = ["graphql"],
        ["Testing"] = ["unit testing", "xunit", "nunit", "tdd"],
        ["IA / LLM"] = ["llm", "openai", "machine learning", "genai", "ia generativa"],
    };

    public static IReadOnlyList<string> Technologies(string text)
    {
        var lower = " " + text.ToLowerInvariant() + " ";
        return TechKeywords
            .Where(kv => kv.Value.Any(k => Contains(lower, k)))
            .Select(kv => kv.Key)
            .ToList();
    }

    public static bool IsDotNet(IReadOnlyList<string> techs) => techs.Contains("C#") || techs.Contains(".NET");

    public static string? Seniority(string text)
    {
        var t = TextTools.RemoveDiacritics(text.ToLowerInvariant());
        if (JuniorRegex().IsMatch(t)) return "junior";
        if (SemiSeniorRegex().IsMatch(t)) return "semi-senior";
        if (SeniorRegex().IsMatch(t)) return "senior";
        return null;
    }

    public static string Modality(string text, bool? remoteFlag = null)
    {
        var t = TextTools.RemoveDiacritics(text.ToLowerInvariant());
        if (HybridRegex().IsMatch(t)) return "hybrid";
        if (remoteFlag == true || RemoteRegex().IsMatch(t)) return "remote";
        if (OnsiteRegex().IsMatch(t) || remoteFlag == false) return "onsite";
        return "unknown";
    }

    public static bool? EnglishRequired(string text)
    {
        var t = TextTools.RemoveDiacritics(text.ToLowerInvariant());
        if (EnglishRegex().IsMatch(t)) return true;
        return null;
    }

    /// <summary>Finds a salary range only when the text states amount, currency and period explicitly.</summary>
    public static Models.Salary? ParseSalary(string text)
    {
        var m = SalaryRegex().Match(text);
        if (!m.Success) return null;
        var currency = m.Groups["cur"].Value.ToUpperInvariant() switch
        {
            "$" or "USD" or "US$" or "U$S" => "USD",
            "€" or "EUR" => "EUR",
            "£" or "GBP" => "GBP",
            "ARS" => "ARS",
            _ => null,
        };
        if (currency is null) return null;
        var min = ParseAmount(m.Groups["min"].Value, m.Groups["k1"].Success && m.Groups["k1"].Value.Length > 0);
        var max = m.Groups["max"].Success ? ParseAmount(m.Groups["max"].Value, m.Groups["k2"].Value.Length > 0 || m.Groups["k1"].Value.Length > 0) : min;
        var after = text.Substring(m.Index + m.Length, Math.Min(40, text.Length - m.Index - m.Length)).ToLowerInvariant();
        var period = PeriodYearRegex().IsMatch(after) ? "year" : PeriodMonthRegex().IsMatch(after) ? "month" : PeriodHourRegex().IsMatch(after) ? "hour" : null;
        if (period is null || min is null) return null;
        return new Models.Salary(min, max, currency, period);
    }

    private static decimal? ParseAmount(string raw, bool thousands)
    {
        var digits = raw.Replace(",", "").Replace(".", "");
        if (!decimal.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var value)) return null;
        return thousands ? value * 1000 : value;
    }

    private static bool Contains(string haystack, string keyword)
    {
        var idx = haystack.IndexOf(keyword, StringComparison.Ordinal);
        while (idx >= 0)
        {
            var before = idx == 0 ? ' ' : haystack[idx - 1];
            var afterIdx = idx + keyword.Length;
            var after = afterIdx >= haystack.Length ? ' ' : haystack[afterIdx];
            if (!char.IsLetterOrDigit(before) && !char.IsLetterOrDigit(after) && after != '#') return true;
            idx = haystack.IndexOf(keyword, idx + 1, StringComparison.Ordinal);
        }
        return false;
    }

    [GeneratedRegex(@"\b(junior|jr\.?|trainee|entry[- ]level|intern(ship)?|pasante|sin experiencia|graduate)\b")]
    private static partial Regex JuniorRegex();

    [GeneratedRegex(@"\b(semi[- ]?senior|ssr|mid[- ]level|mid)\b")]
    private static partial Regex SemiSeniorRegex();

    [GeneratedRegex(@"\b(senior|sr\.?|lead|staff|principal)\b")]
    private static partial Regex SeniorRegex();

    [GeneratedRegex(@"\b(hybrid|hibrido|hibrida)\b")]
    private static partial Regex HybridRegex();

    [GeneratedRegex(@"\b(remote|remoto|remota|100% remote|teletrabajo|work from home)\b")]
    private static partial Regex RemoteRegex();

    [GeneratedRegex(@"\b(onsite|on-site|on site|presencial|in office|in-office)\b")]
    private static partial Regex OnsiteRegex();

    [GeneratedRegex(@"\b(english|ingles)\b.{0,40}\b(fluent|advanced|intermediate|b2|c1|c2|required|avanzado|intermedio|fluido|requerido|excluyente|conversational)\b|\b(fluent|advanced|intermediate|b2|c1|avanzado|intermedio|fluido)\b.{0,20}\b(english|ingles)\b")]
    private static partial Regex EnglishRegex();

    [GeneratedRegex(@"(?<cur>US\$|U\$S|USD|ARS|EUR|GBP|\$|€|£)\s?(?<min>\d{1,3}(?:[.,]\d{3})+|\d+)(?<k1>[kK])?(?:\s?(?:-|–|to|a)\s?(?:US\$|USD|\$|€|£)?\s?(?<max>\d{1,3}(?:[.,]\d{3})+|\d+)(?<k2>[kK])?)?")]
    private static partial Regex SalaryRegex();

    [GeneratedRegex(@"^\s*(/\s*)?(per\s+|a\s+|al\s+|por\s+)?(year|yr|annual|annum|ano|año|anual)")]
    private static partial Regex PeriodYearRegex();

    [GeneratedRegex(@"^\s*(/\s*)?(per\s+|a\s+|al\s+|por\s+)?(month|mo|mes|mensual)")]
    private static partial Regex PeriodMonthRegex();

    [GeneratedRegex(@"^\s*(/\s*)?(per\s+|an\s+|por\s+)?(hour|hr|h|hora)\b")]
    private static partial Regex PeriodHourRegex();
}
