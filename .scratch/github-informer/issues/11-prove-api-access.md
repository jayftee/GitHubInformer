# Prove API access to one Watched Repo

Type: task
Status: resolved
Part of: [GitHub Informer map](../map.md)
Blocked by: 10

## Question

Can a non-interactive credential actually read every signal for one real Watched Repo in this organization?

Checklist (HITL: the human creates the credential, since it needs their MFA sign-in):

1. Following the findings of [GitHub authentication under 2FA/SSO and org token policies](./10-github-auth-policies.md), create the most readily available credential, probably a fine-grained PAT. Make it read-only and scoped to one Watched Repo, with the four permissions from [GitHub API coverage, permissions & rate budget per signal](./01-github-api-coverage.md). Note any approval or SSO-authorization step it required.
2. From the intended server (or a machine on the same network, to surface any proxy issues), call for that repo:
   - `/dependabot/alerts`
   - `/code-scanning/alerts`
   - `/secret-scanning/alerts?hide_secret=true`
   - `/pulls`
3. Record the HTTP status per endpoint, any approval or SSO-authorization steps, any proxy or TLS issues, and the `X-RateLimit-Limit` header value. Never record the token itself.
4. Revoke the test credential if it is not the one going forward.

Resolved when the outcome per endpoint is recorded.

## Comments

**Pre-check (2026-12-19)**: run from the user's workstation with the user's interactive `gh` session token (OAuth, scopes `repo`, `read:org`), not the target credential.

| Repo | Dependabot | Code Quality | Secret scanning | Open PRs |
|---|---|---|---|---|
| OrgRootName/repo1 | 200 · 0 | 200 · 0 | 200 · 0 | 200 · 0 |
| OrgRootName/repo13 | 200 · 0 | 200 · 0 | 200 · 0 | 200 · 1 |
| OrgRootName/repo35 | 200 · 4 | 200 · 1 | 200 · 0 | 200 · 0 |

- Account matches the EMU `_<shortcode>` pattern. No proxy or IP-restriction failures from the workstation. User-token rate limit 5,000/h.
- **Field shapes confirmed**: Dependabot advisories carry `classification` (all `general`, npm). Code scanning returns `security_severity_level`. A CodeQL security finding carries **both** `rule.severity=warning` and `security_severity_level=high`; under the Code Quality rule it counts as High.
- Code scanning is set up on all three repos (no "not enabled" error).
- The generic-secret call with guessed `secret_type` names returned 0 with no error. The exact generic type names must come from GitHub's supported-patterns list in the spec.

**Asset**: [prove-api-access.ps1](../assets/prove-api-access.ps1). Prompts for the token hidden, never prints or stores it, and reports status, item count, `X-RateLimit-Limit` and `X-GitHub-SSO` per endpoint. Verified on Windows PowerShell 5.1 and PowerShell 7 with a valid and an invalid token.

Remaining: run it on the server with a fine-grained PAT (user, HITL).

**Run with a fine-grained PAT (2026-12-19)**: the user ran [prove-api-access.ps1](../assets/prove-api-access.ps1) on the workstation `V-VD-PD-0-4001`.

- First run: Code Quality returned `403` with `X-Accepted-GitHub-Permissions: security_events=read`. The token had Secret scanning alerts but **not Code scanning alerts**. Corrected by editing the token.
- Final run:

| Endpoint | Status | Items | X-RateLimit-Limit |
|---|---|---|---|
| Dependabot | 200 | 4 | 5000 |
| Code Quality | 200 | 1 | 5000 |
| Secret scanning | 200 | 0 | 5000 |
| Open PRs | 200 | 0 | 5000 |

## Answer

**Yes. A non-interactive fine-grained PAT reads every signal** for a private Watched Repo in OrgRootName.

- **No owner approval delay** for a fine-grained PAT on OrgRootName: the token worked immediately.
- **No SSO authorization step**, and no `X-GitHub-SSO` challenge.
- **No network block** from the workstation.
- **PAT rate limit is 5,000/h**, as researched.
- **Required repository permissions** (all Read-only): Dependabot alerts, **Code scanning alerts** (API name `security_events`), Secret scanning alerts, Pull requests, plus Metadata (automatic). A missing Code scanning alerts permission shows as `403` with `X-Accepted-GitHub-Permissions: security_events=read`.
- **Not proven**:
  - Calls from the **server** itself; moved to deployment (map: Not yet specified).
  - A GitHub App, which needs the org owners.
  - Exact generic secret-type names (for the spec).
- The test token (`githubinformer-access-check`, 7-day expiry) is to be revoked by the user.
