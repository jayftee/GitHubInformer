namespace GitHubInformer.Core.Tests;

public sealed class ActivityReportTests
{
    private const string Exb = "repo13";
    private const string Skills = "repo35";
    private const string Quiet = "repo1-quiet";
    private static readonly DateTimeOffset _now = new(2026, 12, 23, 18, 0, 0, TimeSpan.Zero);
    private static readonly Period _today = Period.Of(PeriodKind.Today, _now, TimeZoneInfo.Utc);
    private static readonly WatchedRepo[] _watched = [new(Quiet), new(Skills), new(Exb)];

    // 31 days of retention before 2026-12-23.
    private static readonly DateTimeOffset _retentionStart = new(2026, 11, 22, 0, 0, 0, TimeSpan.Zero);

    private static readonly ActivityLog _log = new(
    [
        Pr(Exb, 1, ActivityOutcome.Merged, PrGroup.Dependabot, _now.AddHours(-1)),
        Pr(Exb, 2, ActivityOutcome.Merged, PrGroup.Dependabot, _now.AddHours(-3)),
        Pr(Exb, 3, ActivityOutcome.Merged, PrGroup.Human, _now.AddHours(-2)),
        Pr(Exb, 4, ActivityOutcome.ClosedNotMerged, PrGroup.Dependabot, _now.AddHours(-4)),
        Pr(Exb, 5, ActivityOutcome.Merged, PrGroup.Human, _today.Start.AddTicks(-1)),
        Pr(Skills, 6, ActivityOutcome.Merged, PrGroup.AiGarage, _today.Start),
    ]);

    private static readonly Snapshot _noOpenItems = new(_now, []);

    private static readonly string[] _dismissedLabels =
    [
        "False positive", "Won't fix", "Used in tests", "Pattern deleted", "Pattern edited", "Mitigated",
        "Fix started", "Inaccurate", "No bandwidth", "Not used", "Tolerable risk", "Without comment", "Total", "Auto-dismissed",
    ];

    private static readonly ActivityLog _alerts = new(
    [
        Alert(Exb, Signal.Dependabot, 1, ActivityOutcome.Remediated, "Critical", _now.AddHours(-1)),
        Alert(Exb, Signal.Dependabot, 2, ActivityOutcome.Remediated, "High", _now.AddHours(-2)),
        Alert(Exb, Signal.Malware, 3, ActivityOutcome.Remediated, CountLevel.All, _now.AddHours(-3)),
        Alert(Skills, Signal.Dependabot, 4, ActivityOutcome.Dismissed, "Medium", _now.AddHours(-4)) with { Actor = "jdoe_org", Reason = "tolerable_risk", Comment = "Build-time only." },
        Alert(Skills, Signal.Malware, 5, ActivityOutcome.Dismissed, CountLevel.All, _now.AddHours(-5)) with { Actor = "asmith_org", Reason = "inaccurate" },
        Alert(Skills, Signal.Dependabot, 6, ActivityOutcome.AutoDismissed, "Low", _now.AddHours(-6)),
        Alert(Exb, Signal.Dependabot, 7, ActivityOutcome.Remediated, "Low", _today.Start.AddHours(-1)),
    ]);

    [Fact]
    public void From_SeededActivity_PrsMergedTileCountsTheMergesInThePeriodByPrGroup()
    {
        var report = ActivityReport.From(_log, _noOpenItems, _today, RepoFilter.All, _watched, _retentionStart);

        var tile = Assert.Single(report.Tiles, t => t.Label == "PRs merged");
        Assert.Equal(4, tile.Value);
        Assert.Equal("Dependabot 2 · AI Garage 1 · Other automation 0 · Human 1", tile.Breakdown);
    }

    [Fact]
    public void From_SeededActivity_TableCountsMergedAndClosedByPrGroupPerRepoWithTotals()
    {
        var report = ActivityReport.From(_log, _noOpenItems, _today, RepoFilter.All, _watched, _retentionStart);

        Assert.Equal(
            ["Dependabot", "AI Garage", "Other automation", "Human", "Total", "Dependabot", "AI Garage", "Other automation", "Human", "Total"],
            PrColumns(report).Select(c => c.Label));
        Assert.Equal([Exb, Skills, Quiet], report.Rows.Select(r => r.Repo!.Name));
        Assert.Equal([2, 0, 0, 1, 3, 1, 0, 0, 0, 1], PrCounts(report, report.Rows[0]));
        Assert.Equal([0, 1, 0, 0, 1, 0, 0, 0, 0, 0], PrCounts(report, report.Rows[1]));
        Assert.Equal([0, 0, 0, 0, 0, 0, 0, 0, 0, 0], PrCounts(report, report.Rows[2]));
        Assert.Equal([2, 1, 0, 1, 4, 1, 0, 0, 0, 1], PrCounts(report, report.Totals));
        Assert.Equal([4, 1, 0], report.Rows.Select(r => r.Total));
        Assert.Equal(5, report.Totals.Total);
    }

    [Fact]
    public void From_RepoFilter_KeepsOnlyTheSelectedReposInTilesTableAndFeed()
    {
        var filter = RepoFilter.Parse([Skills], _watched);

        var report = ActivityReport.From(_log, _noOpenItems, _today, filter, _watched, _retentionStart);

        Assert.Equal(1, report.Tiles.Single(t => t.Label == "PRs merged").Value);
        Assert.Equal([Skills], report.Rows.Select(r => r.Repo!.Name));
        Assert.Equal([0, 1, 0, 0, 1, 0, 0, 0, 0, 0], PrCounts(report, report.Totals));
        Assert.Equal([6], report.Feed(null, null).Select(a => a.Number));
    }

    [Fact]
    public void From_ReposWithTheSameTotal_SortedByName()
    {
        var log = new ActivityLog([Pr(Skills, 1, ActivityOutcome.Merged, PrGroup.Human, _now.AddHours(-1)), Pr(Exb, 2, ActivityOutcome.ClosedNotMerged, PrGroup.Human, _now.AddHours(-1))]);

        var report = ActivityReport.From(log, _noOpenItems, _today, RepoFilter.All, _watched, _retentionStart);

        Assert.Equal([Exb, Skills, Quiet], report.Rows.Select(r => r.Repo!.Name));
    }

    [Fact]
    public void Feed_NewestFirst_FilteredToARepoAndAColumn()
    {
        var report = ActivityReport.From(_log, _noOpenItems, _today, RepoFilter.All, _watched, _retentionStart);
        var mergedDependabot = PrColumns(report).First(c => c.Label == "Dependabot");
        var closedTotal = PrColumns(report).Last(c => c.Label == "Total");

        Assert.Equal([1, 3, 2, 4, 6], report.Feed(null, null).Select(a => a.Number));
        Assert.Equal([1, 3, 2, 4], report.Feed(Exb, null).Select(a => a.Number));
        Assert.Equal([1, 2], report.Feed(Exb, mergedDependabot.Key).Select(a => a.Number));
        Assert.Equal([4], report.Feed(null, closedTotal.Key).Select(a => a.Number));
        Assert.Equal([1, 3, 2, 4, 6], report.Feed(null, "not-a-column").Select(a => a.Number));
        Assert.Empty(report.Feed("not-a-watched-repo", null));
    }

    [Fact]
    public void ActivityKeptSince_PeriodsWithinTheRetention_NoNoteEvenWhenNothingClosedEarlyInThePeriod()
    {
        var thisMonth = Period.Of(PeriodKind.ThisMonth, _now, TimeZoneInfo.Utc);
        var last30Days = Period.Of(PeriodKind.Last30Days, _now, TimeZoneInfo.Utc);

        // _log's oldest Activity closed yesterday, long after both periods start.
        var reports = new[] { thisMonth, last30Days }.Select(p => ActivityReport.From(_log, _noOpenItems, p, RepoFilter.All, _watched, _retentionStart));

        Assert.All(reports, r => Assert.Null(r.ActivityKeptSince));
        Assert.All(reports, r => Assert.Null(r.KeptSinceNote(TimeZoneInfo.Utc)));
    }

    [Fact]
    public void ActivityKeptSince_PeriodStartingBeforeTheRetentionStart_IsTheRetentionStartWithANote()
    {
        var last30Days = Period.Of(PeriodKind.Last30Days, _now, TimeZoneInfo.Utc);
        var laterRetentionStart = new DateTimeOffset(2026, 12, 10, 0, 0, 0, TimeSpan.Zero);

        var report = ActivityReport.From(new ActivityLog([]), _noOpenItems, last30Days, RepoFilter.All, _watched, laterRetentionStart);

        Assert.Equal(laterRetentionStart, report.ActivityKeptSince);
        Assert.Equal("Activity kept since 2026-12-10: earlier Activity isn't kept, so this period is only partly covered.", report.KeptSinceNote(TimeZoneInfo.Utc));
    }

    [Fact]
    public void From_SeededAlerts_RemediatedTileCountsFixedAlertsByFamily()
    {
        var report = ActivityReport.From(_alerts, _noOpenItems, _today, RepoFilter.All, _watched, _retentionStart);

        var tile = Assert.Single(report.Tiles, t => t.Label == "Remediated");
        Assert.Equal(3, tile.Value);
        Assert.Equal("Vulnerability 2 · Code Quality 0 · Malware 1 · Secrets 0", tile.Breakdown);
    }

    [Fact]
    public void From_SeededAlerts_DismissedTileLeavesAutoDismissalsOutAndCountsThoseWithoutComment()
    {
        var report = ActivityReport.From(_alerts, _noOpenItems, _today, RepoFilter.All, _watched, _retentionStart);

        var tile = Assert.Single(report.Tiles, t => t.Label == "Dismissed");
        Assert.Equal(2, tile.Value);
        Assert.Equal("Without comment 1", tile.Breakdown);
    }

    [Fact]
    public void From_SeededAlerts_TableCountsRemediatedBySeverityAndMalware()
    {
        var report = ActivityReport.From(_alerts, _noOpenItems, _today, RepoFilter.All, _watched, _retentionStart);

        Assert.Equal(
            [
                "Vulnerability Critical", "Vulnerability High", "Vulnerability Medium", "Vulnerability Low",
                "Code Quality Critical", "Code Quality High", "Code Quality Medium", "Code Quality Low", "Code Quality Error", "Code Quality Warning", "Code Quality Note",
                "Malware", "Secrets", "Total",
            ],
            ActivityLayout.Remediated.Columns.Select(c => c.Label));
        Assert.Equal([1, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0, 3], CountsIn(report, "Remediated", report.Rows.Single(r => r.Repo!.Name == Exb)));
        Assert.Equal([0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], CountsIn(report, "Remediated", report.Rows.Single(r => r.Repo!.Name == Skills)));
    }

    [Fact]
    public void RemediatedColumns_AreHeadedLikeTheOverviewHeatmap()
    {
        var heatmapHeadings = HeatmapColumn.All.Select(c => c.Label).ToHashSet();
        var levelColumns = ActivityLayout.Remediated.Columns.Take(11).ToList();

        Assert.Equal("Vulnerability\ncritical", levelColumns[0].Heading);
        Assert.Equal("Code quality\nnote", levelColumns[^1].Heading);
        Assert.All(levelColumns, c => Assert.Contains(c.Heading, heatmapHeadings));
        Assert.Equal("Total", ActivityLayout.Remediated.Total.Heading);
    }

    [Fact]
    public void From_SeededAlerts_TableCountsDismissedByReasonWithoutCommentAndAutoDismissedApart()
    {
        var report = ActivityReport.From(_alerts, _noOpenItems, _today, RepoFilter.All, _watched, _retentionStart);

        Assert.Equal(
            _dismissedLabels,
            ActivityLayout.Dismissed.Columns.Select(c => c.Label));
        Assert.Equal([0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 1, 1, 2, 1], CountsIn(report, "Dismissed", report.Rows.Single(r => r.Repo!.Name == Skills)));
        Assert.Equal([0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 1, 1, 2, 1], CountsIn(report, "Dismissed", report.Totals));
    }

    [Fact]
    public void Feed_DismissalWithoutComment_FlaggedAndFilterable()
    {
        var report = ActivityReport.From(_alerts, _noOpenItems, _today, RepoFilter.All, _watched, _retentionStart);

        Assert.Equal([5], report.Feed(null, ActivityLayout.Dismissed.Columns.Single(c => c.Label == "Without comment").Key).Select(a => a.Number));
        Assert.Equal([5], report.Items.Where(a => a.IsDismissedWithoutComment).Select(a => a.Number));
    }

    [Fact]
    public void LevelLabel_AlertActivity_IsItsSeverityOrMalware()
    {
        Assert.Equal(
            ["Critical", "High", "Malware", "Medium", "Malware", "Low", "Low"],
            _alerts.Items.Select(ActivityLayout.LevelLabel));
    }

    [Fact]
    public void From_ResolvedSecrets_RevokedCountedAsRemediatedOtherResolutionsAsDismissedByReason()
    {
        var log = new ActivityLog(
        [
            Secret(Exb, 1, ActivityOutcome.Remediated, null, null),
            Secret(Exb, 2, ActivityOutcome.Remediated, null, null),
            Secret(Exb, 3, ActivityOutcome.Dismissed, "false_positive", "Vendor sample key"),
            Secret(Exb, 4, ActivityOutcome.Dismissed, "wont_fix", null),
            Secret(Skills, 5, ActivityOutcome.Dismissed, "used_in_tests", "   "),
            Secret(Skills, 6, ActivityOutcome.Dismissed, "pattern_deleted", "Pattern retired"),
            Secret(Skills, 7, ActivityOutcome.Dismissed, "pattern_edited", null),
            Secret(Skills, 8, ActivityOutcome.Remediated, null, null),
        ]);

        var report = ActivityReport.From(log, _noOpenItems, _today, RepoFilter.All, _watched, _retentionStart);

        Assert.Equal(["Secrets", "Total"], Group(report, "Remediated").Columns.TakeLast(2).Select(c => c.Label));
        Assert.Equal(_dismissedLabels, Group(report, "Dismissed").Columns.Select(c => c.Label));
        Assert.Equal([2, 2], CountsIn(report, "Remediated", report.Rows[0]).TakeLast(2));
        Assert.Equal([1, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 2, 0], CountsIn(report, "Dismissed", report.Rows[0]));
        Assert.Equal([1, 1], CountsIn(report, "Remediated", report.Rows[1]).TakeLast(2));
        Assert.Equal([0, 0, 1, 1, 1, 0, 0, 0, 0, 0, 0, 2, 3, 0], CountsIn(report, "Dismissed", report.Rows[1]));
    }

    [Fact]
    public void From_ResolvedSecrets_RemediatedAndDismissedTilesCountThemBeforePrsMerged()
    {
        var log = new ActivityLog(
        [
            Secret(Exb, 1, ActivityOutcome.Remediated, null, null),
            Secret(Exb, 3, ActivityOutcome.Dismissed, "false_positive", "Vendor sample key"),
            Secret(Exb, 4, ActivityOutcome.Dismissed, "wont_fix", null),
            Secret(Skills, 5, ActivityOutcome.Dismissed, "used_in_tests", null),
        ]);

        var report = ActivityReport.From(log, _noOpenItems, _today, RepoFilter.All, _watched, _retentionStart);

        Assert.Equal(["Remediated", "Dismissed", "PRs merged", "New alerts", "Net change"], report.Tiles.Select(t => t.Label));
        Assert.Equal((1, "Vulnerability 0 · Code Quality 0 · Malware 0 · Secrets 1"), (report.Tiles[0].Value, report.Tiles[0].Breakdown));
        Assert.Equal((3, "Without comment 2"), (report.Tiles[1].Value, report.Tiles[1].Breakdown));
        Assert.Equal([4, 5], report.Feed(null, report.Tiles[1].FeedColumn).Where(a => a.Comment is null).Select(a => a.Number).Order());
    }

    [Fact]
    public void From_CodeQualityActivity_RemediatedAndDismissedTilesCountIt()
    {
        var report = ActivityReport.From(CodeQualityLog(), _noOpenItems, _today, RepoFilter.All, _watched, _retentionStart);

        Assert.Equal((3, "Vulnerability 0 · Code Quality 3 · Malware 0 · Secrets 0"), (report.Tiles[0].Value, report.Tiles[0].Breakdown));
        Assert.Equal((3, "Without comment 2"), (report.Tiles[1].Value, report.Tiles[1].Breakdown));
    }

    [Fact]
    public void From_CodeQualityActivity_TableCountsRemediatedByLevelAndDismissedByReasonAndWithoutComment()
    {
        var report = ActivityReport.From(CodeQualityLog(), _noOpenItems, _today, RepoFilter.All, _watched, _retentionStart);

        Assert.Equal(
            ["Code Quality Critical", "Code Quality High", "Code Quality Medium", "Code Quality Low", "Code Quality Error", "Code Quality Warning", "Code Quality Note"],
            Group(report, "Remediated").Columns.Skip(4).Take(7).Select(c => c.Label));
        var exb = report.Rows.Single(r => r.Repo!.Name == Exb);
        Assert.Equal([0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 2], CountsIn(report, "Remediated", exb));
        Assert.Equal([1, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 2, 0], CountsIn(report, "Dismissed", exb));
        Assert.Equal([0, 0, 0, 0, 1, 1, 0, 0, 0, 0, 1, 0, 0, 3], CountsIn(report, "Remediated", report.Totals));
        Assert.Equal([1, 1, 0, 0, 0, 1, 0, 0, 0, 0, 0, 2, 3, 0], CountsIn(report, "Dismissed", report.Totals));
    }

    [Fact]
    public void Feed_FilteredToCodeQualityDismissalsByReasonAndWithoutComment()
    {
        var report = ActivityReport.From(CodeQualityLog(), _noOpenItems, _today, RepoFilter.All, _watched, _retentionStart);

        Assert.Equal([13, 15], report.Feed(null, ActivityLayout.DismissedWithoutComment.Key).Select(a => a.Number));
        Assert.Equal([14], report.Feed(null, "dismissed-wont-fix").Select(a => a.Number));
        Assert.Equal([15], report.Feed(null, "dismissed-mitigated").Select(a => a.Number));
    }

    [Fact]
    public void From_AlertsOpenedInThePeriod_CountAsNewAlertsWhetherStillOpenOrSinceClosed()
    {
        var yesterday = Period.Of(PeriodKind.Yesterday, _now, TimeZoneInfo.Utc);
        var inYesterday = yesterday.Start.AddHours(2);
        var log = new ActivityLog(
        [
            Alert(Exb, Signal.Dependabot, 1, ActivityOutcome.Remediated, "High", inYesterday.AddHours(1)) with { OpenedAt = inYesterday },
            Alert(Exb, Signal.Dependabot, 2, ActivityOutcome.Remediated, "High", inYesterday.AddHours(1)) with { OpenedAt = yesterday.Start.AddDays(-3) },
            Alert(Skills, Signal.Malware, 3, ActivityOutcome.Dismissed, CountLevel.All, _now.AddHours(-1)) with { OpenedAt = inYesterday },
            Pr(Exb, 4, ActivityOutcome.Merged, PrGroup.Human, inYesterday.AddHours(1)) with { OpenedAt = inYesterday },
        ]);
        var snapshot = new Snapshot(_now, [OpenItems(Exb, inYesterday), OpenItems(Skills, yesterday.Start.AddTicks(-1))]);

        var report = ActivityReport.From(log, snapshot, yesterday, RepoFilter.All, _watched, _retentionStart);

        Assert.Equal(2, NewAlertsIn(report, report.Rows.Single(r => r.Repo!.Name == Exb)));
        Assert.Equal(1, NewAlertsIn(report, report.Rows.Single(r => r.Repo!.Name == Skills)));
        Assert.Equal(0, NewAlertsIn(report, report.Rows.Single(r => r.Repo!.Name == Quiet)));
        Assert.Equal(3, NewAlertsIn(report, report.Totals));
        Assert.Equal(3, report.Tiles.Single(t => t.Label == "New alerts").Value);
        Assert.Equal(2, report.Tiles.Single(t => t.Label == "Remediated").Value);
    }

    [Fact]
    public void From_NetChange_IsNewAlertsMinusAlertsClosedLeavingPrsOut()
    {
        var log = new ActivityLog(
        [
            Alert(Exb, Signal.Dependabot, 1, ActivityOutcome.Remediated, "High", _now.AddHours(-1)) with { OpenedAt = _now.AddHours(-2) },
            Alert(Exb, Signal.Dependabot, 2, ActivityOutcome.Dismissed, "Low", _now.AddHours(-1)) with { Comment = "Accepted." },
            Alert(Exb, Signal.Dependabot, 3, ActivityOutcome.AutoDismissed, "Low", _now.AddHours(-1)),
            Pr(Exb, 4, ActivityOutcome.Merged, PrGroup.Human, _now.AddHours(-1)),
            Pr(Exb, 5, ActivityOutcome.ClosedNotMerged, PrGroup.Human, _now.AddHours(-1)),
        ]);

        var report = ActivityReport.From(log, _noOpenItems, _today, RepoFilter.All, _watched, _retentionStart);

        var tile = report.Tiles.Single(t => t.Label == "Net change");
        Assert.Equal(-2, tile.Value);
        Assert.Equal(ActivityTrend.Shrinking, tile.Trend);
    }

    [Theory]
    [InlineData(0, 1, ActivityTrend.Shrinking)]
    [InlineData(1, 1, ActivityTrend.Neutral)]
    [InlineData(2, 1, ActivityTrend.Growing)]
    public void From_NetChangeTile_GreenWhenShrinkingRedWhenGrowingNeutralAtZero(int opened, int closed, ActivityTrend trend)
    {
        var log = new ActivityLog([.. Enumerable.Range(1, closed).Select(n => Alert(Exb, Signal.Dependabot, n, ActivityOutcome.Remediated, "High", _now.AddHours(-1)))]);
        var openAlerts = Enumerable.Range(100, opened).Select(n => new DependabotAlert(n, "Alert", Severity.High, new Uri($"https://github.com/OrgRootName/{Exb}/security/dependabot/{n}"), _now.AddHours(-2)));
        var snapshot = new Snapshot(_now, [new RepoSnapshot(new WatchedRepo(Exb), _now, []) { DependabotAlerts = [.. openAlerts] }]);

        var report = ActivityReport.From(log, snapshot, _today, RepoFilter.All, _watched, _retentionStart);

        var tile = report.Tiles.Single(t => t.Label == "Net change");
        Assert.Equal((opened - closed, trend), (tile.Value, tile.Trend));
        Assert.Equal(ActivityTrend.Neutral, report.Tiles.Single(t => t.Label == "Remediated").Trend);
    }

    [Fact]
    public void Timeline_Today_CountsEachTileByHourWithTheRestOfTheDayEmpty()
    {
        var report = ActivityReport.From(_alerts, _noOpenItems, _today, RepoFilter.All, _watched, _retentionStart);

        var timeline = report.Timeline(TimeZoneInfo.Utc);

        Assert.Equal(24, timeline.Slots.Count);
        Assert.Equal(("00:00", "23:00"), (timeline.Labels[0], timeline.Labels[^1]));
        Assert.Equal(report.Tiles.Select(t => t.Key), timeline.Series.Keys);
        var remediated = timeline.Series["remediated"];
        Assert.Equal([0, 1, 1, 1], remediated.Skip(14).Take(4));
        Assert.All(remediated.Skip(18), Assert.Null);
        Assert.Equal(report.Tiles[0].Value, remediated.Sum());
        Assert.Equal([1, 1, 0, 0], timeline.Series["dismissed"].Skip(13).Take(4));
    }

    [Fact]
    public void Timeline_NetChange_IsARunningTotalOfNewAlertsMinusAlertsClosed()
    {
        var log = new ActivityLog(
        [
            Alert(Exb, Signal.Dependabot, 1, ActivityOutcome.Remediated, "High", _now.AddHours(-1)) with { OpenedAt = _now.AddHours(-2) },
            Alert(Exb, Signal.Dependabot, 2, ActivityOutcome.Dismissed, "Low", _now.AddHours(-1)) with { Comment = "Accepted." },
            Alert(Exb, Signal.Dependabot, 3, ActivityOutcome.AutoDismissed, "Low", _now.AddHours(-1)),
            Pr(Exb, 4, ActivityOutcome.Merged, PrGroup.Human, _now.AddHours(-1)),
        ]);
        var report = ActivityReport.From(log, _noOpenItems, _today, RepoFilter.All, _watched, _retentionStart);

        var timeline = report.Timeline(TimeZoneInfo.Utc);

        Assert.Equal([0, 1, 0, null], timeline.Series["new-alerts"].Skip(15).Take(4));
        Assert.Equal([0, 1, -2, null], timeline.Series["net-change"].Skip(15).Take(4));
        Assert.Equal(report.Tiles.Single(t => t.Label == "Net change").Value, timeline.Series["net-change"][17]);
    }

    // One open alert of each Alert Family, and one Open PR, all opened at the same time.
    private static RepoSnapshot OpenItems(string repo, DateTimeOffset openedAt)
    {
        var url = new Uri($"https://github.com/OrgRootName/{repo}/security");
        return new RepoSnapshot(new WatchedRepo(repo), _now, [new OpenPr(50, "PR", url, openedAt)])
        {
            DependabotAlerts = repo == Exb ? [new DependabotAlert(51, "Alert", Severity.Low, url, openedAt)] : [],
            SecretScanningAlerts = repo == Skills ? [new SecretScanningAlert(52, "Secret", url, openedAt)] : [],
        };
    }

    private static int NewAlertsIn(ActivityReport report, ActivityTableRow row) =>
        row.Counts[IndexOf(report, ActivityLayout.NewAlerts.Total)];

    private static ActivityLog CodeQualityLog() => new(
    [
        CodeQuality(Exb, 10, ActivityOutcome.Remediated, "High", _now.AddHours(-1)),
        CodeQuality(Exb, 11, ActivityOutcome.Remediated, "Note", _now.AddHours(-2)),
        CodeQuality(Skills, 12, ActivityOutcome.Remediated, "Critical", _now.AddHours(-3)),
        CodeQuality(Exb, 13, ActivityOutcome.Dismissed, "Warning", _now.AddHours(-4)) with { Reason = "false positive", Comment = " " },
        CodeQuality(Exb, 14, ActivityOutcome.Dismissed, "Error", _now.AddHours(-5)) with { Reason = "won't fix", Comment = "Legacy module." },
        CodeQuality(Skills, 15, ActivityOutcome.Dismissed, "Low", _now.AddHours(-6)) with { Reason = "mitigated" },
        CodeQuality(Skills, 16, ActivityOutcome.Remediated, "Low", _today.Start.AddTicks(-1)),
    ]);

    private static Activity CodeQuality(string repo, int number, ActivityOutcome outcome, string level, DateTimeOffset closedAt) =>
        new(new WatchedRepo(repo), Signal.CodeQuality, number, outcome, closedAt, $"Rule {number}", new Uri($"https://github.com/OrgRootName/{repo}/security/code-scanning/{number}"), closedAt.AddDays(-1))
        {
            Level = level,
        };

    private static ActivityColumnGroup Group(ActivityReport report, string label) => report.Groups.Single(g => g.Label == label);

    private static IReadOnlyList<ActivityColumn> PrColumns(ActivityReport report) =>
        [.. report.Groups.Where(g => g.Label.StartsWith("PRs ", StringComparison.Ordinal)).SelectMany(g => g.Columns)];

    private static IReadOnlyList<int> PrCounts(ActivityReport report, ActivityTableRow row) =>
        [.. PrColumns(report).Select(c => row.Counts[IndexOf(report, c)])];

    private static IReadOnlyList<int> CountsIn(ActivityReport report, string group, ActivityTableRow row) =>
        [.. Group(report, group).Columns.Select(c => row.Counts[IndexOf(report, c)])];

    private static int IndexOf(ActivityReport report, ActivityColumn column) => report.Columns.ToList().IndexOf(column);

    private static Activity Secret(string repo, int number, ActivityOutcome outcome, string? reason, string? comment) =>
        new(new WatchedRepo(repo), Signal.Secrets, number, outcome, _now.AddHours(-1), $"Secret {number}", new Uri($"https://github.com/OrgRootName/{repo}/security/secret-scanning/{number}"), _now.AddDays(-9))
        {
            Reason = reason,
            Comment = comment,
        };

    private static Activity Alert(string repo, Signal signal, int number, ActivityOutcome outcome, string level, DateTimeOffset closedAt) =>
        new(new WatchedRepo(repo), signal, number, outcome, closedAt, $"Alert {number}", new Uri($"https://github.com/OrgRootName/{repo}/security/dependabot/{number}"), closedAt.AddDays(-10))
        {
            Level = level,
        };

    private static Activity Pr(string repo, int number, ActivityOutcome outcome, PrGroup group, DateTimeOffset closedAt) =>
        new(new WatchedRepo(repo), Signal.OpenPrs, number, outcome, closedAt, $"PR {number}", new Uri($"https://github.com/OrgRootName/{repo}/pull/{number}"), closedAt.AddDays(-1))
        {
            Level = group.ToString(),
        };
}
