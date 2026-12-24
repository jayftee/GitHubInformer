using GitHubInformer.Core;

namespace GitHubInformer.GitHub;

/// <summary>
/// The closed code scanning alerts of a Watched Repo, as Code Quality Activity.
/// </summary>
public sealed partial class GitHubDataSource
{
    private static Activity ToCodeQualityActivity(WatchedRepo repo, CodeScanningAlertItem alert, ActivityOutcome outcome) =>
        new(
            repo,
            Signal.CodeQuality,
            alert.Number,
            outcome,
            (outcome == ActivityOutcome.Remediated ? alert.FixedAt : alert.DismissedAt) ?? alert.UpdatedAt,
            alert.Rule.Description ?? alert.Rule.Id ?? string.Empty,
            alert.HtmlUrl,
            alert.CreatedAt)
        {
            Level = ToCodeQualityLevel(alert.Rule).ToString(),
            Actor = alert.DismissedBy?.Login,
            Reason = alert.DismissedReason,
            Comment = alert.DismissedComment,
        };

    // Fixed alerts are Remediated; dismissed ones carry who, why and the comment. GitHub's docs list state=closed but don't
    // say it covers both fixed and dismissed, so each state has its own request (checked 2026-12-23).
    private async Task<IEnumerable<Activity>> FetchClosedCodeScanningAlertsAsync(WatchedRepo repo, ActivityFetch fetch, CancellationToken cancellationToken)
    {
        if (!fetch.Current.IsEnabled(CountFamily.CodeQuality))
        {
            return [];
        }

        var activity = new List<Activity>();
        foreach (var (state, outcome) in new[] { ("fixed", ActivityOutcome.Remediated), ("dismissed", ActivityOutcome.Dismissed) })
        {
            var alerts = await GetAllPagesAsync<CodeScanningAlertItem>(
                RepoUrl(repo, $"code-scanning/alerts?state={state}&sort=updated&direction=desc&per_page=100"),
                cancellationToken,
                e => e.IsCodeScanningNotEnabled(),
                a => a.UpdatedAt < fetch.Since).ConfigureAwait(false) ?? [];
            activity.AddRange(alerts.Select(a => ToCodeQualityActivity(repo, a, outcome)));
        }

        return activity;
    }
}
