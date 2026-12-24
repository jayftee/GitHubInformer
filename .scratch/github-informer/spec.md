# Spec: GitHub Informer

Status: ready-for-agent
Map: [GitHub Informer: security & PR dashboard for Watched Repos](./map.md)
Vocabulary: [GLOSSARY.md](../../GLOSSARY.md). Capitalised terms (Watched Repo, Alert Family, Severity, Harvest, Snapshot, Daily Count, Digest, …) are used exactly as defined there.

Every decision below was settled on the map; the linked ticket holds its full reasoning. When this spec and a ticket disagree, the ticket's latest amendment wins. Report the conflict rather than guessing.

## Problem Statement

The team is responsible for 38 of the OrgRootName organization's 360+ GitHub repositories (every non-archived repo whose name contains `repo1`). Security and quality signals for those repositories are spread across GitHub:

- Dependabot vulnerability and malware alerts
- CodeQL code scanning findings
- Secret scanning alerts
- A steady stream of pull requests, many opened by automation

GitHub's organization-level security overview can't be narrowed to a hand-picked set of this size. Opening each repository one by one doesn't give an overview either. Nobody can see at a glance:

- how much Critical and High exposure the team carries;
- where it sits;
- whether it is getting better or worse.

Executives have no single place to look, and nothing tells the team daily what changed.

## Solution

GitHub Informer is an internal application hosted on the team's IIS server. It has three parts that share one core:

- **The Collector**: a Windows Service that **Harvests** the current state of every Watched Repo from the GitHub REST API on a configurable interval (minimum 5 minutes). It stores the latest **Snapshot** and one **Daily Count** row per repo per day, for 31 days (amended by the [Activity page spec](../activity-page/spec.md): This month needs up to 31), in a local SQLite database. It is the only component that talks to GitHub.
- **The dashboard**: a Blazor web app (static server rendering) behind Windows Integrated authentication, restricted to members of a configured Windows group. Its landing page is an executive view:
  - five KPI tiles (Malware, Secrets, Vulnerability, Code Quality, Open PRs: the heatmap's column order), each with a day-over-day delta and a 30-day sparkline, in its family colour;
  - a repo × family heatmap;
  - a 30-day trend, one line per KPI tile.

  Any figure drills down to tables of every level and to the individual items on GitHub. A repo filter narrows everything to one, several, or all Watched Repos, and the selection lives in the URL. A TV mode keeps a wall display current.
- **The Cli**: a console host. `digest send` emails the **Digest**, a short plain-text email carrying the Activity Export for a period and/or the Open Items Export, through the internal SMTP relay; Windows Task Scheduler runs it, once per wanted period. `snapshot` prints the stored Snapshot.

The dashboard and the Digest always show when the data was last harvested, and warn when it is stale.

## User Stories

### Overview at a glance

1. As an executive, I want one landing page that shows the team's open Critical and High exposure across all Watched Repos, so that I understand our security posture in seconds.
2. As an executive, I want five headline figures (Malware, Secrets, Vulnerability, Code Quality, Open PRs), so that I see every kind of signal without reading tables.
3. As an executive, I want each headline figure to show its change since yesterday, so that I know whether things are improving.
4. As an executive, I want a worsening alert figure shown with a red ▲ and an improving one with a green ▼, so that direction is obvious without reading numbers.
5. As an executive, I want the Open PRs delta shown in neutral grey, so that more PRs isn't mistaken for bad news.
6. As an executive, I want a small 30-day sparkline in every tile, so that I see each figure's direction over the month.
7. As an executive, I want each tile's big number to count every Level of its Signal (Vulnerability: Critical + High + Medium + Low; Code Quality: all seven Levels; Open PRs: all four PR Groups) with every Level listed below it (e.g. "Critical 0 · High 12 · Medium 3 · Low 1"), so that the big number is the complete tally. (Amended 2026-12-20, issue 44; amended 2026-12-21, issue 45: users found a partial big number misleading.)
8. As an executive, I want the Code Quality tile to count findings rated Critical, High or Error, with a breakdown line, so that serious code issues are visible without the noise of warnings and notes.
9. As an executive, I want Code Quality kept visually separate from dependency vulnerabilities and malware, so that I can tell "our code" problems from "our dependencies" problems.
10. ~~As an executive, I want the Malware and Secrets tiles to turn fully red with a pulsing border whenever their count is above zero, so that an act-today signal is impossible to miss, even on a TV across the room.~~ Removed 2026-12-24: the red hid the tile's family colour, which links it to its trend line.
11. ~~As a user who prefers reduced motion, I want the alarm state to use a static outline instead of pulsing, so that the page respects my accessibility settings.~~ Removed with story 10.
12. As an executive, I want a heatmap of Watched Repos against every Signal and Level (Malware, Secrets, Vulnerability ×4, Code Quality ×7, Open PRs ×4), every column coloured, and its rows sorted by every column in display order (each descending, then by repo name), so that I see which repositories carry the exposure. (Amended 2026-12-21, issue 45.)
13. As an executive, I want a 30-day stacked-area trend of Critical and High (Vulnerability plus Code Quality), with shaded, labelled bands on days when Malware or Secrets were present, so that I can tell whether exposure is growing or shrinking and when incidents happened.
14. As an executive, I want gauges avoided, so that I'm never shown a "full" dial for a quantity that has no meaningful maximum.

### Filtering and drill-down

15. As a team member, I want to filter every figure, the heatmap and the trend to one, several, or all Watched Repos, so that I can focus on the repos I own.
16. As a team member, I want the repo selection kept in the page URL, so that I can bookmark or share a filtered view.
17. As a team member, I want to click a tile and land on a table of that Alert Family, so that I can see the detail behind the number.
18. As a team member, I want to click a heatmap cell and land on the table filtered to that repo and level, so that I go straight to the problem.
19. As a team member, I want the drill-down table to show every level (all four Severities, plus Error/Warning/Note for Code Quality) per Watched Repo with a total, so that nothing below the executive threshold is hidden.
20. As a team member, I want family tabs and a breadcrumb back to the overview on the drill-down page, so that I can move between families without losing my filter.
21. As a team member, I want the item list to link every alert and PR to its page on GitHub, so that I can act on it immediately.
22. As a team member, I want each repo row to show its own last-harvested time, so that I know how current that repo's numbers are.

### Freshness, coverage and trust in the numbers

23. As a viewer, I want the last-harvested date and time always visible, so that I know how fresh the data is.
24. As a viewer, I want an amber "data may be out of date" warning when the last Harvest is older than the configured threshold, so that I don't trust stale numbers.
25. As a viewer, I want a repo whose latest Harvest failed to keep its last good data, marked stale with its own timestamp, so that one failing repo doesn't blank the dashboard.
26. As a viewer, I want an Alert Family that isn't enabled on a repo shown as "—" with an explanation and never as 0, so that "not scanned" is never mistaken for "clean".
27. As a viewer, I want Not enabled repos and families excluded from totals, so that the totals mean what they say.
28. As a viewer, I want coverage shown, for example "Code Quality enabled on 21/25 repos", so that I know how much of the estate is actually scanned.
29. As a viewer, I want a Watched Repo that has never been harvested successfully shown as "No data yet" with its latest error, and excluded from totals, so that configuration mistakes are visible.
30. As a viewer, I want the Malware figure to carry a fixed note that malware detection covers npm dependencies only, so that I read a zero correctly.
31. As a viewer, I want Secret Scanning to count both provider tokens and generic secrets (private keys, passwords), so that the most dangerous leaks are included.
32. As a viewer, I want open PRs split by PR Group (Dependabot, AI Garage, Other automation, Human), every group counted in the tile's total, so that I see how much automated remediation is pending. (Amended 2026-12-20, issue 44: was "every open PR counted regardless of who opened it"; amended 2026-12-21, issue 45: the total counts every group.)

### Look, feel and access

33. As an Authorized User, I want to sign in silently with my Windows account, so that I never manage another password.
34. As a team lead, I want access limited to members of one Windows group named in the settings, so that only the right people see security data.
35. As a user, I want the dashboard to look like the team's other Organization apps (Organization tokens, fonts, Bootstrap styling, header and footer shell), carrying the GitHub Informer banner as its logo, so that it feels like part of the same family and is instantly recognizable.
36. As a user, I want a light/dark toggle that follows my system preference by default and remembers my choice, so that the dashboard is comfortable to read.
37. As a user, I want severity colours and charts to stay legible in both themes, so that dark mode doesn't hide the important colours.
38. As a TV display, I want a `display=tv` mode that hides header controls and enlarges text, so that the dashboard is readable from across a room.
39. As a TV display, I want the page to reload itself every configurable number of minutes, so that a wall screen always shows recent data without anyone touching it.
40. As a kiosk operator, I want the TV signed in with a dedicated kiosk account in the authorized group, so that the wall display needs no personal credentials.

### Collection and history

41. As the team, I want the Collector to Harvest on a configurable interval of at least 5 minutes, so that the data is never more than a few minutes old.
42. As the team, I want the Collector to fetch the current state plus the recent closed items, bounded by the retention period (amended by the [Activity page spec](../activity-page/spec.md), which records closed items as Activity), and never query GitHub for older history, so that we don't overload GitHub.
43. As the team, I want the Collector to use conditional requests (ETags), so that unchanged data costs no rate limit.
44. As the team, I want one Daily Count row per Watched Repo per day, overwritten by each Harvest, so that every past day is frozen at its last successful Harvest and day-over-day deltas are exact.
45. As the team, I want Daily Counts older than the retention period (31 days; amended by the Activity page spec) purged only after a successful Harvest, so that a failing Collector never destroys history.
46. As the team, I want one GitHub credential held only by the Collector, so that the dashboard and the Cli never see a GitHub secret.
47. As an operator, I want adding a Watched Repo to be a settings change plus granting the PAT access to it, so that onboarding a repo takes minutes.

### Digest

> Amended by the [Activity page spec](../activity-page/spec.md) (user stories 18–20, 2026-12-23): the Digest now carries the exports chosen per run, with a short plain-text body. Stories 49, 50 and 53 (count table, per-count links, HTML) no longer apply; 48 becomes one scheduled task per wanted period.

48. As a recipient, I want a Digest email every weekday morning, so that I start the day knowing our posture without opening the dashboard.
49. As a recipient, I want the Digest to show a totals row and one row per Watched Repo with counts per Alert Family and level, and day-over-day deltas, so that I see what changed overnight.
50. As a recipient, I want every count in the Digest to link to the matching filtered dashboard view, so that one click takes me to the detail.
51. As a recipient, I want the Digest sent even when everything is zero, so that silence never hides a broken job.
52. As a recipient, I want the Digest to show the last-harvested time, warn when the data is stale, and flag No data yet repos, so that I know whether to trust it.
53. As a recipient using any mail client, I want an HTML Digest with a plain-text alternative, so that it reads well everywhere.
54. As an operator, I want the Digest sent through the internal SMTP relay without credentials, with the port configurable, so that it works with our existing mail setup.
55. As an operator, I want the sender address and Reply-To configured once in the shared settings, so that the Digest comes from a recognizable address.
56. As an operator, I want a `snapshot` command that prints the stored Snapshot as a table or JSON, so that I can check the data on the server without a browser.

### Operations

57. As an operator, I want `/health/live` and `/health/ready` endpoints, with ready returning 503 when the last Harvest is stale, so that any monitor can detect a dead Collector or an expired PAT.
58. As an operator, I want rolling daily log files for each host, kept 30 days, plus Collector start/stop/fatal events in the Windows Event Log, so that I can diagnose problems with standard tools.
59. As an operator, I want a publish script that builds all three hosts into a local artifacts folder, so that a manual deployment always starts from a clean, consistent build.
60. As an operator, I want first-install, update, add-a-Watched-Repo and rotate-the-PAT runbooks, so that I can operate the system safely without the original developer.
61. As an operator, I want updates never to overwrite settings, data, logs or the secrets file, so that a redeploy can't lose configuration or history.

## Implementation Decisions

### Solution layout and dependencies ([Solution structure](./issues/03-solution-structure.md), amended by [Data freshness](./issues/06-data-freshness.md) and [Web UI framework](./issues/07-web-ui-framework.md))

- **Solution**: one solution in the modern `.slnx` format at the repo root, targeting **.NET 10**. It inherits the repo's existing analyzer baseline (NetAnalyzers `AllEnabledByDefault`, Microsoft.VisualStudio.Threading.Analyzers, StyleCop) and `.editorconfig`.
- **Modules**:

| Module | Role | References |
|---|---|---|
| **Core** | Domain (Watched Repo, Alert Family, Severity, Code Quality levels, Open PR, Not enabled, No data yet), classification, aggregation into the Snapshot, Daily Count / delta logic, the Harvest workflow. Defines two interfaces: the **GitHub data source** and the **Snapshot store**. No ASP.NET, HTTP or SQL dependencies. | none |
| **GitHub** | `HttpClient` implementation of the GitHub data source: paging, ETags, back-off, PAT auth, error-to-state mapping. | Core |
| **Data** | SQLite + Dapper implementation of the Snapshot store. | Core |
| **Components** | Razor class library of shared count-table components, used by the dashboard. | Core |
| **Exports** | Builds the Open Items and Activity Export workbooks (ClosedXML) for the dashboard's downloads and the Digest's attachments. | Core |
| **Collector** | Worker Service hosted as the "GitHub Informer Collector" Windows Service. The only host that calls GitHub. | Core, GitHub, Data |
| **Web** | Blazor Web App dashboard (static server rendering only). | Core, Data, Components, Exports |
| **Cli** | Console host: `digest send`, `snapshot`. | Core, Data, Exports |

  Where the shared components live was left to the spec by Solution structure; a Razor class library is the chosen form.
- **Wiring**: all hosts use the .NET Generic Host with `Microsoft.Extensions.DependencyInjection`. Hosts are the only composition roots.
- **No NuGet GitHub SDK**: no package covers every Alert Family correctly (Octokit lacks the security endpoints; the generated SDK lacks the malware `classification` filter). The GitHub module is a small hand-written typed client ([.NET GitHub client options](./issues/02-dotnet-github-client-options.md)).

### Configuration

All time settings carry their unit in their name.

- **Shared settings file** (`githubinformer.shared.json`, at a path given in each host's own settings), read by every host:

| Setting | Value |
|---|---|
| `GitHub:OrganizationUrl` | `https://github.com/OrgRootName`. The REST API base is **derived** from it (`github.com` → `https://api.github.com`). |
| `GitHub:WatchedRepos` | Repo names within that organization. |
| `GitHub:PrAuthors` | Bot logins per PR group: `Dependabot` (`dependabot[bot]`, `evergreen-for-dependabot[bot]`) and `AiGarage` (`security-vulnerability-review[bot]`); an empty list falls back to these. Any other bot is Other automation, any person Human. Read by the Collector only. |
| `HarvestIntervalMinutes` | Default 5, minimum 5, no maximum. |
| `HistoryRetentionDays` | Default 31, minimum 31 (amended by the Activity page spec: This month needs up to 31 days; Activity uses the same retention). |
| `StaleWarningAfterMinutes` | Default 15. |
| Database file path | |
| Dashboard base URL | Used for Digest links. |
| Email sender address and optional Reply-To | |

- **Web settings**: the authorized Windows group (empty leaves the dashboard open to anyone, with no sign-in, for development; a startup warning says so); `AutoReloadIntervalMinutes`.
- **Cli settings**: SMTP host (`xmail.gov.ab.ca`), port (default 25), `Smtp:Security` (default `None`: plain connection, amended 2026-12-19 after STARTTLS failed the relay certificate's revocation check on the server; TLS options available), no authentication today, optional credentials supported via the secrets file); Digest recipient list.
- **Collector secrets**: `appsettings.Secrets.json` next to the Collector, never committed, readable only by the service account. It holds only the **PAT** ([GitHub service identity](./issues/05-github-service-identity.md)).
- Settings are validated at start-up (`ValidateOnStart`). An interval below 5 minutes or an empty Watched Repo list fails fast.

### GitHub identity ([GitHub service identity](./issues/05-github-service-identity.md), [Prove API access to one Watched Repo](./issues/11-prove-api-access.md))

- **Credential**: a **fine-grained PAT owned by the team lead's EMU account** is the permanent identity. GitHub App mode is out of scope.
  - Resource owner: OrgRootName.
  - Repository access: the Watched Repos.
  - Read-only permissions: **Dependabot alerts, Code scanning alerts, Secret scanning alerts, Pull requests**, plus Metadata (automatic).
- **Proven**: a fine-grained PAT reads all four signals with no approval delay and no SSO step. A missing Code scanning permission surfaces as `403` with `X-Accepted-GitHub-Permissions: security_events=read`.
- **Accepted risks**:
  - Harvesting stops if the owner's account is suspended.
  - The PAT expires (≤ 366 days) and renewal needs the owner's MFA.
  - The 5,000 requests/h budget is shared with the owner's other usage.
  - All three surface as failed Harvests: stale markers, the stale warning, `/health/ready` 503, and error logs.

### GitHub data source contract ([GitHub API coverage, permissions & rate budget per signal](./issues/01-github-api-coverage.md), [Signal classification edge cases](./issues/09-signal-classification-edge-cases.md))

- **Requests per Watched Repo per Harvest**, all `state=open`, `per_page=100`, paged:

| Signal | Request |
|---|---|
| Dependabot (incl. malware) | `/dependabot/alerts?classification=general,malware`; split client-side on `security_advisory.classification` |
| Code Quality | `/code-scanning/alerts` |
| Secret scanning, default types | `/secret-scanning/alerts?hide_secret=true` |
| Secret scanning, generic types | Second call with `secret_type` set to GitHub's documented **generic** pattern names (private keys, passwords, etc.). Take the exact list from GitHub's supported-patterns documentation at build time; it was not verified here. |
| Open PRs | `/pulls` |

- **Cost**: about 190–230 calls per full Harvest of the 38 Watched Repos for open items (5 calls each, plus paging), plus about 4–5 closed-item requests per repo (Activity, see the Activity page spec) and one `GET pulls/{n}` per newly merged PR, so roughly 380–420 calls per Harvest, ~2,300–2,500/h at the shared settings' 10-minute interval (amended by the Activity page spec; the validated minimum stays 5) against the PAT's 5,000/h shared budget. `304` responses are free, which keeps steady-state cost far lower. If `X-RateLimit-Remaining` trends low, raise `HarvestIntervalMinutes`.
- **Classification rules**:
  - **Dependabot Alert**: `security_advisory.severity` → Critical/High/Medium/Low. **Malware Alert**: advisories with `classification = malware`, counted as one Malware figure.
  - **Code Quality Alert**: if `rule.security_severity_level` is present, it gives the Severity (Critical/High/Medium/Low) and **wins** over `rule.severity`. Otherwise the level is `rule.severity` (Error/Warning/Note). Verified: a CodeQL security finding carries both `rule.severity=warning` and `security_severity_level=high`, and counts as High.
  - **Secret Scanning Alert**: one count; no Severity.
  - **Open PR**: every open pull request, grouped by its author (`user.login`, `user.type` from the same `/pulls` response): a login in `GitHub:PrAuthors:Dependabot` → Dependabot; in `GitHub:PrAuthors:AiGarage` → AI Garage; any other `Bot` → Other automation; otherwise Human. Verified 2026-12-20 on 866 PRs of the Watched Repos: Dependabot is `dependabot[bot]` (and `evergreen-for-dependabot[bot]`, which turns Dependabot on), the AI Garage is `security-vulnerability-review[bot]` (branch `goa-aig-remediation`).
- **Tile totals** (landing page): every Level of the Signal (issue 45, 2026-12-21; until then Vulnerability and Code Quality counted Critical + High, Open PRs Dependabot + AI Garage). The Open PRs sparkline and delta count the PR total, including the single `All` Daily Counts from before PR Groups.
- **Error mapping**:
  - GitHub's documented "feature disabled / not set up" responses for an endpoint → that repo × Alert Family is **Not enabled**.
    - *Review fixes (observed 2026-12-19 on the 38 Watched Repos, read-only):* code scanning `404` "no analysis found" (repo21, repo24) and `404` "no default branch found" (repo12) → Code Quality Not enabled; secret scanning `404` with message exactly "Not Found" (repo7, repo17, repo31, repo33) → Secrets Not enabled, so any secret-scanning `404` counts as Not enabled (a repo the PAT can't see already fails the earlier pull-request and Dependabot calls). Dependabot answered `200` everywhere; its `403` "alerts are disabled" rule is unverified.
  - A missing permission (`403` naming a permission in `X-Accepted-GitHub-Permissions`), a repo the PAT can't see (`404`), timeouts, and rate-limit exhaustion → a **failed** repo Harvest with the error recorded.
  - A repo with no successful Harvest yet is **No data yet**.
- **Rate limits**: requests run sequentially or with low concurrency, honour `Retry-After` / `X-RateLimit-Reset` with back-off, and record `X-RateLimit-Remaining`.

### Harvest, storage and history ([Data freshness](./issues/06-data-freshness.md))

- **Harvest**: every `HarvestIntervalMinutes`, the Collector Harvests every Watched Repo.
- **Per repo**:
  - Success → the repo's part of the latest Snapshot is replaced (counts and items), and its last-harvested time is set.
  - Failure → the repo keeps its last good data, marked **stale**, with its error recorded.
- **Stored state** (the Collector is the **only writer**; Web and Cli only read):
  - The **latest Snapshot**: per Watched Repo per Alert Family per level, a count, plus the items behind it (number, title, level, GitHub URL, opened date), and Not enabled flags.
  - **Harvest records**: time, overall outcome, per-repo outcome, last-harvested time and error.
  - **Daily Counts**: one row per day per Watched Repo per Alert Family per level. Each successful Harvest overwrites **today's** row, so past days stay frozen.
  - **ETags** per repo per request, for conditional requests.
- **Purge**: after a **successful** Harvest, Daily Counts older than `HistoryRetentionDays` are deleted. A failing Collector never purges.
- **Deltas**: "+n since yesterday" = today's Daily Count − yesterday's Daily Count. **Trends**: the last 30 Daily Counts.
- **Stale warning**: readers show "data may be out of date" when the last Harvest is older than `StaleWarningAfterMinutes`.
- **Not provided**: a manual refresh. Concurrent requests from several users would need queueing; the always-visible last-harvested time answers "how fresh is this".

### Dashboard ([Web UI framework](./issues/07-web-ui-framework.md), [Landing page content & executive visuals](./issues/12-landing-page-content.md), [Dashboard layout & repo filter](./issues/08-dashboard-layout-and-filter.md))

- **Framework**: Blazor Web App, **static server rendering only**: no interactive render modes, no WebSockets or circuits. Enhanced navigation is on.
- **Auth**: Negotiate (Windows Integrated). The authorization policy requires membership of the configured group. Health endpoints are the only anonymous routes.
- **Assets**:
  - Bootstrap 5.3.3 and the Organization theme (design tokens, Acumin Pro and Montserrat fonts, the theme-toggle script), copied from the team's visual reference app. Licensing already validated.
  - **Apache ECharts 6.1.0**.
  - All copied into the web root. No npm or bundler step; no JS framework.
- **Theme**: light/dark via `data-theme` + `data-bs-theme`. Defaults to `prefers-color-scheme`, persisted in `localStorage`, toggled from the header. Severity and signal colours are CSS variables defined **per theme** on top of the Organization tokens. Charts re-theme when the toggle flips.
- **Branding**: the application logo is the **GitHub Informer banner** (map asset `GitHub-Informer-banner-high-res.png`, 5607 × 1196, transparent background).
  - It replaces the visual reference app's shield and wordmark in the header. The Organization theme, fonts and palette stay.
  - Web-sized derivatives are produced once from the high-resolution source and committed to the web root:
    - a header-height banner (~40 px tall, plus a 2× version);
    - a square **icon** cropped from the banner's left-hand mark (code windows, ring and bell) for the favicon, the apple-touch icon, and narrow or TV layouts.
  - The banner's orange and teal are **logo-only**. They are never reused for severity, delta or alarm colours, because the orange is close to the High-severity colour.
- **Landing page (Variant A, "Executive grid")**, top to bottom:
  1. Title and repo filter.
  2. **Five KPI tiles**: family-coloured border; big number; delta (red ▲ worse, green ▼ better, grey for Open PRs, "● 0" unchanged); breakdown line; ECharts sparkline. The tile links to its drill-down. (The former full-red pulsing alarm for Malware/Secrets > 0 was removed 2026-12-24: it hid the family colour that links a tile to its trend line.)
  3. **"What is opened" heatmap**: a server-rendered **HTML table**, not an ECharts heatmap, so each column keeps its own colour scale.
     - Columns: every Level of every Signal in display order (Malware, Secrets, Vulnerability critical/high/medium/low, Code quality critical/high/medium/low/error/warning/note, Open PRs Dependabot/AI Garage/other automation/human), two-line headings.
     - Rows: Watched Repos sorted by every column in display order, each descending, then by name.
     - Colours (issue 45): **flat** columns show one colour for any non-zero count: Malware, Secrets, Vulnerability critical, Code quality critical deepest red; Code quality warning and note pale orange; Open PRs AI Garage crimson, Dependabot medium slate blue, other automation sandy brown, human dark sea green. **Scaled** columns (Vulnerability high/medium/low, Code quality high/medium/low/error) run from deepest orange to pale orange, the intensity relative to the column maximum. Every cell links to the filtered drill-down.
     - Not enabled → hatched "—". Stale repos in italics with a marker.
  4. **30-day trend**: ECharts, one plain line (no area) per KPI tile, in tile order: each Signal's daily total, in the
     same family colour as its tile's border and sparkline. One shared y axis; clicking a legend entry hides that line.
     Legend top-left. Family colours: Malware vermillion, Secrets magenta, Vulnerability blue, Code Quality green,
     Open PRs slate.
  5. **Freshness strip**: stale warning, "Enabled in" per family, No data yet repos, stale repos. The last-harvested time (amber when stale, with the server time zone abbreviated) sits next to the page title; the app version is in the footer.
- **Drill-down page** (`/alerts`):
  - Family tabs and a breadcrumb.
  - A counts-by-repo table: every level, Total, per-repo last-harvested time and stale marker. Not enabled / No data yet rows are spelled out.
  - The item list (level, repo, number, title linking to GitHub, opened date).
- **URL scheme** (query string): `repos` (repeated per Watched Repo), `family`, `level`, `display=tv`. Every internal link carries the current filter. The repo filter is a plain GET form, so it works without JavaScript.
- **TV mode** (`display=tv`): hides header controls, enlarges text, follows the current theme.
- **Auto-reload**: a small script reloads the page every `AutoReloadIntervalMinutes`.
- **Enhanced navigation**: chart initialisation re-runs on Blazor's `enhancedload` event, the stored theme is re-applied, and the theme toggle is bound once. All proven in the prototype.
- **Health**:
  - `/health/live`: anonymous; process up.
  - `/health/ready`: anonymous; **503** when the last Harvest is older than `StaleWarningAfterMinutes`.

### Cli and Digest ([Email digest](./issues/04-email-digest.md), amended by the [Activity page spec](../activity-page/spec.md))

- **`digest send [--period <value>] [--open]`**: reads the stored Snapshot and Activity (never calls GitHub) and sends **one** Digest for all Watched Repos.
  - **Attachments, chosen per run**: `--period <value>` (exactly the Period Selector's values: `today`, `yesterday`, `this-week`, `last-week`, `this-month`, `last-30-days`) attaches the Activity Export for that period; `--open` attaches the Open Items Export. They are the same workbooks, with the same file names, as the dashboard's downloads (one builder, in the Exports module). Neither option, an unknown value or an unknown option is a usage error (exit code 2).
  - **Subject**: names what is attached, e.g. `GitHub Informer: activity yesterday (2026-12-22) + open items`; ` · data may be out of date` is appended when the data is stale.
  - **Body**: plain text only: the period with the Activity page's headline numbers (Remediated, Dismissed, PRs merged, New alerts, Net change), the open totals per Signal, each attachment's file name, the last-harvested time with its time zone, a stale warning when applicable, No data yet repos, and links to the Overview and the Activity page (with the period). No HTML, banner or count table.
  - **Always sent**, even when every count is zero.
  - **Transport**: **MailKit** via the relay `xmail.gov.ab.ca`. Sender and Reply-To come from the shared settings; recipients from Cli settings.
- **Schedule**: Windows Task Scheduler owns it, one task per wanted Digest, e.g. daily 07:00 `--period yesterday --open`, Sundays 07:00 `--period last-week`, the 1st of the month 07:00 `--period last-30-days`. The app has no schedule setting.
- **`snapshot`**: prints the stored latest Snapshot as a console table, or JSON (`--json`).

### Deployment and operations ([Deployment & operations](./issues/13-deployment-and-operations.md))

- **Server and topology**:
  - One production server, not yet chosen, plus developer machines.
  - Web, Collector and Cli all on that server; SQLite on a **local disk** (never a share).
  - Install root configurable, default `D:\GitHubInformer`.
- **Layout under the install root**:
  - `app\{Web,Collector,Cli}`
  - `config\` (shared settings)
  - `data\` (database)
  - `logs\{web,collector,cli}`
  - The secrets file next to the Collector.
- **Accounts**:

| Account | Runs | Access |
|---|---|---|
| One dedicated domain service account (gMSA if available) | Collector service and the Cli scheduled task | Reads config and secrets; reads/writes data and logs; sends mail |
| Web's ApplicationPoolIdentity | Web | Read-only on config and data; writes its own logs |
| A dedicated AD kiosk account in the authorized group | TV PC browser | Dashboard only |

- **Server prerequisites**:
  - ASP.NET Core Hosting Bundle 10.x.
  - IIS Windows Authentication on, Anonymous off.
  - App pool "No Managed Code", `AlwaysRunning`, idle timeout 0.
  - Outbound HTTPS to `api.github.com` and SMTP to the relay on port 25.
- **Collector service**: Automatic (Delayed Start); restart after 1 minute on the first and second failure; failure counter reset daily.
- **Logging**: Serilog rolling daily files (compact JSON) per host, retained 30 days. The Collector also writes start/stop/fatal events to the Windows Event Log.
- **Build and release**:
  - A repo `publish.ps1` publishes Web, Collector and Cli (Release, framework-dependent, `win-x64`) into a git-ignored local `artifacts` folder.
  - Deployment is **manual**, by runbook. No deploy script and no CI until the repo has a remote.

## Testing Decisions

- **What a good test is here**: it exercises **external behaviour through a seam** and asserts on observable outcomes (counts, states, deltas, rendered request URLs, emitted results), never on private methods or internal call sequences. Tests read like the user stories.
- **Seam 1: one Harvest end-to-end** (primary).
  - Set-up: a Harvest runs through Core with a **fake GitHub data source** (in-memory alerts and PRs per Watched Repo, scriptable to return Not enabled or failures) writing into a **real SQLite Snapshot store in a temporary file**.
  - Assertions are made through the read side. Covers:
    - classification and headline thresholds, including security severity winning over `rule.severity`;
    - totals that exclude Not enabled and No data yet;
    - coverage;
    - per-repo failure keeping last good data as stale;
    - Daily Count overwrite-today semantics and day-over-day deltas across a date change (inject the clock via `TimeProvider`);
    - purge only after a successful Harvest;
    - 30-day trend series.

  This seam covers Core and Data together.
- **Seam 2: GitHub adapter at the HTTP boundary**.
  - Set-up: **recorded GitHub JSON responses** served through a fake `HttpMessageHandler`.
  - Covers:
    - query strings per endpoint, including `classification=general,malware`, `hide_secret=true` and the generic-secret call;
    - paging via `Link` headers;
    - ETag / `304` reuse;
    - malware split and Code Quality level mapping;
    - "not enabled" responses → Not enabled;
    - `403` with `X-Accepted-GitHub-Permissions` and `404` → failed repo with error;
    - rate-limit back-off.

  Fixtures are trimmed copies of real responses. The pre-check against OrgRootName confirmed the field shapes.
- **Not tested**: the Web and Cli hosts get no test projects; their rendering stays thin over Core's read model. Add host tests only if logic accumulates there. **No test calls live GitHub.**
  - *Review fixes:* logic did accumulate in the hosts (the KPI alarm and readiness check in Web; command dispatch, settings validation and Digest composition in Cli), so the `GitHubInformer.Web.Tests` and `GitHubInformer.Cli.Tests` projects added during the build are kept.
  - *Quality bar (amended 2026-12-19):* **host test projects are allowed** (Cli, Collector, Web) wherever they help reach the bar. The bar is **at least 80% line coverage in every backend project** (Core, Data, GitHub, Components, Cli, Collector) and **no method with a CRAP score above 15**, checked by `quality.ps1` at the repo root (see TOOLSET.md). Web is excluded from the bar for now: dashboard testing is deferred.
- **Framework**: **xUnit v3**, test projects under the repo's tests folder, one per seam (Core with Data, and GitHub).
- **Prior art**: none in this repo yet (greenfield). The repo's analyzer baseline applies to test projects too. The prototype on branch `prototype/dashboard-layout` is reference material for the dashboard, not test prior art.

## Out of Scope

- **GitHub App authentication**: the org owners won't approve an App; the PAT is permanent.
- **Per-user GitHub permissions**: one identity behind Windows-group access.
- **Trend charts beyond 30 days**, or beyond the landing-page trend and sparklines.
- **Manual "Refresh now"**: the Harvest interval and the visible last-harvested time replace it.
- ~~**Bot / human PR split**~~: brought into scope 2026-12-20 as PR Groups (issue 44).
- **Automated deployment or CI**: local publish and manual deployment until the repo has a remote.
- **A test or staging server**.
- **Charts in the Digest**: the Digest is a plain-text body with export attachments (amended 2026-12-23).
- **Watched Repos outside the configured organization**, and automatic discovery of repos from GitHub teams.

## Further Notes

### Runbooks (to be kept as operations documentation)

**First install**

1. Install the server prerequisites and create the folder layout under the install root.
2. Run the access-check script (`prove-api-access.ps1`, in the map's assets) **on the server as the service account** with the production PAT. All four endpoints must return 200.
3. Copy the published artifacts into `app\`.
4. Create the shared settings file and the Collector's secrets file. Set ACLs per the accounts table.
5. Create the IIS site and app pool.
6. Install the Collector service with `New-Service`, using the start mode and recovery options above.
7. Create one scheduled task per wanted Digest under the service account (e.g. daily 07:00 `digest send --period yesterday --open`; see Cli and Digest).
8. Confirm `/health/ready` returns 200 after the first Harvest.

**Update**

1. Run `publish.ps1` locally.
2. Stop the Collector service and the app pool.
3. Copy the artifacts over `app\`, never overwriting `config\`, `data\`, `logs\` or the secrets file.
4. Start both.
5. Confirm `/health/ready`.

**Adding a Watched Repo**

1. Add the repo name to `GitHub:WatchedRepos`.
2. Add the repo to the PAT's selected repositories.
3. The next Harvest picks it up. If it shows **No data yet**, read the error it displays (usually the PAT's repository list).

**Rotating the PAT** (before expiry, or after any 401)

1. Create a new fine-grained PAT with the same five permissions and repositories.
2. Replace the token in the secrets file.
3. Restart the Collector and confirm the next Harvest.
4. Revoke the old PAT.

### Reference material (not merged into main)

| Branch | Contents |
|---|---|
| `research/github-api-coverage` | Endpoint, permission and rate-budget findings |
| `research/dotnet-github-client` | NuGet client comparison |
| `research/github-auth-policies` | EMU / MFA / token-policy findings and questions for org owners |
| `prototype/dashboard-layout` | Runnable Blazor prototype of variants A/B/C and the drill-down. **Variant A was chosen.** Its markup, CSS (per-theme severity variables, heatmap colour mixing, alarm animation) and chart script are the best starting point for the real Web and Components modules. Rewrite them properly rather than promoting prototype code. |

### Open facts to fill in at deployment

- Production server name, OS version and drive.
- The service account (gMSA or regular).
- The Windows group name for Authorized Users: initially `SOME_AD_GROUP`, to be replaced by a dedicated group through settings only.
- Digest recipients.
- The sender address.
