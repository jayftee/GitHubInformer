using System.Globalization;
using System.Net;
using System.Text.Json;

namespace GitHubInformer.GitHub;

/// <summary>
/// Reads a GitHub error response and decides whether it means "this feature is not enabled on the repo" (Not enabled)
/// or a failed request (missing permission, repo not found, rate-limit exhaustion, anything else).
/// </summary>
/// <remarks>
/// GitHub documents the status codes but not every message text, so "not enabled" matches status plus a message fragment, case-insensitively.
/// Responses observed on 2026-12-19 across the 38 Watched Repos (read-only calls with <c>gh api</c>) are marked "observed":
/// <list type="bullet">
/// <item>Dependabot: <c>403</c> "Dependabot alerts are disabled for this repository." (text seen in https://github.com/cli/cli/issues/14962;
/// unverified here: Dependabot answered <c>200</c> on all 38 Watched Repos).</item>
/// <item>Code scanning: <c>403</c> mentioning "Advanced Security" or "Code Security" (documented as the response when GitHub Advanced Security
/// is not enabled; wording from docs.github.com troubleshooting "Advanced Security must be enabled"); <c>404</c> "no analysis found"
/// (observed: code scanning never set up, e.g. repo21, repo24); or <c>404</c> "no default branch found"
/// (observed: repo12).</item>
/// <item>Secret scanning: any <c>404</c> (observed: message exactly "Not Found" on repo7, repo17, repo31 and
/// repo33; documented as "Secret scanning is disabled for the repository, or the repository was not found"). A repo
/// that is missing or invisible to the PAT already fails the earlier pull-request and Dependabot calls, so here a 404 means disabled.</item>
/// </list>
/// Rate-limit responses are checked first and always fail the repo.
/// </remarks>
internal sealed class GitHubErrorResponse
{
    private GitHubErrorResponse(HttpResponseMessage response, string message)
    {
        Response = response;
        Message = message;
    }

    /// <summary>Gets the failed response.</summary>
    public HttpResponseMessage Response { get; }

    /// <summary>Gets the body's <c>message</c>, or the reason phrase when the body has none.</summary>
    public string Message { get; }

    /// <summary>Gets a value indicating whether the primary or secondary rate limit is exhausted.</summary>
    public bool IsRateLimited =>
        Response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests
        && (Header("x-ratelimit-remaining") == "0" || MessageContains("rate limit"));

    /// <summary>Reads the error response.</summary>
    /// <param name="response">The non-success response.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The error.</returns>
    public static async Task<GitHubErrorResponse> ReadAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        string? message = null;
        try
        {
            using var json = JsonDocument.Parse(body);
            if (json.RootElement.ValueKind == JsonValueKind.Object && json.RootElement.TryGetProperty("message", out var property))
            {
                message = property.GetString();
            }
        }
        catch (JsonException)
        {
            // Not a GitHub JSON error body (e.g. a proxy's HTML page): fall back to the reason phrase.
        }

        return new GitHubErrorResponse(response, message ?? response.ReasonPhrase ?? string.Empty);
    }

    /// <summary>Whether Dependabot reports its alerts as disabled on the repo (unverified: never observed on the Watched Repos).</summary>
    /// <returns><see langword="true"/> for Not enabled.</returns>
    public bool IsDependabotDisabled() =>
        !IsRateLimited && Response.StatusCode == HttpStatusCode.Forbidden && MessageContains("Dependabot alerts are disabled");

    /// <summary>Whether code scanning reports itself as not enabled (no Advanced Security / Code Security) or not set up (no analysis, no default branch).</summary>
    /// <returns><see langword="true"/> for Not enabled.</returns>
    public bool IsCodeScanningNotEnabled() =>
        !IsRateLimited
        && ((Response.StatusCode == HttpStatusCode.Forbidden && (MessageContains("Advanced Security") || MessageContains("Code Security")))
            || (Response.StatusCode == HttpStatusCode.NotFound && (MessageContains("no analysis found") || MessageContains("no default branch found"))));

    /// <summary>Whether secret scanning answers as disabled on the repo: any 404 (see the remarks).</summary>
    /// <returns><see langword="true"/> for Not enabled.</returns>
    public bool IsSecretScanningDisabled() =>
        !IsRateLimited && Response.StatusCode == HttpStatusCode.NotFound;

    /// <summary>Describes the failure for the repo's recorded error: request, status, GitHub's message, and the permission or reset time when known.</summary>
    /// <returns>The exception failing the repo's Harvest.</returns>
    public HttpRequestException ToException()
    {
        var request = Response.RequestMessage?.RequestUri?.PathAndQuery ?? "request";
        var status = $"{(int)Response.StatusCode} {Response.StatusCode}";
        var detail = IsRateLimited
            ? $"GitHub rate limit exhausted{ResetDetail()}: {Message}"
            : $"{Message}{PermissionDetail()}";
        return new HttpRequestException($"GET {request} returned {status}. {detail}", null, Response.StatusCode);
    }

    private string PermissionDetail() =>
        Response.StatusCode == HttpStatusCode.Forbidden && Header("X-Accepted-GitHub-Permissions") is { Length: > 0 } permissions
            ? $" (the PAT needs {permissions})"
            : string.Empty;

    private string ResetDetail()
    {
        if (Header("retry-after") is { } retryAfter)
        {
            return $", retry after {retryAfter} s";
        }

        return long.TryParse(Header("x-ratelimit-reset"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var reset)
            ? $", resets at {DateTimeOffset.FromUnixTimeSeconds(reset).ToString("u", CultureInfo.InvariantCulture)}"
            : string.Empty;
    }

    private bool MessageContains(string fragment) => Message.Contains(fragment, StringComparison.OrdinalIgnoreCase);

    private string? Header(string name) =>
        Response.Headers.TryGetValues(name, out var values) ? string.Join(", ", values) : null;
}
