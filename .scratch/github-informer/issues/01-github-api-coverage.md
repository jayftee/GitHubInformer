# GitHub API coverage, permissions & rate budget per signal

Type: research
Status: resolved
Part of: [GitHub Informer map](../map.md)

## Question

For each signal on the dashboard, which GitHub API (REST and/or GraphQL) provides it, and at what cost for ~25 Watched Repos in one organization?

- **Dependabot Alert**: endpoint(s), severity field, open-state filtering; repo-level vs org-level endpoint (can an org-level call be filtered to a repo list?).
- **Malware Alert**: does GitHub expose malware advisories separately from vulnerability alerts (e.g. advisory `type`/classification), and how do you filter them?
- **Code Scanning Alert**: endpoint(s), severity mapping (`security_severity_level` vs rule `severity`) onto Critical/High/Medium/Low.
- **Secret Scanning Alert**: endpoint(s), open-state filtering.
- **Bot PR / Human PR**: listing open PRs and reliably telling bot authors apart (`user.type == "Bot"`, `[bot]` suffix, Renovate, etc.).

For each: required permission/scope for a **GitHub App** and for a **fine-grained PAT**; pagination; whether GraphQL can batch it across repos.

Then the **rate budget**: estimated calls per full refresh of 25 repos, against REST (5,000/h PAT, App installation limits) and GraphQL point limits. Is a fully live dashboard feasible, and what refresh interval is safe? Note any secondary-rate-limit or ETag/conditional-request savings.

Cite primary sources (docs.github.com).

## Answer

Full findings: `research/github-api-coverage.md` on branch `research/github-api-coverage` (commit `3a2e3b9`; throwaway branch, never merged).

- **All signals come from per-repo REST endpoints**, each called with `state=open&per_page=100`: `/dependabot/alerts`, `/code-scanning/alerts`, `/secret-scanning/alerts`, `/pulls`. The org-level alert endpoints can't be filtered to a repo list. GraphQL covers only Dependabot and PRs, so REST is the common path.
- **Malware Alert**: a Dependabot alert whose advisory `classification` is `malware`. Query with `classification=general,malware` and split client-side. Malware alerting covers npm only and must be enabled at org level.
- **Code Scanning Severity**: `rule.security_severity_level` maps to Critical/High/Medium/Low. Quality-only alerts carry only `rule.severity` (error/warning/note), so how to show them is an open product decision.
- **Secret Scanning**: a plain call returns only "default" alerts and misses "generic" ones (private keys, AI-detected passwords), so both types must be requested explicitly. Use `hide_secret=true`.
- **Bot PR**: author `user.type == "Bot"`, plus a configurable list of bot logins for bots running as ordinary user accounts (e.g. self-hosted Renovate).
- **Permissions**: GitHub App and fine-grained PAT need the same four read-only permissions: Dependabot alerts, Code scanning alerts, Secret scanning alerts, Pull requests.
  - A PAT is limited to what its owner can see. For secret scanning the owner must be repo admin, security manager, or hold a custom role.
  - An App can be installed on exactly the Watched Repos.
- **Rate budget**: ~100 calls per full refresh (4 × 25 repos), 125–150 with paging.
  - GitHub App: 15,000 REST requests/h if the org is on GitHub Enterprise Cloud (unconfirmed).
  - PAT: 5,000/h, shared with everything else its owner does.
  - Conditional requests answered `304` are free.
- **Live?** Querying GitHub per page view fits the budget but costs ~100 calls of latency per view. Recommended: one background refresh into an in-memory cache, default every 5 minutes, configurable 1–15 minutes (App) or at least 3 minutes (PAT).
