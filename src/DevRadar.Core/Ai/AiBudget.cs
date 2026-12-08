using DevRadar.Core.Models;

namespace DevRadar.Core.Ai;

/// <summary>Counts AI calls for one run and for the provider's quota day. Every attempt counts, retries included.</summary>
public sealed class AiBudget(int maxCallsThisRun, int maxCallsPerQuotaDay, string quotaDay, AiUsageState usage)
{
    private readonly Dictionary<string, AiUsageDay> _days = usage.Days.ToDictionary(d => d.QuotaDay, StringComparer.Ordinal);

    public int CallsThisRun { get; private set; }

    public int CallsToday => _days.TryGetValue(quotaDay, out var d) ? d.Calls : 0;

    public int CallsTodayFor(string model) => _days.TryGetValue(quotaDay, out var d) ? d.ByModel.GetValueOrDefault(model) : 0;

    public int Remaining => Math.Max(0, Math.Min(maxCallsThisRun - CallsThisRun, maxCallsPerQuotaDay - CallsToday));

    public bool CanCall => Remaining > 0;

    public void Record(string model, bool rateLimited)
    {
        CallsThisRun++;
        var day = _days.TryGetValue(quotaDay, out var d) ? d : new AiUsageDay(quotaDay, 0, new Dictionary<string, int>(), 0);
        var byModel = new Dictionary<string, int>(day.ByModel, StringComparer.Ordinal);
        byModel[model] = byModel.GetValueOrDefault(model) + 1;
        _days[quotaDay] = day with { Calls = day.Calls + 1, ByModel = byModel, RateLimited = day.RateLimited + (rateLimited ? 1 : 0) };
    }

    /// <summary>Usage to persist, keeping the last 30 quota days.</summary>
    public AiUsageState ToState() => new()
    {
        Days = _days.Values.OrderByDescending(d => d.QuotaDay, StringComparer.Ordinal).Take(30).ToList(),
    };
}
