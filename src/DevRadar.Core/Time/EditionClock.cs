using System.Globalization;

namespace DevRadar.Core.Time;

/// <summary>Edition dates follow Argentina's calendar; AI quota days follow Pacific time.</summary>
public sealed class EditionClock(TimeProvider time, string editionTimeZone, string quotaTimeZone)
{
    private readonly TimeZoneInfo _editionZone = TimeZoneInfo.FindSystemTimeZoneById(editionTimeZone);
    private readonly TimeZoneInfo _quotaZone = TimeZoneInfo.FindSystemTimeZoneById(quotaTimeZone);

    public DateTimeOffset UtcNow => time.GetUtcNow();

    public DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(UtcNow, _editionZone).DateTime);

    public string QuotaDay => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(UtcNow, _quotaZone).DateTime).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public DateOnly EditionDateOf(DateTimeOffset instant) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instant, _editionZone).DateTime);

    /// <summary>End of the collection window: now for today, the end of that local day for past dates.</summary>
    public DateTimeOffset WindowEndFor(DateOnly date)
    {
        if (date >= Today) return UtcNow;
        var localEnd = date.AddDays(1).ToDateTime(TimeOnly.MinValue);
        var offset = _editionZone.GetUtcOffset(localEnd);
        return new DateTimeOffset(localEnd, offset).ToUniversalTime();
    }

    public static string FormatDate(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static bool TryParseDate(string? value, out DateOnly date) =>
        DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
}

public static class IsoWeeks
{
    public static string WeekId(DateOnly date)
    {
        var dt = date.ToDateTime(TimeOnly.MinValue);
        return $"{ISOWeek.GetYear(dt):D4}-W{ISOWeek.GetWeekOfYear(dt):D2}";
    }

    public static bool TryParse(string? weekId, out int year, out int week)
    {
        year = week = 0;
        if (weekId is null || weekId.Length != 8 || weekId[4] != '-' || weekId[5] != 'W') return false;
        if (!int.TryParse(weekId.AsSpan(0, 4), NumberStyles.None, CultureInfo.InvariantCulture, out year)) return false;
        if (!int.TryParse(weekId.AsSpan(6, 2), NumberStyles.None, CultureInfo.InvariantCulture, out week)) return false;
        return week >= 1 && week <= ISOWeek.GetWeeksInYear(year);
    }

    public static (DateOnly Monday, DateOnly Sunday) Range(string weekId)
    {
        if (!TryParse(weekId, out var year, out var week)) throw new FormatException($"Semana inválida: {weekId}. Formato esperado: AAAA-Www.");
        var monday = DateOnly.FromDateTime(ISOWeek.ToDateTime(year, week, DayOfWeek.Monday));
        return (monday, monday.AddDays(6));
    }

    public static string Previous(string weekId, int weeksBack = 1)
    {
        var (monday, _) = Range(weekId);
        return WeekId(monday.AddDays(-7 * weeksBack));
    }
}
