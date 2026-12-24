# 41: Dashboard wording and polish (nitpicks), heatmap columns and sort, TV mode button, repo filter Clear

Spec: [GitHub Informer spec](../spec.md)

**What to build:** a round of small dashboard fixes on branch `nitpick/ui-wording`: consistent, unabbreviated wording with
sentence-case capitalisation (the dashboard is a desktop/TV app, not mobile, so there is room for full words); the
heatmap's Code Quality columns split to mirror Vulnerability, its columns reordered by urgency and its rows sorted by
those columns in order; the last Harvest time moved next to the page title with its time zone; a clearer label for the
per-family "Coverage"; a button to enter and leave TV mode; and a Clear button in the repo filter.

**Blocked by:** None (can start immediately)

**Status:** resolved

**Released as:** version 1.1.0 (`<Version>` in `Directory.Build.props`, shown in the footer).

### Tally cards (KPI tiles)

- [x] Breakdown lines under the numbers use full words and sentence case: `Critical 0 · High 12` (was `Crit`), `Critical · High · Error` for Code Quality (was `C · H · E`), `Only npm dependencies` (was `npm dependencies only`; reordered so lowercase "npm" is not capitalised), `Provider tokens + generic secrets`, `All authors`. (`Home.razor`)
- [x] The `KpiTile.Breakdown` doc example matches (`Critical 3 · High 9`). (`KpiTile.razor`)

### "Where it is" heatmap

- [x] Column headings unabbreviated, sentence case: `Vulnerability critical`, `Vulnerability high` (were `Vuln Critical`, `Vuln High`). Column keys unchanged, so links and colours keep working. (`HeatmapColumn.cs`, `HeatmapTests.cs`)
- [x] The combined `Code Quality C/H` column split into `Code quality critical` and `Code quality high`, mirroring the Vulnerability columns; `Code Quality Error` removed from the heatmap (still on the tally card and the drill-down). Collector and database unchanged: every Code Quality level was already stored separately. New keys `code-quality-critical` / `code-quality-high` coloured like their Vulnerability counterparts. (`HeatmapColumn.cs`, `dashboard.css`)
- [x] Column order: Malware, Secrets, Vulnerability critical, Vulnerability high, Code quality critical, Code quality high, Open PRs. (`HeatmapColumn.cs`)
- [x] Rows sort like a SQL `ORDER BY` on every displayed column in display order, each descending, then repo name ascending; a Not enabled cell (—) sorts below zero. Replaces "Critical, then High". Spec user story 12 updated. (`Heatmap.cs`, `HeatmapTests.cs`, `spec.md`)
- [x] The four Vulnerability / Code quality headings break onto two lines after `Vulnerability` / `Code quality`: a `\n` in the label, shown by `white-space: pre` on data column headings only; each line stays centred. (`HeatmapColumn.cs`, `dashboard.css`)
- [x] Cell tooltips show the heading on one line (`\n` replaced by a space). (`RepoHeatmap.razor`)

### Last harvested time

- [x] `Last harvested: <time> <zone>` moved from the bottom freshness strip to the page head, right after the `Overview` title, bottom (baseline) aligned with it, 2rem apart; the Repos filter stays on the right. Same size and colours as before; the time still turns orange when the data is stale. New component `LastHarvested.razor`; `.page-title-group` and `.last-harvested*` rules in `dashboard.css`; TV mode enlarges it like the strip.
- [x] The stale warning ("⚠ data may be out of date …") stays in the bottom strip, not moved. (`FreshnessStrip.razor`)
- [x] The server time zone is shown abbreviated (`EST`, `EDT` in daylight time), with the full name on hover (`<abbr title="Eastern Standard Time">`). `HarvestTime.ZoneName` picks the standard or daylight name for the Harvest time; `HarvestTime.ZoneAbbreviation` takes its initials (`UTC` for UTC), since Windows gives no abbreviations. Tests in `HarvestTimeTests.cs`.

### Freshness strip

- [x] `Coverage:` renamed `Enabled in:` (e.g. `Enabled in: Vulnerability 34/34 · Code Quality 31/34`): it counts repos where the Alert Family is enabled, out of repos with data, not repos reached. The per-item tooltip already said so. (`FreshnessStrip.razor`)

### TV mode

- [x] Round TV button left of the theme toggle, same style; it links to the same page with `display=tv`, keeping repo filter, Signal and Levels. Own line-art retro TV icon (antennas, screen, knobs), not a stock image. (`MainLayout.razor`, `app.css`)
- [x] TV mode hides the header and the breadcrumb completely (as the prototype did), so the enlarged text no longer enlarges the header and the figures get the whole screen. The footer stays; the page head (title, Last harvested, Repos filter) stays. No logo in TV mode. (`MainLayout.razor`)
- [x] "Exit TV mode (Esc)" button at the right of the footer: the same TV icon crossed by a thicker (3 vs 2) red slash in the alarm colour (`--sig-alarm`); it links back without `display=tv`. The icon drawing is shared by both buttons (`TvIcon`). (`MainLayout.razor`, `app.css`)
- [x] The footer is no longer pinned to the bottom of the screen: it scrolls with the content and sits after the page (at the bottom of the screen only when the page is short), in both modes; in TV mode, scroll down to reach the exit. Content and footer share one scrolling area (`.app-scroll`); the header stays fixed. (`MainLayout.razor`, `app.css`)
- [x] Esc leaves TV mode by following that link. (`js/tvmode.js`)
- [x] `DashboardQuery.TvToggleHref(path)` builds the toggle link (overview path `./`, never an empty href). Test in `DrillDownTests.cs`.
- [x] Header round buttons do not shrink in a cramped header (`flex: 0 0 auto`). (`app.css`)
- [x] `docs/operations.md` TV PC step says how to enter (`?display=tv` or the button) and leave TV mode (footer button, after scrolling to the end of the page, or Esc).

### Repo filter

- [x] `Clear` button between `Apply` and `All repos`: unticks every repo checkbox in the browser, without navigating, so a few repos can be picked from scratch. (`RepoFilterForm.razor`, new `js/repofilter.js`)
- [x] `Apply` is disabled while no repo is ticked (tooltip: "Tick at least one repo, or use All repos"), because submitting no repos means every repo. (`js/repofilter.js`)

**Verification (2026-12-20, developer machine):**

- Verified: the solution builds with 0 warnings; the full suite (207 tests, Release) passes, including the new `HarvestTimeTests`, the `TvToggleHref` test and the heatmap sort test. The sort test replays the production example (`repo15` with a Secret first, then `repo3`, then `repo28`, whose Vulnerability high tie with `repo4` is broken by Code quality critical), plus alphabetical clean repos and a Not enabled cell sorting last; the old Critical-then-High sort fails it. Edited files keep their original BOM/line endings.
- Verified visually on static pages that use the app's real CSS and scripts (the running app could not be signed into from the agent session: Windows authentication has no credentials there): two-line heatmap headings stay centred; `Last harvested … EST` sits after the title on its baseline, orange when stale; the TV and theme buttons render as matching 32px circles; the footer's exit button shows the TV crossed by the red slash; on a long page the footer is out of view until scrolled to the end, on a short page it sits flush at the bottom of the screen; `Clear` unticks all and disables `Apply`, ticking one re-enables it.
- **To confirm in the running, signed-in app:** the page head layout at real widths, TV mode round trip through enhanced navigation, the repo filter on the alerts page, and the new heatmap column order, colours and row order on production data.
- Deployed by hand for testing (2026-12-20) from `artifacts\GitHubInformer-1.0.0-98c8ea8-dirty.zip`; the first package (before the heatmap columns and sort) was reviewed in production, which led to those changes; the second package (heatmap) was reviewed too, which led to the TV mode rework (header and breadcrumb hidden, exit in the footer); the third package (always-visible footer) was reviewed too, which led to the footer scrolling with the page.

**Not changed (decided):**

- The Digest (email and text) and the Cli `snapshot` output still say `Coverage: … repos enabled`; renaming them to `Enabled in:` was offered and left open.
- The zone abbreviation stays initials-only (no UTC offset).
- Heatmap headings keep sentence case (`Code quality critical`) and `Open PRs`, per the wording rule above.
