# 31: Core to 80% coverage and CRAP ≤ 15

Spec: [GitHub Informer spec](../spec.md)

**What to build:** Core's behaviour is covered by tests well enough to pass the quality gate: at least 80% line coverage, and no Core method above CRAP 15.

**Blocked by:** 30 (Coverage and CRAP quality gate)

**Status:** resolved

- [x] `SharedSettingsValidator.Validate` is tested through every rule it enforces (valid settings, each invalid field, boundary values such as `HarvestIntervalMinutes` = 4/5, `HistoryRetentionDays`, `StaleWarningAfterMinutes`, empty/blank Watched Repos, bad organization URL, missing paths).
- [x] `DailySeries.Episodes` is tested (no episodes, one span, several spans, span reaching today, gaps).
- [x] Other uncovered Core behaviour flagged by the gate is tested until Core ≥ 80%; tests assert observable behaviour, not internals.
- [x] The quality gate shows Core ≥ 80% and no Core method above 15.