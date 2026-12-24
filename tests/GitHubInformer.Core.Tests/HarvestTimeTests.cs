namespace GitHubInformer.Core.Tests;

public sealed class HarvestTimeTests
{
    // A fixed zone with daylight saving time from April to October, so the test does not depend on the machine's zone.
    private static readonly TimeZoneInfo _zone = TimeZoneInfo.CreateCustomTimeZone(
        "Test",
        TimeSpan.FromHours(-5),
        "Test",
        "Test Standard Time",
        "Test Daylight Time",
        [
            TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(
                DateTime.MinValue.Date,
                DateTime.MaxValue.Date,
                TimeSpan.FromHours(1),
                TimeZoneInfo.TransitionTime.CreateFixedDateRule(new DateTime(1, 1, 1, 2, 0, 0), 4, 1),
                TimeZoneInfo.TransitionTime.CreateFixedDateRule(new DateTime(1, 1, 1, 2, 0, 0), 10, 1)),
        ]);

    [Theory]
    [InlineData(1, "Test Standard Time")]
    [InlineData(7, "Test Daylight Time")]
    public void ZoneName_NamesTheZoneAsItAppliedAtTheTime(int month, string expected) =>
        Assert.Equal(expected, HarvestTime.ZoneName(new DateTimeOffset(2026, month, 15, 12, 0, 0, TimeSpan.Zero), _zone));

    [Theory]
    [InlineData(1, "TST")]
    [InlineData(7, "TDT")]
    public void ZoneAbbreviation_IsTheInitialsOfTheZoneNameAtTheTime(int month, string expected) =>
        Assert.Equal(expected, HarvestTime.ZoneAbbreviation(new DateTimeOffset(2026, month, 15, 12, 0, 0, TimeSpan.Zero), _zone));

    [Fact]
    public void ZoneAbbreviation_Utc_IsUtc() =>
        Assert.Equal("UTC", HarvestTime.ZoneAbbreviation(DateTimeOffset.UnixEpoch, TimeZoneInfo.Utc));
}
