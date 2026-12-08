using DevRadar.Core.Time;
using Microsoft.Extensions.Time.Testing;

namespace DevRadar.Tests;

public class TimeTests
{
    private static EditionClock Clock(DateTimeOffset utc) =>
        new(new FakeTimeProvider(utc), "America/Argentina/Buenos_Aires", "America/Los_Angeles");

    [Fact]
    public void Edition_date_uses_argentina_not_utc()
    {
        // 02:30 UTC on Dec 9 is still 23:30 of Dec 8 in Buenos Aires (UTC-3).
        Assert.Equal(new DateOnly(2026, 12, 8), Clock(new DateTimeOffset(2026, 12, 9, 2, 30, 0, TimeSpan.Zero)).Today);
        Assert.Equal(new DateOnly(2026, 12, 9), Clock(new DateTimeOffset(2026, 12, 9, 3, 0, 0, TimeSpan.Zero)).Today);
    }

    [Fact]
    public void Quota_day_changes_at_pacific_midnight()
    {
        // 07:59 UTC on Dec 9 is 23:59 of Dec 8 in Los Angeles (UTC-8).
        Assert.Equal("2026-12-08", Clock(new DateTimeOffset(2026, 12, 9, 7, 59, 0, TimeSpan.Zero)).QuotaDay);
        Assert.Equal("2026-12-09", Clock(new DateTimeOffset(2026, 12, 9, 8, 0, 0, TimeSpan.Zero)).QuotaDay);
    }

    [Theory]
    [InlineData(2026, 12, 31, "2026-W53")]
    [InlineData(2027, 1, 3, "2026-W53")]
    [InlineData(2027, 1, 4, "2027-W01")]
    [InlineData(2025, 12, 29, "2026-W01")]
    public void Iso_week_across_year_change(int y, int m, int d, string expected) =>
        Assert.Equal(expected, IsoWeeks.WeekId(new DateOnly(y, m, d)));

    [Fact]
    public void Iso_week_range_and_previous()
    {
        var (monday, sunday) = IsoWeeks.Range("2027-W01");
        Assert.Equal(new DateOnly(2027, 1, 4), monday);
        Assert.Equal(new DateOnly(2027, 1, 10), sunday);
        Assert.Equal("2026-W53", IsoWeeks.Previous("2027-W01"));
        Assert.False(IsoWeeks.TryParse("2027-W54", out _, out _));
    }

    [Fact]
    public void Window_end_for_past_dates_is_end_of_local_day()
    {
        var clock = Clock(new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero));
        Assert.Equal(new DateTimeOffset(2026, 12, 9, 3, 0, 0, TimeSpan.Zero), clock.WindowEndFor(new DateOnly(2026, 12, 8)));
    }
}
