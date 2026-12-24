# 30: Coverage and CRAP quality gate

Spec: [GitHub Informer spec](../spec.md)

**What to build:** one command a developer runs locally that proves the backend meets the quality bar: **at least 80% line coverage in every backend project** and **no method with a CRAP score above 15**. It exits non-zero when either is broken.

**Blocked by:** None (can start immediately)

**Status:** resolved

- [x] Every test project can produce Cobertura coverage on Microsoft.Testing.Platform (the coverage extension is referenced centrally for test projects).
- [x] A repo script (e.g. `quality.ps1`) runs each test project separately with its own coverage file, then merges them so a line counts as covered if any test project hits it.
- [x] Per-project line coverage is reported and checked against **80%** for the backend projects: Core, Data, GitHub, Components, Cli, Collector. **Web is excluded for now** (dashboard testing deferred by the user) and the exclusion is visible in the script's settings and output.
- [x] Per-method CRAP is computed with the formula `complexity² × (1 − coverage)³ + complexity`. Complexity comes from Crap4DotNet. Coverage is recomputed from the merged line data over each method's lines, because Crap4DotNet mis-attributes async/record coverage. Any backend method **above 15** fails the gate.
- [x] Output: a readable table (per project %, offending methods) plus the merged/recomputed files under a git-ignored output folder; exit code 0 on pass, 1 on fail.
- [x] TOOLSET.md documents the gate (how to run, thresholds, the recomputation and why). The spec's Testing Decisions are amended: host test projects are allowed, and the quality bar is 80% per backend project and CRAP ≤ 15.
- [x] Running the gate today reports the current gaps (expected to fail until tickets 31–34 land); record the baseline numbers in this ticket.

Background: the first measurement (2026-12-19) and its method are in the orchestrator's notes; current gaps: Core 77.4%, Cli 73.3%, Collector unmeasured; CRAP > 15 in `SharedSettingsValidator.Validate` (210), `HarvestWorker.HarvestOnceAsync` (30), `CountTableModel.ForDrillDown` (30), `DailySeries.Episodes` (30).

## Baseline (2026-12-19, first run of `.\quality.ps1`, exit code 1)

Acceptance criteria were done in the listed order; no reordering.

| Project | Line % | Covered / lines | Status |
|---|---|---|---|
| Core | 77.4 | 398 / 514 | FAIL |
| Data | 98.3 | 287 / 292 | ok |
| GitHub | 93.9 | 338 / 360 | ok |
| Components | 84.3 | 263 / 312 | ok |
| Cli | 73.3 | 376 / 513 | FAIL |
| Collector | 0 | 0 / 0 | FAIL (no test project reaches it) |
| Web | 4.3 | 16 / 375 | excluded |

Methods with CRAP > 15 (189 methods analysed):

| Project | Method | Complexity | Coverage | CRAP |
|---|---|---|---|---|
| Core | `SharedSettingsValidator.Validate` | 14 | 0 | 210 |
| Core | `DailySeries.Episodes` | 5 | 0 | 30 |
| Collector | `HarvestWorker.HarvestOnceAsync` | 5 | 0 (tool value) | 30 |
| Components | `CountTableModel.ForDrillDown` | 5 | 0 | 30 |
| Cli | `Program.<Main>$` | 4 | 0 | 20 |

Not checked (Web excluded): Web `Program.<Main>$` CRAP 6. The recomputation matters: Crap4DotNet alone reports `ConditionalRequestHandler.SendAsync` at CRAP 90 (0%); the merged lines give 91% and CRAP 9.1.
