# Spec: Activity page

Status: ready-for-agent
Vocabulary: [GLOSSARY.md](../../GLOSSARY.md). Capitalised terms (Watched Repo, Alert Family, Severity, Level, PR Group, Harvest, Snapshot, Daily Count, Digest, …) are used exactly as defined there. New terms are listed under [Glossary additions](#glossary-additions).
Builds on: [GitHub Informer spec](../github-informer/spec.md). When this spec changes a decision made there, it says so.

## Problem Statement

The dashboard shows what is **open now**, plus day-over-day deltas and trends of the open counts. People now also ask
**what the teams accomplished**: what was remediated, merged, closed or dismissed today, yesterday, this week.

- An open count going down by 5 can't tell "5 alerts fixed" from "8 fixed and 3 new".
- The Collector only fetches open items and replaces them on every Harvest. Once something closes, the app has no
  record of it: no outcome, date, person, reason or comment.
- Today the answer is a spreadsheet built by hand. The sample we were given covers 2026-12-18 (Friday) to 2026-12-20
  (Sunday): per repo, Dependabot and code scanning alerts remediated by Severity, PRs merged and closed, and alerts
  dismissed.
- The teams also work on weekends, so a report can't assume a Monday-to-Friday week.

## Solution

- **Overview stays as is.** A second page, **Activity** (`/activity`), shows what was closed during a period, chosen
  with the **Period Selector**.
- **The Collector asks GitHub for closed items** (fixed, dismissed or resolved alerts; merged or closed PRs) and keeps
  one **Activity** row per closed item: outcome, when, who, reason, comment.
- **Two Excel exports**:
  - **Open Items Export**: what the Overview shows now.
  - **Activity Export**: what the Activity page shows for the selected period.
- **The Digest switches to the exports.** It becomes a short plain-text email carrying the exports chosen on the
  command line. The Activity period comes from a `--period` option that takes the same values as the Period Selector,
  so the Cli can be scheduled 2–3 times, once per wanted period. The HTML Digest is dropped.
- **Exporting to disk is the dashboard's job**; the Cli only mails.

## User Stories

### Period Selector

1. As a viewer, I want to choose the period with a Period Selector offering exactly **Today**, **Yesterday**,
   **This week**, **Last week**, **This month** and **Last 30 days** (decided 2026-12-23), so that I can answer "what
   was done" for whatever span I'm reporting on.
2. As a viewer, I want **Today** as the default, labelled "so far, as of HH:mm TZ", so that the numbers aren't
   mistaken for a full day.
3. As a viewer, I want a week to run **Sunday to Saturday**, and every period to use calendar days in the server's time
   zone (the same one that sets the Daily Count's day), so that weekend work is counted and periods match the Overview.
4. As a viewer on a Monday, I want **Last week** (or This month, or Last 30 days) to cover the previous Friday and the
   weekend, so that I can report on it (the sample spreadsheet's case).
5. As a viewer, I want the period in the query string
   (`period=today|yesterday|this-week|last-week|this-month|last-30-days`), kept with the repo filter and TV mode, so
   that I can bookmark or share a view.

### Activity page

6. As a viewer, I want to reach Activity from the header, and get back to the Overview from the header or the
   breadcrumb's **Home**, without losing my repo filter.
7. As a viewer, I want KPI tiles for **Remediated**, **Dismissed**, **PRs merged**, **New alerts** and **Net change**,
   so that I see the size of the effort and whether it outpaced new findings.
8. As a viewer, I want a per-repo table with a totals row (columns below), so that I see where the work happened.
9. ~~As a viewer, I want a "hide repos with no activity" toggle, so that I can read a short table.~~ Removed
   2026-12-24: the table already sorts the most active repos first, so the toggle added nothing.
10. As a viewer, I want an **activity feed** listing every Activity in the period, newest first. Each entry shows repo,
    Signal, Level, title linking to GitHub, outcome, time, who, and the reason and comment for a dismissal, so that every
    number in the table can be checked.
11. As a viewer, I want dismissals without a comment flagged, so that undocumented risk acceptance stands out.
12. As a viewer, I want Dependabot **auto-dismissals** counted apart from the team's dismissals, so that rule-based
    closures don't inflate the team's effort.
13. As a viewer, I want PRs closed without merging split by PR Group, so that superseded Dependabot PRs aren't read as
    rejected work.

### Exports

14. As a viewer, I want an **Export to Excel** button on the Overview and on the Alerts drill-down that downloads the
    **Open Items Export** for the current repo filter, so that I can work with what is open now.
15. As a viewer, I want an **Export to Excel** button on the Activity page that downloads the **Activity Export** for the
    selected period and repo filter, so that I can report on it without rebuilding the spreadsheet by hand.
16. As a viewer, I want each export as an `.xlsx` workbook with a summary sheet (grouped headings, a totals row) and a
    detail sheet (one row per item or Activity, with its GitHub link), so that it reads like the spreadsheet we
    use today and can still be filtered.
17. As a viewer, I want each file name and its summary sheet to state the scope (period or "open as of", repos, harvest
    time and time zone), so that a forwarded file explains itself.

### Digest

18. As a recipient, I want the Digest to carry the exports its schedule asks for (the Activity Export, the Open Items
    Export, or both), so that I get the same files the dashboard gives.
19. As a recipient, I want a short plain-text body with the period, the headline numbers for what is attached
    (remediated, dismissed, PRs merged, net change; open totals), the harvest time, a stale warning when applicable,
    and links to the Overview and Activity page, so that I can decide whether to open the files.
20. As an operator, I want `digest send --period <value>` to take exactly the Period Selector's values, and to choose
    the attachments per run, so that I can schedule one Digest per wanted period (e.g. daily for yesterday, Sunday for
    the week, the 1st for the last 30 days) in the same language as the page.

### Collection

21. As the team, I want the Collector to read the closed items GitHub already keeps, rather than inferring closures by
    comparing Harvests, so that each Activity has GitHub's own outcome, time, person, reason and comment, and items
    opened and closed between two Harvests aren't missed.
22. As the team, I want the first Harvest after upgrading to backfill Activity for the retention period, so that the
    page and the exports are useful on day one.
23. As the team, I want Activity purged like Daily Counts (after a successful Harvest, older than the retention
    period), so that the database stays small and a failing Collector never loses history.

## Implementation Decisions

### Period Selector

A pill drawn like the repo filter's, reading e.g. **Period: Yesterday**, next to it; it opens a pane of radio buttons
(matching the repo pane's checkboxes, without the "Period:" prefix), and picking one reloads the page for that period
at once, with no Show button (decided 2026-12-24; without JavaScript a Show button appears).

| Value | Range (server time zone, calendar days) |
|---|---|
| `today` | today 00:00 → now |
| `yesterday` | yesterday 00:00 → today 00:00 |
| `this-week` | the most recent Sunday 00:00 (today, on a Sunday) → now |
| `last-week` | the Sunday before that 00:00 → the most recent Sunday 00:00 (the full Sunday-to-Saturday week before this one) |
| `this-month` | the 1st of this month 00:00 → now |
| `last-30-days` | 29 days ago 00:00 → now (today plus the 29 days before) |

- **One shared type** (Core) parses the value and turns it into a `[start, end)` range for a given "now" and time zone.
  The Web page and the Cli both use it. Unknown values: the page falls back to `today`; the Cli fails with a usage
  error (exit code 2).
- A period starting before the retention start (now − `HistoryRetentionDays`, midnight in the server time zone) shows an
  "Activity kept since …" note instead of under-reporting quietly; page, Activity Export and Digest word it the same
  way (decided 2026-12-23, accepted at review: the oldest Activity kept made the note show for This month and Last 30
  days whenever nothing closed early in the window).

### Retention

- **This month** needs up to 31 days. `HistoryRetentionDays` stays the one retention setting for Daily Counts and
  Activity. Its default and its validated minimum become **31**; today it is 30. The Overview's 30-day trend is
  unchanged.

### GitHub data source (amends user story 42 of the GitHub Informer spec: the Collector now reads recent closed items, bounded by the retention period)

Each Watched Repo, each Harvest, newest-updated first, paging stops at the first item updated before the retention
start:

| Signal | Request | Activity fields |
|---|---|---|
| Dependabot + Malware | `dependabot/alerts?state=fixed,dismissed,auto_dismissed&classification=general,malware&sort=updated&direction=desc` | `state`, `fixed_at` / `dismissed_at` / `auto_dismissed_at`, `dismissed_by.login`, `dismissed_reason`, `dismissed_comment`, advisory severity, `created_at` |
| Code Quality | `code-scanning/alerts?state=closed&sort=updated&direction=desc` (to verify: `closed` covers fixed and dismissed; otherwise one request each) | `state`, `fixed_at` / `dismissed_at`, `dismissed_by.login`, `dismissed_reason`, `dismissed_comment`, Level as today, `created_at` |
| Secrets | `secret-scanning/alerts?state=resolved&hide_secret=true&sort=updated&direction=desc`, plus the generic secret types as today | `resolution`, `resolved_at`, `resolved_by.login`, `resolution_comment`, `created_at` |
| PRs | `pulls?state=closed&sort=updated&direction=desc` | `merged_at` or `closed_at`, author (gives the PR Group), `merged_by.login` |

- **Every Harvest fetches closed items** (decided 2026-12-23), so Activity is always current and reopened items drop
  out on the next Harvest.
- **Rate budget**: about 4–5 extra requests per repo per Harvest, roughly doubling today's ~190 per Harvest across 38
  repos. To stay well inside 5,000 requests/hour, `HarvestIntervalMinutes` in `config/githubinformer.shared.json`
  goes from **5 to 10** (decided 2026-12-23); the validated minimum stays 5. `StaleWarningAfterMinutes` goes from 15
  to **25** so one slow Harvest doesn't raise the stale warning (and `/health/ready`). The existing ETag cache makes
  unchanged first pages free (a 304 doesn't count against the limit); the Harvest already records
  `X-RateLimit-Remaining`. Who merged a PR isn't in the PR list: it costs one `GET pulls/{n}` per newly merged PR,
  fetched once and stored, so the first Harvest after the upgrade makes one per PR merged in the retention window
  (decided 2026-12-23, accepted at review).
- **Who closed an unmerged PR** isn't in GitHub's PR list; the feed shows "—" (decided 2026-12-23, accepted at review).
- **A closed-item fetch failure fails the whole repo's Harvest**, like any other request: the repo keeps its last good
  data (open items and Activity), marked stale. Per-repo all-or-nothing is kept on purpose (decided 2026-12-23,
  accepted at review).
- **Not enabled** families are skipped for closed items, exactly as for open ones.
- **What "fixed" means differs by family**: for Dependabot, the vulnerable version left the default branch; for code
  scanning, the latest analysis no longer finds it. Neither links the fix to a PR, so the app never claims "PR X
  fixed alert Y".

### Storage

- New table `activity`, key `(repo, signal, number)`: outcome, closed_at, actor, reason, comment, level, title,
  html_url, opened_at. A PR Activity's PR Group is stored in its level; there is no separate `pr_group` column
  (decided 2026-12-23, accepted at review). Upserted from GitHub's current state on each successful repo Harvest.
- **Reopened items**: an alert that is open again no longer appears in GitHub's closed list. When a closed item shows
  up in the open fetch, its Activity row is deleted, so it isn't counted twice when it closes again.
- An Activity whose item leaves GitHub's closed list for another reason (alert deleted, family disabled) stays until
  purged (decided 2026-12-23, accepted at review).
- **New alerts** in a period = alerts with `opened_at` in the period, open (existing item tables) or closed
  (`activity`).
- **Net change** = New alerts − (Remediated + Dismissed + Auto-dismissed), for alerts only (PRs excluded).

### Outcomes

| Signal | Outcome | From GitHub |
|---|---|---|
| Dependabot, Malware, Code Quality | **Remediated** | `fixed` |
| Dependabot, Malware, Code Quality | **Dismissed** (reason, comment, actor) | `dismissed` |
| Dependabot, Malware | **Auto-dismissed** | `auto_dismissed` |
| Secrets | **Remediated** | resolution `revoked` |
| Secrets | **Dismissed** (reason = resolution) | resolution `false_positive`, `wont_fix`, `used_in_tests`, `pattern_deleted`, `pattern_edited` |
| PRs | **Merged** | `merged_at` set |
| PRs | **Closed (not merged)** | closed, `merged_at` null |

### Activity page (`/activity`)

Same layout, filter form, TV mode and auto-reload as the Overview. Static server rendering, no new JS framework.

1. Title and Last harvested, as on the Overview (the "so far, as of …" / period dates line was removed 2026-12-24: the
   Period Selector pill already names the period), Period Selector, repo filter, **Export to Excel**.
2. **KPI tiles**: Remediated (breakdown by family), Dismissed (breakdown: without comment), PRs merged (breakdown by
   PR Group), New alerts, Net change (its number green when negative, red when positive).
   - Each tile has its own colour (border, sparkline and chart series), distinct from the Overview's family colours:
     Remediated green, Dismissed amber, PRs merged purple, New alerts red, Net change indigo (decided 2026-12-24).
   - Each tile has a sparkline across its full width, which stands for the whole period: one time slot per hour
     (Today, Yesterday) or per day (other periods), ongoing periods keeping their future slots empty. Counting tiles
     draw bars (items closed per slot; New alerts: opened); Net change draws its running total as a stepped line over a
     dashed zero line.
3. **Per-repo table** (header groups, totals row, rows sorted by total activity then name):
   - Remediated: Vulnerability Critical/High/Medium/Low, Code Quality Critical/High/Medium/Low/Error/Warning/Note,
     Malware, Secrets, Total.
   - PRs: Merged, Closed (not merged); each splittable by PR Group.
   - Dismissed: by reason, "without comment", Auto-dismissed.
   - New alerts.
   - Every non-zero cell links to the feed filtered to that repo and column, except New alerts cells and tiles: the
     feed lists closed items only. The row sort also counts closed items only (decided
     2026-12-23, accepted at review).
4. **"Alerts in and out" chart** (decided 2026-12-24): over the same time slots, New alerts, Remediated and Dismissed
   as bars on the left axis (per hour or per day), and the running Net change as a line on the right axis; both axes
   put zero at the same height, since Net change can go below zero. Each series in its tile's colour. PRs merged stays
   out (PRs aren't alerts) and keeps its tile sparkline.
5. **Activity feed**: described in user story 10.

### Exports

- **Format**: `.xlsx`, built server-side with **ClosedXML** (MIT; decided 2026-12-23 for its readable API and
  output: merged group headings, fills, number formats, hyperlinks, frozen panes, auto-filter). Added to
  `TOOLSET.md`.
- **Open Items Export** (`/export/open?repos=…`): sheet "Summary" (the Overview's per-repo counts by Signal and Level,
  totals row), sheet "Items" (Signal, Level, repo, number, title, link, opened date, PR Group for PRs).
- **Activity Export** (`/export/activity?period=…&repos=…`): sheet "Summary" (the Activity page's table), sheet
  "Activity" (the feed's columns). It lists every repo in the filter.
- **File names**: `GitHubInformer-open-2026-12-23-1135.xlsx`, `GitHubInformer-activity-yesterday-2026-12-22.xlsx`.
- **One builder in a shared project**, used by the Web endpoints and the Cli, so the dashboard and the Digest attach
  the same bytes.
- Same authorization as the pages.

### Digest (amends "Cli and Digest" and user stories 48–53 of the GitHub Informer spec)

- `digest send [--period <value>] [--open]` (decided 2026-12-23: attachments chosen per run):
  - `--period <value>` (Period Selector values) attaches the Activity Export for that period.
  - `--open` attaches the Open Items Export.
  - At least one is required; neither, an unknown value or an unknown option is a usage error (exit code 2).
  - The Digest's subject names what it carries, e.g. `GitHub Informer: activity yesterday (2026-12-22) + open items`,
    and ends with ` · data may be out of date` when the data is stale (decided 2026-12-23, accepted at review).
- **Body**: plain text only (user story 19). It also shows New alerts (context for Net change) and a "No data yet"
  line naming the Watched Repos never harvested (decided 2026-12-23, accepted at review). The HTML body, the inline
  banner, `DigestEmail.razor`, the `HtmlRenderer` path and the Digest-only count-table rendering go away, unless the
  Web still uses them.
- **Always sent**, even when everything is zero (unchanged).
- **Schedule** (operations doc): one scheduled task per wanted Digest, all under the service account. Since the teams
  work weekends, the runbook documents this example set; the operator picks the actual one:
  - daily 07:00: `digest send --period yesterday --open`;
  - Sundays 07:00: `digest send --period last-week` (the Sunday-to-Saturday week that just ended);
  - 1st of the month 07:00: `digest send --period last-30-days`.

### Cli

- The Cli mails; it gets **no** export-to-disk command (decided 2026-12-23: exporting is the dashboard's job).
- Usage text and `docs/operations.md` updated for `--period` and `--open`.
- With the HTML Digest gone, the Cli no longer needs the ASP.NET Core runtime: the plain .NET Runtime is enough
  (decided 2026-12-23, accepted at review).

## Testing Decisions

- **Period Selector**: each value's range for a fixed "now" and time zone, including a Sunday (This week = today
  only; Last week = the 7 days before), a Saturday (This week = 7 days), the 1st of a month, the 31st (This month
  spans 31 days), a week straddling a month or year end, and a daylight-saving change.
- **Data source**: closed-item mapping per Signal and outcome, paging stops at the retention start, Not enabled
  families skipped (fake HTTP handler, as today).
- **Storage**: upsert, reopened item removed, purge only after a successful Harvest, backfill on an empty table.
- **Aggregation**: KPI and table numbers for a seeded set of Activity rows, including auto-dismissed kept apart,
  dismissal without comment, PRs closed not merged by group, Net change.
- **Exports**: open the workbook and check sheet names, header groups, totals row and one detail row per item.
- **Digest**: `--period` and `--open` parsing and usage errors (neither given, unknown value); attachments match the
  options; subject and plain-text body content for each combination.

## Out of Scope

- Linking an alert's fix to the PR that fixed it.
- Commits pushed directly to the default branch (a possible later governance signal).
- Periods other than the six listed, and custom date ranges.
- Per-person leaderboards (the feed shows who, nothing ranks people).
- A Cli command writing exports to disk (the dashboard does that).

## Decisions (2026-12-23)

1. Closed items are fetched on every Harvest; the Harvest interval goes to 10 minutes to pay for it.
2. Export library: ClosedXML.
3. The Cli only mails; exporting to disk is in the dashboard.
4. Digest attachments are chosen per run (`--period`, `--open`), so the Cli can run 2–3 times, once per wanted period.
5. The Period Selector offers exactly Today, Yesterday, This week, Last week, This month and Last 30 days; weeks run
   Sunday to Saturday.

## Glossary additions

To merge into `GLOSSARY.md` when implemented:

- **Activity**: one item that closed on a Watched Repo: an alert remediated, dismissed or auto-dismissed, or a PR
  merged or closed. Carries when, who, and for dismissals a reason and comment. _Avoid_: event, change, history.
- **Remediation**: an alert GitHub reports as fixed (Dependabot, Malware, Code Quality) or a secret resolved as
  revoked. _Avoid_: fix (as a count), resolution.
- **Dismissal**: an alert closed by a person without a fix, with a reason and optional comment. _Avoid_: suppression,
  ignore.
- **Auto-dismissal**: a Dependabot alert closed by a rule, not a person.
- **Merged PR / Closed (not merged) PR**: a pull request merged, or closed without merging; the UI names the second
  outcome "Closed (not merged)". _Avoid_: Closed PR.
- **Period Selector**: the choice of Today, Yesterday, This week, Last week (weeks run Sunday to Saturday), This month
  or Last 30 days, in the server's time zone, shared by the Activity page, the Activity Export and the Digest.
  _Avoid_: date range, time filter.
- **Open Items Export / Activity Export**: the two Excel workbooks.
