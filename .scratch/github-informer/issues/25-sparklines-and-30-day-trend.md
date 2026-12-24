# 25: Sparklines and 30-day trend

Spec: [GitHub Informer spec](../spec.md)

**What to build:** every tile carries a 30-day sparkline, and the landing page shows a 30-day stacked-area trend of Critical + High with the Malware/Secrets episodes marked.

**Blocked by:** 19 (Page shell, Organization theme, light/dark and banner), 20 (Daily Counts, deltas and purge)

**Status:** resolved

- [x] Apache ECharts 6.1.0 copied into the web root; the server embeds chart data as JSON and a small script draws it.
- [x] Each tile has a sparkline of its headline series from the last 30 Daily Counts.
- [x] Trend: stacked area of Critical and High across Vulnerability + Code Quality, legend top-left, Malware/Secrets episodes as shaded spans with one label each.
- [x] Charts re-theme when the light/dark toggle flips and re-initialise after Blazor enhanced navigation.
