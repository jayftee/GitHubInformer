using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using GitHubInformer.Core;

namespace GitHubInformer.GitHub;

/// <summary>
/// The GitHub data source over the REST API: one paged request per signal per Watched Repo, authenticated with the PAT.
/// </summary>
public sealed partial class GitHubDataSource : IGitHubDataSource
{
    /// <summary>The REST API version every request pins.</summary>
    public const string ApiVersion = "2022-11-28";

    private const string UserAgent = "GitHubInformer-Collector";

    private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
    };

    /// <summary>
    /// The generic secret types, which the secret scanning API returns only when named in <c>secret_type</c>.
    /// From "Supported generic patterns" and "Supported AI-detected patterns" at
    /// https://docs.github.com/en/code-security/secret-scanning/introduction/supported-secret-scanning-patterns (checked 2026-12-19).
    /// </summary>
    private static readonly string[] _genericSecretTypes =
    [
        "ec_private_key",
        "generic_private_key",
        "http_basic_authentication_header",
        "http_bearer_authentication_header",
        "mongodb_connection_string",
        "mysql_connection_url",
        "openssh_private_key",
        "pgp_private_key",
        "postgres_connection_string",
        "rsa_private_key",
        "password",
    ];

    private readonly HttpClient _httpClient;
    private readonly GitHubConnection _connection;

    /// <summary>Initializes a new instance of the <see cref="GitHubDataSource"/> class.</summary>
    /// <param name="httpClient">The client that sends the requests.</param>
    /// <param name="connection">The API base, organization and PAT.</param>
    public GitHubDataSource(HttpClient httpClient, GitHubConnection connection)
    {
        _httpClient = httpClient;
        _connection = connection;
    }

    /// <inheritdoc />
    public int? RateLimitRemaining { get; private set; }

    /// <inheritdoc />
    public async Task<RepoSignals> FetchSignalsAsync(WatchedRepo repo, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(repo);
        var notEnabled = new List<string>();
        var pulls = await GetAllPagesAsync<PullRequestItem>(RepoUrl(repo, "pulls?state=open&per_page=100"), cancellationToken).ConfigureAwait(false) ?? [];
        var openPrs = pulls
            .Select(p => new OpenPr(p.Number, p.Title, p.HtmlUrl, p.CreatedAt)
            {
                Author = p.User?.Login,
                AuthorIsBot = string.Equals(p.User?.Type, "Bot", StringComparison.OrdinalIgnoreCase),
            })
            .ToList();

        var dependabot = await GetAllPagesAsync<DependabotAlertItem>(
            RepoUrl(repo, "dependabot/alerts?state=open&classification=general,malware&per_page=100"),
            cancellationToken,
            e => e.IsDependabotDisabled()).ConfigureAwait(false);
        if (dependabot is null)
        {
            notEnabled.AddRange([CountFamily.Dependabot, CountFamily.Malware]);
        }

        var codeScanning = await GetAllPagesAsync<CodeScanningAlertItem>(
            RepoUrl(repo, "code-scanning/alerts?state=open&per_page=100"),
            cancellationToken,
            e => e.IsCodeScanningNotEnabled()).ConfigureAwait(false);
        if (codeScanning is null)
        {
            notEnabled.Add(CountFamily.CodeQuality);
        }

        var defaultSecrets = await GetAllPagesAsync<SecretScanningAlertItem>(
            RepoUrl(repo, "secret-scanning/alerts?state=open&hide_secret=true&per_page=100"),
            cancellationToken,
            e => e.IsSecretScanningDisabled()).ConfigureAwait(false);
        List<SecretScanningAlertItem>? genericSecrets = null;
        if (defaultSecrets is null)
        {
            notEnabled.Add(CountFamily.SecretScanning);
        }
        else
        {
            genericSecrets = await GetAllPagesAsync<SecretScanningAlertItem>(
                RepoUrl(repo, $"secret-scanning/alerts?state=open&hide_secret=true&secret_type={string.Join(',', _genericSecretTypes)}&per_page=100"),
                cancellationToken).ConfigureAwait(false);
        }

        dependabot ??= [];
        var malware = dependabot.Where(IsMalware).ToList();

        return new RepoSignals(openPrs)
        {
            NotEnabledFamilies = notEnabled,
            DependabotAlerts = dependabot
                .Where(a => !IsMalware(a))
                .Select(a => new DependabotAlert(a.Number, a.SecurityAdvisory.Summary, ToSeverity(a.SecurityAdvisory.Severity), a.HtmlUrl, a.CreatedAt))
                .ToList(),
            MalwareAlerts = malware.Select(a => new MalwareAlert(a.Number, a.SecurityAdvisory.Summary, a.HtmlUrl, a.CreatedAt)).ToList(),
            CodeQualityAlerts = (codeScanning ?? [])
                .Select(a => new CodeQualityAlert(a.Number, a.Rule.Description ?? a.Rule.Id ?? string.Empty, ToCodeQualityLevel(a.Rule), a.HtmlUrl, a.CreatedAt))
                .ToList(),
            SecretScanningAlerts = (defaultSecrets ?? [])
                .Concat(genericSecrets ?? [])
                .DistinctBy(a => a.Number)
                .Select(a => new SecretScanningAlert(a.Number, a.SecretTypeDisplayName, a.HtmlUrl, a.CreatedAt))
                .ToList(),
        };
    }

    // A security severity, when present, wins over the rule severity. A rule rated "none" or not at all counts as Note.
    private static CodeQualityLevel ToCodeQualityLevel(CodeScanningRule rule) =>
        (rule.SecuritySeverityLevel ?? rule.Severity ?? "none").ToUpperInvariant() switch
        {
            "CRITICAL" => CodeQualityLevel.Critical,
            "HIGH" => CodeQualityLevel.High,
            "MEDIUM" => CodeQualityLevel.Medium,
            "LOW" => CodeQualityLevel.Low,
            "ERROR" => CodeQualityLevel.Error,
            "WARNING" => CodeQualityLevel.Warning,
            "NOTE" or "NONE" => CodeQualityLevel.Note,
            var level => throw new InvalidDataException($"Unknown code scanning severity '{level}'."),
        };

    private static bool IsMalware(DependabotAlertItem alert) =>
        string.Equals(alert.SecurityAdvisory.Classification, "malware", StringComparison.OrdinalIgnoreCase);

    private static Severity ToSeverity(string severity) => severity.ToUpperInvariant() switch
    {
        "CRITICAL" => Severity.Critical,
        "HIGH" => Severity.High,
        "MEDIUM" => Severity.Medium,
        "LOW" => Severity.Low,
        _ => throw new InvalidDataException($"Unknown advisory severity '{severity}'."),
    };

    private void RecordRateLimitRemaining(HttpResponseMessage response)
    {
        if (response.Headers.TryGetValues("X-RateLimit-Remaining", out var values)
            && int.TryParse(values.FirstOrDefault(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var remaining))
        {
            RateLimitRemaining = remaining;
        }
    }

    private Uri RepoUrl(WatchedRepo repo, string pathAndQuery) => new(
        _connection.ApiBaseUrl,
        $"repos/{Uri.EscapeDataString(_connection.Organization)}/{Uri.EscapeDataString(repo.Name)}/{pathAndQuery}");

    /// <summary>Reads every page of a list, following <c>Link: rel="next"</c>.</summary>
    /// <typeparam name="T">The item type.</typeparam>
    /// <param name="firstPage">The first page's URL.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <param name="isNotEnabled">Tells whether an error response means the family is Not enabled, rather than a failure.</param>
    /// <param name="isTooOld">For a list sorted newest-updated first: the first item it matches, and every item after it, is left out and paging stops.</param>
    /// <returns>The items, or <see langword="null"/> when the family is Not enabled.</returns>
    private async Task<List<T>?> GetAllPagesAsync<T>(Uri firstPage, CancellationToken cancellationToken, Func<GitHubErrorResponse, bool>? isNotEnabled = null, Func<T, bool>? isTooOld = null)
    {
        var items = new List<T>();
        Uri? page = firstPage;
        while (page is not null)
        {
            using var response = await SendAsync(page, cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                var error = await GitHubErrorResponse.ReadAsync(response, cancellationToken).ConfigureAwait(false);
                return isNotEnabled?.Invoke(error) == true ? null : throw error.ToException();
            }

            var pageItems = await response.Content.ReadFromJsonAsync<List<T>>(_json, cancellationToken).ConfigureAwait(false) ?? [];
            var tooOld = isTooOld is null ? -1 : pageItems.FindIndex(i => isTooOld(i));
            if (tooOld >= 0)
            {
                items.AddRange(pageItems.Take(tooOld));
                break;
            }

            items.AddRange(pageItems);
            page = LinkHeader.NextPage(response);
        }

        return items;
    }

    private async Task<T> GetAsync<T>(Uri url, CancellationToken cancellationToken)
    {
        using var response = await SendAsync(url, cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            throw (await GitHubErrorResponse.ReadAsync(response, cancellationToken).ConfigureAwait(false)).ToException();
        }

        return await response.Content.ReadFromJsonAsync<T>(_json, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidDataException($"GitHub returned an empty body for {url}.");
    }

    private async Task<HttpResponseMessage> SendAsync(Uri url, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _connection.Token);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        request.Headers.Add("X-GitHub-Api-Version", ApiVersion);
        request.Headers.UserAgent.Add(new ProductInfoHeaderValue(UserAgent, null));

        var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
        RecordRateLimitRemaining(response);
        return response;
    }
}
