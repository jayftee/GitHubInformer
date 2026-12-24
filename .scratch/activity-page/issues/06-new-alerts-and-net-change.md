# 06: New alerts and Net change

Spec: [Activity page spec](../spec.md) (user story 7; "Storage")

**What to build:** the Activity page shows how many alerts were **opened** in the period and the **Net change**
(opened minus closed), so the effort can be read against the incoming flow.

**Blocked by:** 03, 04, 05

**Status:** resolved

- [x] New alerts in a period = alerts of every Alert Family whose opened date falls in the period, whether still open
      or since closed.
- [x] Net change = New alerts − (Remediated + Dismissed + Auto-dismissed), alerts only, PRs excluded.
- [x] KPI tiles **New alerts** and **Net change**: green when negative (shrinking), red when positive, neutral at 0.
- [x] Per-repo table: a New alerts column, included in the totals row.
- [x] Tests: an alert opened and closed within the period counts in both; an alert opened before the period and closed
      in it counts only as closed; PRs never count; the sign colour.

### Verification (2026-12-23, developer machine, branch `ticket/06-new-alerts-and-net-change`)

- Implemented: `ActivityReport.From` now takes the latest Snapshot. New alerts = alerts of every Alert Family
  (`ActivityLayout.AlertFamilies`: Vulnerability, Code Quality, Malware, Secrets) whose opened date falls in the period,
  taken from the Snapshot's open alerts and from the whole Activity log read since the period start (so an alert opened
  in Yesterday and closed today still counts), deduplicated by repo, Signal and number. PRs never count.
  Net change = New alerts − Activity that closes an alert (`ActivityLayout.ClosesAlert`: Remediated, Dismissed,
  Auto-dismissed), PRs excluded.
- Tiles: `ActivityLayout.FlowTiles` adds **New alerts** (breakdown by Alert Family) and **Net change** (breakdown
  "New n − closed m") after PRs merged. `ActivityTile.Trend` (`ActivityTrend`: Shrinking / Growing / Neutral) drives
  the CSS classes `kpi-shrinking` (green) and `kpi-growing` (red); 0 stays neutral. Neither tile links to the feed
  (`FeedColumn` is now nullable).
- Table: new `ActivityLayout.NewAlerts` group ("New alerts" › "Opened"), last, included in the totals row. Its column
  (`ActivityColumn.CountsNewAlerts`) counts opened alerts instead of Activity.
- GLOSSARY: New alerts and Net change added under Activity.
- Verified: Release build 0 warnings; full suite passes (323 tests); `quality.ps1` passes (backend coverage 91–99%,
  no method above CRAP 15).
- New tests (`ActivityReportTests`): an alert opened and closed in the period counts as new and as remediated; one
  opened before the period and closed in it counts only as closed; one opened in the period and closed after it counts
  as new; open alerts opened in or before the period; open and merged PRs never count; per-repo and totals New alerts
  column; Net change subtracts Remediated, Dismissed and Auto-dismissed but not PRs; sign colour for −, 0 and +.
- Deviations: New alerts cells and the two new tiles don't link to the feed, since the feed lists closed Activity only
  and most new alerts are still open (spec: "every non-zero cell links to the feed"). New alerts don't add to a row's
  Total, so rows still sort, and "hide repos with no activity" still hides, by closed Activity only. The page was not
  checked visually.
