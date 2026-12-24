using System.Collections.Concurrent;
using System.Net;

namespace GitHubInformer.GitHub.Tests;

/// <summary>
/// Fake GitHub: answers each absolute request URL with a recorded JSON fixture, and records every request.
/// </summary>
internal sealed class RecordedGitHubHandler : HttpMessageHandler
{
    private readonly Dictionary<Uri, (string Fixture, string? Link, string? ETag)> _responses = [];
    private readonly ConcurrentDictionary<Uri, ConcurrentQueue<Func<HttpResponseMessage>>> _oneOffResponses = [];
    private readonly Dictionary<Uri, (HttpStatusCode Status, string Fixture, (string Name, string Value)[] Headers)> _errors = [];
    private int _inFlight;

    /// <summary>Gets the requests received, in order.</summary>
    public ConcurrentQueue<HttpRequestMessage> Requests { get; } = [];

    /// <summary>Gets or sets the <c>X-RateLimit-Remaining</c> value sent on every response, if any.</summary>
    public int? RateLimitRemaining { get; set; }

    /// <summary>Gets or sets how long each response takes, to expose overlapping requests.</summary>
    public TimeSpan Latency { get; set; }

    /// <summary>Gets the highest number of requests seen in flight at once.</summary>
    public int MaxConcurrentRequests { get; private set; }

    /// <summary>Serves a fixture from the Fixtures folder for one URL, optionally with a <c>Link</c> header and an <c>ETag</c>.</summary>
    /// <param name="url">The absolute request URL.</param>
    /// <param name="fixture">The fixture file name.</param>
    /// <param name="link">The <c>Link</c> header value, if any.</param>
    /// <param name="etag">The <c>ETag</c>; a request sending it back in <c>If-None-Match</c> gets <c>304 Not Modified</c>.</param>
    public void Serve(string url, string fixture, string? link = null, string? etag = null) => _responses[new Uri(url)] = (fixture, link, etag);

    /// <summary>Answers the next request for one URL with the given response, before falling back to the served fixture.</summary>
    /// <param name="url">The absolute request URL.</param>
    /// <param name="response">Creates the one-off response.</param>
    public void ServeOnce(string url, Func<HttpResponseMessage> response) =>
        _oneOffResponses.GetOrAdd(new Uri(url), _ => new ConcurrentQueue<Func<HttpResponseMessage>>()).Enqueue(response);

    /// <summary>Answers one URL with a recorded GitHub error response, replacing any fixture served for it.</summary>
    /// <param name="url">The absolute request URL.</param>
    /// <param name="status">The HTTP status.</param>
    /// <param name="fixture">The error body's fixture file name, under Fixtures\errors.</param>
    /// <param name="headers">Extra response headers, e.g. <c>X-Accepted-GitHub-Permissions</c> or the rate-limit headers.</param>
    public void ServeError(string url, HttpStatusCode status, string fixture, params (string Name, string Value)[] headers) =>
        _errors[new Uri(url)] = (status, fixture, headers);

    /// <summary>Serves empty results for both secret scanning calls (default and generic types) of one OrgRootName repo.</summary>
    /// <param name="repo">The repo name.</param>
    public void ServeNoSecretScanningAlerts(string repo)
    {
        var alerts = $"https://api.github.com/repos/OrgRootName/{repo}/secret-scanning/alerts?state=open&hide_secret=true";
        Serve($"{alerts}&per_page=100", "secret-scanning-alerts.none.json");
        Serve(
            $"{alerts}&secret_type=ec_private_key,generic_private_key,http_basic_authentication_header,http_bearer_authentication_header,mongodb_connection_string,mysql_connection_url,openssh_private_key,pgp_private_key,postgres_connection_string,rsa_private_key,password&per_page=100",
            "secret-scanning-alerts.none.json");
    }

    /// <summary>Serves empty results for both closed code scanning calls (fixed and dismissed) of one OrgRootName repo.</summary>
    /// <param name="repo">The repo name.</param>
    public void ServeNoClosedCodeScanningAlerts(string repo)
    {
        foreach (var state in new[] { "fixed", "dismissed" })
        {
            Serve($"https://api.github.com/repos/OrgRootName/{repo}/code-scanning/alerts?state={state}&sort=updated&direction=desc&per_page=100", "code-scanning-alerts.none.json");
        }
    }

    /// <inheritdoc />
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Enqueue(request);
        var inFlight = Interlocked.Increment(ref _inFlight);
        MaxConcurrentRequests = Math.Max(MaxConcurrentRequests, inFlight);
        try
        {
            if (Latency > TimeSpan.Zero)
            {
                await Task.Delay(Latency, cancellationToken);
            }

            var message = await RespondAsync(request, cancellationToken);
            message.RequestMessage = request;
            if (RateLimitRemaining is { } remaining)
            {
                message.Headers.TryAddWithoutValidation("X-RateLimit-Remaining", remaining.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }

            return message;
        }
        finally
        {
            Interlocked.Decrement(ref _inFlight);
        }
    }

    private async Task<HttpResponseMessage> RespondAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (_oneOffResponses.TryGetValue(request.RequestUri!, out var queue) && queue.TryDequeue(out var oneOff))
        {
            return oneOff();
        }

        if (_errors.TryGetValue(request.RequestUri!, out var error))
        {
            var body = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Fixtures", "errors", error.Fixture), cancellationToken);
            var errorMessage = new HttpResponseMessage(error.Status)
            {
                Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json"),
            };
            foreach (var (name, value) in error.Headers)
            {
                errorMessage.Headers.TryAddWithoutValidation(name, value);
            }

            return errorMessage;
        }

        if (!_responses.TryGetValue(request.RequestUri!, out var response))
        {
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        }

        if (response.ETag is not null && request.Headers.IfNoneMatch.Any(e => e.Tag == response.ETag))
        {
            return new HttpResponseMessage(HttpStatusCode.NotModified);
        }

        var json = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Fixtures", response.Fixture), cancellationToken);
        var message = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json"),
        };
        if (response.Link is not null)
        {
            message.Headers.TryAddWithoutValidation("Link", response.Link);
        }

        if (response.ETag is not null)
        {
            message.Headers.TryAddWithoutValidation("ETag", response.ETag);
        }

        return message;
    }
}
