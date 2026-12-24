# 43: Digest and Cli match the 1.1 dashboard (wording, time zone, family order)

Spec: [GitHub Informer spec](../spec.md)

**What to build:** the Digest (email and text) and the Cli `snapshot` output still read as dashboard 1.0. Bring them in
line with what [issue 41](./41-dashboard-wording-and-polish.md) and [issue 42](./42-tally-cards-heatmap-order.md)
changed on the dashboard, so a reader sees the same labels, the same time zone and the same family order everywhere.
None of 1.1.0/1.1.1 changed the Digest's content; these are the gaps that remain.

**Blocked by:** None (can start immediately)

**Status:** resolved

**Released as:** version 1.1.2 (`<Version>` in `Directory.Build.props`, shown in the footer).

### Tasks

Ordered so the shared order changes first and every output picks it up before its own wording is touched.

- [x] **Family order everywhere:** reorder `Signal.All` (`src/GitHubInformer.Core/Signal.cs`) to Malware, Secrets, Vulnerability (Dependabot), Code Quality, Open PRs, the heatmap's column order. It drives the Digest email table and its text lines (`CountTableModel`), the Cli `snapshot` table, and the dashboard drill-down page's family links (`Alerts.razor`).
- [x] **"Enabled in" order:** reorder `SnapshotCounts._alertFamilies` (`src/GitHubInformer.Core/SnapshotCounts.cs`) to Malware, Secrets, Dependabot, Code Quality, so the coverage line lists families in the same order on the dashboard, the Digest and the Cli.
- [x] **Row sort, Digest table and text:** repo rows follow the heatmap's rule instead of `counts.Repos` order: a SQL-like `ORDER BY` on every column the Digest shows, in display order (after the reorder above: Malware, Secrets, Vulnerability Critical/High/Medium/Low, Code Quality Critical/High/Medium/Low/Error/Warning/Note, Open PRs), each descending, a Not enabled cell below zero, then repo name ascending. The "All Watched Repos" totals row stays first; No data yet repos (no cells) come last, by name. Share one comparer with `Heatmap.From` rather than a second copy of the rule. (`src/GitHubInformer.Components/CountTableModel.cs`, `src/GitHubInformer.Core/Heatmap.cs`)
- [x] **Row sort, Cli `snapshot`:** same rule, if its table lists repos in configuration order today. (`src/GitHubInformer.Cli/SnapshotTable.cs`)
- [x] **Coverage wording, Digest email:** `Coverage: … repos enabled.` becomes `Enabled in: Malware 34/34, Secrets 34/34, …`, keeping the `— = Not enabled, excluded from totals.` note. (`src/GitHubInformer.Cli/DigestEmail.razor`)
- [x] **Coverage wording, Digest text:** same change. (`src/GitHubInformer.Cli/DigestText.cs`)
- [x] **Coverage wording, Cli `snapshot`:** same change; it also prints raw family keys (`dependabot 34/34`), so switch to `Signal.LabelOf` like the Digest. (`src/GitHubInformer.Cli/SnapshotTable.cs`)
- [x] **Time zone after "Last harvested", Digest email and text:** append the abbreviation from `HarvestTime.ZoneAbbreviation` for the Digest's own time zone (`DigestContent.TimeZone`), e.g. `Last harvested: 2026-12-20 07:24 CCST`; the email puts the full `HarvestTime.ZoneName` in an `<abbr title>` like the dashboard. Nothing after `never`. (`DigestEmail.razor`, `DigestText.cs`, `DigestContent.cs`)
- [x] **Time zone after "Last harvested", Cli `snapshot`:** same, in the zone it already formats times in. (`SnapshotTable.cs`)
- [x] **Tests:** update the assertions that pin the old text or order (`tests/GitHubInformer.Cli.Tests/DigestSendTests.cs`: the `Last harvested:` lines and the family-ordered table/text lines; `SnapshotCommandTests.cs`); add one case each for the `Enabled in:` line, the zone suffix (Digest with a fixed custom time zone, as in `HarvestTimeTests`), and the Digest row sort (a tie broken by a later column, totals first, No data yet last).
- [x] **Docs:** update any sample Digest or Cli output that shows `Coverage:` or the old family order (`docs/operations.md`, `TOOLSET.md`, spec).
- [x] Release as 1.1.2 (`<Version>` in `Directory.Build.props`, `TOOLSET.md`), commit, publish, fast-forward `main`.

**Verification (2026-12-20, developer machine, branch `issue/43-digest-cli-match-dashboard`):**

- Implemented: one shared rule, `RepoOrder.Sort` (`src/GitHubInformer.Core/RepoOrder.cs`), now used by the heatmap, the Digest table (and so its text) and the Cli `snapshot`; `Heatmap.From` lost its private copy. The Cli table also lists its columns in `Signal.All` and Level order (it used "first-seen order"), which the row sort needed.
- Verified: clean build with 0 warnings; the full suite (209 tests) passes. New Digest tests: rows sorted with Secrets outranking Vulnerability, a Vulnerability High tie split by Code Quality Critical, totals first and No data yet last, in both HTML and text (configuration order fails it); families in the new order in the table header; `Enabled in: Malware 2/2, Secrets 2/2, Vulnerability 2/2, Code Quality 1/2` in HTML and text; `Last harvested: 2026-12-19 05:50 CCST` (text) and `<abbr title="Canada Central Standard Time">CCST</abbr>` (HTML) for a fixed UTC−6 zone named like production's. The Cli test now expects the `Enabled in:` line with family names.
- Spec updated: user story 2 lists the headline figures in the new order; the Digest table section states the family order and row sort; the freshness strip description matches issue 41 (Last harvested beside the title, "Enabled in").
- Not covered by its own test: the Cli `snapshot` row sort and its zone suffix (the shared rule is tested through the Digest and the heatmap).
- Tested on the Organization server before release (2026-12-20): Digest and Cli output confirmed as intended.
- Left as is (not in a task): the Cli line `Not enabled on <repo>: code-quality` still prints raw family keys.

**Out of scope (decided):**

- The Digest table keeps every Level per family (Critical, High, Medium, Low; Error, Warning, Note), unlike the heatmap's selected columns: the email is the full record. Code Quality Error stays there, on the Code Quality tally card and in the drill-down. Confirmed 2026-12-20: "what is there is fine", only the column order and the sorting rule change.
- The zone abbreviation stays initials-only.
