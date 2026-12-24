# 44: Show every level on the dashboard, and split Open PRs by who opened them

Spec: [GitHub Informer spec](../spec.md)

**What to build:** reviewers find the dashboard misleading next to the Digest: the dashboard shows only Critical and High
while the Digest shows every level. Two changes were requested (2026-12-20):

1. **Every level on the dashboard:** add the missing levels (Medium, Low; Code Quality's Error, Warning, Note) to the
   web dashboard, and add Medium and Low to the tally cards.
2. **Open PRs split by author:** two, ideally three, PR figures instead of one: PRs opened by the **AI Garage**, by
   **Dependabot**, and by **humans**.

This issue starts with research: does the Collector need to change, and can PRs truly be told apart (prototype below).

**Blocked by:** None

**Status:** resolved

**Released as:** version 1.2.0 (`<Version>` in `Directory.Build.props`, shown in the footer).

**Branch:** `issue/44-every-level-and-pr-split`

### Research findings

**Part 1, every level: no Collector change.** Every level is already collected and stored separately: Dependabot
alerts with all four Severities, Code Quality alerts with all seven levels (Critical, High, Medium, Low, Error, Warning,
Note), in both the alert items and the Daily Counts (issue 41's research). The Digest already shows them all. This part
is dashboard-only (Web, plus `HeatmapColumn`/`Signal` display rules in Core).

**Part 2, PR split: the Collector must change.**

- The Collector reads `GET /repos/{owner}/{repo}/pulls?state=open` but keeps only `number`, `title`, `html_url` and
  `created_at` (`src/GitHubInformer.GitHub/PullRequestItem.cs`, `src/GitHubInformer.Core/OpenPr.cs`). The author is
  discarded, so nothing stored today can split PRs.
- The same response already carries the author (`user.login`, `user.type`) and the branch (`head.ref`): **no new API
  call, no new token permission, no extra rate budget.**
- What changes: keep the author on `OpenPr`; store it (SQLite schema for open PR items); count Open PRs per author
  category as Levels of the Open PR family in the Daily Counts (today a single `All` level); the dashboard, the Digest
  and the Cli show the split.
- History: Daily Counts before the change only have the PR total, so the per-category sparklines and deltas start on
  the first Harvest after deployment (the total keeps its history).
- This reverses a recorded decision: the spec lists "Bot / human PR split" as out of scope and says "every open PR,
  whatever the author. No bot detection"; the glossary's **Open PR** says _Avoid: Bot PR, Human PR_. Both must be
  updated.

**Prototype: PRs can be told apart reliably (2026-12-20, read-only, `gh api`, the 38 Watched Repos).**

Sampled the 100 newest PRs per repo (open and closed): 866 PRs in 37 repos, 2025-03 to 2026-12. 12 were open at the
time (6 Dependabot, 1 governance scanner, 5 human accounts). Authors seen:

| Author (`user.login`, `user.type`) | PRs | Branch (`head.ref`) | What it is |
|---|---|---|---|
| `dependabot[bot]`, Bot | 273 | `dependabot/…` | **Dependabot** version and security updates |
| `security-vulnerability-review[bot]`, Bot | 5 | `org-aig-remediation` | **AI Garage**: titles read "AI Garage: dependency remediation for <repo> — please review" |
| `repo-governance-scanner[bot]`, Bot | 81 | `governance/…` | Org governance automation: "Add repo.json metadata file", "Add MIT License" |
| `Copilot`, Bot | 5 | `copilot/…` | GitHub Copilot coding agent: code fixes, vulnerability fixes |
| `evergreen-for-dependabot[bot]`, Bot | 7 | `dependabot-<guid>` | Org tooling that turns Dependabot on: "Enable full dependabot capabilities" |
| human accounts, User | the rest | `feature/…`, `fix/…`, … | **Humans**; a few are Copilot-assisted but opened by a person (`alert-autofix-N` from Copilot Autofix for code scanning, `copilot/…`) |

- **Dependabot** and **AI Garage** are each identified exactly by their bot login (`user.type` = Bot). The AI Garage's
  branch `org-aig-remediation` and its "AI Garage:" title prefix agree, but the login is the stable key.
- **Humans** are `user.type` = User. A PR a person opens with Copilot's help (Autofix, Copilot Chat) is authored by
  that person and counts as human: GitHub records no other author.
- **Three more automated sources exist** and fit none of the three requested groups: the governance scanner (the
  most frequent after Dependabot), the Copilot coding agent, and the "evergreen" Dependabot enabler.
- Raw prototype output (human logins included, not committed): session files `open-prs-prototype.json`,
  `all-prs-prototype.json`.

### Decisions (2026-12-20)

1. **Four PR groups**, in this order: **Dependabot**, **AI Garage**, **Other automation**, **Human**.
   `evergreen-for-dependabot[bot]` counts as Dependabot; any other Bot (governance scanner, Copilot coding agent, future
   bots) is Other automation; any User is Human.
2. **Bot logins come from the shared settings** (`githubinformer.shared.json`, `GitHub` section, next to
   `WatchedRepos`), so the exact names are configured, not hard-coded: Dependabot = `dependabot[bot]`,
   `evergreen-for-dependabot[bot]`; AI Garage = `security-vulnerability-review[bot]`. The Collector classifies each PR
   at Harvest and stores its group, so only the Collector reads them.
3. **Tally cards:** the big number counts what matters; the breakdown line below lists **every** level.
   - Vulnerability: big number Critical + High; breakdown Critical · High · Medium · Low.
   - Code Quality: big number **Critical + High** (Error leaves the big number); breakdown all seven levels.
   - Open PRs: big number **Dependabot + AI Garage**; breakdown Dependabot · AI Garage · Other automation · Human.
   - Malware, Secrets: unchanged (single level).
4. **Heatmap: every level is a column** (Malware, Secrets, Vulnerability ×4, Code Quality ×7, Open PRs ×4 = 17), in
   the families' order. **Only the levels a tally card's big number counts are coloured and drive the row sort** (the
   "headline" levels: Malware, Secrets, Vulnerability Critical/High, Code Quality Critical/High, Open PRs Dependabot/AI
   Garage). Every other column shows its count without colour ("there, but not important") and is left out of the sort.
5. The Digest table and text, and the Cli, get the four PR columns; the Digest keeps every level as today.

### Tasks

Collector and storage first, then Core counts and display rules, then each output, then docs. Each task's tests were written with it.

- [x] **Settings:** `SharedSettings.GitHub.PrAuthors` with `Dependabot` and `AiGarage` login lists (defaults as in
  decision 2), bound from the shared settings file and validated (no login in both lists); document it in
  `docs/operations.md` and the shipped `config/githubinformer.shared.json`.
- [x] **Collector, read the author:** `PullRequestItem` keeps `user.login` and `user.type`; `OpenPr` gains the author
  login and its **PR group** (Dependabot, AI Garage, Other automation, Human), classified at Harvest from the settings
  (login lists first, then Bot → Other automation, else Human). Same API call, no new permission.
- [x] **Storage:** `open_pr` gains `author` and `pr_group` columns, added to existing databases with `ALTER TABLE` like
  `harvest.rate_limit_remaining`; rows written before the change read as Human (no author) and are replaced at the
  next Harvest.
- [x] **Counts:** the Open PR family is counted per PR group as its Levels (Daily Counts and Snapshot), replacing the
  single `All` level; `Signal.OpenPrs` lists the four groups as Levels (labels "Dependabot", "AI Garage", "Other
  automation", "Human") with headline Levels Dependabot and AI Garage. Older Daily Counts keep their `All` row: the
  per-group sparklines and deltas start at the first Harvest after deployment (deltas only compare Levels present both
  days, so day one shows no false jump).
- [x] **Headline Levels:** Code Quality's headline becomes Critical + High (drop Error). Check every user of
  `HeadlineLevels`/`HeadlineTotal` (tiles, deltas, sparklines, alarm state, the trend) still reads right.
- [x] **Tally cards:** breakdown lines list every Level (Vulnerability 4, Code Quality 7, Open PRs 4); the Open PRs big
  number is Dependabot + AI Garage. Keep sentence case and full words (issue 41). (`Home.razor`)
- [x] **Heatmap columns:** one column per Level of every Signal in `Signal.All` order (17), two-line headings as in issue
  41 (e.g. "Vulnerability / medium", "Open PRs / AI Garage"); each column knows whether it is a headline Level.
  (`HeatmapColumn.cs`)
- [x] **Heatmap colour and sort:** headline columns keep their colour scale; other columns show the count in neutral
  grey with no intensity. The row sort uses the headline columns only, in display order, then the repo name
  (`RepoOrder`). Colours for the new headline columns (Open PRs Dependabot / AI Garage) per theme. (`Heatmap.cs`,
  `RepoHeatmap.razor`, `dashboard.css`)
- [x] **Drill-down:** Open PRs filter by PR group like the other Levels; the item list shows each PR's group.
  (`Alerts.razor`)
- [x] **Digest and Cli:** the four PR columns appear through `Signal.OpenPrs.Levels` (HTML table, text lines, Cli
  table); check the Digest's row sort and the Cli now sort on the headline Levels, to stay the same rule as the heatmap.
- [x] **Tests:** PR classification (each login list, other Bot, User, a login in neither list), the `open_pr` migration
  on an old database, Open PR counts per group, the Open PRs tile number and breakdown, heatmap columns (17, headline
  flags), colour only on headline columns, sort on headline columns only (a tie on a headline column not broken by a
  non-headline one), the Digest's PR columns.
- [x] **Spec and glossary:** glossary **Open PR** loses _Avoid: Bot PR, Human PR_ and gains **PR group** (Dependabot,
  AI Garage, Other automation, Human); spec user stories 7 (Vulnerability breakdown), 12 (heatmap), 32 (every PR
  counted, now split by group), the data source contract line "No bot detection", the landing page heatmap columns,
  the Digest table, and the out-of-scope "Bot / human PR split".
- [x] Release as 1.2.0 (decided 2026-12-20: a significant change to the Collector, storage and settings): `<Version>`
  in `Directory.Build.props` and `TOOLSET.md`, commit, publish, fast-forward `main`.
### Verification (2026-12-20, developer machine, branch `issue/44-every-level-and-pr-split`)

- Verified: clean build with 0 warnings; the full suite passes (225 tests); `quality.ps1` passes (coverage 91–99% per
  backend project, no method above CRAP 15).
- New and updated tests: PR classification (each configured list, case-insensitive, configured lists replacing the
  defaults, other bot, person, no author); settings validation (login in both groups, blank login); the GitHub client
  keeps `user.login`/`user.type`; a Harvest groups, stores, reads back and counts PRs per group, with the Open PRs
  headline Dependabot + AI Garage and its breakdown line; an upgraded database (old `open_pr` without the new columns)
  reads before the Collector migrates it and gets groups after the next Harvest; the heatmap's 17 columns, their
  headline flags, counts, links, colour only on headline columns, and a tie on headline columns not broken by Medium,
  Error or human PRs; the Digest's PR group columns, links and text; the Cli JSON per group; a per-group sparkline
  shows a gap, not a zero, for days before PR groups existed.
- Found and fixed while testing: the read side opens the database read-only, so right after deployment (before the
  Collector's first Harvest adds the columns) selecting `author`/`pr_group` would have failed the dashboard; it now
  checks the columns first (empty strings, not `NULL`: Dapper cannot type a computed `NULL`). Also, PR sparklines would
  have drawn zero for every day before deployment; a day with no matching Daily Count is now a gap.
- Visual check on a static page using the app's real CSS (the signed-in app is out of reach from the agent session):
  Code Quality's seven-level breakdown fits one line in its card; headline cells coloured, other cells a muted
  uncoloured count with a lighter heading. **To confirm on the server:** the full 17-column heatmap at real widths
  (it scrolls horizontally when needed), the drill-down "Opened by" column, and the PR groups on real data.
- Tested on the Organization server before release (2026-12-20): dashboard (tally cards, 17-column heatmap, PR groups,
  drill-down), Digest and Cli confirmed working; the existing database upgraded in place.
- Not added: a test for the Cli's own row sort on headline Levels (the shared `RepoOrder` rule is tested through the
  heatmap and the Digest); no Web page test (the Web project is outside the quality bar).

### Also noticed

- `spec.md` line "Columns: Vuln Critical, Vuln High, Malware, Code Quality Critical/High, Code Quality Error, Secrets,
  Open PRs" (landing page section) still describes the pre-1.1 heatmap; issue 41 updated user story 12 but not this
  line. Fixed with this issue (landing page section rewritten).
