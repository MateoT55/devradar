using System.Text.RegularExpressions;

namespace DevRadar.Core.Text;

/// <summary>Checks that every number or version written by the AI also appears in the source text.</summary>
public static partial class NumberChecker
{
    public static IReadOnlyList<string> Extract(string? text)
    {
        if (string.IsNullOrEmpty(text)) return [];
        return NumberRegex().Matches(text).Select(m => Normalize(m.Value)).Where(n => n.Length > 0).Distinct().ToList();
    }

    public static IReadOnlyList<string> FindMissing(string generated, string source)
    {
        var available = Extract(source).ToHashSet(StringComparer.Ordinal);
        // "10.0" in a summary is fine if the source says "10" or ".NET 10".
        foreach (var n in available.ToList())
        {
            if (n.EndsWith(".0", StringComparison.Ordinal)) available.Add(n[..^2]);
            else if (!n.Contains('.')) available.Add(n + ".0");
        }
        return Extract(generated).Where(n => !available.Contains(n)).ToList();
    }

    private static string Normalize(string raw)
    {
        var value = raw.Trim().TrimEnd('.', ',');
        // 1.000 / 1,000 / 1 000 thousands separators -> 1000
        if (ThousandsRegex().IsMatch(value)) return ThousandsSepRegex().Replace(value, "");
        // Spanish decimal comma -> dot
        return value.Replace(',', '.');
    }

    [GeneratedRegex(@"\d+(?:[.,]\d+)*")]
    private static partial Regex NumberRegex();

    [GeneratedRegex(@"^\d{1,3}(?:[.,]\d{3})+$")]
    private static partial Regex ThousandsRegex();

    [GeneratedRegex(@"[.,]")]
    private static partial Regex ThousandsSepRegex();
}
