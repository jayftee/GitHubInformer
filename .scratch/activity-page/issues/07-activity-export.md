# 07: Activity Export

Spec: [Activity page spec](../spec.md) (user stories 15–17; "Exports")

**What to build:** an **Export to Excel** button on the Activity page downloads the **Activity Export** for the
selected period and repo filter: the page's table and feed as an `.xlsx` workbook.

**Blocked by:** 01, 06

**Status:** resolved

- [x] Built with the shared workbook builder from ticket 01.
- [x] Sheet "Summary": the scope header (period name and dates, "so far, as of …" for an open period, repos, harvest
      time and time zone), then the Activity page's per-repo table with its grouped headings and totals row.
- [x] Sheet "Activity": one row per Activity, with the feed's columns (repo, Signal, Level or PR Group, number, title,
      GitHub link, outcome, time, who, reason, comment). Header row frozen, auto-filter on.
- [x] File name `GitHubInformer-activity-<period>-<start date>.xlsx`, e.g. `GitHubInformer-activity-yesterday-2026-12-22.xlsx`.
- [x] Same authorization as the pages; honours `period` and the repo filter; hidden in TV mode.
- [x] Tests open the workbook and check the sheets, the grouped headings, the totals matching the page, and one
      Activity row per Activity in the period.
- [x] Glossary: **Activity Export** added.

### Verification (2026-12-23, developer machine, branch `ticket/07-activity-export`)

- Implemented: `GitHubInformer.Exports.ActivityExport` on the shared `WorkbookBuilder`. `Build(log, snapshot, settings,
  period, filter, now, timeZone)` builds the page's `ActivityReport` (same `ActivityLayout`, so the same numbers);
  `BuildAsync(ISnapshotStore, settings, PeriodKind, filter, now, timeZone, ct)` reads the Activity since the period
  start and the latest Snapshot itself, so ticket 08's Cli can build it from the stored data without the Web project.
  - "Summary": scope lines (title, `Period: <name>, <dates>` with "so far, as of HH:mm TZ" for an ongoing period, the
    "History starts on …" note when applicable, repos, `Last Harvest <time> <zone>`, export time, stale warning), then
    the page's grouped headings (Remediated, PRs merged, PRs closed (not merged), Dismissed, New alerts) and one row per
    kept Watched Repo in the page's order. The totals row is the page's own `ActivityReport.Totals` (new optional
    `SummarySheet.Totals`), not a re-sum, so it matches the page.
  - "Activity": one row per Activity in the period, newest first: Repo, Signal, Level or PR Group, Number, Title,
    Link (clickable), Outcome, Closed (date and time in the server zone, new `ExportValue.Timestamp`), Who, Reason
    (the page's reason label), Comment. Header frozen, auto-filter on (builder).
  - File names shared in `ExportFileName` (`Open(now, tz)`, `Activity(period, tz)`);
    `OpenItemsExport.FileName` moved there. Scope lines shared by both exports in `ExportScope`.
  - Web: `GET /export/activity?period=…&repos=…` (`ExportEndpoints.DownloadActivityAsync`, under the fallback
    authorization policy like the pages and `/export/open`; unknown or missing period → Today, as on the page);
    `DashboardQuery.ActivityExportHref()` keeps repos and period, drops TV mode and the toggle;
    `<ExportButton Activity="true" />` in the Activity page head, not rendered in TV mode.
  - `GLOSSARY.md`: **Activity Export**.
- Verified: `dotnet build GitHubInformer.slnx -c Release` 0 warnings; `dotnet test` 338 passed; `quality.ps1` passed
  (Exports 97.1% line coverage, no method above CRAP 15).
- Tests: `ActivityExportTests` (file name, sheet names, scope for a closed and an ongoing period, grouped headings and
  their order, per-repo counts, totals row equal to the page's `ActivityReport.Totals` and to literal values, one
  Activity row per Activity in the period newest first with link/time/who/reason/comment, frozen header and
  auto-filter, repo filter, `BuildAsync` from a store); endpoint (period and repos honoured, unknown period → today);
  button (Activity href, hidden in TV mode); `ActivityExportHref`.
- Choices and limits:
  - The export ignores "hide repos with no activity": every kept Watched Repo gets a row, so the totals row always
    adds up visually (a hidden repo can still have New alerts).
  - The totals row is labelled "Total" (builder convention), the page says "All Watched Repos".
  - A dismissal without a comment has an empty Comment cell (filterable) rather than the page's "No comment" pill.
  - Not verified in a browser or in Excel (same limitation as ticket 01); checked by tests that open the workbook.
