using GitHubInformer.Core;

namespace GitHubInformer.GitHub.Tests;

public sealed class SecretsActivityTests : IDisposable
{
    private const string GenericSecretTypes =
        "ec_private_key,generic_private_key,http_basic_authentication_header,http_bearer_authentication_header,"
        + "mongodb_connection_string,mysql_connection_url,openssh_private_key,pgp_private_key,"
        + "postgres_connection_string,rsa_private_key,password";

    private const string DefaultFirstPage = "https://api.github.com/repos/OrgRootName/repo13/secret-scanning/alerts?state=resolved&hide_secret=true&sort=updated&direction=desc&per_page=100";
    private const string DefaultSecondPage = "https://api.github.com/repositories/123456/secret-scanning/alerts?state=resolved&hide_secret=true&sort=updated&direction=desc&per_page=100&page=2";
    private const string DefaultThirdPage = "https://api.github.com/repositories/123456/secret-scanning/alerts?state=resolved&hide_secret=true&sort=updated&direction=desc&per_page=100&page=3";
    private const string Generic = "https://api.github.com/repos/OrgRootName/repo13/secret-scanning/alerts?state=resolved&hide_secret=true&secret_type=" + GenericSecretTypes + "&sort=updated&direction=desc&per_page=100";
    private static readonly DateTimeOffset _since = new(2026, 11, 18, 0, 0, 0, TimeSpan.Zero);
    private static readonly WatchedRepo _repo = new("repo13");

    private readonly RecordedGitHubHandler _handler = new();
    private readonly HttpClient _httpClient;
    private readonly GitHubDataSource _gitHub;

    public SecretsActivityTests()
    {
        _httpClient = new HttpClient(_handler);
        _gitHub = new GitHubDataSource(_httpClient, GitHubConnection.ForOrganization(new Uri("https://github.com/OrgRootName"), "github_pat_TEST_ONLY_not_a_real_token"));
        _handler.Serve("https://api.github.com/repos/OrgRootName/repo13/pulls?state=closed&sort=updated&direction=desc&per_page=100", "pulls.closed.none.json");
        _handler.Serve("https://api.github.com/repos/OrgRootName/repo13/dependabot/alerts?state=fixed,dismissed,auto_dismissed&classification=general,malware&sort=updated&direction=desc&per_page=100", "dependabot-alerts.none.json");
        _handler.Serve(DefaultFirstPage, "secret-scanning-alerts.resolved.page1.json", $"<{DefaultSecondPage}>; rel=\"next\"");
        _handler.Serve(DefaultSecondPage, "secret-scanning-alerts.resolved.page2.json", $"<{DefaultThirdPage}>; rel=\"next\", <{DefaultFirstPage}>; rel=\"first\"");
        _handler.Serve(DefaultThirdPage, "secret-scanning-alerts.none.json");
        _handler.Serve(Generic, "secret-scanning-alerts.resolved.generic.json");
        _handler.ServeNoClosedCodeScanningAlerts("repo13");
    }

    public void Dispose()
    {
        _httpClient.Dispose();
        _handler.Dispose();
    }

    [Fact]
    public async Task FetchActivity_ResolvedSecrets_RevokedRemediatedEveryOtherResolutionDismissedWithReasonCommentAndWho()
    {
        var activity = await _gitHub.FetchActivityAsync(_repo, new ActivityFetch(_since, new RepoSignals([])), TestContext.Current.CancellationToken);

        Assert.Equal(
            [
                Secret(18, ActivityOutcome.Dismissed, "2026-12-21T08:00:00Z", "Password", "2026-12-02T08:00:00Z") with { Reason = "pattern_edited" },
                Secret(17, ActivityOutcome.Remediated, "2026-12-20T10:00:00Z", "GitHub Personal Access Token", "2026-12-01T08:00:00Z") with { Actor = "jdoe_org" },
                Secret(16, ActivityOutcome.Dismissed, "2026-12-19T15:00:00Z", "Azure Storage Account Access Key", "2026-11-02T08:00:00Z") with { Actor = "asmith_org", Reason = "false_positive", Comment = "Sample key from the vendor docs" },
                Secret(15, ActivityOutcome.Dismissed, "2026-12-18T09:00:00Z", "Slack API Token", "2026-10-12T08:00:00Z") with { Actor = "asmith_org", Reason = "wont_fix" },
                Secret(14, ActivityOutcome.Dismissed, "2026-12-01T09:00:00Z", "Google API Key", "2026-10-01T08:00:00Z") with { Actor = "jdoe_org", Reason = "used_in_tests", Comment = "Fixture key" },
                Secret(11, ActivityOutcome.Dismissed, "2026-12-05T08:00:00Z", "RSA Private Key", "2026-11-05T08:00:00Z") with { Actor = "jdoe_org", Reason = "pattern_deleted" },
            ],
            activity.OrderByDescending(a => a.Number));
    }

    [Fact]
    public async Task FetchActivity_BlankResolutionComment_NoCommentAndFlaggedAsDismissedWithoutComment()
    {
        var activity = await _gitHub.FetchActivityAsync(_repo, new ActivityFetch(_since, new RepoSignals([])), TestContext.Current.CancellationToken);

        var blank = Assert.Single(activity, a => a.Number == 15);
        Assert.Null(blank.Comment);
        Assert.True(blank.IsDismissedWithoutComment);
    }

    [Fact]
    public async Task FetchActivity_SecretsInBothTheDefaultAndGenericLists_ListedOnce()
    {
        var activity = await _gitHub.FetchActivityAsync(_repo, new ActivityFetch(_since, new RepoSignals([])), TestContext.Current.CancellationToken);

        Assert.Single(activity, a => a.Number == 16);
    }

    [Fact]
    public async Task FetchActivity_PagingStopsAtTheFirstSecretUpdatedBeforeTheRetentionStart_SecretsHidden()
    {
        var activity = await _gitHub.FetchActivityAsync(_repo, new ActivityFetch(_since, new RepoSignals([])), TestContext.Current.CancellationToken);

        var secretRequests = _handler.Requests.Select(r => r.RequestUri!).Where(u => u.AbsolutePath.EndsWith("/secret-scanning/alerts", StringComparison.Ordinal)).ToList();
        Assert.Equal([new Uri(DefaultFirstPage), new Uri(DefaultSecondPage), new Uri(Generic)], secretRequests);
        Assert.All(secretRequests, u => Assert.Contains("hide_secret=true", u.Query, StringComparison.Ordinal));

        // 13 was updated after the retention start but resolved before it; 12 was updated before it.
        Assert.DoesNotContain(activity, a => a.Number is 13 or 12);
    }

    [Fact]
    public async Task FetchActivity_SecretScanningNotEnabled_SecretsNotRequested()
    {
        var current = new RepoSignals([]) { NotEnabledFamilies = [CountFamily.SecretScanning] };

        var activity = await _gitHub.FetchActivityAsync(_repo, new ActivityFetch(_since, current), TestContext.Current.CancellationToken);

        Assert.Empty(activity);
        Assert.DoesNotContain(_handler.Requests, r => r.RequestUri!.AbsolutePath.EndsWith("/secret-scanning/alerts", StringComparison.Ordinal));
    }

    private static Activity Secret(int number, ActivityOutcome outcome, string resolvedAt, string title, string createdAt) =>
        new(_repo, Signal.Secrets, number, outcome, At(resolvedAt), title, new Uri($"https://github.com/OrgRootName/repo13/security/secret-scanning/{number}"), At(createdAt));

    private static DateTimeOffset At(string time) => DateTimeOffset.Parse(time, System.Globalization.CultureInfo.InvariantCulture);
}
