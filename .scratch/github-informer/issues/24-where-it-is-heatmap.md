# 24: "Where it is" heatmap

Spec: [GitHub Informer spec](../spec.md)

**What to build:** the landing page shows which Watched Repos carry the exposure, as a heatmap whose every cell leads to the detail.

**Blocked by:** 21 (Coverage and failure states), 23 (Drill-down page)

**Status:** resolved

- [x] A server-rendered HTML table (not an ECharts heatmap). Rows: Watched Repos sorted by Critical, then High. Columns: Vuln Critical, Vuln High, Malware, Code Quality Critical/High, Code Quality Error, Secrets, Open PRs.
- [x] Cell colour intensity relative to the column maximum, using that column's own per-theme colour; zero cells muted.
- [x] Not enabled cells hatched "—"; stale repos italic with a marker.
- [x] Every cell links to the drill-down filtered to that repo, family and level.
