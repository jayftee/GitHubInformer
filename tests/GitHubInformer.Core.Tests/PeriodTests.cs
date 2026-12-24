namespace GitHubInformer.Core.Tests;

public sealed class PeriodTests
{
    private static readonly TimeZoneInfo _edmonton = TimeZoneInfo.FindSystemTimeZoneById("America/Edmonton");

    public static TheoryData<string, string, string, string> Ranges => new()
    {
        // Wednesday 2026-12-23, mid-morning.
        { "2026-12-23T11:35:00-07:00", "today", "2026-12-23T00:00:00-07:00", "now" },
        { "2026-12-23T11:35:00-07:00", "yesterday", "2026-12-22T00:00:00-07:00", "2026-12-23T00:00:00-07:00" },
        { "2026-12-23T11:35:00-07:00", "this-week", "2026-12-20T00:00:00-07:00", "now" },
        { "2026-12-23T11:35:00-07:00", "last-week", "2026-12-13T00:00:00-07:00", "2026-12-20T00:00:00-07:00" },
        { "2026-12-23T11:35:00-07:00", "this-month", "2026-12-01T00:00:00-07:00", "now" },
        { "2026-12-23T11:35:00-07:00", "last-30-days", "2026-11-24T00:00:00-07:00", "now" },

        // A Sunday: this week is today only; last week is the 7 days before.
        { "2026-12-20T09:00:00-07:00", "this-week", "2026-12-20T00:00:00-07:00", "now" },
        { "2026-12-20T09:00:00-07:00", "last-week", "2026-12-13T00:00:00-07:00", "2026-12-20T00:00:00-07:00" },

        // A Saturday: this week is the full 7 days so far.
        { "2026-12-26T22:00:00-07:00", "this-week", "2026-12-20T00:00:00-07:00", "now" },

        // The 1st of a month, in a week straddling the year end.
        { "2027-01-01T08:00:00-07:00", "this-month", "2027-01-01T00:00:00-07:00", "now" },
        { "2027-01-01T08:00:00-07:00", "yesterday", "2026-12-31T00:00:00-07:00", "2027-01-01T00:00:00-07:00" },
        { "2027-01-01T08:00:00-07:00", "this-week", "2026-12-27T00:00:00-07:00", "now" },
        { "2027-01-01T08:00:00-07:00", "last-week", "2026-12-20T00:00:00-07:00", "2026-12-27T00:00:00-07:00" },
        { "2027-01-01T08:00:00-07:00", "last-30-days", "2026-12-03T00:00:00-07:00", "now" },

        // The 31st: this month spans 31 days.
        { "2026-12-31T23:00:00-07:00", "this-month", "2026-12-01T00:00:00-07:00", "now" },

        // A week straddling a month end.
        { "2026-12-01T10:00:00-07:00", "this-week", "2026-11-29T00:00:00-07:00", "now" },
        { "2026-12-01T10:00:00-07:00", "last-week", "2026-11-22T00:00:00-07:00", "2026-11-29T00:00:00-07:00" },

        // Daylight saving time ended on Sunday 2026-11-01: that week starts at midnight MDT and is an hour longer.
        { "2026-11-08T10:00:00-07:00", "last-week", "2026-11-01T00:00:00-06:00", "2026-11-08T00:00:00-07:00" },
        { "2026-11-04T10:00:00-07:00", "this-week", "2026-11-01T00:00:00-06:00", "now" },
        { "2026-11-02T10:00:00-07:00", "yesterday", "2026-11-01T00:00:00-06:00", "2026-11-02T00:00:00-07:00" },

        // Daylight saving time started on Sunday 2026-03-08 at 02:00; midnight is still MST.
        { "2026-03-08T15:00:00-06:00", "today", "2026-03-08T00:00:00-07:00", "now" },
        { "2026-03-10T15:00:00-06:00", "last-30-days", "2026-02-09T00:00:00-07:00", "now" },
    };

    [Theory]
    [MemberData(nameof(Ranges))]
    public void Of_EachValue_CoversCalendarDaysInTheTimeZone(string now, string value, string start, string end)
    {
        var nowTime = DateTimeOffset.Parse(now, System.Globalization.CultureInfo.InvariantCulture);

        Assert.True(Period.TryParse(value, out var kind));
        var period = Period.Of(kind, nowTime, _edmonton);

        Assert.Equal(DateTimeOffset.Parse(start, System.Globalization.CultureInfo.InvariantCulture), period.Start);
        Assert.Equal(end == "now" ? nowTime : DateTimeOffset.Parse(end, System.Globalization.CultureInfo.InvariantCulture), period.End);
        Assert.Equal(value, period.Key);
    }

    [Fact]
    public void Of_LastWeekAcrossTheEndOfDaylightSavingTime_Spans169Hours()
    {
        var period = Period.Of(PeriodKind.LastWeek, new DateTimeOffset(2026, 11, 8, 10, 0, 0, TimeSpan.FromHours(-7)), _edmonton);

        Assert.Equal(TimeSpan.FromHours(169), period.End - period.Start);
    }

    [Theory]
    [InlineData("TODAY", PeriodKind.Today)]
    [InlineData(" last-week ", PeriodKind.LastWeek)]
    [InlineData("last-30-days", PeriodKind.Last30Days)]
    public void TryParse_KnownValueInAnyCase_Recognized(string value, PeriodKind expected)
    {
        Assert.True(Period.TryParse(value, out var kind));
        Assert.Equal(expected, kind);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("last-month")]
    [InlineData("Today2")]
    public void TryParse_UnknownValue_Rejected(string? value)
    {
        Assert.False(Period.TryParse(value, out _));
    }

    [Fact]
    public void Describe_Today_SaysSoFarAsOfTheCurrentTime()
    {
        var period = Period.Of(PeriodKind.Today, new DateTimeOffset(2026, 12, 23, 11, 35, 0, TimeSpan.FromHours(-7)), _edmonton);

        Assert.Equal("so far, as of 11:35 MST", period.Describe(_edmonton));
    }

    [Fact]
    public void Describe_CompletedPeriods_ShowTheirDates()
    {
        var now = new DateTimeOffset(2026, 12, 23, 11, 35, 0, TimeSpan.FromHours(-7));

        Assert.Equal("2026-12-22", Period.Of(PeriodKind.Yesterday, now, _edmonton).Describe(_edmonton));
        Assert.Equal("2026-12-13 to 2026-12-19", Period.Of(PeriodKind.LastWeek, now, _edmonton).Describe(_edmonton));
        Assert.Equal("2026-12-01 to 2026-12-23, so far, as of 11:35 MST", Period.Of(PeriodKind.ThisMonth, now, _edmonton).Describe(_edmonton));
    }

    [Theory]
    [InlineData("2026-12-23T11:35:00-07:00", "today", 24, "2026-12-23T23:00:00-07:00")]
    [InlineData("2026-12-23T11:35:00-07:00", "yesterday", 24, "2026-12-22T23:00:00-07:00")]
    [InlineData("2026-12-23T11:35:00-07:00", "this-week", 7, "2026-12-26T00:00:00-07:00")]
    [InlineData("2026-12-23T11:35:00-07:00", "this-month", 31, "2026-12-31T00:00:00-07:00")]
    [InlineData("2026-12-23T11:35:00-07:00", "last-30-days", 30, "2026-12-23T00:00:00-07:00")]
    [InlineData("2026-11-01T10:00:00-07:00", "today", 25, "2026-11-01T23:00:00-07:00")]
    public void Slots_CoverThePeriodsWholeSpanInHoursOrDays(string now, string period, int count, string last)
    {
        Assert.True(Period.TryParse(period, out var kind));

        var slots = Period.Of(kind, DateTimeOffset.Parse(now, System.Globalization.CultureInfo.InvariantCulture), _edmonton).Slots(_edmonton);

        Assert.Equal(count, slots.Count);
        Assert.Equal(DateTimeOffset.Parse(last, System.Globalization.CultureInfo.InvariantCulture), slots[^1]);
    }
}
