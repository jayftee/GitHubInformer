# 02: Activity page, first slice: PRs merged and closed

Spec: [Activity page spec](../spec.md) (user stories 1–10, 13, 21–23; "Period Selector", "Retention", "GitHub data
source", "Storage", "Activity page")

**What to build:** the tracer bullet. A viewer opens **Activity** from the header or breadcrumb, picks a period with
the **Period Selector**, and sees which PRs were merged or closed without merging, per Watched Repo and in a feed. The
Collector fetches closed PRs on every Harvest into a new Activity store. Later tickets add the alert families to the
same page and store.

**Blocked by:** None (can start immediately)

**Status:** resolved

### Period Selector

- [x] A shared Core type parses `today`, `yesterday`, `this-week`, `last-week`, `this-month` and `last-30-days` into a
      `[start, end)` range for a given "now" and time zone, as tabled in the spec. Weeks run Sunday to Saturday.
- [x] Tests: each value for a fixed "now", including a Sunday (This week is today only; Last week is the 7 days
      before), a Saturday, the 1st and the 31st of a month, a week straddling a month and a year end, and a
      daylight-saving change.

### Collection and storage

- [x] Each successful repo Harvest fetches closed PRs newest-updated first and stops paging at the first PR updated
      before the retention start. On an empty store this backfills the retention period.
- [x] Each closed PR is upserted as one Activity: Merged (merge time, merged by) or Closed (not merged) (close time),
      with its title, link, opened date and PR Group (from the author, as for Open PRs).
- [x] Activity older than `HistoryRetentionDays` is purged only after a successful Harvest. A failed repo keeps its
      Activity.
- [x] `HistoryRetentionDays` default and validated minimum become 31.
- [x] Shared settings: `HarvestIntervalMinutes` 10 and `StaleWarningAfterMinutes` 25; validated minimum interval
      stays 5; operations doc updated.
- [x] Tests: mapping merged and closed PRs, paging stops at the retention start, upsert, purge only after success.

### Page

- [x] `/activity`, linked from the header and the breadcrumb; every link keeps the repo filter and TV mode.
- [x] Period Selector as a plain GET form (works without JavaScript), default Today labelled "so far, as of HH:mm TZ";
      other periods show their dates. `period` is carried in the query string; an unknown value falls back to Today.
- [x] "History starts on …" note when the period starts before the oldest Activity kept.
- [x] KPI tile **PRs merged**, with a breakdown by PR Group.
- [x] Per-repo table: Merged and Closed (not merged), each by PR Group, with a totals row. Rows sorted by total
      Activity, then name. A "hide repos with no activity" toggle. Each non-zero cell links to the feed filtered to that
      repo and column.
- [x] Activity feed, newest first: repo, Signal, PR Group, title linking to GitHub, outcome, time, who.
- [x] Auto-reload and TV mode behave as on the Overview.
- [x] Tests: tile and table numbers for seeded Activity in and out of the period; the repo filter applies.
- [x] Glossary: **Activity**, **Merged PR / Closed PR** and **Period Selector** added.

### Verification (2026-12-23, developer machine, branch `ticket/02-activity-page-prs`)

- Implemented:
  - **Period Selector**: `Core.Period` / `PeriodKind` parse the six values (case-insensitive) into a `[Start, End)` range
    for a "now" and time zone (`Period.Of`), Sunday-to-Saturday weeks, midnight via `Period.StartOfDay` (DST-safe);
    `Describe` gives "so far, as of HH:mm TZ" for Today and the dates otherwise.
  - **Collection**: `IGitHubDataSource.FetchActivityAsync(repo, ActivityFetch, ct)`, called by the Harvester after
    `FetchSignalsAsync` with the retention start (local midnight of Harvest day − `HistoryRetentionDays`, the Daily Count
    purge boundary) and the repo's stored Activity. `GitHubDataSource.Activity.cs` reads
    `pulls?state=closed&sort=updated&direction=desc&per_page=100` and stops paging at the first PR updated before the
    retention start (`GetPagesUpdatedSinceAsync`); PRs closed before it are left out. Merged → merge time and who merged;
    Closed (not merged) → close time. The Harvester sets the PR Group from the author, as for Open PRs.
  - **Storage**: table `activity` keyed `(repo, signal, number)`, upserted for each successful repo; rows of items open
    again (any Signal, generic) are deleted; `PurgeActivityBeforeAsync` runs only after a successful Harvest;
    `GetActivityAsync(since)` returns the Activity closed since a time plus `HistoryStart` (oldest kept). A failed repo
    keeps its Activity. A read-only database without the table reads as empty.
  - **Settings**: `HistoryRetentionDays` default and validated minimum 31; `config/githubinformer.shared.json`
    `HarvestIntervalMinutes` 10, `StaleWarningAfterMinutes` 25, `HistoryRetentionDays` 31; `docs/operations.md` updated.
  - **Page** `/activity` (`ActivityPage.razor`): header nav (Overview, Activity) and breadcrumb links built from
    `DashboardQuery.ActivityHref`, which keeps repos, period, toggle and TV mode (`period`, `hide-empty` now part of
    `DashboardQuery`, so the repo filter and TV toggle keep them). GET-form Period Selector with the hide toggle; history
    note; **PRs merged** tile with the PR Group breakdown; per-repo table (PRs merged and PRs closed (not merged), each by
    PR Group with a Total; totals row; rows by total Activity then name; non-zero cells link to the feed via `feed-repo`
    and `feed-column`); feed newest first (repo, Signal, PR Group as Level, title → GitHub, outcome, time, who).
    Auto-reload and TV mode come from the shared layout, as on the Overview. All numbers come from `Core.ActivityReport`
    over the declarative `ActivityLayout` (column groups and tile definitions), so the Activity Export can reuse them.
  - **Glossary**: Activity, Merged PR / Closed PR, Period Selector.
- Verified: Release build of the solution with 0 warnings; full suite passes (279 tests; 294 after merging `activity-page` with ticket 01); `quality.ps1` passes
  (coverage 91–99% per backend project, no method above CRAP 15). The page was rendered locally against a seeded
  database (temporary anonymous access, not committed): tile, table, cell links, toggle, Period Selector and feed as
  expected.
- New tests: every Period value for fixed "now"s (Wednesday, Sunday, Saturday, 1st, 31st, week across a month and a
  year end, both DST changes; 169-hour last week); closed-PR mapping, paging stop, who-merged fetched once (fake HTTP);
  Harvest stores Activity with PR Group, retention start, upsert, reopened PR removed, failed repo keeps its Activity,
  purge only after success, read since a time; report tiles/table/totals/sort/feed filters/history note, in and out
  of the period, with the repo filter; `DashboardQuery` Activity links; retention minimum 31.
- Deviations and limits:
  - GitHub's pull request **list** omits `merged_by`, so a merged PR not yet stored costs one
    `GET /pulls/{number}` (once: later Harvests reuse the stored actor via `ActivityFetch.Known`). The first Harvest
    after upgrading therefore makes one extra request per PR merged in the last 31 days; each such response also lands
    in the ETag cache table.
  - The list doesn't say who **closed** an unmerged PR either; the feed shows "—" for it.
  - The PR Group is stored in the `activity.level` column (the PR Group is the Open PR Signal's Level), not a separate
    `pr_group` column; the feed's Level column shows it.
  - "History starts on …" uses the oldest Activity kept (literal spec), so it can show when nothing closed in the
    first days of the retention period.
  - The Web page has no automated test (Web is excluded from the quality gate); its numbers are tested in Core.
  - **To confirm on the server:** the layout at real widths and in both themes, and the Harvest duration with the
    closed-PR fetch.
