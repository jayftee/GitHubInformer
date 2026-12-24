namespace GitHubInformer.Core;

/// <summary>
/// A GitHub repository in the configured organization that the team is responsible for.
/// </summary>
/// <param name="Name">The repository name within the organization, e.g. <c>repo13</c>.</param>
public sealed record WatchedRepo(string Name);
