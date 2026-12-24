using GitHubInformer.Core;

namespace GitHubInformer.GitHub.Tests;

public sealed class ClosedPrsTests : IDisposable
{
    private const string Token = "github_pat_TEST_ONLY_not_a_real_token";
    private const string FirstPage = "https://api.github.com/repos/OrgRootName/repo13/pulls?state=closed&sort=updated&direction=desc&per_page=100";
    private const string SecondPage = "https://api.github.com/repositories/123456/pulls?state=closed&sort=updated&direction=desc&per_page=100&page=2";
    private const string ThirdPage = "https://api.github.com/repositories/123456/pulls?state=closed&sort=updated&direction=desc&per_page=100&page=3";
    private const string MergedPr = "https://api.github.com/repos/OrgRootName/repo13/pulls/50";
    private static readonly DateTimeOffset _since = new(2026, 11, 18, 0, 0, 0, TimeSpan.Zero);
    private static readonly WatchedRepo _repo = new("repo13");

    private readonly RecordedGitHubHandler _handler = new();
    private readonly HttpClient _httpClient;
    private readonly GitHubDataSource _gitHub;

    public ClosedPrsTests()
    {
        _httpClient = new HttpClient(_handler);
        _gitHub = new GitHubDataSource(_httpClient, GitHubConnection.ForOrganization(new Uri("https://github.com/OrgRootName"), Token));
        _handler.Serve(FirstPage, "pulls.closed.page1.json", $"<{SecondPage}>; rel=\"next\"");
        _handler.Serve(SecondPage, "pulls.closed.page2.json", $"<{ThirdPage}>; rel=\"next\", <{FirstPage}>; rel=\"first\"");
        _handler.Serve(ThirdPage, "pulls.page2.json");
        _handler.Serve(MergedPr, "pull.50.json");
        _handler.Serve("https://api.github.com/repos/OrgRootName/repo13/dependabot/alerts?state=fixed,dismissed,auto_dismissed&classification=general,malware&sort=updated&direction=desc&per_page=100", "dependabot-alerts.none.json");
        _handler.ServeNoClosedCodeScanningAlerts("repo13");
    }

    public void Dispose()
    {
        _httpClient.Dispose();
        _handler.Dispose();
    }

    [Fact]
    public async Task FetchActivity_MergedAndClosedPrs_MappedWithMergeTimeAndWhoMergedOrCloseTime()
    {
        var activity = await _gitHub.FetchActivityAsync(_repo, new ActivityFetch(_since, new RepoSignals([])), TestContext.Current.CancellationToken);

        Assert.Equal(
            [
                new Activity(_repo, Signal.OpenPrs, 50, ActivityOutcome.Merged, At("2026-12-19T09:00:00Z"), "Bump lodash from 4.17.20 to 4.17.21", new Uri("https://github.com/OrgRootName/repo13/pull/50"), At("2026-12-18T10:00:00Z"))
                {
                    Actor = "asmith_org",
                    Author = "dependabot[bot]",
                    AuthorIsBot = true,
                },
                new Activity(_repo, Signal.OpenPrs, 49, ActivityOutcome.ClosedNotMerged, At("2026-12-18T11:00:00Z"), "Try a new basemap", new Uri("https://github.com/OrgRootName/repo13/pull/49"), At("2026-12-01T16:30:00Z"))
                {
                    Author = "jdoe_org",
                },
            ],
            activity);
    }

    [Fact]
    public async Task FetchActivity_PagingStopsAtTheFirstPrUpdatedBeforeTheRetentionStart()
    {
        var activity = await _gitHub.FetchActivityAsync(_repo, new ActivityFetch(_since, new RepoSignals([])), TestContext.Current.CancellationToken);

        Assert.Equal(
            [new Uri(FirstPage), new Uri(SecondPage)],
            _handler.Requests.Select(r => r.RequestUri).Where(u => u!.AbsolutePath.EndsWith("/pulls", StringComparison.Ordinal)));
        Assert.DoesNotContain(activity, a => a.Number is 45 or 30);
    }

    [Fact]
    public async Task FetchActivity_MergedPrAlreadyStoredWithWhoMergedIt_NotFetchedAgain()
    {
        var known = new Activity(_repo, Signal.OpenPrs, 50, ActivityOutcome.Merged, At("2026-12-19T09:00:00Z"), "Bump lodash", new Uri("https://github.com/OrgRootName/repo13/pull/50"), At("2026-12-18T10:00:00Z"))
        {
            Actor = "stored_login",
        };

        var activity = await _gitHub.FetchActivityAsync(_repo, new ActivityFetch(_since, new RepoSignals([])) { Known = [known] }, TestContext.Current.CancellationToken);

        Assert.Equal("stored_login", activity.Single(a => a.Number == 50).Actor);
        Assert.DoesNotContain(_handler.Requests, r => r.RequestUri == new Uri(MergedPr));
    }

    private static DateTimeOffset At(string time) => DateTimeOffset.Parse(time, System.Globalization.CultureInfo.InvariantCulture);
}
