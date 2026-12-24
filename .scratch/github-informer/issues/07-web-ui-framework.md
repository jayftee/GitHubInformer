# Web UI framework

Type: grilling
Status: resolved
Part of: [GitHub Informer map](../map.md)
Blocked by: 03

## Question

Which ASP.NET Core UI model hosts the dashboard on IIS: **Razor Pages**, **MVC**, or **Blazor Server** (or Blazor static SSR with interactive islands)?

Weigh: fit with Windows Integrated auth and group-based authorization; interactivity needed for the repo filter and drill-down; IIS hosting constraints (WebSockets for Blazor Server); team familiarity; simplicity; how it plugs into the layout from [Solution structure](./03-solution-structure.md).

The visual reference app (see map Notes) happens to use Razor Pages, but it is a reference for **look and feel only**. Choose the framework on its merits; whatever is chosen must be able to reproduce that theme, including the light/dark toggle.

## Answer

Resolved by grilling with the user.

- **Framework**: Blazor Web App with **static server rendering only** (no interactive render modes, so no WebSockets or circuits on IIS).
  - Enhanced navigation is on; chart init scripts re-run on Blazor's `enhancedload` event.
  - Filters are bound from the query string (`[SupplyParameterFromQuery]`), satisfying the URL-expressible filter the [Email digest](./04-email-digest.md) needs.
  - Chosen over Razor Pages: equally simple to host, and its components can render HTML outside ASP.NET. The Cli renders the Digest's count tables with the same components via `HtmlRenderer`.
- **Charts**: **Apache ECharts** (Apache-2.0), vendored in `wwwroot`. The server embeds chart data as JSON; a small init script draws it. ECharts' light/dark themes follow the `data-theme` toggle.
  - Rejected: Google Charts (its terms forbid self-hosting, so it needs runtime calls to Google); Blazor chart component libraries (need interactive mode).
- **Front-end assets**: Bootstrap 5.3.3, Organization theme CSS, `theme.js` (from the visual reference), and ECharts vendored in `wwwroot`. No npm or bundler step; no JS framework.
- **Audience & visuals**: the landing page is a high-impact **executive** view.
  - Executive visuals show **Critical and High only**.
  - Medium and Low appear in **tables** (drill-down and Digest), where all four Severities stay separate.
  - Which widgets are used is decided in [Landing page content & executive visuals](./12-landing-page-content.md).
- **Trends**: 30-day trend visuals built from Daily Counts are **in scope** (redraws scope; was out of scope).
- **Digest**: tables and deltas only; no server-rendered chart images.
- **Auto-reload**: a small client script reloads the page every `AutoReloadIntervalMinutes` (Web `appsettings.json`), so a TV or kiosk display stays current.

_Refined by [Dashboard layout & repo filter](./08-dashboard-layout-and-filter.md)_: ECharts draws the **sparklines and the 30-day trend**. The "Where it is" heatmap is a server-rendered **HTML table** with per-column colour intensity: ECharts' single colour scale per chart would paint Open PRs in alarm colours. ECharts version pinned at **6.1.0**.
