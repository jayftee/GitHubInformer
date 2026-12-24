using System.Diagnostics.CodeAnalysis;

namespace GitHubInformer.GitHub;

/// <summary>A GitHub account as list items give it (a pull request's <c>user</c>, a secret's <c>resolved_by</c>), trimmed to the fields used.</summary>
/// <param name="Login">The account's login, e.g. <c>dependabot[bot]</c>.</param>
/// <param name="Type">The account type: <c>User</c>, <c>Bot</c> or <c>Organization</c>.</param>
[SuppressMessage("Performance", "CA1812", Justification = "System.Text.Json creates it.")]
internal sealed record GitHubAccount(string Login, string Type);
