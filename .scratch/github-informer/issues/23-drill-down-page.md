# 23: Drill-down page

Spec: [GitHub Informer spec](../spec.md)

**What to build:** clicking a tile opens a drill-down for that Alert Family showing every level per Watched Repo, and the individual items linking to GitHub.

**Blocked by:** 15 (Vulnerability and Malware tiles), 16 (Code Quality tile), 17 (Secrets tile), 22 (Repo filter in the URL)

**Status:** resolved

- [x] `/alerts` takes `family`, optional `level`, and `repos`; tiles link to it.
- [x] Family tabs and a breadcrumb back to the overview, both keeping the filter.
- [x] Counts-by-repo table: every level (four Severities; Code Quality also Error/Warning/Note), Total, per-repo last-harvested time and stale marker; Not enabled and No data yet rows spelled out.
- [x] Item list: level, repo, number, title linking to the item on GitHub, opened date; `level` narrows it.

## Comments

**Implementation note (ticket 23)**: criteria done in order. The counts table spells out No data yet; Not enabled per repo × family depends on ticket 21, which had not landed on `build/github-informer` at merge time. The hook is the comment in `Components/Pages/Alerts.razor` (render "— {Family} not enabled on this repo" across the level columns), so the third criterion stays open until then.

_Orchestrator note_: resolved with the **Not enabled** row rendering handed to [21: Coverage and failure states](./21-coverage-and-failure-states.md), which introduces that state. The hook is marked in the drill-down page.

_Orchestrator note (verified 2026-12-19)_: the Not enabled part was delivered by [21: Coverage and failure states](./21-coverage-and-failure-states.md): DrillDown marks the row (DrillDownTests.CodeQuality_NotEnabledOnRepo_...) and the shared count table spells it out as "— <family> not enabled on this repo" with no counts or total (CountTableModelDrillDownTests.NotEnabledRowSpellsItOutInsteadOfCountsOrATotal).
