# 42: Tally cards in the heatmap's column order

Spec: [GitHub Informer spec](../spec.md)

**What to build:** the five tally cards (KPI tiles) follow the same order as the "Where it is" heatmap columns set in
[issue 41](./41-dashboard-wording-and-polish.md), so the two read left to right the same way: the act-today
signals first.

**Blocked by:** None (can start immediately)

**Status:** resolved

**Released as:** version 1.1.1 (`<Version>` in `Directory.Build.props`, shown in the footer).

- [x] Tally cards ordered Malware, Secrets, Vulnerability, Code Quality, Open PRs (were Vulnerability, Malware, Code Quality, Secrets, Open PRs). (`Home.razor`)
- [x] Spec updated: the five KPI tiles are listed in the new order, noted as the heatmap's column order. (`spec.md`)
- [x] Version bumped to 1.1.1. (`Directory.Build.props`, `TOOLSET.md`)

**Verification (2026-12-20, developer machine):**

- Verified: no style or test depends on tile position (no `nth-child`/`first-child`-style selectors); the full suite (207 tests, Release) passes.
- Found in production review of 1.1.0, deployed on the Organization server.

**Not changed (decided):**

- The time zone label reads `CCST` in production: the Organization servers run on Windows' "Canada Central Standard Time" (Saskatchewan, UTC−6, no daylight time) while the new Organization zone settles. That is the server's real zone, so the label is correct; it will read `AST` once the servers move to Windows' `Organization Standard Time`, as accepted in issue 41.
