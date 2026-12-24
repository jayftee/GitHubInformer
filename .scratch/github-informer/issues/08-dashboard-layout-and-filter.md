# Dashboard layout & repo filter

Type: prototype
Status: resolved
Part of: [GitHub Informer map](../map.md)
Blocked by: 07, 12

## Question

How should the dashboard look and behave, in practice? The content is decided; this prototype tests its look and feel.

Prototype:

- the **landing page** exactly as decided in [Landing page content & executive visuals](./12-landing-page-content.md): five KPI tiles with deltas and sparklines, the Malware/Secrets alarm state, the heatmap, the 30-day stacked area, the footer strip, and TV mode (`?display=tv`);
- the **drill-down tables**: Watched Repos × Alert Family × every level (Severity, or Error/Warning/Note for Code Quality), plus Open PR counts and totals, and the item lists with links to GitHub;
- the repo filter (one, several, all) and the URL scheme for it. The selection **must** be expressible in the URL (repo(s) plus Alert Family), because the [Email digest](./04-email-digest.md) and the heatmap cells link to filtered views;
- per-repo stale markers in the tables (see [Data freshness](./06-data-freshness.md)).

Open look-and-feel questions to settle by reacting to the prototype: severity and alarm colours in light and dark themes, tile and heatmap sizing on a laptop vs a TV, and the drill-down navigation (separate page vs panel).

Built with Blazor static server rendering + Apache ECharts, as decided in [Web UI framework](./07-web-ui-framework.md).

Match the visual reference app's look (see map Notes): Organization theme tokens, light/dark toggle, Bootstrap styling, and the header/breadcrumb/footer shell. The dashboard should look like a sibling of that app. Severity colours and charts must stay legible in both themes.

## Comments

**Prototype built (2026-12-19)**: branch `prototype/dashboard-layout`, commit `4b7729e` (throwaway, never merged).

- Project: `src/GitHubInformer.Web.Prototype`. Blazor static SSR, ECharts 6.1.0, Organization theme assets copied from the visual reference, fake in-memory data (25 repos, 30 days).
- Run: `dotnet run --project src/GitHubInformer.Web.Prototype --launch-profile http`, then open `http://localhost:5049/`.
- URL switches:
  - `?variant=A|B|C`: A Executive grid (as decided) · B Command centre (TV-first; trend leads, alarm tiles stacked) · C Repo-first (number banner, ranked repo bars, no heatmap).
  - `?scenario=alarm|calm|stale`, `?display=tv`, `?repos=…`.
  - Drill-down at `/alerts?family=…&level=…`.
  - A floating bar (and ← →) switches variants and scenarios.
- Verified in a browser:
  - Light and dark themes, family-coloured sparklines, the alarm state.
  - The HTML-table heatmap with per-column colours and "—" for Not enabled.
  - Trend with shaded Malware/Secrets spans.
  - Enhanced navigation re-initialising the charts.
  - Drill-down with every level and stale markers.
- Prototype finding: the heatmap is an **HTML table**, not an ECharts heatmap. ECharts uses one colour scale per chart, so PRs would be painted in alarm colours; the table also keeps real links and works without JavaScript.

## Answer

**Verdict: Variant A (Executive grid).** The user compared A, B (Command centre) and C (Repo-first) in the running prototype and chose A. The layout from [Landing page content & executive visuals](./12-landing-page-content.md) is confirmed as built.

Validated by the prototype and carried into the spec:

- **Layout**: page title + repo filter → five KPI tiles → "Where it is" heatmap → 30-day trend → freshness strip.
- **Tiles**: family-coloured left border and sparkline. Malware and Secrets go full alarm red with a pulsing border when > 0, with a static outline under `prefers-reduced-motion`.
- **Heatmap**: an **HTML table** with per-column colour intensity (`color-mix`), real links per cell, hatched "—" for Not enabled, italic + dot for stale repos. Not an ECharts heatmap: one colour scale per chart would paint Open PRs in alarm colours.
- **Trend**: ECharts stacked area (Critical, High). Malware/Secrets episodes are **shaded spans with one label each**, not per-day lines. Legend at top-left.
- **Drill-down**: a **separate page** `/alerts?family=…&level=…&repos=…`.
  - Family tabs and a breadcrumb back to the overview.
  - A counts-by-repo table with every level, a Total, and per-repo last-harvested time / stale marker. "No data yet" and "not enabled" rows are spelled out.
  - An item list linking to GitHub.
- **URL scheme**: `repos` repeated per Watched Repo, plus `family`, `level`, and `display=tv`. The repo filter is a plain GET form (works with no JavaScript). Every link carries the current filter.
- **Colours**: severity and signal colours are defined per theme (light/dark) as CSS variables on top of the Organization tokens. Deltas: red ▲ worse, green ▼ better, grey for Open PRs. Charts re-theme on toggle.
- **Blazor static SSR**: chart init re-runs on `enhancedload`; the stored theme is re-applied after enhanced navigation; a theme toggle bound once. All confirmed working.
- **Assets**: Bootstrap 5.3.3, Organization theme CSS, Acumin/Montserrat fonts, `theme.js`, and ECharts **6.1.0** are copied into `wwwroot`.

Not carried over: variants B and C, the prototype switcher bar, the fake data, and the disabled analyzers. All of these stay on the `prototype/dashboard-layout` branch only.
