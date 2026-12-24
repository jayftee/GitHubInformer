# GitHub service identity

Type: grilling
Status: resolved
Part of: [GitHub Informer map](../map.md)
Blocked by: 01, 10, 11

## Question

Which single identity does the app use to call GitHub: a **GitHub App** installed on the organization (scoped to the Watched Repos), or a **fine-grained PAT** owned by a service/user account?

Weigh: the permissions each needs for every signal (from [GitHub API coverage, permissions & rate budget per signal](./01-github-api-coverage.md)); org-admin approval required for each; rate limits; token expiry and rotation burden; auditability; what happens when the owning person leaves.

_Narrowed by [Data freshness](./06-data-freshness.md)_: only the **Collector** Windows Service calls GitHub, so only it holds this identity's credential. Web and Cli never do.

## Answer

Resolved by grilling with the user. Evidence: [GitHub API coverage, permissions & rate budget per signal](./01-github-api-coverage.md), [GitHub authentication under 2FA/SSO and org token policies](./10-github-auth-policies.md), [Prove API access to one Watched Repo](./11-prove-api-access.md).

- **Shared settings** (`githubinformer.shared.json`):
  - `GitHub:OrganizationUrl`: `https://github.com/OrgRootName`. All Watched Repos live in this single org.
  - `GitHub:WatchedRepos`: repo names within that org.
  - `GitHub:AuthMode`: `Pat` (**default**) or `App`.
  - The REST API base is **derived** from the organization URL (`github.com` → `https://api.github.com`); no separate setting.
- **Target identity**: an **org-owned GitHub App**, installed on the Watched Repos only, with read-only repository permissions: Dependabot alerts, Code scanning alerts, Secret scanning alerts, Pull requests, Metadata. Chosen because it survives staff departures, needs no MFA renewal, is exempt from Conditional Access IP checks, and has its own 15,000/h budget. Needs org-owner action; the questions are in the auth research.
- **Interim identity (default)**: a **fine-grained PAT owned by the user**, with the same five permissions, covering every Watched Repo.
  - Known risks, accepted as interim: it stops if the owner's account is suspended; it expires (≤ 366 days) and needs an MFA sign-in to renew; it shares the owner's 5,000/h budget.
  - Switching to the App is a **config change only**, recorded as a deployment milestone in the spec.
- **Adapter**: the GitHub adapter supports both modes. `App` mode mints a JWT from the private key, exchanges it for an installation token, and refreshes before the 1-hour expiry.
- **Credential storage** (graduated from Not yet specified): `appsettings.Secrets.json` next to the Collector, never committed, readable only by the Collector's service account.
  - `Pat` mode: the token.
  - `App` mode: App ID, installation ID, and the **path** to the `.pem` private key, which is restricted to the same account.
  - Web and Cli never read it.
- **Keeping access in sync**: adding a Watched Repo also means adding it to the PAT's repositories or the App installation. A mismatch shows as **No data yet** with the GitHub error. The spec's "adding a Watched Repo" runbook covers both steps. No automatic discovery.

_Amended (2026-12-19, user decision)_: the org owners will not approve a GitHub App.

- **The fine-grained PAT is the permanent identity**, owned by the **user's own EMU account**.
- **GitHub App mode is dropped**: no `GitHub:AuthMode` setting, no JWT / installation-token code. The App moves to the map's Out of scope.
- `appsettings.Secrets.json` holds only the token.
- The adapter still sits behind Core's GitHub data-source interface (per [Solution structure](./03-solution-structure.md)), but no App-specific seam is built.
- **Risks accepted explicitly by the user**:
  - Harvesting stops if the owner's account is suspended or deprovisioned.
  - The PAT expires (≤ 366 days) and renewal needs the owner's MFA sign-in (see the *rotating the PAT* runbook).
  - The 5,000/h budget is shared with the owner's other GitHub usage.
- **Detection**: a failing PAT surfaces as failed Harvests. Per-repo stale markers, the stale-Harvest warning, `/health/ready` returning 503, and Collector error logs all flag it, so an expired token is visible within `StaleWarningAfterMinutes`.
