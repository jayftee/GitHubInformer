using GitHubInformer.Core;

namespace GitHubInformer.GitHub.Tests;

public sealed class ClosedCodeScanningAlertsTests : IDisposable
{
    private const string Alerts = "https://api.github.com/repos/OrgRootName/repo35/code-scanning/alerts";
    private const string FixedFirstPage = $"{Alerts}?state=fixed&sort=updated&direction=desc&per_page=100";
    private const string FixedSecondPage = "https://api.github.com/repositories/123/code-scanning/alerts?state=fixed&sort=updated&direction=desc&per_page=100&page=2";
    private const string FixedThirdPage = "https://api.github.com/repositories/123/code-scanning/alerts?state=fixed&sort=updated&direction=desc&per_page=100&page=3";
    private const string Dismissed = $"{Alerts}?state=dismissed&sort=updated&direction=desc&per_page=100";
    private static readonly DateTimeOffset _since = new(2026, 11, 18, 0, 0, 0, TimeSpan.Zero);
    private static readonly WatchedRepo _repo = new("repo35");

    private readonly RecordedGitHubHandler _handler = new();
    private readonly HttpClient _httpClient;
    private readonly GitHubDataSource _gitHub;

    public ClosedCodeScanningAlertsTests()
    {
        _httpClient = new HttpClient(_handler);
        _gitHub = new GitHubDataSource(_httpClient, GitHubConnection.ForOrganization(new Uri("https://github.com/OrgRootName"), "github_pat_TEST_ONLY_not_a_real_token"));
        _handler.Serve(FixedFirstPage, "code-scanning-alerts.fixed.page1.json", $"<{FixedSecondPage}>; rel=\"next\"");
        _handler.Serve(FixedSecondPage, "code-scanning-alerts.fixed.page2.json", $"<{FixedThirdPage}>; rel=\"next\"");
        _handler.Serve(FixedThirdPage, "code-scanning-alerts.none.json");
        _handler.Serve(Dismissed, "code-scanning-alerts.dismissed.json");
        _handler.Serve("https://api.github.com/repos/OrgRootName/repo35/pulls?state=closed&sort=updated&direction=desc&per_page=100", "code-scanning-alerts.none.json");
        _handler.Serve("https://api.github.com/repos/OrgRootName/repo35/dependabot/alerts?state=fixed,dismissed,auto_dismissed&classification=general,malware&sort=updated&direction=desc&per_page=100", "dependabot-alerts.none.json");
    }

    public void Dispose()
    {
        _httpClient.Dispose();
        _handler.Dispose();
    }

    [Fact]
    public async Task FetchActivity_FixedAndDismissedAlerts_MappedAsRemediatedAndDismissedAtTheirLevel()
    {
        var activity = await _gitHub.FetchActivityAsync(_repo, new ActivityFetch(_since, new RepoSignals([])), TestContext.Current.CancellationToken);

        Assert.Equal(
            [
                new Activity(_repo, Signal.CodeQuality, 31, ActivityOutcome.Remediated, At("2026-12-19T08:00:00Z"), "Database query built from user-controlled sources", AlertUrl(31), At("2026-12-01T09:00:00Z"))
                {
                    Level = "High",
                },
                new Activity(_repo, Signal.CodeQuality, 30, ActivityOutcome.Remediated, At("2026-12-18T14:30:00Z"), "Missed 'readonly' opportunity", AlertUrl(30), At("2026-11-10T09:00:00Z"))
                {
                    Level = "Warning",
                },
                new Activity(_repo, Signal.CodeQuality, 33, ActivityOutcome.Dismissed, At("2026-12-20T16:00:00Z"), "Uncontrolled command line", AlertUrl(33), At("2026-12-05T09:00:00Z"))
                {
                    Level = "Critical",
                    Actor = "jdoe_org",
                    Reason = "won't fix",
                    Comment = "Legacy module, retired in Q1.",
                },
                new Activity(_repo, Signal.CodeQuality, 32, ActivityOutcome.Dismissed, At("2026-12-19T11:00:00Z"), "Useless assignment to local variable", AlertUrl(32), At("2026-12-06T09:00:00Z"))
                {
                    Level = "Note",
                    Actor = "asmith_org",
                    Reason = "false positive",
                },
            ],
            activity.Where(a => a.Signal == Signal.CodeQuality));
    }

    [Fact]
    public async Task FetchActivity_BlankDismissalComment_NoCommentAndFlaggedAsDismissedWithoutComment()
    {
        var activity = await _gitHub.FetchActivityAsync(_repo, new ActivityFetch(_since, new RepoSignals([])), TestContext.Current.CancellationToken);

        var blank = Assert.Single(activity, a => a.Signal == Signal.CodeQuality && a.Number == 32);
        Assert.Null(blank.Comment);
        Assert.True(blank.IsDismissedWithoutComment);
    }

    [Fact]
    public async Task FetchActivity_FixedPagingStopsAtTheFirstAlertUpdatedBeforeTheRetentionStart()
    {
        var activity = await _gitHub.FetchActivityAsync(_repo, new ActivityFetch(_since, new RepoSignals([])), TestContext.Current.CancellationToken);

        Assert.Equal(
            [new Uri(FixedFirstPage), new Uri(FixedSecondPage), new Uri(Dismissed)],
            _handler.Requests.Select(r => r.RequestUri!).Where(u => u.AbsolutePath.EndsWith("/code-scanning/alerts", StringComparison.Ordinal)));
        Assert.DoesNotContain(activity, a => a.Number is 12 or 11);
    }

    [Fact]
    public async Task FetchActivity_CodeQualityNotEnabled_NoCodeScanningRequest()
    {
        var notEnabled = new RepoSignals([]) { NotEnabledFamilies = [CountFamily.CodeQuality] };

        var activity = await _gitHub.FetchActivityAsync(_repo, new ActivityFetch(_since, notEnabled), TestContext.Current.CancellationToken);

        Assert.DoesNotContain(activity, a => a.Signal == Signal.CodeQuality);
        Assert.DoesNotContain(_handler.Requests, r => r.RequestUri!.AbsolutePath.Contains("/code-scanning/", StringComparison.Ordinal));
    }

    private static Uri AlertUrl(int number) => new($"https://github.com/OrgRootName/repo35/security/code-scanning/{number}");

    private static DateTimeOffset At(string time) => DateTimeOffset.Parse(time, System.Globalization.CultureInfo.InvariantCulture);
}
