# .NET GitHub client options

Type: research
Status: resolved
Part of: [GitHub Informer map](../map.md)

## Question

Which NuGet package(s) should a .NET 10 app use to call the GitHub API for this dashboard?

Compare at least: **Octokit** (REST), **Octokit.GraphQL**, GitHub's newer generated SDK (**GitHub.Octokit.SDK** / Kiota-based, if it exists and is maintained), and plain **HttpClient** with typed models.

For each: maintenance status and latest release; .NET 10 compatibility; coverage of the security endpoints (Dependabot, code scanning, secret scanning alerts) and pull requests; GitHub App authentication support (JWT + installation token, e.g. via `GitHubJwt` or similar); pagination and rate-limit handling; testability (can it be faked behind an interface).

End with a recommendation and its trade-offs. Cite primary sources (NuGet, GitHub repos, release notes).

## Answer

Full findings: `research/dotnet-github-client-options.md` on branch `research/dotnet-github-client` (commit `af453c3`; throwaway branch, never merged).

**Recommendation: plain `HttpClient` with a small typed GitHub client in the shared core.** No package covers all four Alert Families correctly:

| | Octokit 14.0.0 | Octokit.GraphQL 0.4.0-beta | GitHub.Octokit.SDK 0.0.31 | HttpClient |
|---|---|---|---|---|
| Status | Dormant since 2025-01 | Beta, 2024-04 | Alpha, stale since 2024-12 | n/a |
| Dependabot / Malware | ✗ / ✗ | ✓ / likely (unverified) | ✓ / ✗ (no `classification`) | ✓ / ✓ |
| Code / Secret scanning | ✗ / ✗ | impossible (not in schema) | ✓ / ✓ | ✓ / ✓ |
| Pull requests | ✓ | ✓ | ✓ | ✓ |
| GitHub App auth | DIY JWT | DIY | built in | ~50 LOC |
| Testability | interfaces | weak | concrete classes | best |

- **Trade-off:** we own ~200–400 lines (DTOs, pagination, token cache, back-off) and track API changes ourselves. GitHub's REST versioning guarantees at least 24 months of support per API version, which keeps this cheap. In return the client is fully fakeable behind our own interface and works with either a GitHub App or a PAT.
- **Runner-up:** Octokit with raw `IApiConnection` calls for the alert endpoints; its pagination on those endpoints is unverified.
- **Unverified:** nothing was compiled against .NET 10.
