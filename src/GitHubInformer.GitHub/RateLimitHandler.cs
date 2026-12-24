using System.Globalization;
using System.Net;
using Microsoft.Extensions.Logging;

namespace GitHubInformer.GitHub;

/// <summary>
/// Runs GitHub requests one at a time and backs off when GitHub signals a rate limit:
/// waits for <c>Retry-After</c>, else until <c>X-RateLimit-Reset</c> when the budget is spent, else one minute doubling per retry,
/// and waits for the reset before the next request when the last response left no budget.
/// See https://docs.github.com/en/rest/using-the-rest-api/rate-limits-for-the-rest-api.
/// </summary>
public sealed partial class RateLimitHandler : DelegatingHandler
{
    /// <summary>How many times a rate-limited request is retried before its response is returned as a failure.</summary>
    public const int MaxRetries = 3;

    /// <summary>
    /// How long one attempt may take. Applied here, per attempt, because the waits between attempts can outlast
    /// <see cref="HttpClient.Timeout"/>, which the Collector therefore turns off.
    /// </summary>
    public static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(100);

    private static readonly TimeSpan _firstSecondaryBackOff = TimeSpan.FromMinutes(1);

    private readonly TimeProvider _clock;
    private readonly ILogger<RateLimitHandler> _logger;
    private readonly SemaphoreSlim _oneAtATime = new(1, 1);
    private DateTimeOffset? _budgetResetsAt;

    /// <summary>Initializes a new instance of the <see cref="RateLimitHandler"/> class.</summary>
    /// <param name="clock">The clock the back-off waits on.</param>
    /// <param name="logger">The logger.</param>
    public RateLimitHandler(TimeProvider clock, ILogger<RateLimitHandler> logger)
    {
        _clock = clock;
        _logger = logger;
    }

    /// <inheritdoc />
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        await _oneAtATime.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            for (var attempt = 0; ; attempt++)
            {
                await WaitForBudgetAsync(cancellationToken).ConfigureAwait(false);
                var response = await SendWithTimeoutAsync(request, cancellationToken).ConfigureAwait(false);
                if (ExhaustedBudgetResetsAt(response) is { } resetsAt)
                {
                    _budgetResetsAt = resetsAt;
                }

                if (attempt == MaxRetries || await BackOffAsync(response, attempt, cancellationToken).ConfigureAwait(false) is not { } wait)
                {
                    return response;
                }

                LogBackingOff(_logger, request.RequestUri, (int)response.StatusCode, wait, attempt + 1, MaxRetries);
                response.Dispose();
                _budgetResetsAt = null;
                await Task.Delay(wait, _clock, cancellationToken).ConfigureAwait(false);
            }
        }
        finally
        {
            _oneAtATime.Release();
        }
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _oneAtATime.Dispose();
        }

        base.Dispose(disposing);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "GitHub rate limit hit on {Url} ({StatusCode}); waiting {Wait} before retry {Retry} of {MaxRetries}.")]
    private static partial void LogBackingOff(ILogger logger, Uri? url, int statusCode, TimeSpan wait, int retry, int maxRetries);

    [LoggerMessage(Level = LogLevel.Warning, Message = "GitHub rate limit budget spent; waiting {Wait} for it to reset.")]
    private static partial void LogWaitingForReset(ILogger logger, TimeSpan wait);

    private static int? Remaining(HttpResponseMessage response) =>
        response.Headers.TryGetValues("X-RateLimit-Remaining", out var values)
        && int.TryParse(values.FirstOrDefault(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var remaining)
            ? remaining
            : null;

    private static DateTimeOffset? ExhaustedBudgetResetsAt(HttpResponseMessage response) =>
        Remaining(response) == 0
        && response.Headers.TryGetValues("X-RateLimit-Reset", out var values)
        && long.TryParse(values.FirstOrDefault(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var epochSeconds)
            ? DateTimeOffset.FromUnixTimeSeconds(epochSeconds)
            : null;

    private async Task<HttpResponseMessage> SendWithTimeoutAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(RequestTimeout);
        try
        {
            return await base.SendAsync(request, timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException($"GitHub did not answer {request.RequestUri} within {RequestTimeout}.", ex);
        }
    }

    private async Task<TimeSpan?> BackOffAsync(HttpResponseMessage response, int attempt, CancellationToken cancellationToken)
    {
        if (response.StatusCode is not (HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests))
        {
            return null;
        }

        if (response.Headers.RetryAfter is { } retryAfter)
        {
            return retryAfter.Delta ?? Until(retryAfter.Date ?? _clock.GetUtcNow());
        }

        if (ExhaustedBudgetResetsAt(response) is { } resetsAt)
        {
            return Until(resetsAt);
        }

        var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        var isSecondaryLimit = response.StatusCode == HttpStatusCode.TooManyRequests
            || body.Contains("rate limit", StringComparison.OrdinalIgnoreCase);
        return isSecondaryLimit ? _firstSecondaryBackOff * Math.Pow(2, attempt) : null;
    }

    private async Task WaitForBudgetAsync(CancellationToken cancellationToken)
    {
        if (_budgetResetsAt is not { } resetsAt)
        {
            return;
        }

        _budgetResetsAt = null;
        var wait = Until(resetsAt);
        if (wait > TimeSpan.Zero)
        {
            LogWaitingForReset(_logger, wait);
            await Task.Delay(wait, _clock, cancellationToken).ConfigureAwait(false);
        }
    }

    private TimeSpan Until(DateTimeOffset moment)
    {
        var wait = moment - _clock.GetUtcNow();
        return wait > TimeSpan.Zero ? wait : TimeSpan.Zero;
    }
}
