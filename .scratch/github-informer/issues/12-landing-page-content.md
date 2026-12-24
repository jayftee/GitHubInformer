# Landing page content & executive visuals

Type: grilling
Status: resolved
Part of: [GitHub Informer map](../map.md)

## Question

What does the landing page show, and with which visuals, so that an executive grasps the Critical and High exposure across the Watched Repos at a glance?

The user expects concrete suggestions from the agent.

**Already required by the user** (from [Signal classification edge cases](./09-signal-classification-edge-cases.md)):

- These figures, globally across all Watched Repos: **Open PRs**, **Malware Alerts**, **Dependabot vulnerabilities (Critical + High)**, **Code Quality Alerts (Critical/High/Error)**, and **Secret Scanning Alerts**.
- Switchable from the global view to the selected Watched Repo(s).
- **Day-over-day +/−** on every figure, in both views.
- Code Quality kept visually separate from vulnerabilities and malware.
- Not enabled / No data yet repos are excluded from totals; coverage is visible.

Still to decide; cover:

- **Headline**: the single most important message, and how the five figures above are laid out (KPI tiles with delta badges?).
- **Per-repo comparison**: which Watched Repos carry the most Critical/High (ranking, heatmap, treemap…).
- **30-day trend**: from Daily Counts.
- **Freshness**: last-harvested time and the stale warning.
- **Widget choice**: options from what ECharts offers (KPI tiles, gauges, stacked bars, heatmap, treemap, sunburst, line/area); pick the highest-impact set, not a gallery.
- **Drill-down**: where each visual leads (tables with every level).
- **TV/kiosk**: readability at a distance with auto-reload.

Constraints: [Web UI framework](./07-web-ui-framework.md) (Blazor static server rendering, ECharts, Critical/High only in visuals); [Data freshness](./06-data-freshness.md) (Daily Counts, last harvested); visual reference in map Notes (Organization theme, light/dark).

## Answer

Resolved by grilling; the user accepted every suggestion. The landing page, top to bottom:

```
┌──────────────────────────────────────────────────────────────────────────┐
│ [shield] GitHub Informer          Repos: [All 25 ▾]       ☾   user       │
├──────────────────────────────────────────────────────────────────────────┤
│ [VULNERABILITY] [MALWARE] [CODE QUALITY] [SECRETS] [OPEN PRs]  ← tiles    │
│   12 ▲+2          0 ●0      31 ▼−4         2 ●0      17 ▲+3               │
│   Crit 3·High 9   npm only  C1·H8·E22                                     │
│ WHERE IT IS: heatmap, repos × family/level, sorted Critical then High    │
│ 30-DAY TREND: stacked area, Critical + High                              │
├──────────────────────────────────────────────────────────────────────────┤
│ Last harvested 15:20 · coverage per family · No data yet repos · version │
└──────────────────────────────────────────────────────────────────────────┘
```

1. **KPI tiles** (headline). Five tiles: **Vulnerability** (Dependabot Critical + High), **Malware**, **Code Quality** (Critical/High/Error), **Secrets**, **Open PRs**.
   - Each tile: big number, day-over-day delta, a breakdown line (e.g. "Crit 3 · High 9"; "C 1 · H 8 · E 22"; Malware shows "npm only"), and a **30-day sparkline**.
   - Clicking a tile opens its drill-down table.
   - **No gauges**: there is no meaningful maximum.
2. **Delta colours**:
   - Alert tiles: red ▲ = worse, green ▼ = better.
   - Open PRs: grey (neutral).
   - No change: "● 0".
3. **Alarm state**: the **Malware** and **Secrets** tiles turn fully red with a pulsing border whenever their count > 0. These are "act today" signals, legible on a TV across the room.
4. **"Where it is" heatmap**:
   - One row per Watched Repo, sorted by Critical, then High.
   - Columns: Vuln-Critical, Vuln-High, Malware, Code Quality Critical/High, Code Quality Error, Secrets, Open PRs.
   - Colour intensity by count. "—" for Not enabled.
   - Clicking a cell opens the drill-down filtered to that repo and family.
5. **30-day trend**: one ECharts stacked-area chart of **Critical and High summed across Vulnerability and Code Quality**, from Daily Counts. Days when Malware or Secrets were > 0 are marked.
6. **Repo filter**: "All" by default. Selecting one or more Watched Repos recomputes tiles, deltas, sparklines, heatmap rows and trend for that selection. The selection lives in the URL.
7. **Footer strip**: last-harvested time (turns **amber** past `StaleWarningAfterMinutes`), coverage per family ("Code Quality enabled on 21/25 repos"), any **No data yet** repos, and the app version.
8. **TV mode** (`?display=tv`): hides header controls, enlarges text, follows the current light/dark theme, auto-reloads every `AutoReloadIntervalMinutes`. One URL to bookmark on the TV.
