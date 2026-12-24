using GitHubInformer.Core;

namespace GitHubInformer.Core.Tests;

public sealed class DailySeriesTests
{
    private static readonly DateOnly _today = new(2026, 12, 19);
    private static readonly WatchedRepo _repo = new("repo13");

    [Fact]
    public void Series_BeforeTheFirstHarvest_IsEmpty()
    {
        var series = new DailyCountHistory([]).Series(7, _ => true);

        Assert.Empty(series.Days);
    }

    [Fact]
    public void Series_SpansTheLastDaysEndingTodayWithNoValueForDaysWithoutHarvest()
    {
        var series = History((-3, 2), (-1, 0), (0, 4)).Series(4, _ => true);

        Assert.Equal([_today.AddDays(-3), _today.AddDays(-2), _today.AddDays(-1), _today], series.Days);
        Assert.Equal([2, null, 0, 4], series.Values);
    }

    [Fact]
    public void Series_DayWithCountsButNoneOfTheSelectedLevel_IsAGapNotZero()
    {
        // Before PR Groups existed, Open PRs were stored under a single "All" Level: those days have no AI Garage count.
        DailyCountHistory history = new(
        [
            new(_repo, _today.AddDays(-1), CountFamily.OpenPr, CountLevel.All, 3),
            new(_repo, _today, CountFamily.OpenPr, nameof(PrGroup.AiGarage), 0),
            new(_repo, _today, CountFamily.OpenPr, nameof(PrGroup.Human), 3),
        ]);

        var series = history.Series(2, c => c.Family == CountFamily.OpenPr && c.Level == nameof(PrGroup.AiGarage));

        Assert.Equal([null, 0], series.Values);
    }

    [Fact]
    public void Series_OpenPrTotal_CountsDaysFromBeforePrGroups()
    {
        DailyCountHistory history = new(
        [
            new(_repo, _today.AddDays(-1), CountFamily.OpenPr, CountLevel.All, 3),
            new(_repo, _today, CountFamily.OpenPr, nameof(PrGroup.AiGarage), 1),
            new(_repo, _today, CountFamily.OpenPr, nameof(PrGroup.Human), 3),
        ]);

        var series = history.Series(2, Signal.OpenPrs.Includes);

        Assert.Equal([3, 4], series.Values);
    }

    [Fact]
    public void Series_ZeroDays_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => History((0, 1)).Series(0, _ => true));
    }

    private static DailyCountHistory History(params (int DaysAgo, int Count)[] days) =>
        new([.. days.Select(d => new DailyCount(_repo, _today.AddDays(d.DaysAgo), CountFamily.Malware, "Total", d.Count))]);
}
