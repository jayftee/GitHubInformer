# 04: Code Quality activity

Spec: [Activity page spec](../spec.md) (user stories 7, 10, 11; "GitHub data source", "Storage", "Outcomes")

**What to build:** the Activity page shows Code Quality Alerts that were **remediated** (fixed) or **dismissed** (with
reason, comment and who) in the selected period, at their Code Quality Level.

**Blocked by:** 02

**Status:** resolved

- [x] Verify whether the code scanning alerts endpoint's `state=closed` returns both fixed and dismissed alerts. If not,
      use one request per state. Record the finding in this ticket.
      **Finding (2026-12-23, REST docs for "List code scanning alerts for a repository", not the live API):** the
      `state` filter accepts `open`, `closed`, `dismissed` and `fixed`, while an alert's own `state` is only `open`,
      `dismissed` or `fixed`. The docs never say that `closed` covers both `fixed` and `dismissed`. So we send
      **one request per state** (`state=fixed` and `state=dismissed`). That costs one extra request per repo, and an
      unchanged first page is a free 304.
- [x] Each successful repo Harvest fetches closed code scanning alerts newest-updated first, stopping at the retention
      start. Skipped when Code Quality is Not enabled.
- [x] Each is upserted as an Activity with outcome Remediated or Dismissed (reason, comment, actor), its Level (same
      mapping as open alerts), title, link, opened date and close time.
- [x] **Reopened**: an alert seen in the open fetch has its Activity removed.
- [x] The Remediated and Dismissed tiles include Code Quality. If ticket 03 hasn't landed, this ticket adds them.
- [x] Per-repo table: Remediated Code Quality Critical/High/Medium/Low/Error/Warning/Note; dismissals in the Dismissed
      columns by reason and without comment.
- [x] Tests: fixed and dismissed mapping, Levels, a reopened alert removed, Not enabled skipped.

### Verification (2026-12-23, branch `ticket/04-code-quality-activity`)

**Implemented**
- `GitHubDataSource.CodeQualityActivity.cs`: two newest-updated-first requests
  (`code-scanning/alerts?state=fixed|dismissed&sort=updated&direction=desc`). Paging stops at the first alert updated
  before the retention start, and alerts closed before it are dropped. Skipped when Code Quality is Not enabled, and a
  "not enabled" error during the fetch also counts as none. One `AddRange` line in `FetchActivityAsync`.
- Mapping: fixed → Remediated at `fixed_at`; dismissed → Dismissed at `dismissed_at`, with `dismissed_by.login`,
  `dismissed_reason` (as GitHub sends it, e.g. `won't fix`) and `dismissed_comment`. The Level uses the same mapping as
  open alerts (`ToCodeQualityLevel`), plus title, link and opened date. Storage was unchanged: upsert and reopened
  removal already worked.
- `ActivityLayout`: I extended the groups and tiles ticket 05 added. Remediated gets Code Quality
  Critical/High/Medium/Low/Error/Warning/Note before Secrets. Dismissed gets a `Mitigated` reason column, because code
  scanning's `false positive`, `won't fix` and `used in tests` already share the normalised columns. The Remediated
  tile breakdown is now `Code Quality n · Secrets n`.
- Test helper `RecordedGitHubHandler.ServeNoClosedCodeScanningAlerts(repo)`, used by the closed-PR and secrets fetch
  tests.

**Verified**
- Tests (`ClosedCodeScanningAlertsTests`, `ActivityHarvestTests`, `ActivityReportTests`):
  - fixed and dismissed mapping with Levels High/Warning/Critical/Note;
  - paging stops at the retention start;
  - an alert updated recently but fixed before the retention start is dropped;
  - Not enabled sends no code scanning request;
  - a reopened Code Quality alert's Activity is removed;
  - tile values and breakdowns, table counts per Level and reason, "without comment", and feed filters.
- `dotnet build GitHubInformer.slnx -c Release`: 0 warnings, 0 errors. `dotnet test`: 308 passed. `.\quality.ps1`
  passed (Core 97.3%, GitHub 95.6%, no CRAP > 15).

**Not implemented here (by design)**
- The feed showing the dismissal reason and comment, and flagging "without comment": ticket 03 owns this. The
  Dismissed tile and the "Without comment" column already show it.

### Review check: the Mitigated column (2026-12-23, branch `review-fixes`)

- Kept. GitHub documents `mitigated` as a code scanning `dismissed_reason` value: the alert schema of
  [REST API endpoints for code scanning](https://docs.github.com/en/rest/code-scanning/code-scanning) lists
  `dismissed_reason` as one of `false positive`, `won't fix`, `used in tests`, `mitigated` (checked 2026-12-23).
- The page was not checked by eye. It renders from `ActivityLayout` unchanged, and Web tests pass.
