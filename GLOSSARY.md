# GitHub Informer

A cross-repo overview of security and pull-request activity for the subset of an organization's GitHub repositories a team is responsible for.

## Language

### Scope

**Watched Repo**:
A GitHub repository in the configured organization, explicitly listed in the application's configuration as one the team is responsible for.
_Avoid_: Team repo, my repo, tracked repo

**Authorized User**:
A person allowed to view the dashboard by membership in the configured Windows group.
_Avoid_: Viewer, member, admin

### Signals

**Signal**:
One kind of thing counted per Watched Repo: an Alert Family, or Open PRs.
_Avoid_: Metric, category, family (when Open PRs are included)

**Alert Family**:
One kind of GitHub security finding reported per Watched Repo: Dependabot Alert, Malware Alert, Code Quality Alert, or Secret Scanning Alert.
_Avoid_: Issue type, finding category

**Dependabot Alert**:
A known vulnerability in a dependency of a Watched Repo, as reported by Dependabot.
_Avoid_: Vulnerability, CVE alert

**Malware Alert**:
A dependency of a Watched Repo matching a known-malicious package advisory.
_Avoid_: Virus, malicious dependency alert

**Code Quality Alert**:
Any finding raised by code scanning (such as CodeQL) on a Watched Repo's own code. Security findings carry a Severity; quality-only findings are rated Error, Warning, or Note.
_Avoid_: Code Scanning Alert, CodeQL issue, SAST finding

**Secret Scanning Alert**:
A credential or token detected in a Watched Repo's contents; it carries no severity.
_Avoid_: Leaked secret, credential alert

**Severity**:
The rating of a Dependabot Alert, a Malware Alert, or a security Code Quality Alert: Critical, High, Medium, or Low.
_Avoid_: Priority

**Level**:
The rating an item carries within its Signal: a Severity; Error, Warning, or Note for a quality-only Code Quality Alert; or the PR Group of an Open PR.
_Avoid_: Grade, rank

**Open PR**:
An open pull request on a Watched Repo, counted by its PR Group.
_Avoid_: Automated PR

**PR Group**:
Who opened an Open PR: Dependabot, the AI Garage, Other automation (any other bot), or Human (a person's account, even when an assistant helped).
_Avoid_: Bot PR, Human PR, author type, PR source

**AI Garage**:
The organization's AI remediation service, which opens Open PRs that fix vulnerable dependencies for review.
_Avoid_: AIG, AI bot

### Coverage

**Not enabled**:
The state of an Alert Family that GitHub reports as not set up or not enabled on a Watched Repo; distinct from zero alerts.
_Avoid_: Zero, N/A, unknown

**No data yet**:
The state of a Watched Repo that has never had a successful Harvest.
_Avoid_: Empty, pending, unknown

### Activity

**Activity**:
One item that closed on a Watched Repo: an alert remediated, dismissed or auto-dismissed, or a PR merged or closed. Carries when, who, and for dismissals a reason and comment.
_Avoid_: Event, change, history

**Remediation**:
An alert GitHub reports as fixed (Dependabot, Malware, Code Quality) or a secret resolved as revoked.
_Avoid_: Fix (as a count), resolution

**Dismissal**:
An alert closed by a person without a fix, with a reason and optional comment. A Dismissal without a comment is flagged as undocumented risk acceptance.
_Avoid_: Suppression, ignore

**Auto-dismissal**:
A Dependabot alert closed by a rule, not a person. Counted apart from Dismissals.

**Merged PR / Closed (not merged) PR**:
A pull request merged, or closed without merging. The page, the export and the Digest name the second outcome "Closed (not merged)".
_Avoid_: Closed PR (it reads as if it included merged PRs)

**New alerts**:
The alerts of every Alert Family opened in a period, whether still open or since closed. PRs never count.
_Avoid_: Incoming, new findings (as a count)

**Net change**:
New alerts minus the alerts Remediated, Dismissed or Auto-dismissed in the same period. Negative means the open alerts shrank (shown green), positive that they grew (shown red).
_Avoid_: Delta, balance

**Period Selector**:
The choice of Today, Yesterday, This week, Last week (weeks run Sunday to Saturday), This month or Last 30 days, in the server's time zone, shared by the Activity page, the Activity Export and the Digest.
_Avoid_: Date range, time filter

### Reporting

**Snapshot**:
The state of every signal across the Watched Repos at one point in time: counts by Alert Family and Severity, Open PR counts, and the items behind them.
_Avoid_: Report, scan, data set

**Digest**:
A short plain-text email carrying the exports chosen for each run (the Activity Export for a period, the Open Items Export, or both), sent on a schedule to a configured list of recipients; one scheduled run per wanted period.
_Avoid_: Email report, newsletter, notification

**Open Items Export**:
An Excel workbook of what is open now for a repo filter: a "Summary" sheet with the Overview's counts per Watched Repo by Signal and Level, and an "Items" sheet listing every open item with its GitHub link.
_Avoid_: Report, spreadsheet, dump

**Activity Export**:
An Excel workbook of what the Activity page shows for a period and repo filter: a "Summary" sheet with the page's per-repo table (grouped headings, totals row), and an "Activity" sheet listing every Activity in the period with the feed's columns and its GitHub link.
_Avoid_: Activity report, spreadsheet, dump

### Collection

**Collector**:
The single component that gathers signals from GitHub for all Watched Repos and keeps their history.
_Avoid_: Refresher, poller, sync service

**Harvest**:
One Collector run that captures the current state of every Watched Repo into a new Snapshot.
_Avoid_: Refresh, scan, sync

**Daily Count**:
The counts for one Watched Repo on one calendar day, as of that day's last successful Harvest; the basis for day-over-day changes.
_Avoid_: History row, daily snapshot, trend point
