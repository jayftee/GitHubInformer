using ClosedXML.Excel;
using GitHubInformer.Core;

namespace GitHubInformer.Exports.Tests;

public sealed class OpenItemsExportTests
{
    private static readonly DateTimeOffset _harvestedAt = new(2026, 12, 23, 16, 30, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset _now = new(2026, 12, 23, 16, 35, 0, TimeSpan.Zero);
    private static readonly TimeZoneInfo _eastern = TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time");

    [Fact]
    public void Build_NamesTheFileAfterTheExportTimeInTheServerTimeZone()
    {
        var file = OpenItemsExport.Build(Snapshot(), Settings(), RepoFilter.All, _now, _eastern);

        Assert.Equal("GitHubInformer-open-2026-12-23-1135.xlsx", file.FileName);
    }

    [Fact]
    public void Build_HasASummarySheetThenAnItemsSheet()
    {
        using var workbook = Open(OpenItemsExport.Build(Snapshot(), Settings(), RepoFilter.All, _now, _eastern));

        Assert.Equal(["Summary", "Items"], workbook.Worksheets.Select(w => w.Name));
    }

    [Fact]
    public void Summary_StatesTheScope()
    {
        using var workbook = Open(OpenItemsExport.Build(Snapshot(), Settings(), RepoFilter.All, _now, _eastern));
        var summary = workbook.Worksheet("Summary");

        Assert.Contains("Open as of 2026-12-23 11:30 Eastern Standard Time", ScopeText(summary));
        Assert.Contains("Repos: all 3 Watched Repos", ScopeText(summary));
    }

    [Fact]
    public void Summary_FilteredScope_ListsTheReposInTheFilter()
    {
        var filter = RepoFilter.Parse(["alpha", "gamma"], Settings().GitHub.ToWatchedRepos());

        using var workbook = Open(OpenItemsExport.Build(Snapshot(), Settings(), filter, _now, _eastern));
        var summary = workbook.Worksheet("Summary");

        Assert.Contains("Repos: alpha, gamma", ScopeText(summary));
        Assert.Null(FindRow(summary, "beta"));
    }

    [Fact]
    public void Summary_GroupsTheColumnHeadingsBySignal_InTheHeatmapsOrder()
    {
        using var workbook = Open(OpenItemsExport.Build(Snapshot(), Settings(), RepoFilter.All, _now, _eastern));
        var summary = workbook.Worksheet("Summary");
        var repoHeading = FindRow(summary, "Repo")!;
        var groups = summary.Row(repoHeading.RowNumber());
        var levels = summary.Row(repoHeading.RowNumber() + 1);

        var vulnerability = groups.CellsUsed().Single(c => c.GetString() == "Vulnerability");
        Assert.True(vulnerability.IsMerged());
        Assert.Equal(4, vulnerability.MergedRange().ColumnCount());
        Assert.Equal(
            ["Critical", "High", "Medium", "Low"],
            Enumerable.Range(vulnerability.Address.ColumnNumber, 4).Select(c => levels.Cell(c).GetString()));
        Assert.Equal(
            ["Malware", "Secrets", "Vulnerability", "Code Quality", "Open PRs"],
            groups.CellsUsed().Skip(1).Select(c => c.GetString()));
    }

    [Fact]
    public void Summary_HasOneRowPerWatchedRepo_WithItsCounts()
    {
        using var workbook = Open(OpenItemsExport.Build(Snapshot(), Settings(), RepoFilter.All, _now, _eastern));
        var summary = workbook.Worksheet("Summary");

        Assert.Equal(2, Cell(summary, "alpha", "Vulnerability", "High").GetValue<int>());
        Assert.Equal(1, Cell(summary, "alpha", "Open PRs", "AI Garage").GetValue<int>());
        Assert.Equal(0, Cell(summary, "alpha", "Vulnerability", "Critical").GetValue<int>());
    }

    [Fact]
    public void Summary_SpellsOutNotEnabledAndNoDataYet()
    {
        using var workbook = Open(OpenItemsExport.Build(Snapshot(), Settings(), RepoFilter.All, _now, _eastern));
        var summary = workbook.Worksheet("Summary");

        Assert.Equal("Not enabled", Cell(summary, "beta", "Code Quality", "Critical").GetString());
        Assert.Equal("No data yet", Cell(summary, "gamma", "Malware", "Open").GetString());
    }

    [Fact]
    public void Summary_EndsWithATotalsRow_SummingEveryRepo()
    {
        using var workbook = Open(OpenItemsExport.Build(Snapshot(), Settings(), RepoFilter.All, _now, _eastern));
        var summary = workbook.Worksheet("Summary");

        Assert.Equal(3, Cell(summary, "Total", "Vulnerability", "High").GetValue<int>());
        Assert.Equal(0, Cell(summary, "Total", "Code Quality", "Critical").GetValue<int>());
        Assert.Equal(summary.LastRowUsed()!.RowNumber(), FindRow(summary, "Total")!.RowNumber());
    }

    [Fact]
    public void Items_HasOneRowPerOpenItem_WithItsGitHubLink()
    {
        using var workbook = Open(OpenItemsExport.Build(Snapshot(), Settings(), RepoFilter.All, _now, _eastern));
        var items = workbook.Worksheet("Items");

        Assert.Equal(
            ["Signal", "Level", "Repo", "Number", "Title", "Link", "Opened", "PR Group"],
            items.Row(1).CellsUsed().Select(c => c.GetString()));
        Assert.Equal(5, items.RowsUsed().Count() - 1);

        var pr = items.RowsUsed().Single(r => r.Cell(1).GetString() == "Open PRs");
        Assert.Equal(["Open PRs", "AI Garage", "alpha", "7", "Bump lodash"], pr.Cells(1, 5).Select(c => c.GetString()));
        Assert.Equal(new Uri("https://github.com/org/alpha/pull/7"), pr.Cell(6).GetHyperlink().ExternalAddress);
        Assert.Equal(new DateTime(2026, 12, 1), pr.Cell(7).GetDateTime().Date);
        Assert.Equal("AI Garage", pr.Cell(8).GetString());
    }

    [Fact]
    public void Items_FreezesTheHeaderRowAndFiltersIt()
    {
        using var workbook = Open(OpenItemsExport.Build(Snapshot(), Settings(), RepoFilter.All, _now, _eastern));
        var items = workbook.Worksheet("Items");

        Assert.Equal(1, items.SheetView.SplitRow);
        Assert.True(items.AutoFilter.IsEnabled);
        Assert.Equal("A1", items.AutoFilter.Range.FirstCell().Address.ToString());
    }

    [Fact]
    public void Items_ListsOnlyTheReposInTheFilter()
    {
        var filter = RepoFilter.Parse(["beta"], Settings().GitHub.ToWatchedRepos());

        using var workbook = Open(OpenItemsExport.Build(Snapshot(), Settings(), filter, _now, _eastern));
        var items = workbook.Worksheet("Items");

        Assert.Equal(["beta"], items.RowsUsed().Skip(1).Select(r => r.Cell(3).GetString()));
    }

    private static XLWorkbook Open(ExportFile file) => new(new MemoryStream(file.Content.ToArray()));

    private static IEnumerable<string> ScopeText(IXLWorksheet sheet) =>
        sheet.Column(1).CellsUsed().TakeWhile(c => c.GetString() != "Repo").Select(c => c.GetString());

    private static IXLRow? FindRow(IXLWorksheet sheet, string label) =>
        sheet.RowsUsed().FirstOrDefault(r => r.Cell(1).GetString() == label);

    private static IXLCell Cell(IXLWorksheet sheet, string repo, string group, string level)
    {
        var heading = FindRow(sheet, "Repo")!.RowNumber();
        var groupStart = sheet.Row(heading).CellsUsed().Single(c => c.GetString() == group).Address.ColumnNumber;
        var column = Enumerable.Range(groupStart, 8).First(c => sheet.Cell(heading + 1, c).GetString() == level);
        return FindRow(sheet, repo)!.Cell(column);
    }

    private static SharedSettings Settings()
    {
        var settings = new SharedSettings();
        settings.GitHub.WatchedRepos.Add("alpha");
        settings.GitHub.WatchedRepos.Add("beta");
        settings.GitHub.WatchedRepos.Add("gamma");
        return settings;
    }

    private static Snapshot Snapshot()
    {
        var opened = new DateTimeOffset(2026, 12, 1, 15, 0, 0, TimeSpan.Zero);
        var alpha = new RepoSnapshot(
            new WatchedRepo("alpha"),
            _harvestedAt,
            [new OpenPr(7, "Bump lodash", new Uri("https://github.com/org/alpha/pull/7"), opened) { Group = PrGroup.AiGarage }])
        {
            DependabotAlerts =
            [
                new DependabotAlert(1, "lodash prototype pollution", Severity.High, new Uri("https://github.com/org/alpha/security/dependabot/1"), opened),
                new DependabotAlert(2, "minimist", Severity.High, new Uri("https://github.com/org/alpha/security/dependabot/2"), opened),
            ],
            CodeQualityAlerts = [new CodeQualityAlert(3, "Unused variable", CodeQualityLevel.Note, new Uri("https://github.com/org/alpha/security/code-scanning/3"), opened)],
        };
        var beta = new RepoSnapshot(new WatchedRepo("beta"), _harvestedAt, [])
        {
            DependabotAlerts = [new DependabotAlert(4, "axios", Severity.High, new Uri("https://github.com/org/beta/security/dependabot/4"), opened)],
            NotEnabledFamilies = [CountFamily.CodeQuality],
        };
        return new Snapshot(_harvestedAt, [alpha, beta]);
    }
}
