# 05: Secrets activity

Spec: [Activity page spec](../spec.md) (user stories 7, 10, 11; "GitHub data source", "Storage", "Outcomes")

**What to build:** the Activity page shows Secret Scanning Alerts resolved in the selected period: **revoked** counts
as Remediated, every other resolution as Dismissed (with the resolution as reason, the comment and who).

**Blocked by:** 02

**Status:** resolved

- [x] Each successful repo Harvest fetches resolved secret scanning alerts (provider and generic secret types, secrets
      hidden) newest-updated first, stopping at the retention start. Skipped when Secret Scanning is Not enabled.
- [x] Each is upserted as an Activity: Remediated for `revoked`; Dismissed for `false_positive`, `wont_fix`,
      `used_in_tests`, `pattern_deleted` and `pattern_edited`, with comment and actor.
- [x] **Reopened**: an alert seen in the open fetch has its Activity removed.
- [x] The Remediated and Dismissed tiles include Secrets. If neither ticket 03 nor ticket 04 has landed, this ticket
      adds them.
- [x] Per-repo table: a Secrets column under Remediated; dismissals in the Dismissed columns.
- [x] Tests: each resolution mapped, provider and generic types deduplicated, a reopened alert removed, Not enabled
      skipped. No secret value is ever requested or stored.

### Verification (2026-12-23, developer machine, branch `ticket/05-secrets-activity`)

- Implemented: `GitHubDataSource.SecretsActivity.cs` fetches `secret-scanning/alerts?state=resolved&hide_secret=true`
  for the default types and for the generic types (same `secret_type` list as the open fetch), each
  `sort=updated&direction=desc` and stopping at the retention start; the two lists are merged by number. Skipped when
  Secret Scanning is Not enabled (a 404 on the resolved list also counts as Not enabled). `revoked` maps to Remediated,
  every other resolution to Dismissed with the resolution as reason; actor (`resolved_by.login`) and
  `resolution_comment` kept; title is the secret type's display name, as for open alerts. `SecretScanningAlertItem` still
  has no field for the secret value. Reopened secrets drop out through the existing store logic.
- Layout (ticket 03 and 04 had not landed): new `ActivityLayout.Remediated` group (columns: Secrets, Total of every
  Remediated) and `ActivityLayout.Dismissed` group (False positive, Won't fix, Used in tests, Pattern deleted, Pattern
  edited, Without comment, Total of every Dismissed), built with the new `ActivityColumnGroup.WithTotal`. Table order:
  Remediated, PRs merged, PRs closed, Dismissed. Tiles: Remediated (breakdown by Signal via
  `ActivityLayout.BreakdownBySignal`, currently "Secrets n"), Dismissed (breakdown "Without comment n"), PRs merged.
  Reason columns compare reasons by key ignoring case, `_`, spaces and apostrophes, so code scanning's
  "false positive" / "won't fix" / "used in tests" land in the same columns. For 03/04: add Remediated columns before
  Secrets, Dependabot reasons and Auto-dismissed to Dismissed, and Signals to the Remediated tile's breakdown.
  Tile colours `fam-remediated` / `fam-dismissed` added to `dashboard.css`.
- Verified: Release build 0 warnings; full suite passes (301 tests); `quality.ps1` passes (backend coverage 95–99%,
  no method above CRAP 15).
- New tests: each resolution mapped with reason, comment and actor; default and generic lists deduplicated; paging
  stops at the retention start and every secret request has `hide_secret=true`; a secret resolved before the retention
  start but updated after it left out; Not enabled sends no secret request; a reopened secret's Activity removed;
  Remediated/Dismissed table columns per repo and the two tiles. The PR report tests now read the PR groups' columns
  only, so new groups don't break them.
- Not done here: the feed does not yet show the reason and comment columns, nor flag a dismissal without comment;
  that is ticket 03's feed task (user stories 10–11). The page was not checked visually.
