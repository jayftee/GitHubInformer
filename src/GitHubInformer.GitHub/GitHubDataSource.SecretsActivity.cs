using GitHubInformer.Core;

namespace GitHubInformer.GitHub;

/// <summary>Secrets Activity: resolved Secret Scanning Alerts.</summary>
public sealed partial class GitHubDataSource
{
    // Revoked: Remediated. Every other resolution (false_positive, wont_fix, used_in_tests, pattern_deleted, pattern_edited):
    // Dismissed, with the resolution as reason. Default and generic secret types are two lists, as for open alerts.
    private async Task<IEnumerable<Activity>> FetchResolvedSecretsAsync(WatchedRepo repo, ActivityFetch fetch, CancellationToken cancellationToken)
    {
        if (!fetch.Current.IsEnabled(CountFamily.SecretScanning))
        {
            return [];
        }

        var defaultSecrets = await GetResolvedSecretsAsync(repo, string.Empty, fetch.Since, cancellationToken).ConfigureAwait(false);
        var genericSecrets = await GetResolvedSecretsAsync(repo, $"&secret_type={string.Join(',', _genericSecretTypes)}", fetch.Since, cancellationToken).ConfigureAwait(false);
        return defaultSecrets
            .Concat(genericSecrets)
            .DistinctBy(a => a.Number)
            .Select(a =>
            {
                var revoked = a.Resolution == "revoked";
                return new Activity(
                    repo,
                    Signal.Secrets,
                    a.Number,
                    revoked ? ActivityOutcome.Remediated : ActivityOutcome.Dismissed,
                    a.ResolvedAt ?? a.UpdatedAt,
                    a.SecretTypeDisplayName,
                    a.HtmlUrl,
                    a.CreatedAt)
                {
                    Actor = a.ResolvedBy?.Login,
                    Reason = revoked ? null : a.Resolution,
                    Comment = a.ResolutionComment,
                };
            })
            .ToList();
    }

    private async Task<List<SecretScanningAlertItem>> GetResolvedSecretsAsync(WatchedRepo repo, string secretTypes, DateTimeOffset since, CancellationToken cancellationToken) =>
        await GetAllPagesAsync<SecretScanningAlertItem>(
            RepoUrl(repo, $"secret-scanning/alerts?state=resolved&hide_secret=true{secretTypes}&sort=updated&direction=desc&per_page=100"),
            cancellationToken,
            e => e.IsSecretScanningDisabled(),
            a => a.UpdatedAt < since).ConfigureAwait(false) ?? [];
}
