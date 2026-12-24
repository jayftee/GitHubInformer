using GitHubInformer.Core;

namespace GitHubInformer.GitHub.Tests;

public sealed class ClosedDependabotAlertsTests : IDisposable
{
    private const string FirstPage = "https://api.github.com/repos/OrgRootName/repo13/dependabot/alerts?state=fixed,dismissed,auto_dismissed&classification=general,malware&sort=updated&direction=desc&per_page=100";
    private const string SecondPage = "https://api.github.com/repositories/123456/dependabot/alerts?state=fixed,dismissed,auto_dismissed&classification=general,malware&sort=updated&direction=desc&per_page=100&after=Y3Vyc29y";
    private static readonly DateTimeOffset _since = new(2026, 11, 18, 0, 0, 0, TimeSpan.Zero);
    private static readonly WatchedRepo _repo = new("repo13");

    private readonly RecordedGitHubHandler _handler = new();
    private readonly HttpClient _httpClient;
    private readonly GitHubDataSource _gitHub;

    public ClosedDependabotAlertsTests()
    {
        _httpClient = new HttpClient(_handler);
        _gitHub = new GitHubDataSource(_httpClient, GitHubConnection.ForOrganization(new Uri("https://github.com/OrgRootName"), "github_pat_TEST_ONLY_not_a_real_token"));
        _handler.Serve("https://api.github.com/repos/OrgRootName/repo13/pulls?state=closed&sort=updated&direction=desc&per_page=100", "dependabot-alerts.none.json");
        _handler.Serve(FirstPage, "dependabot-alerts.closed.json", $"<{SecondPage}>; rel=\"next\"");
        _handler.Serve(SecondPage, "dependabot-alerts.page2.json");
        _handler.ServeNoClosedCodeScanningAlerts("repo13");
    }

    public void Dispose()
    {
        _httpClient.Dispose();
        _handler.Dispose();
    }

    [Fact]
    public async Task FetchActivity_FixedDismissedAndAutoDismissedAlerts_MappedToTheirOutcomeWithSeverityReasonCommentAndWho()
    {
        var activity = await FetchAsync(new RepoSignals([]));

        Assert.Equal(
            [
                Alert(Signal.Dependabot, 21, ActivityOutcome.Remediated, "2026-12-19T09:00:00Z", "Prototype pollution in lodash", "2026-11-02T15:04:05Z") with { Level = "High" },
                Alert(Signal.Dependabot, 20, ActivityOutcome.Dismissed, "2026-12-19T07:30:00Z", "ReDoS in minimist", "2026-12-01T09:00:00Z") with
                {
                    Level = "Medium",
                    Actor = "jdoe_org",
                    Reason = "tolerable_risk",
                    Comment = "Only used at build time.",
                },
                Alert(Signal.Dependabot, 19, ActivityOutcome.Dismissed, "2026-12-18T15:00:00Z", "Improper handling of deeply nested JSON", "2026-12-02T09:00:00Z") with
                {
                    Level = "Critical",
                    Actor = "asmith_org",
                    Reason = "not_used",
                },
                Alert(Signal.Dependabot, 18, ActivityOutcome.AutoDismissed, "2026-12-18T11:00:00Z", "Low-impact issue in a dev dependency", "2026-12-03T09:00:00Z") with { Level = "Low" },
                Alert(Signal.Malware, 17, ActivityOutcome.Remediated, "2026-12-17T11:00:00Z", "Malware in evil-pkg", "2026-12-04T09:00:00Z"),
            ],
            activity);
    }

    [Fact]
    public async Task FetchActivity_PagingStopsAtTheFirstAlertUpdatedBeforeTheRetentionStart()
    {
        var activity = await FetchAsync(new RepoSignals([]));

        Assert.Equal(
            [new Uri(FirstPage)],
            _handler.Requests.Select(r => r.RequestUri).Where(u => u!.AbsolutePath.EndsWith("/dependabot/alerts", StringComparison.Ordinal)));
        Assert.DoesNotContain(activity, a => a.Number is 16 or 15);
    }

    [Fact]
    public async Task FetchActivity_DependabotNotEnabled_ClosedAlertsNotFetched()
    {
        var activity = await FetchAsync(new RepoSignals([]) { NotEnabledFamilies = [CountFamily.Dependabot, CountFamily.Malware] });

        Assert.Empty(activity);
        Assert.DoesNotContain(_handler.Requests, r => r.RequestUri!.AbsolutePath.EndsWith("/dependabot/alerts", StringComparison.Ordinal));
    }

    private static Activity Alert(Signal signal, int number, ActivityOutcome outcome, string closedAt, string title, string openedAt) =>
        new(_repo, signal, number, outcome, At(closedAt), title, new Uri($"https://github.com/OrgRootName/repo13/security/dependabot/{number}"), At(openedAt));

    private static DateTimeOffset At(string time) => DateTimeOffset.Parse(time, System.Globalization.CultureInfo.InvariantCulture);

    private Task<IReadOnlyList<Activity>> FetchAsync(RepoSignals current) =>
        _gitHub.FetchActivityAsync(_repo, new ActivityFetch(_since, current), TestContext.Current.CancellationToken);
}
