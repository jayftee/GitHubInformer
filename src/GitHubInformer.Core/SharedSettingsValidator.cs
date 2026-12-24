using Microsoft.Extensions.Options;

namespace GitHubInformer.Core;

/// <summary>
/// Validates the shared settings at start-up so a bad interval, an empty Watched Repo list or a malformed organization URL fails fast.
/// </summary>
public sealed class SharedSettingsValidator : IValidateOptions<SharedSettings>
{
    /// <inheritdoc />
    public ValidateOptionsResult Validate(string? name, SharedSettings options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var failures = new List<string>();

        var url = options.GitHub.OrganizationUrl;
        if (url is null
            || !url.IsAbsoluteUri
            || url.Scheme != Uri.UriSchemeHttps
            || !string.Equals(url.Host, "github.com", StringComparison.OrdinalIgnoreCase)
            || options.GitHub.Organization.Length == 0
            || options.GitHub.Organization.Contains('/', StringComparison.Ordinal))
        {
            failures.Add("GitHub:OrganizationUrl must be a github.com organization URL, e.g. https://github.com/OrgRootName.");
        }

        if (options.GitHub.WatchedRepos.Count == 0)
        {
            failures.Add("GitHub:WatchedRepos must list at least one Watched Repo.");
        }
        else if (options.GitHub.WatchedRepos.Any(string.IsNullOrWhiteSpace))
        {
            failures.Add("GitHub:WatchedRepos must not contain blank names.");
        }

        failures.AddRange(options.GitHub.PrAuthors.ValidationFailures());

        if (options.HarvestIntervalMinutes < SharedSettings.MinimumHarvestIntervalMinutes)
        {
            failures.Add($"HarvestIntervalMinutes must be at least {SharedSettings.MinimumHarvestIntervalMinutes}; it is {options.HarvestIntervalMinutes}.");
        }

        if (options.StaleWarningAfterMinutes < 1)
        {
            failures.Add("StaleWarningAfterMinutes must be at least 1.");
        }

        if (options.HistoryRetentionDays < SharedSettings.MinimumHistoryRetentionDays)
        {
            failures.Add($"HistoryRetentionDays must be at least {SharedSettings.MinimumHistoryRetentionDays}; it is {options.HistoryRetentionDays}.");
        }

        if (string.IsNullOrWhiteSpace(options.DatabasePath))
        {
            failures.Add("DatabasePath must name the SQLite database file.");
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
