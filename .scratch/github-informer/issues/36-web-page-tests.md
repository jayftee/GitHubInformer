# 36: Web page tests

Spec: [GitHub Informer spec](../spec.md)

**What to build:** every dashboard page and URL option is proven over HTTP: what an Authorized User sees for each data state, and where every link leads.

**Blocked by:** 35 (Web test harness)

**Status:** ready-for-agent

- [ ] Landing page: the five tiles show the headline values, breakdowns and deltas from seeded Daily Counts; the heatmap rows are sorted by Critical then High; the 30-day trend and sparklines receive the expected series data; the freshness strip shows last-harvested time, coverage and No data yet / stale repos.
- [ ] Repo filter: `repos` (one, several, unknown names, none) narrows every figure, and every internal link carries the current filter.
- [ ] Drill-down `/alerts`: each `family`, single and multiple `level` values, item links to GitHub, per-repo last-harvested time and stale marker, Not enabled and No data yet rows spelled out.
- [ ] TV mode: `display=tv` hides header controls and is carried by every link and by the repo-filter form.
- [ ] Alarm state: the Malware and Secrets tiles carry the alarm class only when their count is above 0.
- [ ] Freshness: the stale warning appears exactly when the last Harvest is older than `StaleWarningAfterMinutes`.