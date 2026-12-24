# 08: Digest sends the exports

Spec: [Activity page spec](../spec.md) (user stories 18–20; "Digest", "Cli")

**What to build:** `digest send [--period <value>] [--open]` emails a short plain-text Digest carrying the Activity
Export for the period, the Open Items Export, or both. The Cli can be scheduled several times, once per wanted
period. The HTML Digest goes away.

**Blocked by:** 07

**Status:** resolved

- [x] `--period` takes exactly the Period Selector's values and attaches the Activity Export; `--open` attaches the
      Open Items Export. Neither, an unknown value or an unknown option: usage error, exit code 2.
- [x] The attachments are the same workbooks the dashboard downloads (shared builder, same file names).
- [x] Subject names what is attached, e.g. `GitHub Informer: activity yesterday (2026-12-22) + open items`.
- [x] Plain-text body: the period, headline numbers for what is attached (remediated, dismissed, PRs merged, net
      change; open totals), the harvest time and time zone, a stale warning when applicable, and links to the Overview
      and the Activity page (with the period).
- [x] Always sent, even when everything is zero.
- [x] Removed: the HTML body, the inline banner, the Digest's Razor template and HTML rendering path, and any
      Digest-only code or settings left unused (shared components the Web still uses stay).
- [x] Usage text, `docs/operations.md` and the original spec's Digest section updated. The runbook documents three
      example scheduled tasks: daily 07:00 `--period yesterday --open`; Sundays 07:00 `--period last-week`; the 1st of
      the month 07:00 `--period last-30-days`.
- [x] Glossary: **Digest** redefined (exports emailed on a schedule, chosen per run).
- [x] Tests: option parsing and usage errors; each combination attaches the right files; subject and body content;
      the stale warning.

### Verification (2026-12-23, developer machine, branch `ticket/08-digest-sends-exports`)

- Implemented:
  - `digest send [--period <value>] [--open]`. `DigestRequest.TryParse` reads the options: `--period` takes exactly
    the Period Selector's values (`Period.TryParse`, case-insensitive) and attaches the Activity Export; `--open`
    attaches the Open Items Export. Neither, a missing or unknown period, an unknown option, or an option given twice
    writes `<reason> Usage: digest send [--period today|yesterday|this-week|last-week|this-month|last-30-days] [--open]`
    to standard error and exits with 2; nothing is sent. The runner's usage line lists the same syntax.
  - `DigestComposer.ComposeAsync(request)` reads the latest Snapshot (and, with `--period`, the Activity since the
    period start) once, then attaches `ActivityExport.Build(...)` and/or `OpenItemsExport.Build(...)` for all Watched
    Repos: the dashboard's builders, so the same workbooks and `ExportFileName` names
    (`GitHubInformer-activity-yesterday-2026-12-22.xlsx`, `GitHubInformer-open-2026-12-23-0700.xlsx`). It calls
    `Build` rather than `BuildAsync` so the same read also feeds the body's `ActivityReport`.
  - Subject: `GitHub Informer: activity yesterday (2026-12-22) + open items`; a multi-day period shows its days
    (`activity last week (2026-12-13 to 2026-12-19)`, an ongoing one ends today); ` · data may be out of date` is
    appended when stale (kept from the old Digest).
  - Plain-text body only (`DigestText`): the period (`Activity, Yesterday: 2026-12-22`, the page's `Describe`) with
    the Activity page's tiles (Remediated, Dismissed, PRs merged, New alerts, Net change signed, each with its
    breakdown), the "history starts on" note when applicable and the attachment's name; the open totals per Signal
    (`Not enabled` when enabled on no repo with data) and the attachment's name; `Last harvested: <time> <zone name>`;
    the stale warning; No data yet repos; links to the Overview and the Activity page (`activity?period=<value>`, or
    no period with `--open` alone). Always sent, also when everything is zero or before any Harvest.
  - Removed: the HTML body, the inline banner (`Resources\banner-email-600.png`), `DigestEmail.razor`,
    `_Imports.razor`, the `HtmlRenderer` path and the old count-table `DigestText`. The Cli is no longer a Razor
    project (`Microsoft.NET.Sdk.Worker`, so it no longer needs the ASP.NET Core runtime) and references Exports
    instead of Components. In `GitHubInformer.Components`, what only the Digest used is gone: `EmailStyles`,
    `DashboardLinks`, `CountTableModel.ForDigest` with the multi-family grouped header, `CountTable`'s `InlineStyles`
    and `HideUnchangedDeltas`, per-cell deltas, links and the Not enabled dash, `CountRow.IsTotal`/`Filter`,
    `CountColumn.Tone` and `DeltaBadge.InlineStyles`. `CountTable` (drill-down) and `DeltaBadge`/`DeltaTone`
    (Overview) stay; no project was removed, so `quality.ps1`'s list is unchanged.
  - Docs: `docs/operations.md` (hosts table, runtime prerequisite: the Cli now needs only the .NET Runtime, manual
    check command, step 7 rewritten with the options, exit code 2, and the three example scheduled tasks: daily 07:00
    `--period yesterday --open`, Sundays 07:00 `--period last-week`, the 1st 07:00 `--period last-30-days`, the
    monthly one through `schtasks.exe` since `New-ScheduledTaskTrigger` has no monthly trigger); the original spec
    (solution summary, a note on user stories 48–53, modules table with Exports, "Cli and Digest" rewritten, runbook
    step 7, out-of-scope line); `GLOSSARY.md` **Digest** redefined; stale Digest mentions in `RepoOrder` and
    `SnapshotCounts` comments.
- Verified: `dotnet build GitHubInformer.slnx -c Release --no-incremental` 0 warnings; `dotnet test` 362 passed;
  `quality.ps1` passed (Cli 97.9%, Components 98.0% line coverage, no method above CRAP 15).
- Tests (`DigestSendTests`, real Harvests into SQLite, capturing mailer): usage errors (none, `--period` without or
  with an unknown value, `--period --open`, unknown option, duplicates) exit 2 and send nothing; each of the six
  periods attaches only its Activity Export with the literal file name; `--open` alone; both, in order; the
  attachments are xlsx workbooks with the expected sheets and items; sender/recipients/Reply-To; subject per
  combination; body is plain text only; headline numbers for seeded Activity; open totals with Not enabled; harvest
  time with the zone name and both links; Activity link without period for `--open`; stale warning in body and
  subject; sent before any Harvest and when all zero; settings, relay failure and cancellation paths kept.
  `CliApplicationTests` use `--open`. Components: new rendering tests for `CountTable` (drill-down headers and links,
  counts, totals, time zone, stale and No data yet rows) and `DeltaBadge`, which the Digest's rendering used to cover.
- Choices and limits:
  - The body lists New alerts too (the ticket names remediated, dismissed, PRs merged and net change): Net change
    reads `New n − closed m`, so New alerts gives it context; all five are the page's tiles.
  - Exports cover all Watched Repos (no repo filter option), as the Digest always did.
  - Not verified against the real relay or in a mail client; checked through the capturing mailer and the pickup
    folder test.

### Review fixes (2026-12-23, branch `review-fixes`)

Fixed after the two-axis code review of `f8e75bb...activity-page`:
- UTF-8 BOM added to the 22 `.cs` files added or changed on the branch without it (`.editorconfig`: `utf-8-bom`).
- Blank comment and actor: `Activity` turns a blank `Comment` or `Actor` into null for every family (Dependabot, Code
  Quality, Secrets, and rows read from the store); the feed's "No comment" flag and the row tint both use
  `IsDismissedWithoutComment`. Tests: a blank Code Quality and a blank Secrets comment.
- Kept-since note: shown only when the period starts before the retention start (`SharedSettings.RetentionStart`, now −
  `HistoryRetentionDays` in the server time zone), no longer from the oldest Activity kept; one sentence
  (`ActivityReport.KeptSinceNote`, "Activity kept since …") for the page, the Activity Export and the Digest. The store
  no longer reads the oldest Activity. Tests in Core, Exports and the Digest, both ways.
- Duplication: `GitHubSettings.ToWatchedRepos()`; one Activity read path, `ActivityReport.ReadAsync`, and
  `ActivityExport.Build` takes the report, so the Digest builds it once; `Period.Dates` shared by `Describe` and the
  Digest subject; `DashboardQuery.ActivityHref` reuses `Href`; `FetchActivityAsync` drops items closed before the
  retention start once (before asking who merged a PR) and `GetPagesUpdatedSinceAsync` is inlined; `SaveActivityAsync`
  lists open items with `Signal.ItemsOf`; `ExportScope` shares the last-Harvest, Exported and stale lines;
  `SnapshotCounts.OpenTotal` holds the Digest's open-total logic.
- Names: `PullRequestUser` → `GitHubAccount`, `ActivityTileDefinition.Counts` → `Column`; "history" no longer names
  Activity (note text, CSS class `kept-since-note`, store doc); `GLOSSARY.md` names the closed PR outcome "Closed (not
  merged)".
- `Mitigated` column kept: GitHub documents `mitigated` as a code scanning `dismissed_reason` (see ticket 04).
- Specs: the decisions accepted at review recorded inline in the Activity spec; the GitHub Informer spec's user story
  42, retention (31) and rate budget (10 minutes plus closed-item requests) amended.
- Verified: `dotnet build GitHubInformer.slnx -c Release --no-incremental` 0 warnings; `dotnet test` 369 passed;
  `quality.ps1` passed (Core 98.2%, Data 98.5%, GitHub 95.6%, Exports 99.0%, Cli 97.9% line coverage, no method above
  CRAP 15).
- Behaviour notes: the Activity page now reads the Snapshot before the Activity (was after); a merged PR's
  `GET pulls/{n}` now runs after the closed lists rather than right after the PR list. Same requests, same results.
- Not changed: the `HistoryRetentionDays` setting keeps its name (it also covers Daily Counts, and renaming would break
  existing configuration files).
