namespace GitHubInformer.Core;

/// <summary>
/// The latest failed Harvest of one Watched Repo, kept until the repo next succeeds.
/// </summary>
/// <param name="FailedAt">When the failing Harvest ran.</param>
/// <param name="Error">What failed, e.g. a missing permission, a repo the PAT can't see, a timeout or rate-limit exhaustion.</param>
public sealed record RepoFailure(DateTimeOffset FailedAt, string Error);
