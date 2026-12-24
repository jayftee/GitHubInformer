using System.Globalization;
using System.Net;
using GitHubInformer.Core;

namespace GitHubInformer.GitHub.Tests;

public sealed class RateLimitBackOffTests : IDisposable
{
    private const string Repo = "repo13";
    private const string Pulls = "https://api.github.com/repos/OrgRootName/repo13/pulls?state=open&per_page=100";
    private const string Dependabot = "https://api.github.com/repos/OrgRootName/repo13/dependabot/alerts?state=open&classification=general,malware&per_page=100";

    private static readonly DateTimeOffset _now = new(2026, 12, 19, 12, 0, 0, TimeSpan.Zero);

    private readonly RecordedGitHubHandler _handler = new();
    private readonly InstantWaitClock _clock = new(_now);
    private readonly HttpMessageHandler _pipeline;
    private readonly HttpClient _httpClient;
    private readonly GitHubDataSource _gitHub;

    public RateLimitBackOffTests()
    {
        _pipeline = GitHubPipeline.CreateHandler(_handler, new InMemoryETagStore(), _clock);
        _httpClient = new HttpClient(_pipeline, disposeHandler: false);
        _gitHub = new GitHubDataSource(_httpClient, GitHubConnection.ForOrganization(new Uri("https://github.com/OrgRootName"), "github_pat_TEST_ONLY_not_a_real_token"));
        _handler.Serve(Pulls, "pulls.page2.json");
        _handler.Serve(Dependabot, "dependabot-alerts.none.json");
        _handler.Serve("https://api.github.com/repos/OrgRootName/repo13/code-scanning/alerts?state=open&per_page=100", "code-scanning-alerts.none.json");
        _handler.ServeNoSecretScanningAlerts(Repo);
    }

    public void Dispose()
    {
        _httpClient.Dispose();
        _pipeline.Dispose();
        _handler.Dispose();
    }

    [Fact]
    public async Task FetchSignals_SecondaryRateLimitWithRetryAfter_WaitsThatLongThenRetries()
    {
        _handler.ServeOnce(Pulls, () => RateLimited(HttpStatusCode.Forbidden, "You have exceeded a secondary rate limit. Please wait a few minutes before you try again.", retryAfterSeconds: 60));

        var signals = await _gitHub.FetchSignalsAsync(new WatchedRepo(Repo), TestContext.Current.CancellationToken);

        Assert.Equal([TimeSpan.FromSeconds(60)], _clock.Waits);
        Assert.Equal(2, _handler.Requests.Count(r => r.RequestUri == new Uri(Pulls)));
        Assert.Equal([12], signals.OpenPrs.Select(pr => pr.Number));
    }

    [Fact]
    public async Task FetchSignals_PrimaryRateLimitExhausted_WaitsUntilTheResetTimeThenRetries()
    {
        _handler.ServeOnce(Pulls, () => RateLimited(HttpStatusCode.TooManyRequests, "API rate limit exceeded.", remaining: 0, reset: _now.AddMinutes(7)));

        var signals = await _gitHub.FetchSignalsAsync(new WatchedRepo(Repo), TestContext.Current.CancellationToken);

        Assert.Equal([TimeSpan.FromMinutes(7)], _clock.Waits);
        Assert.Equal([12], signals.OpenPrs.Select(pr => pr.Number));
    }

    [Fact]
    public async Task FetchSignals_SecondaryRateLimitWithoutRetryAfter_WaitsAMinuteThenBacksOffExponentiallyAndGivesUp()
    {
        for (var i = 0; i < 4; i++)
        {
            _handler.ServeOnce(Pulls, () => RateLimited(HttpStatusCode.Forbidden, "You have exceeded a secondary rate limit."));
        }

        await Assert.ThrowsAsync<HttpRequestException>(() => _gitHub.FetchSignalsAsync(new WatchedRepo(Repo), TestContext.Current.CancellationToken));

        Assert.Equal([TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(2), TimeSpan.FromMinutes(4)], _clock.Waits);
        Assert.Equal(4, _handler.Requests.Count(r => r.RequestUri == new Uri(Pulls)));
    }

    [Fact]
    public async Task FetchSignals_ForbiddenForAMissingPermission_FailsWithoutWaiting()
    {
        _handler.ServeOnce(Pulls, () => RateLimited(HttpStatusCode.Forbidden, "Resource not accessible by personal access token", remaining: 4999));

        await Assert.ThrowsAsync<HttpRequestException>(() => _gitHub.FetchSignalsAsync(new WatchedRepo(Repo), TestContext.Current.CancellationToken));

        Assert.Empty(_clock.Waits);
        Assert.Single(_handler.Requests, r => r.RequestUri == new Uri(Pulls));
    }

    [Fact]
    public async Task FetchSignals_LastResponseLeftNoRequestsInTheBudget_WaitsForTheResetBeforeTheNextRequest()
    {
        _handler.ServeOnce(Pulls, () =>
        {
            var lastAllowed = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("[]") };
            AddRateLimitHeaders(lastAllowed, remaining: 0, reset: _now.AddMinutes(3));
            return lastAllowed;
        });

        await _gitHub.FetchSignalsAsync(new WatchedRepo(Repo), TestContext.Current.CancellationToken);

        Assert.Equal([TimeSpan.FromMinutes(3)], _clock.Waits);
    }

    [Fact]
    public async Task FetchSignals_ReportsTheRateLimitRemainingGitHubLastSent()
    {
        _handler.RateLimitRemaining = 4321;

        await _gitHub.FetchSignalsAsync(new WatchedRepo(Repo), TestContext.Current.CancellationToken);

        Assert.Equal(4321, _gitHub.RateLimitRemaining);
    }

    [Fact]
    public async Task FetchSignals_TwoReposAtOnce_SendsOneRequestAtATime()
    {
        _handler.Latency = TimeSpan.FromMilliseconds(20);
        const string Other = "repo35";
        _handler.Serve($"https://api.github.com/repos/OrgRootName/{Other}/pulls?state=open&per_page=100", "pulls.page2.json");
        _handler.Serve($"https://api.github.com/repos/OrgRootName/{Other}/dependabot/alerts?state=open&classification=general,malware&per_page=100", "dependabot-alerts.none.json");
        _handler.Serve($"https://api.github.com/repos/OrgRootName/{Other}/code-scanning/alerts?state=open&per_page=100", "code-scanning-alerts.none.json");
        _handler.ServeNoSecretScanningAlerts(Other);

        await Task.WhenAll(
            _gitHub.FetchSignalsAsync(new WatchedRepo(Repo), TestContext.Current.CancellationToken),
            _gitHub.FetchSignalsAsync(new WatchedRepo(Other), TestContext.Current.CancellationToken));

        Assert.Equal(1, _handler.MaxConcurrentRequests);
    }

    private static HttpResponseMessage RateLimited(HttpStatusCode status, string message, int? retryAfterSeconds = null, int? remaining = null, DateTimeOffset? reset = null)
    {
        var response = new HttpResponseMessage(status)
        {
            Content = new StringContent($$"""{"message":"{{message}}","documentation_url":"https://docs.github.com/rest/using-the-rest-api/rate-limits-for-the-rest-api","status":"{{(int)status}}"}"""),
        };
        if (retryAfterSeconds is { } seconds)
        {
            response.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(seconds));
        }

        AddRateLimitHeaders(response, remaining, reset);
        return response;
    }

    private static void AddRateLimitHeaders(HttpResponseMessage response, int? remaining, DateTimeOffset? reset)
    {
        if (remaining is { } left)
        {
            response.Headers.TryAddWithoutValidation("X-RateLimit-Remaining", left.ToString(CultureInfo.InvariantCulture));
        }

        if (reset is { } at)
        {
            response.Headers.TryAddWithoutValidation("X-RateLimit-Reset", at.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture));
        }
    }
}
