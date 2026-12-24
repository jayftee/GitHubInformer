# 37: Web component tests and Web back in the quality gate

Spec: [GitHub Informer spec](../spec.md)

**What to build:** the Web project meets the same quality bar as the backend (at least 80% line coverage, no method above CRAP 15), with component-level tests for the edge cases that are awkward to reach through full pages, and the gate checks Web again.

**Blocked by:** 35 (Web test harness)

**Status:** ready-for-agent

- [ ] bUnit tests for the Web components: tiles (null value shows "—", each delta direction and tone), heatmap cells (zero, maximum, Not enabled, stale), freshness strip states, sparkline and trend data attributes, breadcrumb, repo-filter form hidden fields.
- [ ] `quality.ps1` no longer excludes Web; Web is checked at ≥ 80% and CRAP ≤ 15, and the spec's quality-bar note and TOOLSET.md are updated to say so.
- [ ] Run after ticket 36 has merged if both are in flight, so the gate reflects page and component tests together; the full gate passes.