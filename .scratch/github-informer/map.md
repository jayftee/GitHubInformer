# GitHub Informer: security & PR dashboard for Watched Repos

Label: wayfinder:map

## Destination

A handoff-ready spec at `.scratch/github-informer/spec.md`, with every architectural decision locked (data source, freshness, solution layout, auth, hosting, email digest), ready for `/to-tickets` to slice into build tickets.

**Reached (2026-12-19)**: [spec.md](./spec.md) written from all 13 resolved tickets; status `ready-for-agent`. Next: `/to-tickets` on the spec.

## Notes

- Domain language lives in [GLOSSARY.md](../../GLOSSARY.md); every session reads it first and uses its terms (Watched Repo, Alert Family, Severity, Code Quality Alert, Open PR, Harvest, Daily Count, Authorized User).
- For grilling tickets, call the Skill tool for "grilling" and "domain-modeling".
- Fixed constraints from charting:
  - C# solution targeting **.NET 10**, hosted in **IIS**.
  - Access: **Windows Integrated auth**, limited to members of a Windows group named in the application settings file (Authorized User).
  - Watched Repos come from an explicit **config list** (no GitHub-team discovery).
  - Signals: see [Signal classification edge cases](issues/09-signal-classification-edge-cases.md). Dependabot vulnerability and Malware Alerts by Severity (Critical/High/Medium/Low); Code Quality Alerts (Severity, or Error/Warning/Note); Secret Scanning Alerts as one count; a single Open PR count.
  - The dashboard shows counts, and clicking a count lists the underlying items, each linking to GitHub. The repo filter can select one, several, or all Watched Repos.
  - Freshness: see [Data freshness](issues/06-data-freshness.md). A Collector Windows Service harvests on a configurable interval (≥ 5 min) into SQLite with Dapper; readers show the last-harvested time.
  - **Email digest** on a schedule (not on demand).
  - Fetch/aggregate logic lives in a **shared core** reused by the Collector, the dashboard and the email digest.
  - Use NuGet packages that wrap the GitHub API where they help.
- GitHub calls are made by **one service identity** (not per user), held only by the Collector.
 **Logo**: the app's own banner, [GitHub-Informer-banner-high-res.png](assets/GitHub-Informer-banner-high-res.png), replaces the reference app's shield and wordmark.
  - `wwwroot/css/app.css`: pill buttons and fields, fixed button blue `#6b9fc9`, Acumin Pro font, Montserrat wordmark.
  - Light/dark theme via `wwwroot/js/theme.js`: `data-theme` + `data-bs-theme`, defaults to `prefers-color-scheme`, persists in `localStorage`, sun/moon toggle in the header.
  - Shell in `Pages/Shared/_Layout.cshtml`: fixed header (logo, wordmark, theme toggle, signed-in user), breadcrumb, scrolling main, footer (version and links).

## Decisions so far

<!-- one line per closed ticket: [title](link): gist -->

- [GitHub API coverage, permissions & rate budget per signal](issues/01-github-api-coverage.md): per-repo REST for all signals (~100–150 calls per refresh of 25 repos); App and PAT need the same 4 read permissions; a background refresh into an in-memory cache every ~5 min fits easily.
- [.NET GitHub client options](issues/02-dotnet-github-client-options.md): no NuGet package covers all Alert Families (Malware needs `classification`), so use plain `HttpClient` + our own small typed client behind an interface in the core.
- [GitHub authentication under 2FA/SSO and org token policies](issues/10-github-auth-policies.md): EMU suspected; tokens never hit MFA; the app-pool AD account plays no GitHub role; a GitHub App survives every likely policy except "no new Apps", so it is the default candidate, pending answers from the owners.
- [Solution structure](issues/03-solution-structure.md): `GitHubInformer.slnx` with Core (domain + Snapshot + GitHub interface), GitHub (HttpClient adapter), Web (IIS), Cli (`digest send`, `snapshot`), plus Collector and Data (added by Data freshness), wired via Generic Host DI; shared `githubinformer.shared.json`; xUnit v3 tests for Core and the adapter.
- [Email digest](issues/04-email-digest.md): Task Scheduler runs `Cli digest send` (weekdays 07:00); one HTML+text Digest of counts for all Watched Repos, read from the database, with day-over-day deltas and the last-harvested time, linking into the filtered dashboard, always sent; MailKit via the `xmail.gov.ab.ca` relay (port configurable, no auth today); sender from shared settings.
- [Data freshness](issues/06-data-freshness.md): a GitHub Informer Collector Windows Service is the only GitHub caller. It harvests every `HarvestIntervalMinutes` (≥ 5) with ETags into SQLite + Dapper: the latest Snapshot plus one Daily Count row per day, purged after 30 days on success. Web and Cli only read, always show the last-harvested time, and warn when it is stale. No "Refresh now".
- [Web UI framework](issues/07-web-ui-framework.md): Blazor static server rendering (no WebSockets) + vendored Bootstrap/Organization theme + Apache ECharts. An executive landing page shows Critical/High only; tables carry all four Severities. 30-day trends are in scope. Count-table components are reused for the Digest; the page auto-reloads every `AutoReloadIntervalMinutes` for a TV.
- [Signal classification edge cases](issues/09-signal-classification-edge-cases.md): all CodeQL findings form one Code Quality Alert family (landing counts Critical/High/Error); Secret Scanning (default + generic) gets its own headline figure; Malware is always shown with an npm-only note; PRs are one Open PR count (no bot split); "Not enabled" and "No data yet" are never shown as 0 and are excluded from totals, with coverage displayed.
- [Prove API access to one Watched Repo](issues/11-prove-api-access.md): a fine-grained PAT (5 read-only permissions, including Code scanning alerts = `security_events`) read all four signals on a private OrgRootName repo, with no approval delay, SSO step or network block from the workstation. Server-side check deferred to deployment.
- [GitHub service identity](issues/05-github-service-identity.md): a **fine-grained PAT owned by the user's EMU account is the permanent identity** (amended: the org owners won't approve a GitHub App, so App mode is dropped). 5 read-only permissions; risks of account suspension, expiry and a shared rate budget accepted, and detected through stale Harvests and `/health/ready`. One `GitHub:OrganizationUrl` + repo-name list in shared settings; API host derived. Token in an uncommitted `appsettings.Secrets.json` readable only by the Collector's account.
- [Landing page content & executive visuals](issues/12-landing-page-content.md): five KPI tiles (Vulnerability, Malware, Code Quality, Secrets, Open PRs) with day-over-day deltas and sparklines; red alarm state for Malware/Secrets > 0; repo × family heatmap; 30-day Critical+High stacked area; footer with last-harvested time and coverage; `?display=tv` mode. No gauges.
- [Dashboard layout & repo filter](issues/08-dashboard-layout-and-filter.md): prototype verdict **Variant A (Executive grid)**. Heatmap as a colour-intensity HTML table (not ECharts); trend with shaded Malware/Secrets spans; drill-down as a separate `/alerts` page; repo filter as a GET form in the URL; per-theme severity colours. Prototype kept on branch `prototype/dashboard-layout`.
- [Deployment & operations](issues/13-deployment-and-operations.md): one production server (not yet chosen; install root configurable, default `D:\GitHubInformer`) hosting Web, the Collector service and the Cli task, with SQLite on local disk. One domain service account for Collector + Cli; ApplicationPoolIdentity read-only for Web; kiosk account for the TV. Serilog files + Event Log; `/health/ready` reports a stale Harvest. **Amended**: `publish.ps1` publishes locally to `artifacts\`, and the user deploys manually via the *first install* / *update* runbooks; plus the *adding a Watched Repo* and *rotating the PAT* runbooks.

## Not yet specified

_Nothing left in the fog. Every ticket is resolved; the next step is writing the spec._

## Out of scope

- **GitHub App authentication**: the org owners will not approve an App, so the permanent identity is a user-owned fine-grained PAT ([GitHub service identity](issues/05-github-service-identity.md)).
- **Automated deployment / CI pipeline**: the user publishes locally with `publish.ps1` and deploys manually ([Deployment & operations](issues/13-deployment-and-operations.md)).
- **Trend charts** beyond 30 days or beyond what the landing page needs: deferred. 30 days of Daily Counts, day-over-day deltas ([Data freshness](issues/06-data-freshness.md)) and 30-day trend visuals ([Web UI framework](issues/07-web-ui-framework.md)) were brought **into** scope.
- **Per-user GitHub permissions** (each viewer sees what their own GitHub account sees): ruled out in favour of one service identity behind Windows-group access.
- **Building the application**: this map ends at the spec; implementation is handed to `/to-tickets`.
