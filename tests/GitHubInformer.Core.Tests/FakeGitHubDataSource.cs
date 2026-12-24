using GitHubInformer.Core;

namespace GitHubInformer.Core.Tests;

/// <summary>
/// In-memory GitHub data source: each Watched Repo returns whatever signals the test set for it.
/// </summary>
internal sealed class FakeGitHubDataSource : IGitHubDataSource
{
    private static readonly DateTimeOffset _openedAt = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);

    private readonly Dictionary<string, RepoSignals> _signals = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Exception> _failures = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, IReadOnlyList<Activity>> _activity = new(StringComparer.OrdinalIgnoreCase);

    /// <inheritdoc />
    public int? RateLimitRemaining { get; set; }

    /// <summary>Gets the retention start the last Activity fetch was asked for.</summary>
    public DateTimeOffset? LastActivitySince { get; private set; }

    /// <summary>Gets the stored Activity the last Activity fetch was given.</summary>
    public IReadOnlyList<Activity> LastActivityKnown { get; private set; } = [];

    /// <summary>Sets the closed items the given Watched Repo returns as Activity.</summary>
    /// <param name="repo">The Watched Repo name.</param>
    /// <param name="activity">The Activity.</param>
    public void SetActivity(string repo, params Activity[] activity) => _activity[repo] = activity;

    /// <summary>Sets the Open PRs the given Watched Repo returns, by PR number.</summary>
    /// <param name="repo">The Watched Repo name.</param>
    /// <param name="numbers">The open pull request numbers.</param>
    public void SetOpenPrs(string repo, params int[] numbers)
    {
        var openPrs = numbers
            .Select(n => new OpenPr(
                n,
                $"PR {n}",
                new Uri($"https://github.com/OrgRootName/{repo}/pull/{n}"),
                _openedAt))
            .ToList();
        _signals[repo] = SignalsOf(repo) with { OpenPrs = openPrs };
        _failures.Remove(repo);
    }

    /// <summary>Sets the Open PRs the given Watched Repo returns, each with the account that opened it.</summary>
    /// <param name="repo">The Watched Repo name.</param>
    /// <param name="prs">The pull requests, as (number, author login, whether the author is a bot).</param>
    public void SetOpenPrsBy(string repo, params (int Number, string Author, bool IsBot)[] prs)
    {
        var openPrs = prs
            .Select(p => new OpenPr(p.Number, $"PR {p.Number}", new Uri($"https://github.com/OrgRootName/{repo}/pull/{p.Number}"), _openedAt)
            {
                Author = p.Author,
                AuthorIsBot = p.IsBot,
            })
            .ToList();
        _signals[repo] = SignalsOf(repo) with { OpenPrs = openPrs };
        _failures.Remove(repo);
    }

    /// <summary>Sets the open Dependabot Alerts the given Watched Repo returns.</summary>
    /// <param name="repo">The Watched Repo name.</param>
    /// <param name="alerts">The alerts, as (number, Severity).</param>
    public void SetDependabotAlerts(string repo, params (int Number, Severity Severity)[] alerts)
    {
        var dependabotAlerts = alerts
            .Select(a => new DependabotAlert(a.Number, $"Advisory {a.Number}", a.Severity, AlertUrl(repo, a.Number), _openedAt))
            .ToList();
        _signals[repo] = SignalsOf(repo) with { DependabotAlerts = dependabotAlerts };
    }

    /// <summary>Sets the open Malware Alerts the given Watched Repo returns, by alert number.</summary>
    /// <param name="repo">The Watched Repo name.</param>
    /// <param name="numbers">The alert numbers.</param>
    public void SetMalwareAlerts(string repo, params int[] numbers)
    {
        var malwareAlerts = numbers
            .Select(n => new MalwareAlert(n, $"Malware {n}", AlertUrl(repo, n), _openedAt))
            .ToList();
        _signals[repo] = SignalsOf(repo) with { MalwareAlerts = malwareAlerts };
    }

    /// <summary>Sets the open Code Quality Alerts the given Watched Repo returns.</summary>
    /// <param name="repo">The Watched Repo name.</param>
    /// <param name="alerts">The alerts, as (number, level).</param>
    public void SetCodeQualityAlerts(string repo, params (int Number, CodeQualityLevel Level)[] alerts)
    {
        var codeQualityAlerts = alerts
            .Select(a => new CodeQualityAlert(a.Number, $"Rule {a.Number}", a.Level, new Uri($"https://github.com/OrgRootName/{repo}/security/code-scanning/{a.Number}"), _openedAt))
            .ToList();
        _signals[repo] = SignalsOf(repo) with { CodeQualityAlerts = codeQualityAlerts };
    }

    /// <summary>Sets the open Secret Scanning Alerts the given Watched Repo returns, by alert number.</summary>
    /// <param name="repo">The Watched Repo name.</param>
    /// <param name="numbers">The alert numbers.</param>
    public void SetSecretScanningAlerts(string repo, params int[] numbers)
    {
        var secretScanningAlerts = numbers
            .Select(n => new SecretScanningAlert(n, $"Secret type {n}", new Uri($"https://github.com/OrgRootName/{repo}/security/secret-scanning/{n}"), _openedAt))
            .ToList();
        _signals[repo] = SignalsOf(repo) with { SecretScanningAlerts = secretScanningAlerts };
    }

    /// <summary>Makes GitHub report the given Alert Families as not enabled on the Watched Repo.</summary>
    /// <param name="repo">The Watched Repo name.</param>
    /// <param name="families">The <see cref="CountFamily"/> names; none means every family is enabled.</param>
    public void SetNotEnabled(string repo, params string[] families) =>
        _signals[repo] = SignalsOf(repo) with { NotEnabledFamilies = families };

    /// <summary>Makes the given Watched Repo fail, as GitHub being unreachable would.</summary>
    /// <param name="repo">The Watched Repo name.</param>
    public void SetFailure(string repo) => SetFailure(repo, new HttpRequestException($"{repo} is unreachable."));

    /// <summary>Makes the given Watched Repo fail with the given exception, as the GitHub adapter would throw it.</summary>
    /// <param name="repo">The Watched Repo name.</param>
    /// <param name="exception">The exception, e.g. a timeout's <see cref="TaskCanceledException"/>.</param>
    public void SetFailure(string repo, Exception exception) => _failures[repo] = exception;

    /// <inheritdoc />
    public Task<RepoSignals> FetchSignalsAsync(WatchedRepo repo, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(repo);
        return _failures.TryGetValue(repo.Name, out var exception)
            ? Task.FromException<RepoSignals>(exception)
            : Task.FromResult(SignalsOf(repo.Name));
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<Activity>> FetchActivityAsync(WatchedRepo repo, ActivityFetch fetch, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(repo);
        ArgumentNullException.ThrowIfNull(fetch);
        LastActivitySince = fetch.Since;
        LastActivityKnown = fetch.Known;
        return Task.FromResult(_activity.GetValueOrDefault(repo.Name) ?? []);
    }

    private static Uri AlertUrl(string repo, int number) => new($"https://github.com/OrgRootName/{repo}/security/dependabot/{number}");

    private RepoSignals SignalsOf(string repo) => _signals.TryGetValue(repo, out var signals) ? signals : new RepoSignals([]);
}
