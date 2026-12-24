# 45: Tally cards count every level, and every heatmap column is coloured and sorted

Spec: [GitHub Informer spec](../spec.md)

**What to build:** users find the tally cards misleading: each big number counts only some of its levels (e.g.
Vulnerability counts Critical + High, not Medium and Low), while the breakdown line below lists them all. Requested
(2026-12-21): every big number is the **complete tally**, and the heatmap treats every column that has a number like
the headline columns do today.

This reverses [issue 44](./44-dashboard-every-level-and-pr-split.md) decisions 3 (big number counts "what matters") and
4 (only headline columns coloured and sorted).

**Blocked by:** None (can start immediately)

**Status:** claimed

**Branch:** `issue/45-complete-tally-and-heatmap`

### Requested

1. **Tally cards, big number = every level:**
   - Vulnerability: Critical + High + Medium + Low.
   - Code Quality: Critical + High + Medium + Low + Error + Warning + Note.
   - Open PRs: Dependabot + AI Garage + Other automation + Human.
   - Malware, Secrets: unchanged (single level).
   - Breakdown lines unchanged (they already list every level).
2. **Heatmap, every column coloured and sorted:** all 17 columns get a colour scale and drive the row sort (display
   order, then repo name), not only the former headline columns.

### Tasks

- [x] **Every Level counts:** `Signal.Dependabot`, `Signal.CodeQuality` and `Signal.OpenPrs` count all their Levels
  (`src/GitHubInformer.Core/Signal.cs`). `HeadlineLevels` is then the same as `Levels`: remove it (decided
  2026-12-21); tile value, delta and sparkline count every Level of the Signal.
- [x] **Open PRs history (decided 2026-12-21):** the Open PRs sparkline and delta work on the PR total, so the
  pre-1.2.0 `All` rows count and the history before 1.2.0 shows again.
- [x] **Heatmap colour (decided 2026-12-21):** two kinds of column.
  - **Flat (one colour for any non-zero count):**
    - Malware, Secrets, Vulnerability Critical, Code Quality Critical: deepest red.
    - Code Quality Warning, Note: pale orange.
    - Open PRs AI Garage: Crimson (`#dc143c`).
    - Open PRs Dependabot: MediumSlateBlue (`#7b68ee`).
    - Open PRs Other automation: SandyBrown (`#f4a460`).
    - Open PRs Human: DarkSeaGreen (`#8fbc8f`).
  - **Scaled (the previous heat rule: intensity relative to the column's own maximum, `Heatmap.cs`), deepest orange
    to pale orange:** Vulnerability High, Medium, Low; Code Quality High, Medium, Low, Error.
  - Zero cells stay as today. Every column still takes part in the row sort.
  Remove the `plain` (uncoloured) styling if nothing uses it any more. (`Heatmap.cs`, `RepoHeatmap.razor`, `dashboard.css`)
- [x] **Row sort:** the heatmap, the Digest (`CountTableModel`) and the Cli (`SnapshotTable`) sort on every column in
  display order, then repo name (`RepoOrder`).
- [x] **Unchanged (decided 2026-12-21):** alarm state and the 30-day trend (Critical/High only, Malware/Secrets
  episodes); the Vulnerability and Code Quality deltas keep the Alert tone (a rise of any level shows red).
- [x] **Tests:** tile numbers sum every level (Vulnerability, Code Quality, Open PRs); flat columns full
  intensity for any non-zero count; scaled columns relative to their own maximum; a
  tie on Critical/High broken by Medium, Error or Human PRs; Digest and Cli sort the same way.
- [x] **Spec and glossary:** user stories and landing page section describing the tally cards' big number and the
  heatmap's headline columns; glossary entries that define a headline, if any.
- [ ] Release as 1.3.0 (decided 2026-12-21): `<Version>` in `Directory.Build.props` and `TOOLSET.md` (done), commit, publish, fast-forward `main`.

### Verification (2026-12-21, developer machine, branch `issue/45-complete-tally-and-heatmap`)

- Implemented: `Signal.HeadlineLevels` and `IsHeadline` removed; `Snapshot.Total(signal)` sums every Level;
  `Signal.Includes(DailyCount)` selects a Signal's Daily Counts at any Level (so pre-1.2.0 Open PR `All` rows count).
  `HeatmapColumn.IsScaled` marks the seven scaled columns; flat columns get 100% intensity for any non-zero count.
  Heatmap, Digest and Cli sort on every column. `plain` heatmap styling removed; colours in `dashboard.css`, with
  `--cell-text` keeping counts readable on the lighter flat colours.
- Verified: clean Release build with 0 warnings; full suite passes (226 tests); `quality.ps1` passes (coverage
  91–99% per backend project, no method above CRAP 15).
- New and updated tests: tile totals count every Level (Vulnerability 8, Code Quality 10, Open PRs 5) and their deltas;
  the Open PR total series counts a pre-PR-group `All` day; the 17 columns' scaled flags; scaled intensity relative to
  the column maximum, flat columns 100%; a Vulnerability High tie broken by Medium, then Code Quality Error, then
  human PRs; the Digest ranks a repo with a human PR above a clean one.
- Glossary: **Headline Level** removed. Spec: user stories 7, 12, 32, the tile totals and the heatmap section.
- **To confirm on the server:** the colours in both themes at real widths (not checked visually here).
