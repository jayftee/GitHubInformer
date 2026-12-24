using ClosedXML.Excel;
using GitHubInformer.Core;

namespace GitHubInformer.Exports.Tests;

public sealed class ActivityExportTests
{
    private static readonly DateTimeOffset _harvestedAt = new(2026, 12, 23, 16, 30, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset _now = new(2026, 12, 23, 16, 35, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset _longAgo = new(2026, 11, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly TimeZoneInfo _eastern = TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time");

    [Fact]
    public void Build_NamesTheFileAfterThePeriodAndItsStartDate()
    {
        var file = Build(PeriodKind.Yesterday);

        Assert.Equal("GitHubInformer-activity-yesterday-2026-12-22.xlsx", file.FileName);
    }

    [Fact]
    public void Build_HasASummarySheetThenAnActivitySheet()
    {
        using var workbook = Open(Build(PeriodKind.Yesterday));

        Assert.Equal(["Summary", "Activity"], workbook.Worksheets.Select(w => w.Name));
    }

    [Fact]
    public void Summary_StatesThePeriodReposAndHarvestTime()
    {
        using var workbook = Open(Build(PeriodKind.Yesterday));
        var scope = ScopeText(workbook.Worksheet("Summary")).ToList();

        Assert.Contains("Period: Yesterday, 2026-12-22", scope);
        Assert.Contains("Repos: all 3 Watched Repos", scope);
        Assert.Contains("Last Harvest 2026-12-23 11:30 Eastern Standard Time", scope);
    }

    [Fact]
    public void Summary_ForAnOpenPeriod_SaysSoFar()
    {
        using var workbook = Open(Build(PeriodKind.Today));

        Assert.Contains("Period: Today, so far, as of 11:35 EST", ScopeText(workbook.Worksheet("Summary")));
    }

    [Fact]
    public void Summary_PeriodWithinTheRetention_NoKeptSinceNote()
    {
        using var workbook = Open(Build(PeriodKind.Last30Days));

        Assert.DoesNotContain(ScopeText(workbook.Worksheet("Summary")), l => l.Contains("partly covered", StringComparison.Ordinal));
    }

    [Fact]
    public void Summary_PeriodStartingBeforeTheRetentionStart_SaysItIsOnlyPartlyCovered()
    {
        var settings = Settings();
        settings.HistoryRetentionDays = 5;

        using var workbook = Open(Build(PeriodKind.Last30Days, RepoFilter.All, settings));

        Assert.Contains("Activity kept since 2026-12-18: earlier Activity isn't kept, so this period is only partly covered.", ScopeText(workbook.Worksheet("Summary")));
    }

    [Fact]
    public void Summary_GroupsTheColumnHeadingsLikeTheActivityPage()
    {
        using var workbook = Open(Build(PeriodKind.Yesterday));
        var summary = workbook.Worksheet("Summary");
        var heading = FindRow(summary, "Repo")!.RowNumber();

        Assert.Equal(
            ["Remediated", "PRs merged", "PRs closed (not merged)", "Dismissed", "New alerts"],
            summary.Row(heading).CellsUsed().Skip(1).Select(c => c.GetString()));
        var remediated = summary.Row(heading).CellsUsed().Single(c => c.GetString() == "Remediated");
        Assert.True(remediated.IsMerged());
        Assert.Equal(
            ["Vulnerability Critical", "Vulnerability High", "Vulnerability Medium", "Vulnerability Low"],
            Enumerable.Range(remediated.Address.ColumnNumber, 4).Select(c => summary.Cell(heading + 1, c).GetString()));
    }

    [Fact]
    public void Summary_HasOneRowPerWatchedRepo_WithItsCountsInThePeriod()
    {
        using var workbook = Open(Build(PeriodKind.Yesterday));
        var summary = workbook.Worksheet("Summary");

        Assert.Equal(1, Cell(summary, "alpha", "Remediated", "Vulnerability High").GetValue<int>());
        Assert.Equal(0, Cell(summary, "alpha", "Remediated", "Secrets").GetValue<int>());
        Assert.Equal(1, Cell(summary, "alpha", "PRs merged", "AI Garage").GetValue<int>());
        Assert.Equal(2, Cell(summary, "beta", "Dismissed", "Total").GetValue<int>());
        Assert.Equal(1, Cell(summary, "beta", "Dismissed", "Without comment").GetValue<int>());
        Assert.NotNull(FindRow(summary, "gamma"));
    }

    [Fact]
    public void Summary_EndsWithTheActivityPagesTotalsRow()
    {
        using var workbook = Open(Build(PeriodKind.Yesterday));
        var summary = workbook.Worksheet("Summary");
        var heading = FindRow(summary, "Repo")!.RowNumber();
        var totals = FindRow(summary, "Total")!;

        Assert.Equal(summary.LastRowUsed()!.RowNumber(), totals.RowNumber());
        Assert.Equal(1, Cell(summary, "Total", "Remediated", "Total").GetValue<int>());
        Assert.Equal(1, Cell(summary, "Total", "PRs merged", "Total").GetValue<int>());
        Assert.Equal(0, Cell(summary, "Total", "PRs closed (not merged)", "Total").GetValue<int>());
        Assert.Equal(2, Cell(summary, "Total", "Dismissed", "Total").GetValue<int>());
        Assert.Equal(2, Cell(summary, "Total", "New alerts", "Opened").GetValue<int>());

        var page = Report(PeriodKind.Yesterday, RepoFilter.All, Settings());
        Assert.Equal(page.Totals.Counts, Enumerable.Range(2, page.Columns.Count).Select(c => totals.Cell(c).GetValue<int>()));
        Assert.True(totals.Cell(page.Columns.Count + 2).IsEmpty());
        Assert.Equal("Opened", summary.Cell(heading + 1, page.Columns.Count + 1).GetString());
    }

    [Fact]
    public void Activity_HasOneRowPerActivityInThePeriod_NewestFirst_WithTheFeedsColumns()
    {
        using var workbook = Open(Build(PeriodKind.Yesterday));
        var activity = workbook.Worksheet("Activity");

        Assert.Equal(
            ["Repo", "Signal", "Level or PR Group", "Number", "Title", "Link", "Outcome", "Closed", "Who", "Reason", "Comment"],
            activity.Row(1).CellsUsed().Select(c => c.GetString()));
        Assert.Equal(["7", "3", "4", "1"], activity.RowsUsed().Skip(1).Select(r => r.Cell(4).GetString()));

        var pr = activity.Row(2);
        Assert.Equal(["alpha", "PR", "AI Garage", "7", "Bump lodash"], pr.Cells(1, 5).Select(c => c.GetString()));
        Assert.Equal(new Uri("https://github.com/org/alpha/pull/7"), pr.Cell(6).GetHyperlink().ExternalAddress);
        Assert.Equal("Merged", pr.Cell(7).GetString());
        Assert.Equal(new DateTime(2026, 12, 22, 15, 0, 0), pr.Cell(8).GetDateTime());
        Assert.Equal("octo", pr.Cell(9).GetString());

        var dismissed = activity.Row(3);
        Assert.Equal(["beta", "Code Quality", "Warning"], dismissed.Cells(1, 3).Select(c => c.GetString()));
        Assert.Equal(["Dismissed", "dev"], [dismissed.Cell(7).GetString(), dismissed.Cell(9).GetString()]);
        Assert.Equal(["Won't fix", "Test code only"], dismissed.Cells(10, 11).Select(c => c.GetString()));
    }

    [Fact]
    public void Activity_FreezesTheHeaderRowAndFiltersIt()
    {
        using var workbook = Open(Build(PeriodKind.Yesterday));
        var activity = workbook.Worksheet("Activity");

        Assert.Equal(1, activity.SheetView.SplitRow);
        Assert.True(activity.AutoFilter.IsEnabled);
    }

    [Fact]
    public void Build_HonoursTheRepoFilter()
    {
        var filter = RepoFilter.Parse(["beta"], Settings().GitHub.ToWatchedRepos());

        using var workbook = Open(Build(PeriodKind.Yesterday, filter, Settings()));

        Assert.Contains("Repos: beta", ScopeText(workbook.Worksheet("Summary")));
        Assert.Null(FindRow(workbook.Worksheet("Summary"), "alpha"));
        Assert.Equal(["beta", "beta"], workbook.Worksheet("Activity").RowsUsed().Skip(1).Select(r => r.Cell(1).GetString()));
    }

    [Fact]
    public async Task BuildAsync_ReadsTheStoredActivityAndSnapshotForThePeriod()
    {
        var file = await ActivityExport.BuildAsync(new StoredData(Log(), Snapshot()), Settings(), PeriodKind.Yesterday, RepoFilter.All, _now, _eastern, TestContext.Current.CancellationToken);

        using var workbook = Open(file);
        Assert.Equal("GitHubInformer-activity-yesterday-2026-12-22.xlsx", file.FileName);
        Assert.Equal(4, workbook.Worksheet("Activity").RowsUsed().Count() - 1);
    }

    private static ExportFile Build(PeriodKind kind) => Build(kind, RepoFilter.All, Settings());

    private static ExportFile Build(PeriodKind kind, RepoFilter filter, SharedSettings settings) =>
        ActivityExport.Build(Report(kind, filter, settings), Snapshot(), settings, filter, _now, _eastern);

    private static ActivityReport Report(PeriodKind kind, RepoFilter filter, SharedSettings settings) =>
        ActivityReport.From(Log(), Snapshot(), Period.Of(kind, _now, _eastern), filter, settings.GitHub.ToWatchedRepos(), settings.RetentionStart(_now, _eastern));

    private static XLWorkbook Open(ExportFile file) => new(new MemoryStream(file.Content.ToArray()));

    private static IEnumerable<string> ScopeText(IXLWorksheet sheet) =>
        sheet.Column(1).CellsUsed().TakeWhile(c => c.GetString() != "Repo").Select(c => c.GetString());

    private static IXLRow? FindRow(IXLWorksheet sheet, string label) =>
        sheet.RowsUsed().FirstOrDefault(r => r.Cell(1).GetString() == label);

    private static IXLCell Cell(IXLWorksheet sheet, string repo, string group, string column)
    {
        var heading = FindRow(sheet, "Repo")!.RowNumber();
        var groupCell = sheet.Row(heading).CellsUsed().Single(c => c.GetString() == group);
        var span = groupCell.IsMerged() ? groupCell.MergedRange().ColumnCount() : 1;
        var index = Enumerable.Range(groupCell.Address.ColumnNumber, span).First(c => sheet.Cell(heading + 1, c).GetString() == column);
        return FindRow(sheet, repo)!.Cell(index);
    }

    private static SharedSettings Settings()
    {
        var settings = new SharedSettings();
        settings.GitHub.WatchedRepos.Add("alpha");
        settings.GitHub.WatchedRepos.Add("beta");
        settings.GitHub.WatchedRepos.Add("gamma");
        return settings;
    }

    // Yesterday is 2026-12-22 in Eastern time: 05:00Z on the 22nd to 05:00Z on the 23rd.
    private static ActivityLog Log()
    {
        var alpha = new WatchedRepo("alpha");
        var beta = new WatchedRepo("beta");
        return new ActivityLog(
        [
            new Activity(alpha, Signal.Secrets, 5, ActivityOutcome.Remediated, new(2026, 12, 23, 14, 0, 0, TimeSpan.Zero), "AWS key", new Uri("https://github.com/org/alpha/security/secret-scanning/5"), _longAgo),
            new Activity(alpha, Signal.OpenPrs, 7, ActivityOutcome.Merged, new(2026, 12, 22, 20, 0, 0, TimeSpan.Zero), "Bump lodash", new Uri("https://github.com/org/alpha/pull/7"), _longAgo) { Level = PrGroup.AiGarage.ToString(), Actor = "octo" },
            new Activity(beta, Signal.CodeQuality, 3, ActivityOutcome.Dismissed, new(2026, 12, 22, 18, 0, 0, TimeSpan.Zero), "Unused variable", new Uri("https://github.com/org/beta/security/code-scanning/3"), _longAgo) { Level = CodeQualityLevel.Warning.ToString(), Actor = "dev", Reason = "won't fix", Comment = "Test code only" },
            new Activity(beta, Signal.Dependabot, 4, ActivityOutcome.Dismissed, new(2026, 12, 22, 17, 0, 0, TimeSpan.Zero), "axios", new Uri("https://github.com/org/beta/security/dependabot/4"), new(2026, 12, 22, 12, 0, 0, TimeSpan.Zero)) { Level = Severity.Critical.ToString(), Actor = "dev", Reason = "tolerable_risk" },
            new Activity(alpha, Signal.Dependabot, 1, ActivityOutcome.Remediated, new(2026, 12, 22, 15, 0, 0, TimeSpan.Zero), "lodash prototype pollution", new Uri("https://github.com/org/alpha/security/dependabot/1"), _longAgo) { Level = Severity.High.ToString() },
            new Activity(beta, Signal.OpenPrs, 8, ActivityOutcome.ClosedNotMerged, new(2026, 12, 21, 15, 0, 0, TimeSpan.Zero), "Bump axios", new Uri("https://github.com/org/beta/pull/8"), _longAgo) { Level = PrGroup.Dependabot.ToString() },
        ]);
    }

    private static Snapshot Snapshot()
    {
        var alpha = new RepoSnapshot(new WatchedRepo("alpha"), _harvestedAt, [])
        {
            DependabotAlerts = [new DependabotAlert(9, "minimist", Severity.Low, new Uri("https://github.com/org/alpha/security/dependabot/9"), new(2026, 12, 22, 16, 0, 0, TimeSpan.Zero))],
        };
        return new Snapshot(_harvestedAt, [alpha, new RepoSnapshot(new WatchedRepo("beta"), _harvestedAt, [])]);
    }

    private sealed class StoredData(ActivityLog log, Snapshot snapshot) : ISnapshotStore
    {
        public Task<ActivityLog> GetActivityAsync(DateTimeOffset since, CancellationToken cancellationToken) =>
            Task.FromResult(log with { Items = [.. log.Items.Where(a => a.ClosedAt >= since)] });

        public Task<Snapshot> GetLatestSnapshotAsync(CancellationToken cancellationToken) => Task.FromResult(snapshot);

        public Task<DailyCountHistory> GetDailyCountsAsync(CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task PurgeActivityBeforeAsync(DateTimeOffset firstKept, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task PurgeDailyCountsBeforeAsync(DateOnly firstKeptDay, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task SaveHarvestAsync(HarvestResult harvest, CancellationToken cancellationToken) => throw new NotSupportedException();
    }
}
