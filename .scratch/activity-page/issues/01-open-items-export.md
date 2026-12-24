# 01: Open Items Export

Spec: [Activity page spec](../spec.md) (user stories 14, 16, 17; "Exports")

**What to build:** an **Export to Excel** button on the Overview and on the Alerts drill-down downloads the **Open
Items Export**: an `.xlsx` workbook of what is open now, for the current repo filter. This ticket introduces ClosedXML
and the shared workbook builder that the Activity Export (ticket 07) and the Digest (ticket 08) will reuse.

**Blocked by:** None (can start immediately)

**Status:** resolved

- [x] ClosedXML (MIT) added and recorded in `TOOLSET.md`.
- [x] The workbook builder lives in a project both the Web and the Cli can reference, and has no dependency on either.
- [x] Sheet "Summary": the scope header (open as of the harvest time and time zone, the repos in the filter), then one
      row per Watched Repo with counts per Signal and Level in the heatmap's column order and grouping (grouped
      headings), and a totals row. Not enabled and No data yet are spelled out, not shown as 0.
- [x] Sheet "Items": one row per open item: Signal, Level, repo, number, title, GitHub link (clickable), opened date,
      PR Group for Open PRs. Header row frozen, auto-filter on.
- [x] File name `GitHubInformer-open-<yyyy-MM-dd-HHmm>.xlsx`, in the server time zone.
- [x] The download is served under the same authorization as the pages and honours the repo filter in the query
      string.
- [x] The button appears on the Overview and the Alerts drill-down, and not in TV mode.
- [x] Tests open the produced workbook and check sheet names, grouped headings, the totals row, a Not enabled cell and
      one Items row per open item.
- [x] Glossary: **Open Items Export** added.

### Verification (2026-12-23, developer machine, branch `ticket/01-open-items-export`)

- Implemented: new project `GitHubInformer.Exports` (references Core only; ClosedXML 0.105.1) with a reusable
  `WorkbookBuilder` that writes `SummarySheet`s (scope lines, `ExportColumnGroup` grouped headings merged over their
  columns, rows, a totals row summing every number per column, Not enabled / No data yet text in grey italics) and
  `DetailSheet`s (bold header, frozen header row, auto-filter, clickable `ExportValue.LinkTo` cells, `yyyy-mm-dd`
  dates). `OpenItemsExport.Build` returns an `ExportFile` (file name + bytes) for a Snapshot, repo filter, now and
  time zone: "Summary" uses the heatmap's columns, grouping and row order, then No data yet repos; "Items" lists every
  open item by Signal, Level, repo, number. Scope lines: title, "Open as of <harvest> <zone>", repos (all N or the
  names), export time, and a stale warning when applicable. Web: `GET /export/open?repos=…` (`ExportEndpoints`, under
  the fallback authorization policy like the pages; time zone from `TimeProvider.LocalTimeZone`, as the Daily Count
  day), `DashboardQuery.OpenExportHref()`, and an `ExportButton` in the page head of the Overview and the Alerts
  drill-down, not rendered in TV mode. Ticket 07 adds an `ActivityExport` beside `OpenItemsExport` on the same
  builder; ticket 08 references `GitHubInformer.Exports` from the Cli and attaches `ExportFile.Content`.
- Verified: Release build with 0 warnings; full suite passes (241 tests); `quality.ps1` passes (Exports 97.5% line
  coverage, added to the gate's backend projects; no method above CRAP 15).
- Tests: the workbook opened with ClosedXML: sheet names, scope lines (all repos, filtered repos), the Vulnerability
  group merged over Critical/High/Medium/Low and the group order, counts per repo, a Not enabled and a No data yet
  cell, the totals row (last row), one Items row per open item with link, opened date and PR Group, frozen header and
  auto-filter, Items narrowed by the filter, the file name in the server time zone. Endpoint: content type, file name,
  and the repo filter honoured. Button: links to `export/open?repos=…`, absent in TV mode. `OpenExportHref` drops the
  drill-down and TV mode.
- Docs: `TOOLSET.md` (ClosedXML and its dependencies' licences; quality gate project list), `GLOSSARY.md`
  (**Open Items Export**).
- **Not verified here:** the download through Windows authentication in a browser (Negotiate login fails against a
  local Kestrel on this machine for every page, not only the export), and opening the file in Excel; the endpoint and
  workbook were checked by tests only.
